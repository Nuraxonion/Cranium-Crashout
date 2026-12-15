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

    // Never attack faster than the delayed hit check, so swings and hits stay in step.
    public const float MinAttackCooldown = HitDelay;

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
        // dead players can't attack until they respawn
        if (health != null && health.IsDead)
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

    void StartAttack()
    {
        attackQueued = false;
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
