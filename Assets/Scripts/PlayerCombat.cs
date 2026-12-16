using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// player combat system (sword), third-person view
// attach this script to the player
public class PlayerCombat : MonoBehaviour
{
    public Animator animator;
    public Transform attackPoint; // empty object in front of the player, the hit is measured from here
    public float attackRange = 1.2f;
    public LayerMask enemyLayers; // enemy layer, so the player does not hit themselves

    public float damage = 20f;
    public float attackCooldown = 0.6f; // how long to wait between attacks
    public float comboResetTime = 1f;   // combo resets if you do not attack for this long

    [Tooltip("Remember an attack click made shortly before the cooldown ends, and swing as soon as it does. Off = clicks during the cooldown are ignored.")]
    public bool bufferAttackInput = true;
    [Tooltip("How long before the cooldown ends a click is still remembered (s).")]
    public float inputBufferTime = 0.2f;

    [Header("Block")]
    [Tooltip("Block energy when full (units). Blocking drains it; when it runs empty the block turns off and is locked. The block angle is on Health (Block Angle).")]
    [Min(0.01f)] public float maxBlockEnergy = 30f;
    [Tooltip("Energy lost per second while blocking (units/s). 30 / 10 = 3 s of blocking from full. Blocked hits cost nothing extra.")]
    [Min(0f)] public float blockDrainPerSecond = 10f;
    [Tooltip("Energy regained per second once recharging (units/s), up to Max Block Energy.")]
    [Min(0f)] public float blockRechargePerSecond = 10f;
    [Tooltip("Seconds after the block is released (or the bar runs empty) before recharging starts. Blocking again stops the recharge; releasing restarts this delay.")]
    [Min(0f)] public float blockRechargeDelay = 0.5f;
    [Tooltip("Seconds the block stays locked after the bar ran empty. Recharging already runs during the lock (after its delay). After the lock, block has to be pressed again.")]
    [Min(0f)] public float blockEmptyLock = 2f;

    // Never attack faster than the delayed hit check, so swings and hits stay in step.
    public const float MinAttackCooldown = HitDelay;

    // ---- Block state, for a HUD bar later ----

    /// <summary>Current block energy (units, 0..MaxBlockEnergy).</summary>
    public float BlockEnergy { get; private set; }
    /// <summary>Block energy when full (units).</summary>
    public float MaxBlockEnergy => maxBlockEnergy;
    /// <summary>Block energy as 0..1.</summary>
    public float BlockEnergy01 => maxBlockEnergy > 0f ? Mathf.Clamp01(BlockEnergy / maxBlockEnergy) : 0f;
    /// <summary>True while the player is actually blocking.</summary>
    public bool IsBlocking { get; private set; }
    /// <summary>True during the lock after the bar ran empty.</summary>
    public bool IsBlockLocked => Time.time < blockLockedUntil;
    /// <summary>Seconds left of the lock after the bar ran empty (0 when not locked).</summary>
    public float BlockLockRemaining => Mathf.Max(0f, blockLockedUntil - Time.time);
    /// <summary>True from an attack click until that attack has fully finished; no block and no new attack (except the buffered one) meanwhile.</summary>
    public bool IsAttacking => Time.time < nextAttackTime;

    /// <summary>Raised when the block energy changes: (current, max).</summary>
    public event System.Action<float, float> BlockEnergyChanged;
    /// <summary>Raised when blocking starts (true) or ends (false).</summary>
    public event System.Action<bool> BlockStateChanged;
    /// <summary>Raised when the empty-bar lock starts (true) or ends (false).</summary>
    public event System.Action<bool> BlockLockChanged;

    float blockLockedUntil = float.NegativeInfinity;
    float blockRechargeStartTime = float.NegativeInfinity; // recharge runs from this Time.time on (while not blocking)
    bool blockNeedsNewPress; // a held block button doesn't count until released / pressed again
    bool blockLockReported;  // BlockLockChanged(true) was raised and its end not yet
    bool wasDead;

    float nextAttackTime = 0f;
    bool attackQueued;  // a buffered click waiting for the cooldown to end
    int comboStep = 0;
    float lastAttackTime;
    HeadLauncher headLauncher; // optional, so the throw click doesn't also swing the sword
    Health health;             // optional, a dead player can't attack
    PlayerBuffs buffs;         // optional, crystal buffs (attack speed, damage)

    /// <summary>Raised every time the hit check runs: sphere center, radius, and the targets that were hit. Used by CombatDebugDraw.</summary>
    public event System.Action<Vector3, float, List<Health>> OnAttackResolved;

