using System;
using UnityEngine;

/// <summary>
/// Throws the head along the camera's aim and hands the camera over to it.
/// Lives on the body, so ThirdPersonCamera stays a plain orbit camera that
/// knows nothing about heads.
/// </summary>
[RequireComponent(typeof(TrajectoryPredictor))]
public class HeadLauncher : MonoBehaviour
{
    TrajectoryPredictor trajectoryPredictor;
    
    [Header("Throw")]
    [Tooltip("Medium throw (the normal one) strength: impulse applied to the head on launch (N·s). " +
             "Launch speed = this / head mass, plus the body's velocity if the head inherits it.")]
    [SerializeField] private float launchForce = 8f;

    [Tooltip("Degrees of upward bias added to the aim direction.")]
    [SerializeField] private float launchAngle = 20f;

    [Tooltip("On: looking up throws high and looking down throws low. Off: always the same arc.")]
    [SerializeField] private bool useCameraPitch = true;

    [Tooltip("Aim elevation (degrees above horizontal) where the Launch Angle bias starts to fade out. " +
             "Below it, throws are unchanged. Fading keeps steep throws from going past vertical.")]
    [SerializeField, Range(-90f, 90f)] private float launchAngleFadeStart = 45f;

    [Tooltip("Aim elevation (degrees) where the Launch Angle bias is gone (90 = straight up). The launch " +
             "elevation always rises with the aim; if the fade is narrower than Launch Angle allows, its start is moved down.")]
    [SerializeField, Range(-90f, 90f)] private float launchAngleFadeEnd = 90f;

    [Header("Throw modes (while aiming: wheel / D-pad up = stronger, down = weaker)")]
    [Tooltip("Strong throw: impulse on the head (N·s), like Launch Force for Medium. Higher = faster and further.")]
    [SerializeField] private float strongLaunchForce = 13f;

    [Tooltip("Strong throw: degrees of upward bias, like Launch Angle for Medium. Lower = flatter.")]
    [SerializeField] private float strongLaunchAngle = 5f;

    [Tooltip("Drop: forward speed along the horizontal look direction (m/s). Controls how far in front of the feet it lands.")]
    [SerializeField, Min(0f)] private float dropForwardSpeed = 1.5f;

    [Tooltip("Drop: upward speed (m/s). Camera pitch doesn't count for Drop.")]
    [SerializeField] private float dropUpSpeed = 1f;

    [Tooltip("Arc colour for Drop (alpha is multiplied with the dots' Base Opacity).")]
    [SerializeField] private Color dropArcColor = new Color(0.55f, 0.85f, 1f, 1f);

    [Tooltip("Arc colour for Medium.")]
    [SerializeField] private Color mediumArcColor = Color.white;

    [Tooltip("Arc colour for Strong.")]
    [SerializeField] private Color strongArcColor = new Color(1f, 0.6f, 0.2f, 1f);

    [Header("Camera framing: body")]
    [SerializeField] private float bodyDistance = 4.5f;
    [SerializeField] private float bodyHeight = 1.4f;
    
    [Header("Aim framing (live-tunable in Play mode)")]
    [Tooltip("Camera distance behind the pivot while aiming (m).")]
    [SerializeField] private float aimCameraDistance = 3f;

    [Tooltip("Height of the aim pivot above the body target (m).")]
    [SerializeField] private float aimCameraHeight = 1.2f;

    [Tooltip("Over-the-shoulder shift while aiming, relative to the camera: x = right, y = up (m). " +
             "Moves the camera beside the held head so it looks past it. Blends in and out with the camera glide.")]
    [SerializeField] private Vector2 aimShoulderOffset = new Vector2(0.45f, 0.15f);

    [Tooltip("Extra downward tilt of the camera view while aiming (degrees, + = down). Visual only: " +
             "the throw direction still follows the mouse pitch without this tilt.")]
    [SerializeField] private float aimCameraPitchOffset = 10f;

    [Tooltip("How far up you can aim (degrees above horizontal). The body camera's limit is Default Max Look Up " +
             "on the camera; the limit blends with the camera glide.")]
    [SerializeField, Range(0f, 89f)] private float aimMaxLookUp = 82f;

    [Tooltip("Where the held head sits while aiming, relative to Throw Socket (m; x = right, y = up, z = forward). " +
             "Move it out of the line of sight. Walls pull it back toward the body automatically.")]
    [SerializeField] private Vector3 aimHeadOffset = new Vector3(0f, -0.1f, 0.3f);

