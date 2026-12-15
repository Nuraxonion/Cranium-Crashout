using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Drives an enemy's animated body (e.g. SwordsmanBodyRig, nested in Swordsman.prefab) from the AI.
/// Sits on the rig's root; finds EnemyBase, NavMeshAgent and Health in its parents.
///
/// - Idle / Walk from the agent's speed. Walk is one clip, played faster when running (Walk Clip Speed).
/// - Attack (SwordsmanEnemy only): the clip is timed to the wind-up, so its strike frame (Hit Time)
///   lands exactly when the swing deals damage. During the wind-up it holds the clip's first frame
///   (ready pose, while the body pulses), then swings at Swing Speed; after the hit it plays out.
///   A cancelled wind-up blends back to Idle / Walk.
/// - Staggered / Stunned: the pose freezes until the enemy recovers.
/// - Death: the pose freezes; EnemyBase tips the whole enemy over as before.
///
/// Animator setup: Tools > Cranium Crashout > Setup Enemy Animation.
/// </summary>
public class EnemyAnimator : MonoBehaviour
{
    static readonly int SpeedId = Animator.StringToHash("Speed");
    static readonly int WalkSpeedMulId = Animator.StringToHash("WalkSpeedMul");
    static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");
    const string AttackState = "Attack";
    const string IdleState = "Idle";

    [Tooltip("The Animator on the model (filled in by the setup tool).")]
    [SerializeField] private Animator animator;

    [Header("Walk")]
    [Tooltip("Ground speed (m/s) at which the Walk clip plays at normal speed. Faster movement plays it faster.")]
    [SerializeField, Min(0.1f)] private float walkClipSpeed = 1.5f;
    [Tooltip("Limits for the Walk playback speed (x normal).")]
    [SerializeField] private Vector2 walkSpeedMulRange = new Vector2(0.6f, 2.5f);
    [Tooltip("Below this speed (m/s) the enemy counts as standing (Idle).")]
    [SerializeField, Min(0f)] private float idleBelow = 0.1f;
    [Tooltip("Smoothing of the speed value (s), so Idle / Walk doesn't flicker.")]
    [SerializeField, Min(0f)] private float speedSmoothing = 0.1f;

    [Header("Attack (Swordsman)")]
    [Tooltip("Time in the Attack clip (s) where the sword hits. This frame is lined up with the moment the swing deals damage.")]
    [SerializeField, Min(0.01f)] private float hitTime = 0.32f;
    [Tooltip("Playback speed of the swing (x normal). If the swing wouldn't fit into the wind-up, it is sped up to fit.")]
    [SerializeField, Min(0.1f)] private float swingSpeed = 1f;
    [Tooltip("Blend into the attack's ready pose at the start of the wind-up (s).")]
    [SerializeField, Min(0f)] private float attackBlendIn = 0.1f;
    [Tooltip("Blend back to Idle / Walk when a wind-up is cancelled (s).")]
    [SerializeField, Min(0f)] private float cancelBlend = 0.15f;

    private EnemyBase enemy;
    private SwordsmanEnemy swordsman;
    private NavMeshAgent agent;
    private Health health;

    private float smoothedSpeed;
    private bool swingPending;     // holding the ready pose, swing starts at swingStartTime
    private float swingStartTime;
    private float pendingSwingSpeed;
    private bool attacking;        // from wind-up start until the hit (or the cancel)
    private bool frozen;
    private bool dead;

    private void Awake()
    {
        enemy = GetComponentInParent<EnemyBase>();
        swordsman = enemy as SwordsmanEnemy;
        agent = GetComponentInParent<NavMeshAgent>();
        health = GetComponentInParent<Health>();
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (animator == null || enemy == null)
        {
            Debug.LogWarning(name + ": EnemyAnimator needs an Animator below it and an EnemyBase above it. Run Tools > Cranium Crashout > Setup Enemy Animation.", this);
            enabled = false;
        }
    }

