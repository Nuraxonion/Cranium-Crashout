using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum EnemyState { Wander, Combat, Return, Staggered, Stunned, Dead }

/// <summary>
/// Shared enemy brain: state machine, detection, wandering, leash/return, stagger, stun,
/// knockback and death. Child classes only implement their combat behaviour in
/// <see cref="TickCombat"/>. All values come from <see cref="EnemyData"/>.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Health))]
public abstract class EnemyBase : MonoBehaviour
{
    // Random points tried per wander attempt before waiting and trying again.
    const int WanderSampleAttempts = 10;
    // How far NavMesh.SamplePosition may look for the closest NavMesh spot to a wanted point (m).
    const float NavMeshSampleDistance = 2f;
    // Line segments of the sight cone's arc in the gizmo.
    const int GizmoArcSegments = 24;
    const string PlayerTag = "Player";

    static readonly List<EnemyBase> allEnemies = new List<EnemyBase>();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static bool warnedNoCoordinator;

    [SerializeField] private EnemyData data;

    public EnemyState State { get; private set; } = EnemyState.Wander;
    public float StaggerMeter { get; private set; }
    public float StaggerLimit => health != null && data != null ? health.MaxHealth * data.staggerFactor : 0f;

    /// <summary>True while the "!" should show above the head.</summary>
    public bool IsAlerting => Time.time < alertIndicatorUntil;

    public EnemyData Data => data;

    protected NavMeshAgent Agent { get; private set; }
    protected Health TargetHealth { get; private set; }
    protected Transform Target => TargetHealth != null ? TargetHealth.transform : null;
    protected bool HasAttackSlot { get; private set; }

    /// <summary>Flat (XZ) distance to the player, or infinity if there is none.</summary>
    protected float DistanceToTarget => Target != null ? Flat(Target.position - transform.position).magnitude : float.PositiveInfinity;

    private Health health;
    private Collider targetCollider;
    private Vector3 spawnPoint;

    // Wander
    private bool wanderMoving;
    private float wanderWaitUntil;

    // Aggro: the short reaction pause before Combat
    private bool aggroPending;
    private float aggroAt;
    private float alertIndicatorUntil;

    private float lastSeenTime;
    private float stateEndTime; // end of Staggered / Stunned

    private Vector3 knockbackVelocity;
    private Vector3 lastHitSource;
    private bool hasLastHit;

    // Tint (hit flash and wind-up telegraph)
    private Renderer[] renderers;
    private Color[] baseColors;
    private MaterialPropertyBlock propertyBlock;
    private float flashUntil;
    private Color flashColor;
    private bool telegraphOn;
    private bool tinted;

    private bool AgentReady => Agent != null && Agent.enabled && Agent.isOnNavMesh;

    // ------------------------------------------------------------------ lifecycle

    protected virtual void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        spawnPoint = transform.position;