    [Tooltip("Seconds the head takes to glide from the neck to the aim position. 0 = snap.")]
    [SerializeField, Min(0f)] private float headMoveTime = 0.15f;

    [Header("Camera framing: head")]
    [Tooltip("Shorter than the body distance, so the view sits down near the skull.")]
    [SerializeField] private Rigidbody Head;
    [SerializeField] private float headDistance = 1.5f;
    [SerializeField] private float headHeight = 0.4f;
    [Tooltip("Option \"Head camera looks at body\": the height on the body (m above Body Target) the head camera looks at once the head has landed.")]
    [SerializeField] private float headCameraLookAtHeight = 1f;

    [Header("References")]
    [SerializeField] private HeadController headController;
    [SerializeField] private ThirdPersonCamera cameraRig;
    [Tooltip("What the camera returns to when the head is back on. Usually the body root.")]
    [SerializeField] private Transform bodyTarget;
    [SerializeField] private Transform headSocket;
    [SerializeField] private Transform throwSocket;

    // Gap kept between the held head and a wall it is pulled back from (m). Bigger than
    // PhysX's default contact offset, so the launch never starts in contact.
    const float HeadWallClearance = 0.02f;
    // Sphere cast hits for the head placement.
    const int MaxPlacementHits = 16;

    private readonly RaycastHit[] placementHits = new RaycastHit[MaxPlacementHits];
    private Vector3 headRestLocalPosition;
    private Quaternion headRestLocalRotation = Quaternion.identity;
    private Vector3 headGlideFromLocal;
    private Quaternion headGlideFromRotation = Quaternion.identity;
    private Health health; // optional: a dead player can't aim or throw
    private float headGlideStartTime;

    /// <summary>The head this launcher throws. Settable so the scene builder can wire it up.</summary>
    public HeadController HeadController
    {
        get => headController;
        set => headController = value;
    }

    /// <summary>The camera that follows the throw. Settable so the scene builder can wire it up.</summary>
    public ThirdPersonCamera CameraRig
    {
        get => cameraRig;
        set => cameraRig = value;
    }

    /// <summary>What the camera frames while the head is attached.</summary>
    public Transform BodyTarget
    {
        get => bodyTarget;
        set => bodyTarget = value;
    }

    /// <summary>True while the aim input is held and the head is still attached (aiming a throw).</summary>
    public bool IsAiming { get; private set; }

    /// <summary>The throw mode while aiming. Back to Medium every time aiming starts.</summary>
    public ThrowMode CurrentThrowMode { get; private set; } = ThrowMode.Medium;

    /// <summary>Raised when the throw mode changes (also when aiming starts and it goes back to Medium).</summary>
    public event Action<ThrowMode> OnThrowModeChanged;

    /// <summary>
    /// Aim input held (F / LB) with the head attached, read straight from the input this frame.
    /// Unlike IsAiming it doesn't depend on whether this script's Update has run yet.
    /// </summary>
    public bool IsAimHeld => headController != null && headController.IsAttached && Head && GameInput.AimHead.IsPressed();

    private void OnEnable()
    {
        trajectoryPredictor = GetComponent<TrajectoryPredictor>();
        
        if (headController != null)
        {
            headController.OnDetached += FocusHead;
            headController.OnReattached += FocusBody;
        }
    }

    private void OnDisable()
    {
        if (headController != null)
        {
            headController.OnDetached -= FocusHead;
            headController.OnReattached -= FocusBody;
        }
    }

    private void Awake()
    {
        health = GetComponent<Health>();

        if (Head != null)
        {
            // The head's pose on the neck, restored when an aim is cancelled.
            headRestLocalPosition = Head.transform.localPosition;
            headRestLocalRotation = Head.transform.localRotation;
        }
    }

    private void Start()
    {
        // Make the camera's live values agree with these presets from frame one.
        if (cameraRig !=  null && bodyTarget != null  && headController != null && headController.IsAttached)
        {
            cameraRig.SetTarget(bodyTarget, bodyDistance, bodyHeight);
        }
    }

