using UnityEngine;

/// <summary>
/// Orbit camera driven by the Look input action (mouse or right stick). The target can be
/// swapped at runtime, e.g. from the player's body to a detached head.
/// Mouse: degrees per pixel moved this frame. Stick: degrees per second at full tilt.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("What the camera orbits. Safe to reassign while playing.")]
    public Transform target;

    [Tooltip("How far above the target's pivot the camera aims.")]
    [SerializeField] private float targetHeight = 1.4f;

    [Header("Orbit")]
    [Tooltip("Distance held behind the target.")]
    [SerializeField] private float distance = 4.5f;

    [Tooltip("Mouse: degrees of rotation per pixel of mouse movement.")]
    [SerializeField] private float sensitivity = 0.12f;

    [Tooltip("Lowest the camera can look from (negative looks down from above).")]
    [SerializeField] private float minPitch = -30f;

    [Tooltip("Highest the camera can look from.")]
    [SerializeField] private float maxPitch = 70f;

    [Tooltip("Mouse: invert up/down.")]
    [SerializeField] private bool invertY;

    [Header("Gamepad look")]
    [Tooltip("Right stick: degrees per second at full tilt.")]
    [SerializeField] private float stickSensitivity = 180f;

    [Tooltip("Right stick: invert up/down.")]
    [SerializeField] private bool invertStickY;

    [Tooltip("Right stick: tilt below this (0..1) is ignored, on top of the Input System's own stick deadzone. The rest is rescaled, so there's no jump at the edge.")]
    [SerializeField, Range(0f, 0.5f)] private float stickDeadzone = 0.1f;

    [Header("Follow")]
    [Tooltip("Seconds of catch-up lag. 0 follows rigidly.")]
    [SerializeField] private float followSmoothTime = 0.05f;

    [Tooltip("Seconds taken to glide from the old target and distance to a new one.")]
    [SerializeField] private float targetSwitchTime = 0.45f;

    [Tooltip("The camera never drops below this world height, so it can't sink through the floor.")]
    [SerializeField] private float minWorldHeight = 0.5f;

    [Header("Collision")]
    [Tooltip("Thickness of the sweep that looks for geometry. Keep it just above the camera's near clip plane.")]
    [SerializeField] private float collisionRadius = 0.15f;

    [Tooltip("Closest the camera may be pulled in. Must be small enough to fit the gaps it has to squeeze into.")]
    [SerializeField] private float minCollisionDistance = 0.12f;

    [Tooltip("How fast the camera returns to full distance once the obstruction clears, in units per second.")]
    [SerializeField] private float collisionReturnSpeed = 6f;

    [Tooltip("What counts as an obstruction. Triggers are always ignored.")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    [Tooltip("Collider hierarchy to ignore: the player. Its own body must not push the camera in.")]
    [SerializeField] private Transform ignoreRoot;

    [Header("Cursor")]
    [Tooltip("Lock and hide the cursor when play starts.")]
    [SerializeField] private bool lockCursorOnStart = true;

    private float yaw;
    private float pitch = 15f;
    private Vector3 followVelocity;

    private Transform previousTarget;
    private float previousDistance;
    private float previousTargetHeight;
    private float switchBlend = 1f; // 1 means "no switch in progress".
    private Vector3 lastPivot;

    // Over-the-shoulder shift relative to the camera (x = right, y = up). Blends with every
    // target switch like distance and height; 0 for plain orbit framing.
    private Vector2 shoulderOffset;
    private Vector2 previousShoulderOffset;
    private float currentShoulderLength; // after wall clamping, eased like currentDistance

    // Extra downward tilt of the view only (degrees, + = down). Blends like the shoulder
    // offset. The orbit position and AimRotation ignore it.
    private float pitchOffset;
    private float previousPitchOffset;

    // Keeps the tilted view short of straight up/down, so it can never flip over.
    const float MaxViewPitch = 89f;

    private float currentDistance;
    private readonly RaycastHit[] hits = new RaycastHit[8];

    /// <summary>
    /// The mouse/stick look rotation without the visual pitch offset. Aiming uses this, so a
    /// tilted view never changes where a throw goes. Equals transform.rotation while the offset is 0.
    /// </summary>
    public Quaternion AimRotation => Quaternion.Euler(pitch, yaw, 0f);

    /// <summary>The hierarchy excluded from collision. Settable so the scene builder can wire it up.</summary>
    public Transform IgnoreRoot
    {
        get => ignoreRoot;
        set => ignoreRoot = value;
    }

    /// <summary>Sweep thickness. Settable so the scene builder can keep it in step with the near clip plane.</summary>
    public float CollisionRadius
    {
        get => collisionRadius;
        set => collisionRadius = value;
    }

    /// <summary>Closest permitted orbit distance. Settable so the scene builder can apply it on a rebuild.</summary>
    public float MinCollisionDistance
    {
        get => minCollisionDistance;
        set => minCollisionDistance = value;
    }

    private void Start()
    {
        // Start aimed along whatever rotation the camera was placed with.
        Vector3 euler = transform.eulerAngles;
        yaw = euler.y;
        pitch = Mathf.Clamp(NormalizePitch(euler.x), minPitch, maxPitch);

        // No switch in progress yet: both ends of the blend are the starting framing.
        previousTarget = target;
        previousDistance = distance;
        previousTargetHeight = targetHeight;
        switchBlend = 1f;
        lastPivot = target != null ? target.position + Vector3.up * targetHeight : transform.position;
        currentDistance = distance;

        if (lockCursorOnStart)
        {
            SetCursorLocked(true);
        }
    }

    private void LateUpdate()
    {
        HandleCursorToggle();

        if (target == null)
        {
            return;
        }

        // Mouse look needs a locked cursor; stick look works either way (checked inside).
        ApplyLookInput();

        // Both pivots are read live, so a blend that starts mid-throw tracks the moving
        // head instead of gliding toward a stale point.
        float t = AdvanceSwitchBlend();
        Vector3 pivot = Vector3.Lerp(PivotOf(previousTarget, previousTargetHeight), PivotOf(target, targetHeight), t);
        float blendedDistance = Mathf.Lerp(previousDistance, distance, t);
        Vector2 blendedShoulder = Vector2.Lerp(previousShoulderOffset, shoulderOffset, t);
        float blendedPitchOffset = Mathf.Lerp(previousPitchOffset, pitchOffset, t);
        lastPivot = pivot;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Shift sideways/up first (stopping short of walls), then orbit back from there, so the
        // camera looks past the player parallel to the aim line.
        Vector3 shoulderPivot = ApplyShoulderOffset(pivot, rotation, blendedShoulder);

        // Pull in if there is geometry between the target and where the camera wants to be.
        UpdateCollisionDistance(shoulderPivot, rotation, blendedDistance);
        Vector3 desiredPosition = shoulderPivot - rotation * Vector3.forward * currentDistance;

        // Backstop for anything the sweep's layer mask excludes, and for a low pivot
        // (a head on the ground) being orbited from below.
        desiredPosition.y = Mathf.Max(desiredPosition.y, minWorldHeight);

        Vector3 smoothed = followSmoothTime > 0f
            ? Vector3.SmoothDamp(transform.position, desiredPosition, ref followVelocity, followSmoothTime)
            : desiredPosition;

        transform.position = PullOutOfGeometry(shoulderPivot, smoothed);

        // Rotation is set directly so aiming never lags behind the mouse. The pitch offset only
        // tilts the view: position, collision and AimRotation all use the untilted rotation.
        // The mouse pitch keeps its own clamps; the sum is only kept short of vertical.
        float viewPitch = Mathf.Clamp(pitch + blendedPitchOffset, -MaxViewPitch, MaxViewPitch);
        transform.rotation = Quaternion.Euler(viewPitch, yaw, 0f);
    }

    /// <summary>
    /// Moves the pivot by the shoulder offset (camera right / up). A wall on that side shortens
    /// the shift instantly; it grows back at collisionReturnSpeed once the wall is gone.
    /// </summary>
    private Vector3 ApplyShoulderOffset(Vector3 pivot, Quaternion rotation, Vector2 offset)
    {
        Vector3 shift = rotation * new Vector3(offset.x, offset.y, 0f);
        float length = shift.magnitude;
        if (length < 0.0001f)
        {
            currentShoulderLength = 0f;
            return pivot;
        }

        Vector3 direction = shift / length;
        float wanted = Mathf.Max(0f, RawSweepDistance(pivot, direction, length));
        currentShoulderLength = wanted < currentShoulderLength
            ? wanted
            : Mathf.MoveTowards(currentShoulderLength, wanted, collisionReturnSpeed * Time.deltaTime);

        return pivot + direction * currentShoulderLength;
    }

    /// <summary>
    /// Shortens the orbit distance if anything solid is in the way.
    /// Pulls in immediately, returns at a bounded speed.
    /// </summary>
    private void UpdateCollisionDistance(Vector3 pivot, Quaternion rotation, float blendedDistance)
    {
        Vector3 back = -(rotation * Vector3.forward); // Pivot toward the camera.
        float wanted = SweepDistance(pivot, back, blendedDistance);

        // Snapping in is deliberate: easing in would show a frame or two through the wall.
        // Easing back out is what stops the camera popping as cover clears.
        currentDistance = wanted < currentDistance
            ? wanted
            : Mathf.MoveTowards(currentDistance, wanted, collisionReturnSpeed * Time.deltaTime);
    }

    /// <summary>
    /// The distance validated above is for the position the camera *wants*. Smoothing can
    /// leave it somewhere else entirely while the head is in flight, or mid target-switch,
    /// so re-check the position actually about to be committed.
    /// </summary>
    private Vector3 PullOutOfGeometry(Vector3 pivot, Vector3 position)
    {
        Vector3 toCamera = position - pivot;
        float actual = toCamera.magnitude;
        if (actual <= 0.001f)
        {
            return position;
        }

        Vector3 direction = toCamera / actual;
        float allowed = SweepDistance(pivot, direction, actual);

        return allowed < actual ? pivot + direction * allowed : position;
    }

    /// <summary>
    /// How far from <paramref name="origin"/> the camera may sit along
    /// <paramref name="direction"/> without ending up inside geometry.
    /// </summary>
    private float SweepDistance(Vector3 origin, Vector3 direction, float maxDistance)
    {
        return Mathf.Max(RawSweepDistance(origin, direction, maxDistance), minCollisionDistance);
    }

    /// <summary>Like <see cref="SweepDistance"/>, without the minCollisionDistance floor (can be negative).</summary>
    private float RawSweepDistance(Vector3 origin, Vector3 direction, float maxDistance)
    {
        float allowed = maxDistance;

        // Thick sweep: keeps clearance when approaching a surface at a shallow angle.
        // Triggers are ignored, or the head's own pickup bubble would read as a wall.
        int sphereHits = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, hits, maxDistance,
                                                    obstacleLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < sphereHits; i++)
        {
            if (!ShouldIgnore(hits[i].collider))
            {
                allowed = Mathf.Min(allowed, hits[i].distance);
            }
        }

        // A sphere cast cannot see a collider it already overlaps at the origin, which is
        // exactly the head resting against a wall: the pivot is closer to the surface than
        // the sweep radius, so the wall goes unreported. A ray has no such blind spot.
        // Padded by the radius because a ray reports the surface itself, not a clear centre.
        int rayHits = Physics.RaycastNonAlloc(origin, direction, hits, maxDistance,
                                              obstacleLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < rayHits; i++)
        {
            if (!ShouldIgnore(hits[i].collider))
            {
                allowed = Mathf.Min(allowed, hits[i].distance - collisionRadius);
            }
        }

        return allowed;
    }

    /// <summary>
    /// True for colliders belonging to the player or to whatever the camera is following.
    /// The second clause is what stops a detached head from blocking its own camera.
    /// </summary>
    private bool ShouldIgnore(Collider other)
    {
        if (other == null)
        {
            return true;
        }

        // IsChildOf is true for the transform itself, so this also covers a collider
        // sitting directly on the player root or on the head.
        if (ignoreRoot != null && other.transform.IsChildOf(ignoreRoot))
        {
            return true;
        }

        return target != null && other.transform.IsChildOf(target);
    }

    /// <summary>
    /// Glides to a new target, distance, pivot height, shoulder offset and view tilt
    /// (<paramref name="newPitchOffset"/>, degrees, + = down) instead of cutting to them.
    /// Safe to call at any time, including mid-blend.
    /// </summary>
    public void SetTarget(Transform newTarget, float newDistance, float newTargetHeight, Vector2 newShoulderOffset, float newPitchOffset = 0f)
    {
        // Hand off from wherever the blend currently is, so an interrupted switch
        // continues from the live framing rather than jumping back to the old one.
        float blend = Mathf.SmoothStep(0f, 1f, switchBlend);
        previousTarget = target;
        previousDistance = Mathf.Lerp(previousDistance, distance, blend);
        previousTargetHeight = targetHeight;
        previousShoulderOffset = Vector2.Lerp(previousShoulderOffset, shoulderOffset, blend);
        previousPitchOffset = Mathf.Lerp(previousPitchOffset, pitchOffset, blend);

        target = newTarget;
        distance = newDistance;
        targetHeight = newTargetHeight;
        shoulderOffset = newShoulderOffset;
        pitchOffset = newPitchOffset;

        switchBlend = targetSwitchTime > 0f ? 0f : 1f;
    }

    /// <summary>
    /// Glides to a new target with plain orbit framing (no shoulder offset, no tilt). Any
    /// current offset and tilt blend back to zero over the same glide.
    /// </summary>
    public void SetTarget(Transform newTarget, float newDistance, float newTargetHeight)
    {
        SetTarget(newTarget, newDistance, newTargetHeight, Vector2.zero, 0f);
    }

    /// <summary>Glides to a new target, keeping the current distance, pivot height, shoulder offset and tilt.</summary>
    public void SetTarget(Transform newTarget)
    {
        SetTarget(newTarget, distance, targetHeight, shoulderOffset, pitchOffset);
    }

    /// <summary>
    /// Changes the framing the camera is heading for (or holding) on the current target,
    /// without starting a new glide: a switch in progress keeps its timing and simply ends on
    /// the new values. Meant to be called every frame, e.g. for live Inspector tuning.
    /// </summary>
    public void SetFraming(float newDistance, float newTargetHeight, Vector2 newShoulderOffset, float newPitchOffset)
    {
        distance = newDistance;
        targetHeight = newTargetHeight;
        shoulderOffset = newShoulderOffset;
        pitchOffset = newPitchOffset;
    }

    /// <summary>Returns the eased 0..1 progress of the current target switch.</summary>
    private float AdvanceSwitchBlend()
    {
        if (switchBlend < 1f)
        {
            switchBlend = targetSwitchTime > 0f
                ? Mathf.Min(1f, switchBlend + Time.deltaTime / targetSwitchTime)
                : 1f;
        }

        return Mathf.SmoothStep(0f, 1f, switchBlend);
    }

    /// <summary>
    /// The point a target is orbited around. Falls back to the last known pivot so a
    /// missing or not-yet-assigned previous target can't yank the camera to the origin.
    /// </summary>
    private Vector3 PivotOf(Transform pivotTarget, float height)
    {
        return pivotTarget != null ? pivotTarget.position + Vector3.up * height : lastPivot;
    }

    private void ApplyLookInput()
    {
        Vector2 look = GameInput.Look.ReadValue<Vector2>();
        if (look == Vector2.zero)
        {
            return;
        }

        if (GameInput.IsFromGamepad(GameInput.Look))
        {
            // Stick: a rate, so scale by time.
            look = ApplyStickDeadzone(look, stickDeadzone);
            float step = stickSensitivity * Time.deltaTime;
            yaw += look.x * step;
            pitch += (invertStickY ? look.y : -look.y) * step;
        }
        else if (Cursor.lockState == CursorLockMode.Locked)
        {
            // Mouse: already a per-frame movement, so no deltaTime.
            yaw += look.x * sensitivity;
            pitch += (invertY ? look.y : -look.y) * sensitivity;
        }

        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    /// <summary>Radial deadzone: zero below the threshold, then rescaled to 0..1.</summary>
    private static Vector2 ApplyStickDeadzone(Vector2 value, float deadzone)
    {
        float magnitude = value.magnitude;
        if (magnitude <= deadzone)
        {
            return Vector2.zero;
        }
        float scaled = Mathf.Clamp01((magnitude - deadzone) / (1f - deadzone));
        return value / magnitude * scaled;
    }

    private void HandleCursorToggle()
    {
        if (GameInput.UnlockCursor.WasPressedThisFrame())
        {
            SetCursorLocked(false);
        }

        // Any attack press (left mouse / RT) locks the cursor again, as the left click did before.
        if (GameInput.Attack.WasPressedThisFrame() && Cursor.lockState != CursorLockMode.Locked)
        {
            SetCursorLocked(true);
        }
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    /// <summary>Converts a 0..360 euler angle into the -180..180 range Clamp expects.</summary>
    private static float NormalizePitch(float angle)
    {
        return angle > 180f ? angle - 360f : angle;
    }
}