        renderers = GetComponentsInChildren<Renderer>();
        baseColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            Material mat = renderers[i].sharedMaterial;
            baseColors[i] = mat != null && mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId) : Color.white;
        }
        propertyBlock = new MaterialPropertyBlock();

        if (data == null)
        {
            Debug.LogError(name + ": no EnemyData assigned, AI disabled.", this);
            enabled = false;
        }
    }

    protected virtual void OnEnable()
    {
        allEnemies.Add(this);
        health.OnDamaged += HandleDamaged;
        health.OnDied += HandleDied;
    }

    protected virtual void OnDisable()
    {
        allEnemies.Remove(this);
        health.OnDamaged -= HandleDamaged;
        health.OnDied -= HandleDied;
        ReleaseAttackSlot();
    }

    protected virtual void Start()
    {
        GameObject player = GameObject.FindWithTag(PlayerTag);
        if (player != null)
        {
            TargetHealth = player.GetComponentInParent<Health>();
            targetCollider = player.GetComponent<Collider>();
        }
        if (TargetHealth == null)
        {
            Debug.LogWarning(name + ": no object tagged Player with a Health found. The enemy only wanders.", this);
        }

        Agent.speed = data.walkSpeed;
        Agent.angularSpeed = data.turnSpeed;
        Agent.acceleration = data.acceleration;
        Agent.stoppingDistance = data.arriveDistance;

        EnterWander();
    }

    private void Update()
    {
        if (State == EnemyState.Dead)
        {
            return;
        }

        StaggerMeter = Mathf.Max(0f, StaggerMeter - StaggerLimit * data.staggerDrainPercent * Time.deltaTime);
        UpdateKnockback();
        UpdateTint();

        switch (State)
        {
            case EnemyState.Wander:
                if (aggroPending) TickAggro();
                else TickWander();
                break;

            case EnemyState.Return:
                if (aggroPending) TickAggro();
                else TickReturn();
                break;

            case EnemyState.Combat:
                TickCombatState();
                break;

            case EnemyState.Staggered:
            case EnemyState.Stunned:
                if (Time.time >= stateEndTime)
                {
                    EnterCombat();
                }
                break;
        }
    }

    // ------------------------------------------------------------------ states

    private void SetState(EnemyState next)
    {
        if (State == EnemyState.Combat && next != EnemyState.Combat)
        {
            OnCombatInterrupted();
            ReleaseAttackSlot();
            SetTelegraph(false);
        }

        State = next;

        // The agent turns the body while walking around; in combat the body faces the player.
        if (Agent != null)
        {
            Agent.updateRotation = next == EnemyState.Wander || next == EnemyState.Return;
        }
    }

    private void EnterWander()
    {
        aggroPending = false;
        SetState(EnemyState.Wander);
        wanderMoving = false;
        wanderWaitUntil = Time.time + Random.Range(data.wanderPauseMin, data.wanderPauseMax);
    }

    private void EnterReturn()
    {
        aggroPending = false;
        SetState(EnemyState.Return);
        MoveTo(spawnPoint, data.walkSpeed);
    }

    private void EnterCombat()
    {
        aggroPending = false;
        SetState(EnemyState.Combat);
        lastSeenTime = Time.time;
        OnCombatStarted();
    }

    private void EnterStaggered()
    {
        aggroPending = false;
        SetState(EnemyState.Staggered);
        StaggerMeter = 0f;
        stateEndTime = Time.time + data.staggerDuration;
        StopMoving();
    }

    private void TickWander()
    {
        if (CanDetectTarget())
        {
            BeginAggro(alertAllies: true);
            return;
        }

        if (wanderMoving)
        {
            if (AgentReady && !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance)
            {
                wanderMoving = false;
                wanderWaitUntil = Time.time + Random.Range(data.wanderPauseMin, data.wanderPauseMax);
            }
            return;
        }

        if (Time.time < wanderWaitUntil)
        {
            return;
        }

        if (TryGetWanderPoint(out Vector3 point))
        {
            MoveTo(point, data.walkSpeed);
            wanderMoving = true;
        }
        else
        {
            wanderWaitUntil = Time.time + data.wanderPauseMin;
        }
    }

    private void TickReturn()
    {
        // No detection on the way home. Being hit still counts (see HandleDamaged).
        if (Flat(spawnPoint - transform.position).magnitude <= data.arriveDistance
            || (AgentReady && !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance))
        {
            EnterWander();
        }
    }

    private void TickCombatState()
    {
        // Player gone or dead: go home.
        if (TargetHealth == null || TargetHealth.IsDead)
        {
            EnterReturn();
            return;
        }

        if (HasLineOfSight())
        {
            lastSeenTime = Time.time;
        }

        bool playerTooFarFromHome = Flat(Target.position - spawnPoint).magnitude > data.leashRadius;
        bool lostSight = Time.time - lastSeenTime > data.lostSightTimeout;
        if (playerTooFarFromHome || lostSight)
        {
            EnterReturn();
            return;
        }

        TickCombat();
    }

    // ------------------------------------------------------------------ detection and aggro

    /// <summary>Sight cone or proximity sphere, both only with a clear line of sight.</summary>
    private bool CanDetectTarget()
    {
        if (TargetHealth == null || TargetHealth.IsDead)
        {
            return false;
        }

        Vector3 toTarget = Flat(Target.position - transform.position);
        float distance = toTarget.magnitude;

        bool inProximity = distance <= data.proximityRadius;
        bool inCone = distance <= data.sightRange && Vector3.Angle(transform.forward, toTarget) <= data.sightAngle * 0.5f;

        return (inProximity || inCone) && HasLineOfSight();
    }

    /// <summary>True if nothing on the sightBlockers layers is between the eyes and the player.</summary>
    private bool HasLineOfSight()
    {
        if (Target == null)
        {
            return false;
        }

        Vector3 eye = transform.position + Vector3.up * data.eyeHeight;
        Vector3 aim = targetCollider != null ? targetCollider.bounds.center : Target.position;
        Vector3 toAim = aim - eye;

        if (!Physics.Raycast(eye, toAim.normalized, out RaycastHit hit, toAim.magnitude, data.sightBlockers, QueryTriggerInteraction.Ignore))
        {
            return true;
        }
        return hit.collider.GetComponentInParent<Health>() == TargetHealth;
    }

    private void BeginAggro(bool alertAllies)
    {
        aggroPending = true;
        aggroAt = Time.time + data.reactionDelay;
        alertIndicatorUntil = Time.time + data.alertIndicatorDuration;
        StopMoving();
        Agent.updateRotation = false;

        if (alertAllies)
        {
            AlertAllies();
        }
    }

    private void TickAggro()
    {
        FaceTarget(data.turnSpeed);
        if (Time.time >= aggroAt)
        {
            EnterCombat();
        }
    }

    /// <summary>Only the enemy that noticed the player alerts others; alerted allies don't pass it on.</summary>
    private void AlertAllies()
    {
        foreach (EnemyBase other in allEnemies)
        {
            if (other != this && Flat(other.transform.position - transform.position).magnitude <= data.groupAlertRadius)
            {
                other.ReceiveAlert();
            }
        }
    }

    private void ReceiveAlert()
    {
        if (State == EnemyState.Wander && !aggroPending && TargetHealth != null && !TargetHealth.IsDead)
        {
            BeginAggro(alertAllies: false);
        }
    }

    // ------------------------------------------------------------------ getting hit

    private void HandleDamaged(DamageInfo info)
    {
        lastHitSource = info.sourcePosition;
        hasLastHit = true;

        // On the killing blow OnDamaged fires before OnDied; the death handles that hit.
        if (State == EnemyState.Dead || health.CurrentHealth <= 0f)
        {
            return;
        }

        Flash(data.hitFlashColor, data.hitFlashDuration);
        AddKnockback(AwayFrom(info.sourcePosition) * data.knockbackStrength);

        bool unaware = (State == EnemyState.Wander || State == EnemyState.Return) && !aggroPending;

        // The meter keeps filling while Staggered or Stunned, but only staggers again afterwards.
        StaggerMeter += info.amount;
        if (StaggerMeter >= StaggerLimit && State != EnemyState.Staggered && State != EnemyState.Stunned)
        {
            if (unaware)
            {
                AlertAllies();
            }
            EnterStaggered();
            return;
        }

        // Being hit counts as noticing the player, also on the way home.
        if (unaware && TargetHealth != null)
        {
            BeginAggro(alertAllies: true);
        }
    }

    private void HandleDied()
    {
        SetState(EnemyState.Dead);
        aggroPending = false;
        telegraphOn = false;
        ClearTint();

        DropLoot();

        if (Agent != null)
        {
            Agent.enabled = false;
        }

        TipOver();
        enabled = false;
    }

    /// <summary>Ragdoll if there is one, otherwise a Rigidbody that tips the placeholder over.</summary>
    private void TipOver()
    {
        bool hasRagdoll = false;
        foreach (Rigidbody bone in GetComponentsInChildren<Rigidbody>())
        {
            if (bone.gameObject != gameObject)
            {
                bone.isKinematic = false;
                hasRagdoll = true;
            }
        }

        if (hasRagdoll)
        {
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.enabled = false;
            }
            return;
        }

        Rigidbody body = GetComponent<Rigidbody>();
        if (body == null)
        {
            body = gameObject.AddComponent<Rigidbody>();
        }
        body.isKinematic = false;
        body.mass = data.corpseMass;

        Vector3 away = hasLastHit ? AwayFrom(lastHitSource) : -transform.forward;
        body.AddForceAtPosition(away * data.deathImpulse, transform.position + Vector3.up * data.deathImpulseHeight, ForceMode.Impulse);
    }

    private void AddKnockback(Vector3 velocity)
    {
        velocity.y = 0f;
        knockbackVelocity += velocity;
    }

    private void UpdateKnockback()
    {
        if (knockbackVelocity == Vector3.zero)
        {
            return;
        }

        // Agent.Move keeps the enemy on the NavMesh, so it can't be pushed through walls.
        if (AgentReady)
        {
            Agent.Move(knockbackVelocity * Time.deltaTime);
        }
        knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, data.knockbackDecay * Time.deltaTime);
    }

    // ------------------------------------------------------------------ public API

    /// <summary>Stuns the enemy (no damage), e.g. when hit by the thrown head.</summary>
    public void Stun(float duration)
    {
        if (State == EnemyState.Dead || duration <= 0f)
        {
            return;
        }

        aggroPending = false;
        SetState(EnemyState.Stunned);
        stateEndTime = Time.time + duration;
        StopMoving();
    }

    /// <summary>Stuns the enemy for the default duration from EnemyData.</summary>
    public void Stun()
    {
        Stun(data.stunDuration);
    }

    // ------------------------------------------------------------------ for child classes

    /// <summary>Called every frame in Combat, after the leash checks.</summary>
    protected abstract void TickCombat();

    /// <summary>Called when Combat starts (also after a stagger or stun).</summary>
    protected virtual void OnCombatStarted() { }

    /// <summary>Called when Combat is left (stagger, stun, leash, death). Cancel the attack here.</summary>
    protected virtual void OnCombatInterrupted() { }

    /// <summary>Hook for dropping loot on death. Empty for now.</summary>
    protected virtual void DropLoot() { }

    protected void MoveTo(Vector3 destination, float speed)
    {
        if (!AgentReady)
        {
            return;
        }
        Agent.isStopped = false;
        Agent.speed = speed;
        Agent.SetDestination(destination);
    }

    protected void StopMoving()
    {
        if (!AgentReady)
        {
            return;
        }
        Agent.isStopped = true;
        Agent.ResetPath();
    }

    /// <summary>Turns toward the player on the ground plane at the given speed (degrees per second).</summary>
    protected void FaceTarget(float degreesPerSecond)
    {
        if (Target == null)
        {
            return;
        }
        Vector3 toTarget = Flat(Target.position - transform.position);
        if (toTarget == Vector3.zero)
        {
            return;
        }
        Quaternion look = Quaternion.LookRotation(toTarget, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, look, degreesPerSecond * Time.deltaTime);
    }

    /// <summary>Moves around the player on a circle of the given radius. direction: +1 or -1.</summary>
    protected void Orbit(float radius, int direction, float speed)
    {
        if (Target == null)
        {
            return;
        }
        Vector3 fromTarget = Flat(transform.position - Target.position);
        if (fromTarget == Vector3.zero)
        {
            fromTarget = -transform.forward;
        }
        Vector3 next = Quaternion.Euler(0f, direction * data.circleLeadAngle, 0f) * (fromTarget.normalized * radius);
        MoveTo(Target.position + next, speed);
    }

    /// <summary>Asks the AttackCoordinator for a slot. Without a coordinator, every enemy may attack.</summary>
    protected bool TryGetAttackSlot()
    {
        if (HasAttackSlot)
        {
            return true;
        }

        AttackCoordinator coordinator = AttackCoordinator.Instance;
        if (coordinator == null)
        {
            if (!warnedNoCoordinator)
            {
                Debug.LogWarning("No AttackCoordinator in the scene: enemies attack without a limit.");
                warnedNoCoordinator = true;
            }
            HasAttackSlot = true;
            return true;
        }

        HasAttackSlot = coordinator.TryAcquire(this);
        return HasAttackSlot;
    }

    protected void ReleaseAttackSlot()
    {
        if (!HasAttackSlot)
        {
            return;
        }
        if (AttackCoordinator.Instance != null)
        {
            AttackCoordinator.Instance.Release(this);
        }
        HasAttackSlot = false;
    }

    /// <summary>Wind-up telegraph: the body pulses in EnemyData.windupColor while on.</summary>
    protected void SetTelegraph(bool on)
    {
        telegraphOn = on;
    }

    protected void Flash(Color color, float duration)
    {
        flashColor = color;
        flashUntil = Time.time + duration;
    }

    // ------------------------------------------------------------------ helpers

    private bool TryGetWanderPoint(out Vector3 point)
    {
        for (int i = 0; i < WanderSampleAttempts; i++)
        {
            Vector2 offset = Random.insideUnitCircle * data.wanderRadius;
            Vector3 candidate = spawnPoint + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, NavMeshSampleDistance, NavMesh.AllAreas))
            {
                point = hit.position;
                return true;
            }
        }
        point = spawnPoint;
        return false;
    }

    private void UpdateTint()
    {
        if (Time.time < flashUntil)
        {
            ApplyTint(flashColor, 1f);
        }
        else if (telegraphOn)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * data.windupPulseFrequency * 2f * Mathf.PI);
            ApplyTint(data.windupColor, pulse);
        }
        else if (tinted)
        {
            ClearTint();
        }
    }

    private void ApplyTint(Color color, float amount)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }
            propertyBlock.SetColor(BaseColorId, Color.Lerp(baseColors[i], color, amount));
            renderers[i].SetPropertyBlock(propertyBlock);
        }
        tinted = true;
    }

    private void ClearTint()
    {
        foreach (Renderer r in renderers)
        {
            if (r != null)
            {
                r.SetPropertyBlock(null);
            }
        }
        tinted = false;
    }

    /// <summary>Flat direction from a point to this enemy. Falls back to backwards if they overlap.</summary>
    private Vector3 AwayFrom(Vector3 source)
    {
        Vector3 away = Flat(transform.position - source);
        return away == Vector3.zero ? -transform.forward : away.normalized;
    }

    protected static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    // ------------------------------------------------------------------ gizmos

    protected virtual void OnDrawGizmosSelected()
    {
        if (data == null)
        {
            return;
        }

        Vector3 home = Application.isPlaying ? spawnPoint : transform.position;
        Vector3 eye = transform.position + Vector3.up * data.eyeHeight;

        // Sight cone
        Gizmos.color = Color.yellow;
        float half = data.sightAngle * 0.5f;
        Vector3 previous = eye + Quaternion.Euler(0f, -half, 0f) * transform.forward * data.sightRange;
        Gizmos.DrawLine(eye, previous);
        for (int i = 1; i <= GizmoArcSegments; i++)
        {
            float angle = -half + data.sightAngle * i / GizmoArcSegments;
            Vector3 point = eye + Quaternion.Euler(0f, angle, 0f) * transform.forward * data.sightRange;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawLine(eye, previous);

        Gizmos.color = new Color(1f, 0.5f, 0f); // orange
        Gizmos.DrawWireSphere(transform.position, data.proximityRadius);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(home, data.wanderRadius);

        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(home, data.leashRadius);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, data.groupAlertRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, data.attackRange);
    }
}