    private void Update()
    {
        UpdateHeadCameraLookAt();

        if (headController == null)
        {
            SetAiming(false);
            return;
        }

        // Dead: end any aim (head back on the neck, camera back on the body) and ignore
        // aim, throw and respawn-head input until the RespawnManager revives the player.
        if (health != null && health.IsDead)
        {
            SetAiming(false);
            return;
        }

        // Set before a possible throw, so it stays true for the whole frame of the throw click.
        SetAiming(IsAimHeld);

        // Throw only. Once the head is off, you walk the body over to it to get it back.
        if (IsAiming)
        {
            // Only updates the values the camera glide is heading for; never restarts it.
            if (cameraRig != null)
            {
                cameraRig.SetFraming(AimFraming);
            }

            UpdateThrowModeInput();

            // Place the head first: the snapshot below reads its actual position.
            UpdateHeldHeadPose();

            // One snapshot drives both the dots and the throw, so they can't disagree.
            ProjectileProperties launch = CaptureLaunch();
            trajectoryPredictor.DotColor = ArcColor(CurrentThrowMode);
            trajectoryPredictor.ShowTrajectory(launch);

            if (GameInput.Attack.WasPressedThisFrame())
            {
                trajectoryPredictor.SetTrajectoryVisible(false);
                trajectoryPredictor.NotifyThrown(launch, headController.Body);
                LaunchHead(launch.initialVelocity);
                // IsAiming stays true for the rest of this frame; next frame the head is
                // detached, so SetAiming(false) ends aiming without touching head or camera.
            }
        }

        // Respawn. Deliberately Reattach rather than TryPickUp, so it bypasses the pickup
        // cooldown and always works — it exists to rescue a demo, not to be balanced.
        // Keyboard only for now: gamepad Y is switched off (GameFeatures.HeadRecallOnGamepad).
        if (GameInput.RespawnHead.WasPressedThisFrame()
            && (GameFeatures.HeadRecallOnGamepad || !GameInput.IsFromGamepad(GameInput.RespawnHead)))
        {
            headController.Reattach();
        }
    }

    /// <summary>
    /// Acts only when aiming starts or ends, never every frame: calling SetTarget each frame
    /// restarted the camera's target blend and cut every glide back to the body short.
    /// </summary>
    private void SetAiming(bool aiming)
    {
        if (aiming == IsAiming)
        {
            return;
        }
        IsAiming = aiming;

        if (aiming)
        {
            // Head onto the throw socket, camera over the shoulder, arc on.
            SetThrowMode(ThrowMode.Medium);
            FocusThrow();
            trajectoryPredictor.SetTrajectoryVisible(true);
            return;
        }

        trajectoryPredictor.SetTrajectoryVisible(false);

        // Only an aim cancelled with the head still on goes back to the body. A thrown or
        // knocked-off head is left alone: OnDetached already moved the camera to it.
        if (headController != null && headController.IsAttached)
        {
            FocusBody();
        }
    }

    /// <summary>Launches the head along the current aim.</summary>
    public void Throw()
    {
        LaunchHead(CaptureLaunch().initialVelocity);
    }

    /// <summary>
    /// Everything the throw would use right now. Start point is the head's transform (the
    /// head keeps that world pose when it unparents), not Rigidbody.position, which lags
    /// behind for a kinematic body carried by a moving parent.
    /// </summary>
    private ProjectileProperties CaptureLaunch()
    {
        Rigidbody headBody = headController.Body;
        return new ProjectileProperties
        {
            initialPosition = headController.transform.position,
            initialVelocity = headController.ComputeLaunchVelocity(
                LaunchImpulse(CurrentThrowMode, headBody.mass),
                inheritVelocity: false),
            linearDamping = headBody.linearDamping,
            radius = headController.WorldRadius,
            collisionMask = headController.CollisionMask,
            ignoreRoot = headController.BodyController != null ? headController.BodyController.transform : transform,
            ignoreBody = headBody
        };
    }

    /// <summary>Drop: no spin, no damage, stops where it lands. Medium / Strong: the normal throw.</summary>
    private void LaunchHead(Vector3 velocity)
    {
        if (CurrentThrowMode == ThrowMode.Drop)
        {
            headController.Drop(velocity);
        }
        else
        {
            headController.Launch(velocity);
        }
    }

    /// <summary>Wheel / D-pad: one step stronger or weaker (Drop - Medium - Strong), no wrap-around.</summary>
    private void UpdateThrowModeInput()
    {
        int step = 0;
        if (GameInput.ThrowStronger != null && GameInput.ThrowStronger.WasPressedThisFrame())
        {
            step++;
        }
        if (GameInput.ThrowWeaker != null && GameInput.ThrowWeaker.WasPressedThisFrame())
        {
            step--;
        }
        if (step != 0)
        {
            int mode = Mathf.Clamp((int)CurrentThrowMode + step, (int)ThrowMode.Drop, (int)ThrowMode.Strong);
            SetThrowMode((ThrowMode)mode);
        }
    }

