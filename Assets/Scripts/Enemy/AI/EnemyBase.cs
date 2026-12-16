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
    // Return counts as "home" within this distance, so two enemies sharing a home can't block each other forever.
    const float ReturnArriveDistance = 1.5f;
    // Return ends after this long at the latest (stuck on another enemy or an obstacle).
    const float ReturnTimeout = 8f;
    // Line segments of the sight cone's arc in the gizmo.
    const int GizmoArcSegments = 24;
    const string PlayerTag = "Player";
    // How long a group-alert ray stays visible with the sight debug on (s). Alerts are one-off, so they need to linger.
    const float AlertRayDebugDuration = 2f;
    // Half size of the cross drawn at a sight ray's hit point (m).
    const float DebugCrossSize = 0.15f;

    static readonly List<EnemyBase> allEnemies = new List<EnemyBase>();
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    const string EmissionKeyword = "_EMISSION";
    // Weapon materials with emission switched on, one copy per original material, shared by all enemies.
    // Only the enemies' weapons use them, so the player's sword (same original material) never blinks.
    static readonly Dictionary<Material, Material> emissiveCopies = new Dictionary<Material, Material>();
    // Shared buffer for the sight raycasts (main thread only).
    static readonly RaycastHit[] sightHits = new RaycastHit[16];
    static bool warnedNoCoordinator;

    [SerializeField] private EnemyData data;

    [Tooltip("Draws the sight rays in the Scene view (and the Game view with Gizmos on). " +
             "To the player: green = clear, red = blocked, with a cross at the hit point. " +
             "Group alerts: cyan = ally hears it, magenta = blocked.")]
    [SerializeField] private bool debugSightRay;

    [Tooltip("The enemy's weapon model (Swordsman: the Weapon Holder in the hand, set by Setup Enemy Animation). " +
             "During the wind-up only this blinks (EnemyData Weapon Blink settings). " +
             "Empty = the whole body pulses in the wind-up colour instead (Archer).")]
    [SerializeField] private Transform telegraphModel;

    public EnemyState State { get; private set; } = EnemyState.Wander;
    public float StaggerMeter { get; private set; }
    public float StaggerLimit => health != null && data != null ? health.MaxHealth * data.staggerFactor : 0f;

    /// <summary>True while the "!" should show above the head.</summary>
    public bool IsAlerting => Time.time < alertIndicatorUntil;

    public EnemyData Data => data;

    /// <summary>Which attack slots this enemy uses. Melee unless a ranged enemy overrides it.</summary>
    public virtual AttackKind AttackKind => AttackKind.Melee;

    protected NavMeshAgent Agent { get; private set; }
    protected Health TargetHealth { get; private set; }
    protected Transform Target => TargetHealth != null ? TargetHealth.transform : null;
    protected bool HasAttackSlot { get; private set; }

    /// <summary>Flat (XZ) distance to the player, or infinity if there is none.</summary>
    protected float DistanceToTarget => Target != null ? Flat(Target.position - transform.position).magnitude : float.PositiveInfinity;

    private Health health;
    private Collider targetCollider;
    private Vector3 spawnPoint;
    private float returnStartTime;

    // Wander
    private bool wanderMoving;
    private float wanderWaitUntil;

    // Aggro: the short reaction pause before Combat
    private bool aggroPending;
    private float aggroAt;
    private float alertIndicatorUntil;

    // What the enemy knows about the player: when and where it was last seen (or given by an
    // ally's alert, or a hit). Combat chases the live position only while the player is in sight.
    private float lastSeenTime;
    private Vector3 lastKnownPosition;
    private bool searching; // in Combat, out of sight: going to / looking around lastKnownPosition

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
    private float telegraphStartTime;
    private bool tinted;
    private bool[] isWeaponRenderer; // under telegraphModel: blinks in the wind-up
    private bool hasWeaponTelegraph; // any weapon renderer: the body no longer pulses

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
        SetUpWeaponTelegraph();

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
            searching = false;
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
        returnStartTime = Time.time;
        MoveTo(spawnPoint, data.walkSpeed);
    }

    /// <summary>
    /// Doesn't touch lastSeenTime: only actually seeing the player (or an alert / hit, which
    /// set it to when the player was really noticed) counts. After a stagger or stun the
    /// timer just continues, so a long stun out of sight can send the enemy home.
    /// </summary>
    private void EnterCombat()
    {
        aggroPending = false;
        SetState(EnemyState.Combat);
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
        // On the way home the enemy notices the player again, but only inside its leash area:
        // outside it, Combat would send it straight home again (no back and forth at the edge).
        // Being hit always counts (see HandleDamaged).
        if (Target != null && Flat(Target.position - spawnPoint).magnitude <= data.leashRadius && CanDetectTarget())
        {
            BeginAggro(alertAllies: true);
            return;
        }

        bool home = Flat(spawnPoint - transform.position).magnitude <= Mathf.Max(data.arriveDistance, ReturnArriveDistance)
            || (AgentReady && !Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance);
        bool timedOut = Time.time - returnStartTime >= ReturnTimeout;
        if (home || timedOut)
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

        bool seesTarget = CanSeeTarget(); // also updates lastSeenTime / lastKnownPosition

        bool playerTooFarFromHome = Flat(Target.position - spawnPoint).magnitude > data.leashRadius;
        bool lostSight = Time.time - lastSeenTime > data.lostSightTimeout;
        if (playerTooFarFromHome || lostSight)
        {
            EnterReturn();
            return;
        }

        if (seesTarget)
        {
            if (searching)
            {
                // Found again: restart the combat loop (new slot request, approach).
                searching = false;
                OnCombatStarted();
            }
            TickCombat();
            return;
        }

        // Hidden only for a moment: keep fighting, so one blocked ray doesn't break a wind-up.
        if (!searching && Time.time - lastSeenTime <= data.searchStartDelay)
        {
            TickCombat();
            return;
        }

        if (!searching)
        {
            StartSearch();
        }
        TickSearch();
    }

    /// <summary>Out of sight: stop the attack and run to where the player was last seen.</summary>
    private void StartSearch()
    {
        searching = true;
        OnCombatInterrupted();
        ReleaseAttackSlot();
        SetTelegraph(false);
        MoveTo(lastKnownPosition, data.searchSpeed);
    }

    /// <summary>Walks to the last known position, then looks around until lostSightTimeout runs out.</summary>
    private void TickSearch()
    {
        // agent.updateRotation is off in Combat, so the body is turned by hand.
        bool arrived = !AgentReady || (!Agent.pathPending && Agent.remainingDistance <= Agent.stoppingDistance);
        if (arrived)
        {
            transform.Rotate(0f, data.searchTurnSpeed * Time.deltaTime, 0f);
        }
        else
        {
            TurnTowards(Agent.steeringTarget - transform.position, data.turnSpeed);
        }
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

        return (inProximity || inCone) && CanSeeTarget();
    }

    /// <summary>
    /// True if nothing on the sightBlockers layers is between the eyes and the player's upper body.
    /// A clear view also remembers the sighting (lastSeenTime, lastKnownPosition).
    /// </summary>
    private bool CanSeeTarget()
    {
        if (Target == null)
        {
            return false;
        }

        Vector3 eye = EyePosition;
        Vector3 aim = SightAimPoint();
        bool clear = IsViewClear(eye, aim, out RaycastHit blocker);

        if (debugSightRay)
        {
            DrawSightRay(eye, aim, clear, blocker, Color.green, Color.red, 0f);
        }

        if (clear)
        {
            NoteTargetAt(Target.position);
        }
        return clear;
    }

    /// <summary>Upper body: a bit below the top of the player's collider, never below its centre.</summary>
    private Vector3 SightAimPoint()
    {
        if (targetCollider == null)
        {
            return Target.position;
        }
        Bounds bounds = targetCollider.bounds;
        Vector3 aim = bounds.center;
        aim.y = Mathf.Max(bounds.center.y, bounds.max.y - data.sightAimBelowTop);
        return aim;
    }

    /// <summary>
    /// True if nothing on sightBlockers lies between the two points. The player's own colliders
    /// (body, head) never count as blockers. blocker is the closest blocking hit otherwise.
    /// </summary>
    private bool IsViewClear(Vector3 from, Vector3 to, out RaycastHit blocker)
    {
        blocker = default;
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < Mathf.Epsilon)
        {
            return true;
        }

        int count = Physics.RaycastNonAlloc(from, delta / distance, sightHits, distance, data.sightBlockers, QueryTriggerInteraction.Ignore);
        bool clear = true;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = sightHits[i];
            if (TargetHealth != null && hit.collider.GetComponentInParent<Health>() == TargetHealth)
            {
                continue;
            }
            if (clear || hit.distance < blocker.distance)
            {
                blocker = hit;
                clear = false;
            }
        }
        return clear;
    }

    /// <summary>Remembers that the player was noticed at this position just now.</summary>
    private void NoteTargetAt(Vector3 position)
    {
        lastSeenTime = Time.time;
        lastKnownPosition = position;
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
        // Turns toward where the player is known to be, not its live position (an alerted ally
        // may not see it). Seeing it during the pause updates that position.
        CanSeeTarget();
        TurnTowards(lastKnownPosition - transform.position, data.turnSpeed);
        if (Time.time >= aggroAt)
        {
            EnterCombat();
        }
    }

    /// <summary>
    /// Only the enemy that noticed the player alerts others; alerted allies don't pass it on.
    /// An ally hears it only within groupAlertRadius and with a clear view between the two
    /// enemies' eyes (same sightBlockers as for the player), so walls stop alerts.
    /// </summary>
    private void AlertAllies()
    {
        Vector3 eye = EyePosition;
        foreach (EnemyBase other in allEnemies)
        {
            if (other == this || Flat(other.transform.position - transform.position).magnitude > data.groupAlertRadius)
            {
                continue;
            }

            Vector3 otherEye = other.EyePosition;
            bool clear = IsViewClear(eye, otherEye, out RaycastHit blocker);
            if (debugSightRay || other.debugSightRay)
            {
                DrawSightRay(eye, otherEye, clear, blocker, Color.cyan, Color.magenta, AlertRayDebugDuration);
            }

            if (clear)
            {
                other.ReceiveAlert(lastKnownPosition, lastSeenTime);
            }
        }
    }

    /// <summary>Takes over what the alerting enemy knows. Doesn't count as seeing the player itself.</summary>
    private void ReceiveAlert(Vector3 knownPosition, float seenTime)
    {
        if (State == EnemyState.Wander && !aggroPending && TargetHealth != null && !TargetHealth.IsDead)
        {
            lastKnownPosition = knownPosition;
            lastSeenTime = seenTime;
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
        if (!info.noKnockback) // e.g. spikes: hurt, but no push
        {
            AddKnockback(AwayFrom(info.sourcePosition) * data.knockbackStrength);
        }

        bool unaware = (State == EnemyState.Wander || State == EnemyState.Return) && !aggroPending;

        // Being hit while unaware counts as noticing the player where the hit came from.
        // Set before AlertAllies below, which passes this on.
        if (unaware)
        {
            NoteTargetAt(info.sourcePosition);
        }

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
        GameSfx.Play(SfxId.EnemyDeath, transform.position);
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

    /// <summary>
    /// Makes the current position the enemy's home (wander area and leash centre). For enemies dragged
    /// into the scene during Play mode: Unity creates them where the drag starts, so their home is wrong.
    /// </summary>
    [ContextMenu("Set home to current position")]
    public void SetHomeToCurrentPosition()
    {
        spawnPoint = transform.position;
        if (State == EnemyState.Return)
        {
            EnterWander();
        }
        Debug.Log(name + ": home set to " + spawnPoint, this);
    }

    /// <summary>Stuns the enemy (no damage), e.g. when hit by the thrown head.</summary>
    public void Stun(float duration)
    {
        if (State == EnemyState.Dead || duration <= 0f)
        {
            return;
        }

        // A stun (e.g. the thrown head) on an unaware enemy counts as noticing the player, like a
        // hit; otherwise it would wake up with no sighting and go straight home.
        bool unaware = (State == EnemyState.Wander || State == EnemyState.Return) && !aggroPending;
        if (unaware && Target != null)
        {
            NoteTargetAt(Target.position);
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
        TurnTowards(Target.position - transform.position, degreesPerSecond);
    }

    /// <summary>Turns toward a direction on the ground plane at the given speed (degrees per second).</summary>
    protected void TurnTowards(Vector3 direction, float degreesPerSecond)
    {
        direction = Flat(direction);
        if (direction == Vector3.zero)
        {
            return;
        }
        Quaternion look = Quaternion.LookRotation(direction, Vector3.up);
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

    /// <summary>
    /// Wind-up telegraph. With a Telegraph Model only the weapon blinks (EnemyData Weapon Blink settings),
    /// starting "on" at the beginning of the wind-up; without one the body pulses in EnemyData.windupColor.
    /// </summary>
    protected void SetTelegraph(bool on)
    {
        if (on && !telegraphOn)
        {
            telegraphStartTime = Time.time;
        }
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

    // Hit flash and telegraph are written together per renderer, so neither wipes out the other
    // (SetPropertyBlock replaces the whole block).
    private void UpdateTint()
    {
        bool flashing = Time.time < flashUntil;
        if (!flashing && !telegraphOn)
        {
            if (tinted)
            {
                ClearTint();
            }
            return;
        }

        // Body pulse (only without a weapon telegraph, e.g. the Archer).
        bool bodyPulse = telegraphOn && !hasWeaponTelegraph;
        float pulse = bodyPulse
            ? 0.5f + 0.5f * Mathf.Sin(Time.time * data.windupPulseFrequency * 2f * Mathf.PI)
            : 0f;

        // Weapon blink: hard on/off, "on" for the first half of each period, starting with the wind-up.
        bool blinkOn = telegraphOn && hasWeaponTelegraph &&
            Mathf.Repeat((Time.time - telegraphStartTime) * data.weaponBlinkFrequency, 1f) < 0.5f;
        Color blinkEmission = data.weaponBlinkColor * data.weaponBlinkIntensity;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }
            propertyBlock.Clear();
            if (flashing)
            {
                propertyBlock.SetColor(BaseColorId, flashColor);
            }
            else if (bodyPulse)
            {
                propertyBlock.SetColor(BaseColorId, Color.Lerp(baseColors[i], data.windupColor, pulse));
            }
            if (blinkOn && isWeaponRenderer[i])
            {
                propertyBlock.SetColor(EmissionColorId, blinkEmission);
            }

            if (propertyBlock.isEmpty)
            {
                r.SetPropertyBlock(null);
            }
            else
            {
                r.SetPropertyBlock(propertyBlock);
            }
        }
        tinted = true;
    }

    /// <summary>
    /// Marks the renderers under the Telegraph Model and gives them a copy of their material with emission
    /// on (black, so they look unchanged until they blink). The original material stays untouched, so the
    /// player's sword, which uses the same one, never blinks.
    /// </summary>
    private void SetUpWeaponTelegraph()
    {
        isWeaponRenderer = new bool[renderers.Length];
        hasWeaponTelegraph = false;
        if (telegraphModel == null)
        {
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (!r.transform.IsChildOf(telegraphModel))
            {
                continue;
            }

            Material[] materials = r.sharedMaterials;
            bool canBlink = false;
            for (int m = 0; m < materials.Length; m++)
            {
                Material copy = EmissiveCopy(materials[m]);
                if (copy != null)
                {
                    materials[m] = copy;
                    canBlink = true;
                }
            }
            if (!canBlink)
            {
                Debug.LogWarning(name + ": '" + r.name + "' under the Telegraph Model has no material with an emission colour, so it can't blink.", this);
                continue;
            }
            r.sharedMaterials = materials;
            isWeaponRenderer[i] = true;
            hasWeaponTelegraph = true;
        }
    }

    private static Material EmissiveCopy(Material original)
    {
        if (original == null || !original.HasProperty(EmissionColorId))
        {
            return null;
        }
        // "!= null" also catches a copy Unity destroyed (e.g. between Play sessions without a domain reload).
        if (emissiveCopies.TryGetValue(original, out Material copy) && copy != null)
        {
            return copy;
        }
        copy = new Material(original) { name = original.name + " (Telegraph)" };
        copy.EnableKeyword(EmissionKeyword);
        copy.SetColor(EmissionColorId, Color.black);
        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        emissiveCopies[original] = copy;
        return copy;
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

    /// <summary>
    /// Eyes: eyeHeight above the feet. The pivot sits NavMeshAgent.baseOffset above the feet
    /// (1 m on the Swordsman, whose pivot is at mid-body).
    /// </summary>
    private Vector3 EyePosition
    {
        get
        {
            NavMeshAgent agent = Agent != null ? Agent : GetComponent<NavMeshAgent>(); // Agent is null in edit mode
            float baseOffset = agent != null ? agent.baseOffset : 0f;
            return transform.position + Vector3.up * (data.eyeHeight - baseOffset);
        }
    }

    /// <summary>Debug line from the eyes; on a block it stops at the hit and marks it with a cross.</summary>
    private static void DrawSightRay(Vector3 from, Vector3 to, bool clear, RaycastHit blocker, Color clearColor, Color blockedColor, float duration)
    {
        if (clear)
        {
            Debug.DrawLine(from, to, clearColor, duration);
            return;
        }

        Vector3 p = blocker.point;
        Debug.DrawLine(from, p, blockedColor, duration);
        Debug.DrawLine(p, to, blockedColor * new Color(1f, 1f, 1f, 0.25f), duration); // faint rest of the ray
        Debug.DrawLine(p - Vector3.right * DebugCrossSize, p + Vector3.right * DebugCrossSize, blockedColor, duration);
        Debug.DrawLine(p - Vector3.up * DebugCrossSize, p + Vector3.up * DebugCrossSize, blockedColor, duration);
        Debug.DrawLine(p - Vector3.forward * DebugCrossSize, p + Vector3.forward * DebugCrossSize, blockedColor, duration);
    }

    // ------------------------------------------------------------------ gizmos

    protected virtual void OnDrawGizmosSelected()
    {
        if (data == null)
        {
            return;
        }

        Vector3 home = Application.isPlaying ? spawnPoint : transform.position;
        Vector3 eye = EyePosition;

        // Eye height marker
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(eye, 0.08f);

        // Where the enemy is searching while the player is out of sight
        if (Application.isPlaying && searching)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawLine(transform.position, lastKnownPosition);
            Gizmos.DrawWireSphere(lastKnownPosition, 0.4f);
        }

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