    private void OnEnable()
    {
        if (swordsman != null)
        {
            swordsman.WindupStarted += HandleWindupStarted;
            swordsman.Swung += HandleSwung;
            swordsman.WindupCancelled += HandleWindupCancelled;
        }
        if (health != null)
        {
            health.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        if (swordsman != null)
        {
            swordsman.WindupStarted -= HandleWindupStarted;
            swordsman.Swung -= HandleSwung;
            swordsman.WindupCancelled -= HandleWindupCancelled;
        }
        if (health != null)
        {
            health.OnDied -= HandleDied;
        }
    }

    private void Update()
    {
        if (dead)
        {
            return;
        }

        // Staggered / Stunned: hold the pose; on recovery carry on (a frozen attack blends out).
        bool shouldFreeze = enemy.State == EnemyState.Staggered || enemy.State == EnemyState.Stunned;
        if (shouldFreeze != frozen)
        {
            frozen = shouldFreeze;
            animator.speed = frozen ? 0f : 1f;
            if (!frozen && !attacking)
            {
                LeaveAttack(cancelBlend);
            }
        }
        if (frozen)
        {
            return;
        }

        if (swingPending && Time.time >= swingStartTime)
        {
            swingPending = false;
            animator.SetFloat(AttackSpeedId, pendingSwingSpeed);
        }

        float speed = agent != null && agent.enabled ? new Vector3(agent.velocity.x, 0f, agent.velocity.z).magnitude : 0f;
        float t = speedSmoothing > 0f ? 1f - Mathf.Exp(-Time.deltaTime / speedSmoothing) : 1f;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, t);
        float shown = smoothedSpeed < idleBelow ? 0f : smoothedSpeed;
        animator.SetFloat(SpeedId, shown);
        animator.SetFloat(WalkSpeedMulId, Mathf.Clamp(shown / walkClipSpeed, walkSpeedMulRange.x, walkSpeedMulRange.y));
    }

    // Wind-up started: hold the ready pose, then swing so the strike frame lands when the wind-up ends.
    private void HandleWindupStarted(float windup)
    {
        if (dead)
        {
            return;
        }
        attacking = true;

        float speed = swingSpeed;
        float swingDuration = hitTime / speed;
        if (swingDuration > windup && windup > 0f)
        {
            speed = hitTime / windup; // the swing wouldn't fit into this wind-up: play it faster
            swingDuration = windup;
        }
        pendingSwingSpeed = speed;
        swingStartTime = Time.time + Mathf.Max(0f, windup - swingDuration);
        swingPending = true;

        animator.SetFloat(AttackSpeedId, 0f); // hold frame 0 until the swing starts
        animator.CrossFadeInFixedTime(AttackState, attackBlendIn, 0, 0f);
    }

    // The damage moment: make sure the clip runs and let it play out at normal speed.
    private void HandleSwung()
    {
        attacking = false;
        swingPending = false;
        animator.SetFloat(AttackSpeedId, 1f);
    }

    private void HandleWindupCancelled()
    {
        attacking = false;
        swingPending = false;
        // A stagger / stun freezes the pose this frame; the blend out happens on recovery instead.
        if (enemy.State != EnemyState.Staggered && enemy.State != EnemyState.Stunned && !dead)
        {
            LeaveAttack(cancelBlend);
        }
    }

    private void LeaveAttack(float blend)
    {
        animator.SetFloat(AttackSpeedId, 1f);
        if (animator.GetCurrentAnimatorStateInfo(0).IsName(AttackState) || animator.IsInTransition(0))
        {
            animator.CrossFadeInFixedTime(IdleState, blend, 0);
        }
    }

    // Freeze the pose; EnemyBase tips the enemy over (Rigidbody on the root).
    private void HandleDied()
    {
        dead = true;
        swingPending = false;
        animator.speed = 0f;
    }
}