    private void SetThrowMode(ThrowMode mode)
    {
        if (mode == CurrentThrowMode)
        {
            return;
        }
        CurrentThrowMode = mode;
        OnThrowModeChanged?.Invoke(mode);
    }

    private Color ArcColor(ThrowMode mode)
    {
        switch (mode)
        {
            case ThrowMode.Drop: return dropArcColor;
            case ThrowMode.Strong: return strongArcColor;
            default: return mediumArcColor;
        }
    }

    /// <summary>
    /// The impulse for a throw in <paramref name="mode"/> (N·s). The body's velocity is added on top by
    /// HeadController.ComputeLaunchVelocity, as before. Drop ignores camera pitch: a small push forward and up.
    /// </summary>
    private Vector3 LaunchImpulse(ThrowMode mode, float headMass)
    {
        switch (mode)
        {
            case ThrowMode.Strong:
                return ComputeLaunchDirection(strongLaunchAngle) * strongLaunchForce;
            case ThrowMode.Drop:
                Vector3 forward = cameraRig ? cameraRig.AimRotation * Vector3.forward : transform.forward;
                forward = Vector3.ProjectOnPlane(forward, Vector3.up);
                forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
                return (forward * dropForwardSpeed + Vector3.up * dropUpSpeed) * headMass;
            default:
                return ComputeLaunchDirection(launchAngle) * launchForce;
        }
    }

    /// <summary>
    /// Aim direction: the camera's facing, biased upward by <paramref name="angle"/> (degrees).
    /// </summary>
    private Vector3 ComputeLaunchDirection(float angle)
    {
        // The look rotation without the aim view tilt, so the tilt is purely visual.
        Quaternion aim = cameraRig ? cameraRig.AimRotation : transform.rotation;
        Vector3 aimForward = aim * Vector3.forward;
        Vector3 aimRight = aim * Vector3.right;

        if (useCameraPitch)
        {
            // Negative angle around the right axis pitches the direction up in Unity.
            float aimElevation = Mathf.Asin(Mathf.Clamp(aimForward.y, -1f, 1f)) * Mathf.Rad2Deg;
            return Quaternion.AngleAxis(-LaunchAngleBias(aimElevation, angle), aimRight) * aimForward;
        }

        Vector3 flat = Vector3.ProjectOnPlane(aimForward, Vector3.up);

        // Straight down (or up) flattens to nothing; fall back to the body's own facing.
        flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;

        float radians = angle * Mathf.Deg2Rad;
        return flat * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
    }

    /// <summary>
    /// Upward bias added to the aim: the full Launch Angle below the fade, fading linearly to 0
    /// at the fade end. Launch elevation = aim + bias then always rises with the aim (the fade
    /// is kept wider than the bias) and never passes vertical. Identical to the old fixed bias
    /// below the fade start, so normal throws don't change.
    /// </summary>
    private float LaunchAngleBias(float aimElevation, float launchAngle)
    {
        float end = Mathf.Clamp(launchAngleFadeEnd, -90f, 90f);
        float start = Mathf.Min(launchAngleFadeStart, end);

        // Inside the fade, elevation slope = 1 - launchAngle / (end - start): must stay above 0.
        if (launchAngle > 0f && end - start <= launchAngle)
        {
            start = end - launchAngle - 1f;
        }

        if (aimElevation <= start)
        {
            return launchAngle;
        }
        if (aimElevation >= end)
        {
            return 0f;
        }
        return launchAngle * (end - aimElevation) / (end - start);
    }

    /// <summary>The aim camera framing, from the Aim framing fields (read live every frame).</summary>
    private CameraFraming AimFraming =>
        new CameraFraming(aimCameraDistance, aimCameraHeight, aimShoulderOffset, aimCameraPitchOffset, aimMaxLookUp);

    /// <summary>
    /// Option "Head camera looks at body": once a detached head has landed, the head camera turns
    /// toward the body and ignores mouse/stick. During the flight, with the head on, or with the
    /// option off: free look. Checked every frame, so changing the option in the pause menu applies at once.
    /// </summary>
    private void UpdateHeadCameraLookAt()
    {
        if (cameraRig == null)
        {
            return;
        }
        bool lockOn = LookSettings.HeadCameraLooksAtBody && bodyTarget != null
            && headController != null && !headController.IsAttached && headController.HasLanded;
        cameraRig.LookAtHeight = headCameraLookAtHeight;
        cameraRig.LookAtTarget = lockOn ? bodyTarget : null;
    }

