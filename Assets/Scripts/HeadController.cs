using System;
using UnityEngine;
using UnityEngine.InputSystem;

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
    [Tooltip("Add the body's current velocity to the launch impulse, so running throws the head further.")]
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

    [Header("Safety net")]
    [Tooltip("If a detached head falls below this height, it snaps back automatically.")]
    [SerializeField] private float fallResetHeight = -10f;

    private Rigidbody body;
    private SphereCollider sphere;
    private Vector3 attachedLocalScale;
    private float detachTime;

    /// <summary>True while the head is riding on the body.</summary>
    public bool IsAttached { get; private set; }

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

        EnterAttachedState();
    }

    /// <summary>
    /// Pops the head off the body and launches it with <paramref name="force"/> as an impulse.
    /// </summary>
    public void Detach(Vector3 force)
    {
        if (!IsAttached)
        {
            return;
        }

        // Unparent while still kinematic, so physics takes over from a settled world pose.
        transform.SetParent(null, worldPositionStays: true);

        // The collider must be enabled before IgnoreCollision, or the pairing won't register.
        sphere.enabled = true;
        if (bodyController != null)
        {
            Physics.IgnoreCollision(sphere, bodyController, true);
        }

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

        // Clear anything left over from being dragged around kinematically.
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;

        Vector3 impulse = force;
        if (inheritBodyVelocity && bodyController != null)
        {
            impulse += bodyController.velocity;
        }

        body.AddForce(impulse, ForceMode.Impulse);
        body.AddTorque(UnityEngine.Random.insideUnitSphere * launchTorque, ForceMode.Impulse);

        IsAttached = false;
        OnDetached?.Invoke();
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
    }

    private void Update()
    {
        // Safety net first, so it keeps working with the debug keys switched off.
        if (!IsAttached && transform.position.y < fallResetHeight)
        {
            Reattach();
        }

        ReadDebugKeys();
    }

    // ---------------------------------------------------------------------
    // Temporary debug input. Delete this region once it stops being useful.
    // ---------------------------------------------------------------------

    [Header("Debug (temporary)")]
    [Tooltip("G detaches, H reattaches. Off by default so a demo can't trigger them by accident.")]
    [SerializeField] private bool enableDebugKeys;

    [Tooltip("Debug launch impulse, relative to the body's facing. Z is forward, Y is up.")]
    [SerializeField] private Vector3 debugLaunchImpulse = new Vector3(0f, 6f, 2f);

    private void ReadDebugKeys()
    {
        if (!enableDebugKeys)
        {
            return;
        }

        // Editor and development builds only. The fields above stay outside the #if,
        // so the serialized layout is the same in every build.
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.gKey.wasPressedThisFrame)
        {
            Transform reference = bodyController != null ? bodyController.transform : transform;
            Detach(reference.TransformDirection(debugLaunchImpulse));
        }

        if (keyboard.hKey.wasPressedThisFrame)
        {
            Reattach();
        }
#endif
    }
}
