using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The head: rides on the body while Attached, becomes a free physics object while Detached.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(SphereCollider))]
public class HeadController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The point on the body the head snaps back onto.")]
    [SerializeField] private Transform headSocket;

    [Tooltip("The body's CharacterController. Used to ignore collisions and to inherit velocity.")]
    [SerializeField] private CharacterController bodyController;

    [Header("Launch")]
    [Tooltip("Add the body's current velocity to the launch impulse, so throwing while moving throws the head further.")]
    [SerializeField] private bool inheritBodyVelocity = true;

    [Tooltip("Random spin applied on launch, so the head tumbles instead of sliding.")]
    [SerializeField] private float launchTorque = 3f;

    [Header("Trigger zones")]
    [Tooltip("The trigger the body walks into to pick the head up. Only live while detached.")]
    [SerializeField] private Collider pickupTrigger;

    [Tooltip("Tight trigger that hazards strike to knock the head off. Only live while attached.")]
    [SerializeField] private Collider hitZone;

    [Tooltip("Seconds after a throw during which the head refuses to be picked up.")]
    [SerializeField] private float pickupCooldown = 0.5f;

    [Header("Hit (thrown head)")]
    [Tooltip("Damage a thrown head deals to an enemy it hits in flight, once per throw per enemy. Multiplied by the Strength crystal. A knocked-off head deals none.")]
    [SerializeField, Min(0f)] private float hitDamage = 5f;

    [Tooltip("A thrown head only stuns and damages an enemy if it hits it in flight (before touching the ground) at least this fast (m/s).")]
    [SerializeField, Min(0f)] private float minHitSpeed = 2f;

    [Header("Drop (throw mode)")]
    [Tooltip("A dropped head is stopped dead on its first ground contact; afterwards it gets this linear damping, so a push from an enemy dies out quickly instead of sending it rolling.")]
    [SerializeField, Min(0f)] private float dropSettleLinearDamping = 4f;

    [Tooltip("Angular damping of a dropped head after its first ground contact, so it doesn't keep spinning or rolling.")]
    [SerializeField, Min(0f)] private float dropSettleAngularDamping = 10f;

    [Header("Rolling (after landing)")]
    [Tooltip("Seconds a landed head (thrown or knocked off, not a Drop) rolls freely before it starts to slow down.")]
    [SerializeField, Min(0f)] private float rollFreeTime = 0.25f;

    [Tooltip("Seconds over which the damping rises from the Rigidbody's own values to the Rest values below, so the roll slows down smoothly.")]
    [SerializeField, Min(0f)] private float rollSettleTime = 1.5f;

    [Tooltip("Linear damping of a landed head at the end of the ramp (stays until it is picked up or thrown again).")]
    [SerializeField, Min(0f)] private float restLinearDamping = 2f;

    [Tooltip("Angular damping of a landed head at the end of the ramp (stays until it is picked up or thrown again).")]
    [SerializeField, Min(0f)] private float restAngularDamping = 6f;

    [Tooltip("Below this speed (m/s) a landed head that is slowing down is stopped completely, so it doesn't creep forever.")]
    [SerializeField, Min(0f)] private float restSpeed = 0.05f;

    [Tooltip("Below this spin (rad/s) a landed head that is slowing down is stopped completely.")]
    [SerializeField, Min(0f)] private float restAngularSpeed = 0.5f;

    [Header("Landing")]
    [Tooltip("A detached head counts as landed on its first contact with ground: a surface whose normal points up at least this much (0..1, 0.5 = up to 60 degree slopes). Used by the head camera option.")]
    [SerializeField, Range(0f, 1f)] private float groundNormalMinY = 0.5f;

    [Tooltip("Fallback: the head also counts as landed once it has been slower than this (m/s) for Landed Slow Time.")]
    [SerializeField] private float landedSpeed = 0.3f;

    [Tooltip("How long (s) the head must stay slow to count as landed. Covers a head stuck without ground below; long enough that the top of a steep throw doesn't count.")]
    [SerializeField] private float landedSlowTime = 0.25f;

    [Header("Safety net")]
    [Tooltip("If a detached head falls below this height, it snaps back automatically.")]
    [SerializeField] private float fallResetHeight = -10f;

    private Rigidbody body;
    private SphereCollider sphere;
    private Vector3 attachedLocalScale;
    private float detachTime;
    private float slowSince = -1f; // when the detached head became slow, -1 = not slow
    private float defaultLinearDamping;  // the Rigidbody's own values, restored on every detach and reattach
    private float defaultAngularDamping;
    private bool dropSettled;
    private float landedTime = -1f; // when HasLanded became true, -1 = not landed
    private readonly HashSet<EnemyBase> hitThisThrow = new HashSet<EnemyBase>(); // each enemy is hit once per throw
    

    /// <summary>True while the head is riding on the body.</summary>
    public bool IsAttached { get; private set; }

    /// <summary>
    /// True once a detached head has come down: first ground contact, or slow for a moment.
    /// False while attached and during the flight. The same for a thrown and a knocked-off head.
    /// </summary>
    public bool HasLanded { get; private set; }

    /// <summary>True if the current detach was a throw by the player (Launch), false if it was knocked off (Detach).</summary>
    public bool WasThrown { get; private set; }

    /// <summary>False for a throw that must not deal damage (the Drop throw mode). It can still stun.</summary>
    public bool DealsDamage { get; private set; }

    /// <summary>True if the current detach was a Drop (throw mode): no spin, stops on the first ground contact.</summary>
    public bool IsDrop { get; private set; }

    /// <summary>True once a detached head has sat out its pickup cooldown.</summary>
    public bool CanBePickedUp => !IsAttached && Time.time - detachTime >= pickupCooldown;

    /// <summary>Raised after the head has become a free physics object.</summary>
    public event Action OnDetached;

    /// <summary>Raised after the head has snapped back onto the socket.</summary>
    public event Action OnReattached;

    /// <summary>The socket the head returns to. Settable so the scene builder can wire it up.</summary>
    public Transform HeadSocket
    {
        get => headSocket;
        set => headSocket = value;
    }

    /// <summary>The body this head belongs to. Settable so the scene builder can wire it up.</summary>
    public CharacterController BodyController
    {
        get => bodyController;
        set => bodyController = value;
    }

    /// <summary>The pickup trigger. Settable so the scene builder can wire it up.</summary>
    public Collider PickupTrigger
    {
        get => pickupTrigger;
        set => pickupTrigger = value;
    }

    /// <summary>The knock-off hit zone. Settable so the scene builder can wire it up.</summary>
    public Collider HitZone
    {
        get => hitZone;
        set => hitZone = value;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        sphere = GetComponent<SphereCollider>();
        attachedLocalScale = transform.localScale;
        defaultLinearDamping = body.linearDamping;
        defaultAngularDamping = body.angularDamping;

        EnterAttachedState();
    }

    /// <summary>The head's Rigidbody (for the throw prediction).</summary>
    public Rigidbody Body => body;

    /// <summary>World radius of the head's sphere collider (m), as the physics engine uses it.</summary>
    public float WorldRadius
    {
        get
        {
            Vector3 s = transform.lossyScale;
            return sphere.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }
    }

    /// <summary>
    /// Layers a detached head collides with: the physics collision matrix for the head's layer,
    /// plus the Rigidbody's and collider's Include Layers, minus their Exclude Layers.
    /// </summary>
    public int CollisionMask
    {
        get
        {
            int mask = 0;
            for (int layer = 0; layer < 32; layer++)
            {
                if (!Physics.GetIgnoreLayerCollision(gameObject.layer, layer))
                {
                    mask |= 1 << layer;
                }
            }
            mask |= body.includeLayers | sphere.includeLayers;
            mask &= ~(body.excludeLayers | sphere.excludeLayers);
            return mask;
        }
    }

    /// <summary>
    /// Pops the head off the body and launches it with <paramref name="force"/> as an impulse
    /// (e.g. knocked off by a hazard).
    /// </summary>
    public void Detach(Vector3 force)
    {
        LaunchHead(ComputeLaunchVelocity(force), thrown: false, dealsDamage: false, drop: false);
    }

    /// <summary>
    /// Pops the head off the body and launches it with exactly <paramref name="velocity"/>.
    /// The throw uses this with the velocity its trajectory prediction was made from.
    /// </summary>
    public void Launch(Vector3 velocity)
    {
        LaunchHead(velocity, thrown: true, dealsDamage: true, drop: false);
    }

    /// <summary>
    /// The Drop throw mode: launched with exactly <paramref name="velocity"/> like a throw, but without spin,
    /// it deals no damage (can still stun), and it stops dead on its first ground contact.
    /// </summary>
    public void Drop(Vector3 velocity)
    {
        LaunchHead(velocity, thrown: true, dealsDamage: false, drop: true);
    }

    // Shared by the throw (thrown = true) and a knock-off (thrown = false).
    private void LaunchHead(Vector3 velocity, bool thrown, bool dealsDamage, bool drop)
    {
        if (!IsAttached)
        {
            return;
        }

        // Unparent while still kinematic, so physics takes over from a settled world pose.
        transform.SetParent(null, worldPositionStays: true);

        // Hand physics the exact pose the trajectory was predicted from. The head was moved by its
        // Transform while held; with interpolation switched on below, Unity could otherwise start the
        // flight from the Rigidbody's last synced pose (up to one physics step old) instead.
        body.position = transform.position;
        body.rotation = transform.rotation;
        body.linearDamping = defaultLinearDamping;
        body.angularDamping = defaultAngularDamping;

        // The collider must be enabled before IgnoreCollision, or the pairing won't register.
        sphere.enabled = true;
        IgnorePlayerColliders();

        body.isKinematic = false;
        body.useGravity = true;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // OnTriggerStay is not dispatched for a sleeping Rigidbody, and a head resting on
        // the ground is exactly that. Keeping this one sphere awake makes pickup reliable.
        body.sleepThreshold = 0f;

        detachTime = Time.time;
        if (pickupTrigger != null)
        {
            pickupTrigger.enabled = true;
        }

        // Nothing left to knock off: a loose head is handled by ordinary physics instead.
        if (hitZone != null)
        {
            hitZone.enabled = false;
        }

        // Replaces anything left over from being dragged around kinematically. The throw
        // passes the same value its dot prediction was made from.
        body.linearVelocity = velocity;
        body.angularVelocity = Vector3.zero;

        // Spin only changes how it bounces and rolls, not the flight. A Drop gets none, so it stays put.
        if (!drop)
        {
            body.AddTorque(UnityEngine.Random.insideUnitSphere * launchTorque, ForceMode.Impulse);
        }

        HasLanded = false;
        slowSince = -1f;
        landedTime = -1f;
        WasThrown = thrown;
        DealsDamage = dealsDamage;
        IsDrop = drop;
        dropSettled = false;
        hitThisThrow.Clear();
        IsAttached = false;
        OnDetached?.Invoke();
    }

    /// <summary>
    /// The thrown head never collides with its own player: not the CharacterController and not
    /// any other collider on the body (Body capsule, sword, ...). The throw prediction skips the
    /// same colliders. Runs after unparenting, so the head's own colliders aren't in the list.
    /// </summary>
    private void IgnorePlayerColliders()
    {
        if (bodyController == null)
        {
            return;
        }
        foreach (Collider other in bodyController.GetComponentsInChildren<Collider>(includeInactive: true))
        {
            if (other != sphere && !other.transform.IsChildOf(transform))
            {
                Physics.IgnoreCollision(sphere, other, true);
            }
        }
    }

    /// <summary>
    /// The velocity the head leaves with when <see cref="Detach"/> is called with
    /// <paramref name="force"/>: the impulse divided by the head's mass, plus the body's
    /// current velocity if <c>inheritBodyVelocity</c> is on. Used by the aim arc as well.
    /// </summary>
    public Vector3 ComputeLaunchVelocity(Vector3 force, bool inheritVelocity = true)
    {
        Vector3 velocity = force / body.mass;
        if (inheritVelocity && inheritBodyVelocity && bodyController != null)
        {
            velocity += bodyController.velocity;
        }
        return velocity;
    }

    /// <summary>
    /// Reattaches the head if it is detached and off cooldown. All the pickup policy lives
    /// here, so callers (the trigger relay) stay dumb forwarders.
    /// </summary>
    /// <returns>True if the head was picked up by this call.</returns>
    public bool TryPickUp()
    {
        if (!CanBePickedUp)
        {
            return false;
        }

        Reattach();
        return true;
    }

    /// <summary>
    /// Snaps the head instantly back onto the socket and makes it ride along with the body again.
    /// </summary>
    public void Reattach()
    {
        if (IsAttached)
        {
            return;
        }

        if (headSocket == null)
        {
            Debug.LogWarning($"{nameof(HeadController)} has no Head Socket assigned; cannot reattach.", this);
            return;
        }

        // Go kinematic before reparenting, so no residual physics fights the snap and the
        // body is never a dynamic child of a moving transform, even for a single frame.
        // EnterAttachedState sets this again; doing it here is what makes the order safe.
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.isKinematic = true;

        transform.SetParent(headSocket, worldPositionStays: false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = attachedLocalScale;

        EnterAttachedState();
        OnReattached?.Invoke();
    }

    /// <summary>
    /// The resting configuration: inert, collider off, carried by the body's transform.
    /// Disabling the collider also clears the IgnoreCollision pairing, which is why
    /// <see cref="Detach"/> re-applies it every time.
    /// </summary>
    private void EnterAttachedState()
    {
        body.isKinematic = true;
        body.useGravity = false;
        body.linearDamping = defaultLinearDamping; // the next throw's prediction reads these
        body.angularDamping = defaultAngularDamping;

        // Interpolation must go off while parented: an interpolating kinematic body writes
        // its own pose into the transform every frame, overwriting the movement the parent
        // just applied and pinning the head in world space.
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;

        sphere.enabled = false;
        if (pickupTrigger != null)
        {
            pickupTrigger.enabled = false;
        }

        // The mirror of the pickup trigger: only a head that is on can be knocked off.
        if (hitZone != null)
        {
            hitZone.enabled = true;
        }

        IsAttached = true;
        HasLanded = false;
    }

   
    void OnCollisionEnter(Collision collision)
    {
        if (IsAttached)
        {
            return;
        }

        // The enemy is checked before the landing, so the hit still counts as "in flight". Bouncing
        // off an enemy (even its top) isn't a landing.
        EnemyBase enemy = collision.collider.GetComponentInParent<EnemyBase>();
        if (enemy != null)
        {
            HitEnemy(enemy, collision);
            return;
        }

        if (!HasLanded && TouchesGround(collision))
        {
            HasLanded = true;
        }

        // A Drop stops dead where it first touches the ground, then gets high damping so it stays there.
        // It stays awake (sleepThreshold 0), so enemies can still push it and the pickup trigger still works.
        if (IsDrop && !dropSettled && TouchesGround(collision))
        {
            dropSettled = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.linearDamping = dropSettleLinearDamping;
            body.angularDamping = dropSettleAngularDamping;
        }
    }

    // Thrown head: in flight and fast enough -> stun, then damage, once per enemy per throw.
    // Knocked-off head: only the stun, as before (any collision while still moving).
    private void HitEnemy(EnemyBase enemy, Collision collision)
    {
        if (!WasThrown)
        {
            if (body.linearVelocity.sqrMagnitude > 0.01f) // still moving
            {
                enemy.Stun();
            }
            return;
        }

        // relativeVelocity is the impact speed; the head's own velocity is already slowed by the contact here.
        if (HasLanded || collision.relativeVelocity.magnitude < minHitSpeed || !hitThisThrow.Add(enemy))
        {
            return;
        }

        // Stun first: an enemy that is already Stunned doesn't also stagger from the damage.
        enemy.Stun();

        Health health = enemy.GetComponent<Health>();
        if (health == null || health.IsDead || hitDamage <= 0f || !DealsDamage)
        {
            return;
        }

        // The normal damage path: hit flash, knockback, hit VFX, death and weapon drop as for the sword.
        GameObject player = bodyController != null ? bodyController.gameObject : null;
        health.TakeDamage(new DamageInfo
        {
            amount = hitDamage * StrengthMultiplier(player),
            sourcePosition = transform.position,
            attacker = player,
            unblockable = false,
        });
    }

    // Strength crystal on the player (PlayerBuffs is added on the first crystal use).
    private static float StrengthMultiplier(GameObject player)
    {
        PlayerBuffs buffs = player != null ? player.GetComponent<PlayerBuffs>() : null;
        return buffs != null ? buffs.Multiplier(BuffType.Damage) : 1f;
    }
    // True if any contact point of this collision is on a surface facing up (floor, slope, top of a crate).
    private bool TouchesGround(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            if (collision.GetContact(i).normal.y >= groundNormalMinY)
            {
                return true;
            }
        }
        return false;
    }

    private void FixedUpdate()
    {
        if (IsAttached)
        {
            landedTime = -1f;
            return;
        }
        if (HasLanded)
        {
            SettleRoll();
            return;
        }
        landedTime = -1f;

        // Fallback for "landed": the head has been slow for a moment (e.g. stuck without ground below).
        // The wait means the top of a steep throw, where it is briefly slow in the air, doesn't count.
        if (body.linearVelocity.magnitude > landedSpeed)
        {
            slowSince = -1f;
        }
        else if (slowSince < 0f)
        {
            slowSince = Time.time;
        }
        else if (Time.time - slowSince >= landedSlowTime)
        {
            HasLanded = true;
        }
    }

    // A landed head (thrown or knocked off) would roll forever: a sphere has no rolling resistance and
    // this one never sleeps (sleepThreshold 0). After Roll Free Time the damping rises smoothly to the
    // Rest values over Roll Settle Time; once it is crawling, the rest is cut. The throw and the flight
    // are untouched: this only runs after HasLanded, and LaunchHead / EnterAttachedState restore the
    // Rigidbody's own damping (which the aim arc's prediction reads).
    private void SettleRoll()
    {
        if (IsDrop || body.isKinematic)
        {
            return; // a Drop has its own settle on the first ground contact
        }
        if (landedTime < 0f)
        {
            landedTime = Time.time;
        }
        float rolling = Time.time - landedTime - rollFreeTime;
        if (rolling < 0f)
        {
            return;
        }

        float t = rollSettleTime > 0f ? Mathf.Clamp01(rolling / rollSettleTime) : 1f;
        t = Mathf.SmoothStep(0f, 1f, t);
        body.linearDamping = Mathf.Lerp(defaultLinearDamping, restLinearDamping, t);
        body.angularDamping = Mathf.Lerp(defaultAngularDamping, restAngularDamping, t);

        if (body.linearVelocity.magnitude < restSpeed && body.angularVelocity.magnitude < restAngularSpeed
            && (body.linearVelocity != Vector3.zero || body.angularVelocity != Vector3.zero))
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    private void Update()
    {
        // Safety net: a head that falls out of the level snaps back onto the body.
        if (!IsAttached && transform.position.y < fallResetHeight)
        {
            Reattach();
        }
    }
}