    private void FocusHead()
    {
        if (cameraRig != null)
        {
            cameraRig.SetTarget(headController.transform, headDistance, headHeight);
        }
    }

    /// <summary>
    /// Back to the body framing. The 3-argument SetTarget has no shoulder offset, so the aim
    /// offset blends back to 0 over the same glide instead of snapping.
    /// </summary>
    private void FocusBody()
    {
        if (cameraRig != null && bodyTarget != null)
        {
            // An aim cancelled with the head still on: put it back on the neck in its rest pose.
            bool fromAim = Head.transform.parent == throwSocket;
            Head.transform.SetParent(headSocket, worldPositionStays: false);
            if (fromAim)
            {
                Head.transform.localPosition = headRestLocalPosition;
                Head.transform.localRotation = headRestLocalRotation;
            }
            cameraRig.SetTarget(bodyTarget, bodyDistance, bodyHeight);
        }
    }

    /// <summary>
    /// Aim framing: the camera glides to the body root with the shoulder offset (it no longer
    /// uses the Throw Camera Socket), and the head starts gliding from the neck to the aim spot.
    /// </summary>
    private void FocusThrow()
    {
        if (cameraRig != null && bodyTarget != null)
        {
            // Keep the world pose so the head glides from where it is instead of jumping.
            Head.transform.SetParent(throwSocket, worldPositionStays: true);
            headGlideFromLocal = Head.transform.localPosition;
            headGlideFromRotation = Head.transform.localRotation;
            headGlideStartTime = Time.time;
            cameraRig.SetTarget(bodyTarget, AimFraming);
        }
    }

    /// <summary>
    /// Moves the held head toward Aim Head Offset (gliding in after aiming starts) and keeps it
    /// out of walls: a sphere of the head's size is swept from the player's centre line to the
    /// wanted spot, and the head stops just short of anything in the way.
    /// </summary>
    private void UpdateHeldHeadPose()
    {
        if (Head == null || throwSocket == null || Head.transform.parent != throwSocket)
        {
            return;
        }

        float glide = headMoveTime > 0f ? Mathf.Clamp01((Time.time - headGlideStartTime) / headMoveTime) : 1f;
        glide = Mathf.SmoothStep(0f, 1f, glide);

        Vector3 wantedLocal = Vector3.Lerp(headGlideFromLocal, aimHeadOffset, glide);
        Head.transform.localRotation = Quaternion.Slerp(headGlideFromRotation, Quaternion.identity, glide);
        Head.transform.position = KeepHeadOutOfWalls(throwSocket.TransformPoint(wantedLocal));
    }

    /// <summary>
    /// The closest free spot to <paramref name="wanted"/> on the line from the player's centre
    /// line. That start point is inside the CharacterController, which never overlaps walls,
    /// so it is free space. Only the layers the head collides with count; the player is skipped.
    /// </summary>
    private Vector3 KeepHeadOutOfWalls(Vector3 wanted)
    {
        CharacterController controller = headController.BodyController;
        if (controller == null)
        {
            return wanted;
        }

        Transform playerRoot = controller.transform;
        Vector3 centre = playerRoot.TransformPoint(controller.center);
        float halfSegment = Mathf.Max(0f, controller.height * 0.5f - controller.radius) * playerRoot.lossyScale.y;
        Vector3 origin = new Vector3(centre.x, Mathf.Clamp(wanted.y, centre.y - halfSegment, centre.y + halfSegment), centre.z);

        Vector3 delta = wanted - origin;
        float length = delta.magnitude;
        if (length < 0.0001f)
        {
            return wanted;
        }
        Vector3 direction = delta / length;

        int hitCount = Physics.SphereCastNonAlloc(origin, headController.WorldRadius, direction, placementHits, length,
                                                  headController.CollisionMask, QueryTriggerInteraction.Ignore);
        float allowed = length;
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = placementHits[i].collider;
            if (other.transform.IsChildOf(playerRoot) || other.attachedRigidbody == headController.Body)
            {
                continue;
            }
            allowed = Mathf.Min(allowed, placementHits[i].distance - HeadWallClearance);
        }

        return origin + direction * Mathf.Max(0f, allowed);
    }
}