    /// <summary>Seconds between the attack click and the hit check (matches the swing animation).</summary>
    public const float HitDelay = 0.25f;

    /// <summary>Time.time of the last attack click. PlayerMovement uses it to face the camera during the swing.</summary>
    public float AttackStartTime { get; private set; } = float.NegativeInfinity;

    /// <summary>Raised right before the hit check reads the attack point, so the body can finish turning.</summary>
    public event System.Action HitCheckStarting;

    void Awake()
    {
        headLauncher = GetComponent<HeadLauncher>();
        health = GetComponent<Health>();
        BlockEnergy = maxBlockEnergy;
        if (health != null)
        {
            health.OnBlocked += HandleBlocked;
        }

        if (attackPoint == null)
        {
            Debug.LogWarning("PlayerCombat on " + name + ": Attack Point is not assigned, attacks are disabled.", this);
        }
    }

    void OnDestroy()
    {
        if (health != null)
        {
            health.OnBlocked -= HandleBlocked;
        }
    }

    // Health raises OnBlocked only for a hit stopped by the front-cone block.
    void HandleBlocked(DamageInfo info)
    {
        GameSfx.Play(SfxId.Block, transform.position);
    }

    void Update()
    {
        bool dead = health != null && health.IsDead;
        // Attack first: an attack started this frame turns the block off in the same frame.
        UpdateAttack(dead);
        UpdateBlock(dead);
    }

    void UpdateAttack(bool dead)
    {
        // dead players can't attack until they respawn
        if (dead)
        {
            attackQueued = false;
            return;
        }

        // reset combo
        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        // the attack button throws the head while aiming. IsAimHeld is read straight from the
        // input, so this holds no matter whether HeadLauncher updates before or after us.
        if (headLauncher != null && (headLauncher.IsAiming || headLauncher.IsAimHeld))
        {
            attackQueued = false;
            return;
        }

        // attack on the Attack action (left mouse / RT); a click shortly before the cooldown ends is buffered
        if (GameInput.Attack.WasPressedThisFrame())
        {
            if (Time.time >= nextAttackTime)
            {
                StartAttack();
                return;
            }
            if (bufferAttackInput && nextAttackTime - Time.time <= inputBufferTime)
            {
                attackQueued = true;
            }
        }

        if (attackQueued && Time.time >= nextAttackTime)
        {
            StartAttack();
        }
    }

    // Block rules:
    // - No block while an attack runs (IsAttacking). A block pressed during the swing starts after it, if still held.
    // - Energy drains while blocking. Empty: block off, locked for blockEmptyLock, then a new press is needed.
    // - Recharge starts blockRechargeDelay after the block ends (released, attack, empty) and stops while blocking.
    void UpdateBlock(bool dead)
    {
        float now = Time.time;

        if (wasDead && !dead)
        {
            // Respawned: full bar, no lock, no leftover "press again".
            wasDead = false;
            blockLockedUntil = float.NegativeInfinity;
            blockNeedsNewPress = false;
            blockRechargeStartTime = float.NegativeInfinity;
            SetBlockEnergy(maxBlockEnergy);
        }

        // The empty-bar lock ending (for the HUD bar). Also checked while dead, so it doesn't stay grey.
        if (blockLockReported && !IsBlockLocked)
        {
            blockLockReported = false;
            BlockLockChanged?.Invoke(false);
        }

        if (dead)
        {
            wasDead = true;
            StopBlocking(now);
            return;
        }

        bool held = GameInput.Block.IsPressed();
        bool pressed = GameInput.Block.WasPressedThisFrame();

        // A release or a fresh press clears "press again", but not during the lock: after the
        // lock the block needs a press made after it ended.
        if (!IsBlockLocked && (!held || pressed))
        {
            blockNeedsNewPress = false;
        }

        bool canBlock = held && !blockNeedsNewPress && !IsBlockLocked && !IsAttacking && BlockEnergy > 0f;

        if (canBlock)
        {
            StartBlocking();
            SetBlockEnergy(BlockEnergy - blockDrainPerSecond * Time.deltaTime);
            if (BlockEnergy <= 0f)
            {
                // Empty: off, locked, and only a new press (after the lock) blocks again.
                StopBlocking(now);
                blockNeedsNewPress = true;
                blockLockedUntil = now + blockEmptyLock;
                if (blockEmptyLock > 0f)
                {
                    blockLockReported = true;
                    BlockLockChanged?.Invoke(true);
                }
            }
            return;
        }

        StopBlocking(now);

        // Max Block Energy lowered in Play mode: never stay above it.
        if (BlockEnergy > maxBlockEnergy)
        {
            SetBlockEnergy(maxBlockEnergy);
        }
        if (now >= blockRechargeStartTime && BlockEnergy < maxBlockEnergy)
        {
            SetBlockEnergy(Mathf.Min(maxBlockEnergy, BlockEnergy + blockRechargePerSecond * Time.deltaTime));
        }
    }

