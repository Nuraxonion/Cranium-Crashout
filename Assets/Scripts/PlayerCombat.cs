using System.Collections.Generic;
using System.Collections;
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

    float nextAttackTime = 0f;
    int comboStep = 0;
    float lastAttackTime;
    HeadLauncher headLauncher; // optional, so the throw click doesn't also swing the sword
    Health health;             // optional, a dead player can't attack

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

        if (attackPoint == null)
        {
            Debug.LogWarning("PlayerCombat on " + name + ": Attack Point is not assigned, attacks are disabled.", this);
        }
    }

    void Update()
    {
        // dead players can't attack until they respawn
        if (health != null && health.IsDead)
            return;

        // reset combo
        if (Time.time - lastAttackTime > comboResetTime)
        {
            comboStep = 0;
        }

        // the attack button throws the head while aiming. IsAimHeld is read straight from the
        // input, so this holds no matter whether HeadLauncher updates before or after us.
        if (headLauncher != null && (headLauncher.IsAiming || headLauncher.IsAimHeld))
            return;

        // attack on the Attack action (left mouse / RT)
        if (GameInput.Attack.WasPressedThisFrame())
        {
            if (Time.time >= nextAttackTime)
            {
                Attack();
                nextAttackTime = Time.time + attackCooldown;
            }
        }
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

        // the Animator needs triggers Attack1, Attack2, Attack3
        if (animator != null)
        {
            animator.SetTrigger("Attack" + comboStep);
        }

        // deal damage slightly later so it matches the hit moment in the animation
        Invoke("DealDamage", HitDelay);
    }

    void DealDamage()
    {
        // an attack clicked just before dying still lands HitDelay later (Invoke); skip it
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
        info.amount = comboStep == 3 ? damage * 2 : damage;
        info.sourcePosition = transform.position; // the target's front-only block checks against this
        info.attacker = gameObject;
        info.unblockable = false;

        foreach (Health hp in targets)
        {
            hp.TakeDamage(info);
            Debug.Log("Hit " + hp.name);
        }

        OnAttackResolved?.Invoke(attackPoint.position, attackRange, new List<Health>(targets));
    }
    public void IncreaseAttackSpeed(float amount, float duration) =>
        StartCoroutine(ReduceAttackCD(amount, duration));

    IEnumerator ReduceAttackCD(float amount, float duration)
    {
            attackCooldown /= amount;
            yield return new WaitForSeconds(duration);
            attackCooldown *= amount;
    }
    public void IncreaseDamage(float amount, float duration) =>
        StartCoroutine(ReduceAttackCD(amount, duration));

    IEnumerator BoostDamage(float amount, float duration)
    {
        damage *= amount;
        yield return new WaitForSeconds(duration);
        damage /= amount;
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
