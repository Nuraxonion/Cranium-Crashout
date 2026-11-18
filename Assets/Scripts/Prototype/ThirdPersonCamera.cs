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

    private float currentDistance;
    private readonly RaycastHit[] hits = new RaycastHit[8];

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
        lastPivot = pivot;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);

        // Pull in if there is geometry between the target and where the camera wants to be.
        UpdateCollisionDistance(pivot, rotation, blendedDistance);
        Vector3 desiredPosition = pivot - rotation * Vector3.forward * currentDistance;

        // Backstop for anything the sweep's layer mask excludes, and for a low pivot
        // (a head on the ground) being orbited from below.
        desiredPosition.y = Mathf.Max(desiredPosition.y, minWorldHeight);

        Vector3 smoothed = followSmoothTime > 0f
            ? Vector3.SmoothDamp(transform.position, desiredPosition, ref followVelocity, followSmoothTime)
            : desiredPosition;

        transform.position = PullOutOfGeometry(pivot, smoothed);

        // Rotation is set directly so aiming never lags behind the mouse.
        transform.rotation = rotation;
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

        return Mathf.Max(allowed, minCollisionDistance);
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
    /// Glides to a new target, distance and pivot height instead of cutting to them.
    /// Safe to call at any time, including mid-blend.
    /// </summary>
    public void SetTarget(Transform newTarget, float newDistance, float newTargetHeight)
    {
        // Hand off from wherever the blend currently is, so an interrupted switch
        // continues from the live framing rather than jumping back to the old one.
        previousTarget = target;
        previousDistance = Mathf.Lerp(previousDistance, distance, Mathf.SmoothStep(0f, 1f, switchBlend));
        previousTargetHeight = targetHeight;

        target = newTarget;
        distance = newDistance;
        targetHeight = newTargetHeight;

        switchBlend = targetSwitchTime > 0f ? 0f : 1f;
    }

    /// <summary>Glides to a new target, keeping the current distance and pivot height.</summary>
    public void SetTarget(Transform newTarget)
    {
        SetTarget(newTarget, distance, targetHeight);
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