    void StartBlocking()
    {
        if (IsBlocking)
        {
            return;
        }
        IsBlocking = true;
        if (health != null)
        {
            health.Blocking();
        }
        BlockStateChanged?.Invoke(true);
    }

    // Ends a running block and restarts the recharge delay. Does nothing if not blocking.
    void StopBlocking(float now)
    {
        if (!IsBlocking)
        {
            return;
        }
        IsBlocking = false;
        if (health != null)
        {
            health.NotBlocking();
        }
        blockRechargeStartTime = now + blockRechargeDelay;
        BlockStateChanged?.Invoke(false);
    }

    void SetBlockEnergy(float value)
    {
        value = Mathf.Max(0f, value);
        if (value == BlockEnergy)
        {
            return;
        }
        BlockEnergy = value;
        BlockEnergyChanged?.Invoke(BlockEnergy, maxBlockEnergy);
    }

    void StartAttack()
    {
        attackQueued = false;

        // Attack beats block: a block held now turns off (UpdateBlock, same frame) and stays off
        // until the button is released or pressed again.
        if (GameInput.Block.IsPressed())
        {
            blockNeedsNewPress = true;
        }

        Attack();
        // attack speed buff shortens the cooldown, never below the hit delay
        float speed = BuffMultiplier(BuffType.AttackSpeed);
        float cooldown = Mathf.Max(MinAttackCooldown, attackCooldown / speed);
        nextAttackTime = Time.time + cooldown;
    }

    void Attack()
    {
        // warning is logged once in Awake
        if (attackPoint == null)
            return;

        comboStep++;
        if (comboStep > 3)
        {
            comboStep = 1;
        }
        lastAttackTime = Time.time;
        AttackStartTime = Time.time;
        GameSfx.Play(SfxId.Attack, transform.position);

        // the Animator needs triggers Attack1, Attack2, Attack3
        if (animator != null)
        {
            animator.SetTrigger("Attack" + comboStep);
        }

        // deal damage slightly later so it matches the hit moment in the animation;
        // the hit keeps its own combo step, even if the next swing has started by then
        StartCoroutine(DealDamageAfterDelay(comboStep));
    }

    IEnumerator DealDamageAfterDelay(int step)
    {
        yield return new WaitForSeconds(HitDelay);
        DealDamage(step);
    }

    void DealDamage(int step)
    {
        // an attack clicked just before dying still lands HitDelay later; skip it
        if (health != null && health.IsDead)
            return;

        // lets PlayerMovement snap to the camera direction before the attack point is read
        HitCheckStarting?.Invoke();

        Collider[] hitEnemies = Physics.OverlapSphere(attackPoint.position, attackRange, enemyLayers);

        // collect each Health once, even if several of its colliders were hit
        HashSet<Health> targets = new HashSet<Health>();

        foreach (Collider enemy in hitEnemies)
        {
            Health hp = enemy.GetComponentInParent<Health>();
            if (hp != null && !hp.IsDead)
            {
                targets.Add(hp);
            }
        }
        
        DamageInfo info = new DamageInfo();
        // third hit in the combo is stronger
        info.amount = (step == 3 ? damage * 2 : damage) * BuffMultiplier(BuffType.Damage);
        info.sourcePosition = transform.position; // the target's front-only block checks against this
        info.attacker = gameObject;
        info.unblockable = false;

        foreach (Health hp in targets)
        {
            hp.TakeDamage(info);
            Debug.Log("Hit " + hp.name + " for " + info.amount);
        }

        OnAttackResolved?.Invoke(attackPoint.position, attackRange, new List<Health>(targets));
    }
    // Buffs (crystals) multiply here; damage and attackCooldown themselves stay as the weapon / Inspector set them.
    float BuffMultiplier(BuffType type)
    {
        if (buffs == null)
            buffs = GetComponent<PlayerBuffs>(); // added on the first crystal use
        return buffs != null ? buffs.Multiplier(type) : 1f;
    }

    // draws the red attack sphere in the editor when the player is selected
    void OnDrawGizmosSelected()
    {
        if (attackPoint == null)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(attackPoint.position, attackRange);
    }
}
