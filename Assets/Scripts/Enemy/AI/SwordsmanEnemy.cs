using UnityEngine;

/// <summary>
/// Melee enemy. Combat loop: get an attack slot (or circle the player), approach,
/// telegraphed wind-up, swing, recovery (strafe or step back), repeat.
/// Everything outside combat is handled by <see cref="EnemyBase"/>.
/// </summary>
public class SwordsmanEnemy : EnemyBase
{
    enum Phase { Approach, WindUp, Recovery }

    [Tooltip("The swing's hit check is centred here. Usually a child about 1 m in front.")]
    [SerializeField] private Transform attackPoint;

    /// <summary>A wind-up started; the value is the seconds until the swing deals damage. Used by EnemyAnimator.</summary>
    public event System.Action<float> WindupStarted;
    /// <summary>The swing dealt its damage (end of the wind-up).</summary>
    public event System.Action Swung;
    /// <summary>A running wind-up was cancelled (stagger, stun, lost sight, leash, death).</summary>
    public event System.Action WindupCancelled;

    private Phase phase;
    private float phaseEndTime;
    private int circleDirection = 1;
    private bool recoveryStrafe;
    private float strafeRadius;

    protected override void Awake()
    {
        base.Awake();
        if (attackPoint == null)
        {
            Debug.LogWarning(name + ": Attack Point is not assigned, swings will miss.", this);
        }
    }

    protected override void OnCombatStarted()
    {
        phase = Phase.Approach;
        circleDirection = Random.value < 0.5f ? -1 : 1;
    }

    protected override void OnCombatInterrupted()
    {
        // Cancels a running wind-up. The base class releases the slot and the telegraph.
        if (phase == Phase.WindUp)
        {
            WindupCancelled?.Invoke();
        }
        phase = Phase.Approach;
    }

    protected override void TickCombat()
    {
        switch (phase)
        {
            case Phase.Approach: TickApproach(); break;
            case Phase.WindUp: TickWindUp(); break;
            case Phase.Recovery: TickRecovery(); break;
        }
    }

    private void TickApproach()
    {
        FaceTarget(Data.turnSpeed);

        if (!TryGetAttackSlot())
        {
            // No slot: wait on a circle around the player.
            float radius = Mathf.Clamp(DistanceToTarget, Data.circleDistanceMin, Data.circleDistanceMax);
            Orbit(radius, circleDirection, Data.circleSpeed);
            return;
        }

        if (DistanceToTarget <= Data.attackRange)
        {
            StopMoving();
            SetTelegraph(true);
            phase = Phase.WindUp;
            phaseEndTime = Time.time + Data.windupDuration;
            WindupStarted?.Invoke(Data.windupDuration);
            return;
        }

        MoveTo(Target.position, Data.runSpeed);
    }

    private void TickWindUp()
    {
        // Slow turn, so a sidestep during the wind-up can dodge the swing.
        FaceTarget(Data.windupTurnSpeed);
        if (Time.time >= phaseEndTime)
        {
            Swing();
        }
    }

    private void Swing()
    {
        SetTelegraph(false);
        GameSfx.Play(SfxId.EnemySwing, transform.position);
        DealSwingDamage();
        Swung?.Invoke();
        ReleaseAttackSlot();
        StartRecovery();
    }

    private void DealSwingDamage()
    {
        if (attackPoint == null)
        {
            return;
        }

        Collider[] hits = Physics.OverlapSphere(attackPoint.position, Data.attackHitRadius, Data.targetLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider hit in hits)
        {
            // Only the player: walls and props on the same layer have no Health,
            // and other enemies are on the Enemy layer.
            Health target = hit.GetComponentInParent<Health>();
            if (target == null || target != TargetHealth || target.IsDead)
            {
                continue;
            }

            target.TakeDamage(new DamageInfo
            {
                amount = Data.attackDamage,
                sourcePosition = transform.position, // the player's front-only block checks against this
                attacker = gameObject,
                unblockable = false
            });
            return; // one hit per swing
        }
    }

    private void StartRecovery()
    {
        phase = Phase.Recovery;
        phaseEndTime = Time.time + Random.Range(Data.recoveryMin, Data.recoveryMax);
        recoveryStrafe = Random.value < 0.5f;

        if (recoveryStrafe)
        {
            strafeRadius = DistanceToTarget;
            circleDirection = Random.value < 0.5f ? -1 : 1;
        }
        else
        {
            Vector3 away = Flat(transform.position - Target.position);
            if (away == Vector3.zero)
            {
                away = -transform.forward;
            }
            MoveTo(transform.position + away.normalized * Data.backstepDistance, Data.walkSpeed);
        }
    }

    private void TickRecovery()
    {
        FaceTarget(Data.turnSpeed);
        if (recoveryStrafe)
        {
            Orbit(strafeRadius, circleDirection, Data.circleSpeed);
        }

        if (Time.time >= phaseEndTime)
        {
            phase = Phase.Approach;
        }
    }

    protected override void OnDrawGizmosSelected()
    {
        base.OnDrawGizmosSelected();
        if (attackPoint != null && Data != null)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(attackPoint.position, Data.attackHitRadius);
        }
    }
}
