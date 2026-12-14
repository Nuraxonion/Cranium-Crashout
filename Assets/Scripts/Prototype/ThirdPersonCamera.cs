using UnityEngine;

/// <summary>
/// How the camera frames its target. Every value blends over the camera's target-switch glide.
/// </summary>
public struct CameraFraming
{
    /// <summary>Marks <see cref="maxLookUp"/> as "use the camera's Default Max Look Up".</summary>
    public const float UseDefaultLookUp = -1f;

    /// <summary>Distance behind the pivot (m).</summary>
    public float distance;

    /// <summary>Height of the pivot above the target's position (m).</summary>
    public float height;

    /// <summary>Over-the-shoulder shift relative to the camera: x = right, y = up (m).</summary>
    public Vector2 shoulderOffset;

    /// <summary>Extra downward tilt of the view only (degrees, + = down). Never affects aiming.</summary>
    public float pitchOffset;

    /// <summary>How far up the look may go (degrees above horizontal). Negative = camera default.</summary>
    public float maxLookUp;

    public CameraFraming(float distance, float height, Vector2 shoulderOffset = default,
                         float pitchOffset = 0f, float maxLookUp = UseDefaultLookUp)
    {
        this.distance = distance;
        this.height = height;
        this.shoulderOffset = shoulderOffset;
        this.pitchOffset = pitchOffset;
        this.maxLookUp = maxLookUp;
    }

    public static CameraFraming Lerp(CameraFraming a, CameraFraming b, float t)
    {
        return new CameraFraming(
            Mathf.Lerp(a.distance, b.distance, t),
            Mathf.Lerp(a.height, b.height, t),
            Vector2.Lerp(a.shoulderOffset, b.shoulderOffset, t),
            Mathf.Lerp(a.pitchOffset, b.pitchOffset, t),
            Mathf.Lerp(a.maxLookUp, b.maxLookUp, t));
    }
}

/// <summary>
/// Orbit camera driven by the Look input action (mouse or right stick). The target can be
/// swapped at runtime, e.g. from the player's body to a detached head.
/// Mouse: degrees per pixel moved this frame. Stick: degrees per second at full tilt.
///
/// Looking up orbits the camera below the pivot. Instead of letting it sink into the floor,
/// it dollies in with the look-up angle and keeps Floor Clearance above whatever level
/// geometry is actually under it (no fixed ground height). None of this touches
/// <see cref="AimRotation"/>, so aiming is unaffected.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    // Keeps the tilted view short of straight up/down, so it can never flip over.
    const float MaxViewPitch = 89f;
    // Highest look-up limit any framing may ask for (degrees), for the same reason.
    const float MaxLookUpLimit = 89f;
    // Rounds of "sample the floor under the camera, move the camera" per frame.
    const int FloorPasses = 2;

    [Header("Target")]
    [Tooltip("What the camera orbits. Safe to reassign while playing.")]
    public Transform target;

    [Tooltip("Pivot height above the target at startup (m). Later framings set their own.")]
    [SerializeField] private float targetHeight = 1.4f;

    [Header("Orbit")]
    [Tooltip("Distance behind the pivot at startup (m). Later framings set their own.")]
    [SerializeField] private float distance = 4.5f;

    [Tooltip("Mouse: degrees of rotation per pixel of mouse movement.")]
    [SerializeField] private float sensitivity = 0.12f;

    [Tooltip("How far up the camera can look (degrees above horizontal) when the framing doesn't " +
             "set its own limit (body and head camera). Aiming sets a higher one on Head Launcher.")]
    [SerializeField, Range(0f, 89f)] private float defaultMaxLookUp = 50f;

    [Tooltip("How far down the camera can look (degrees below horizontal).")]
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

    [Tooltip("Seconds taken to glide from the old target and framing to a new one.")]
    [SerializeField] private float targetSwitchTime = 0.45f;

    [Header("Look at (head camera option)")]
    [Tooltip("While a Look At target is set: how long the camera takes to turn toward it (s).")]
    [SerializeField, Min(0f)] private float lookAtSmoothTime = 0.1f;

    [Tooltip("While a Look At target is set: closer than this (m, horizontally) the left/right angle is kept, so the view doesn't spin when the target walks around the pivot.")]
    [SerializeField, Min(0f)] private float lookAtMinDistance = 0.75f;

    [Header("Looking up")]
    [Tooltip("Lowest the camera may sit above the level geometry directly under it (m). " +
             "When looking up would put it lower, it slides along its orbit line toward the pivot " +
             "(up and closer) instead of being pressed into the floor. Uses Obstacle Layers.")]
    [SerializeField, Min(0f)] private float floorClearance = 0.6f;

    [Tooltip("Look-up angle (degrees) where the camera starts to move closer.")]
    [SerializeField, Range(0f, 89f)] private float lookUpDollyStart = 15f;

    [Tooltip("Look-up angle (degrees) where the camera has moved fully in to Look Up Distance Scale.")]
    [SerializeField, Range(1f, 89f)] private float lookUpDollyEnd = 80f;

    [Tooltip("Distance multiplier at Look Up Dolly End. Keeps the view readable looking up, even with no floor below.")]
    [SerializeField, Range(0.1f, 1f)] private float lookUpDistanceScale = 0.6f;

    [Tooltip("The floor and look-up adjustments never bring the camera closer to the pivot than this (m), " +
             "so it doesn't end up in the player. Wall collision may still go closer.")]
    [SerializeField, Min(0f)] private float minFloorAdjustDistance = 1.2f;

    [Tooltip("Smoothing of the floor/look-up distance change (s), both in and out. Wall collision stays instant.")]
    [SerializeField, Min(0f)] private float floorAdjustSmoothTime = 0.15f;

    [Header("Collision")]
    [Tooltip("Thickness of the sweep that looks for geometry. Raised automatically to cover the camera's " +
             "near clip plane, so a large Near Clip makes the camera pull in earlier (use 0.1).")]
    [SerializeField] private float collisionRadius = 0.15f;

    [Tooltip("Closest the camera may be pulled in. Must be small enough to fit the gaps it has to squeeze into.")]
    [SerializeField] private float minCollisionDistance = 0.12f;

    [Tooltip("How fast the camera returns to full distance once the obstruction clears, in units per second.")]
    [SerializeField] private float collisionReturnSpeed = 6f;

    [Tooltip("What counts as an obstruction (also the floor under the camera). Triggers are always ignored.")]
    [SerializeField] private LayerMask obstacleLayers = ~0;

    [Tooltip("Collider hierarchy to ignore: the player. Its own body must not push the camera in.")]
    [SerializeField] private Transform ignoreRoot;

    [Header("Cursor")]
    [Tooltip("Lock and hide the cursor when play starts.")]
    [SerializeField] private bool lockCursorOnStart = true;

    private float yaw;
    private float pitch = 15f;
    private float startPitch; // the pitch at level start, reused after a respawn
    private Vector3 followVelocity;

    private Transform previousTarget;
    private float switchBlend = 1f; // 1 means "no switch in progress".
    private Vector3 lastPivot;

    // The framing being glided to, and where the glide started (maxLookUp resolved).
    private CameraFraming framing;
    private CameraFraming previousFraming;

    private float currentShoulderLength; // after wall clamping, eased like currentDistance
    private float currentDistance;       // after wall collision
    private float orbitDistance;         // after look-up dolly and floor clearance, smoothed
    private float orbitDistanceVelocity;

    // Look At: point the camera turns toward instead of following mouse/stick (null = free look).
    private Transform lookAtTarget;
    private float lookAtHeight;
    private float lookAtYawVelocity;
    private float lookAtPitchVelocity;

    // Set by SnapToTarget: the next LateUpdate skips all smoothing once.
    private bool snapNextFrame;

    private Camera cam;
    private readonly RaycastHit[] hits = new RaycastHit[8];

    /// <summary>
    /// The mouse/stick look rotation without any camera-only adjustment (view tilt, dolly,
    /// floor clearance). Aiming uses this, so the camera never changes where a throw goes.
    /// </summary>
    public Quaternion AimRotation => Quaternion.Euler(pitch, yaw, 0f);

    /// <summary>
    /// While set, mouse and stick are ignored and the camera turns smoothly toward this target
    /// (its position plus <see cref="LookAtHeight"/>), still orbiting its own target from there.
    /// Null = free look. Clearing it keeps the current angles, so free look resumes without a jump.
    /// </summary>
    public Transform LookAtTarget
    {
        get => lookAtTarget;
        set
        {
            if (value != lookAtTarget)
            {
                lookAtYawVelocity = 0f;
                lookAtPitchVelocity = 0f;
            }
            lookAtTarget = value;
        }
    }

    /// <summary>Height above the Look At target's position that the camera aims at (m).</summary>
    public float LookAtHeight
    {
        get => lookAtHeight;
        set => lookAtHeight = value;
    }

    /// <summary>The up/down angle the camera started the level with (degrees, positive looks down).</summary>
    public float StartPitch => startPitch;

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

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Start()
    {
        framing = new CameraFraming(distance, targetHeight);

        // Start aimed along whatever rotation the camera was placed with.
        Vector3 euler = transform.eulerAngles;
        yaw = euler.y;
        pitch = Mathf.Clamp(NormalizePitch(euler.x), -ResolveLookUp(framing.maxLookUp), maxPitch);
        startPitch = pitch;

        // No switch in progress yet: both ends of the blend are the starting framing.
        previousTarget = target;
        previousFraming = Resolved(framing);
        switchBlend = 1f;
        lastPivot = target != null ? target.position + Vector3.up * targetHeight : transform.position;
        currentDistance = distance;
        orbitDistance = distance;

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

        // Both pivots are read live, so a blend that starts mid-throw tracks the moving
        // head instead of gliding toward a stale point.
        float t = AdvanceSwitchBlend();
        CameraFraming blended = CameraFraming.Lerp(previousFraming, Resolved(framing), t);
        Vector3 pivot = Vector3.Lerp(PivotOf(previousTarget, previousFraming.height), PivotOf(target, framing.height), t);
        lastPivot = pivot;

        // Mouse look needs a locked cursor; stick look works either way (checked inside).
        // The look-up limit blends too: leaving the aim while looking steeply up eases the
        // view back down to the body limit instead of snapping.
        if (lookAtTarget != null)
        {
            TurnTowardLookAt(pivot);
        }
        else
        {
            ApplyLookInput();
        }
        pitch = Mathf.Clamp(pitch, -blended.maxLookUp, maxPitch);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 back = -(rotation * Vector3.forward); // Pivot toward the camera.

        // Shift sideways/up first (stopping short of walls), then orbit back from there, so the
        // camera looks past the player parallel to the aim line.
        Vector3 shoulderPivot = ApplyShoulderOffset(pivot, rotation, blended.shoulderOffset);

        // Looking up: closer in, and never below Floor Clearance over the real floor. Smoothed.
        float wantedOrbit = FloorLimitedDistance(shoulderPivot, back, blended.distance * LookUpDollyScale());
        orbitDistance = floorAdjustSmoothTime > 0f && !snapNextFrame
            ? Mathf.SmoothDamp(orbitDistance, wantedOrbit, ref orbitDistanceVelocity, floorAdjustSmoothTime)
            : wantedOrbit;

        // After a snap the old collision distance belongs to another place. Infinity makes
        // UpdateCollisionDistance take the new value at once instead of easing out to it.
        if (snapNextFrame)
        {
            currentDistance = float.PositiveInfinity;
        }

        // Pull in if there is geometry between the target and where the camera wants to be.
        UpdateCollisionDistance(shoulderPivot, back, orbitDistance);
        Vector3 desiredPosition = shoulderPivot + back * currentDistance;

        Vector3 smoothed = followSmoothTime > 0f && !snapNextFrame
            ? Vector3.SmoothDamp(transform.position, desiredPosition, ref followVelocity, followSmoothTime)
            : desiredPosition;
        snapNextFrame = false;

        transform.position = PullOutOfGeometry(shoulderPivot, smoothed);

        // Rotation is set directly so aiming never lags behind the mouse. The pitch offset only
        // tilts the view: position, collision and AimRotation all use the untilted rotation.
        float viewPitch = Mathf.Clamp(pitch + blended.pitchOffset, -MaxViewPitch, MaxViewPitch);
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

    /// <summary>Distance multiplier from the look-up angle alone, so it never jumps when limits change.</summary>
    private float LookUpDollyScale()
    {
        float lookUp = -pitch;
        if (lookUp <= lookUpDollyStart || lookUpDollyEnd <= lookUpDollyStart)
        {
            return 1f;
        }
        float t = Mathf.Clamp01((lookUp - lookUpDollyStart) / (lookUpDollyEnd - lookUpDollyStart));
        return Mathf.Lerp(1f, lookUpDistanceScale, t);
    }

    /// <summary>
    /// Shortens the orbit so the camera stays Floor Clearance above the geometry directly
    /// under it. Moving along the orbit line toward the pivot raises a camera that sits below
    /// the pivot, so this only acts when the camera is below the pivot (looking up).
    /// The floor is found by a ray straight down at the camera's spot, from pivot height.
    /// </summary>
    private float FloorLimitedDistance(Vector3 pivot, Vector3 back, float wanted)
    {
        float lower = Mathf.Min(minFloorAdjustDistance, wanted);
        if (back.y > -0.001f || floorClearance <= 0f)
        {
            return wanted; // camera level with or above the pivot: nothing to slide out of
        }

        float d = wanted;
        for (int pass = 0; pass < FloorPasses; pass++)
        {
            Vector3 camPos = pivot + back * d;
            Vector3 origin = new Vector3(camPos.x, pivot.y, camPos.z);
            float searchDepth = pivot.y - camPos.y + floorClearance;
            if (!TryFindFloor(origin, searchDepth, out float floorY))
            {
                break; // nothing close below (open space, pit): keep the distance
            }

            float minY = floorY + floorClearance;
            if (camPos.y >= minY)
            {
                break;
            }

            // camPos.y = pivot.y + back.y * d, so the highest allowed d is:
            float allowed = (pivot.y - minY) / -back.y;
            d = Mathf.Max(Mathf.Min(d, allowed), lower);
        }
        return d;
    }

    /// <summary>Highest level surface below <paramref name="origin"/> within <paramref name="depth"/>, ignoring the player and the target.</summary>
    private bool TryFindFloor(Vector3 origin, float depth, out float floorY)
    {
        floorY = 0f;
        if (depth <= 0f)
        {
            return false;
        }

        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, depth, obstacleLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (!ShouldIgnore(hits[i].collider) && hits[i].distance < nearest)
            {
                nearest = hits[i].distance;
            }
        }

        if (float.IsPositiveInfinity(nearest))
        {
            return false;
        }
        floorY = origin.y - nearest;
        return true;
    }

    /// <summary>
    /// Shortens the orbit distance if anything solid is in the way.
    /// Pulls in immediately, returns at a bounded speed.
    /// </summary>
    private void UpdateCollisionDistance(Vector3 pivot, Vector3 back, float wantedDistance)
    {
        float wanted = SweepDistance(pivot, back, wantedDistance);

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
        float radius = EffectiveCollisionRadius;

        // Thick sweep: keeps clearance when approaching a surface at a shallow angle.
        // Triggers are ignored, or the head's own pickup bubble would read as a wall.
        int sphereHits = Physics.SphereCastNonAlloc(origin, radius, direction, hits, maxDistance,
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
                allowed = Mathf.Min(allowed, hits[i].distance - radius);
            }
        }

        return allowed;
    }

    /// <summary>
    /// Collision Radius, raised to the near clip plane's half diagonal so the corners of the
    /// view can't poke through a wall or the floor the camera is pressed against.
    /// </summary>
    private float EffectiveCollisionRadius
    {
        get
        {
            if (cam == null)
            {
                return collisionRadius;
            }
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfHeight = cam.nearClipPlane * tanHalf;
            float halfWidth = halfHeight * cam.aspect;
            float nearRadius = Mathf.Sqrt(cam.nearClipPlane * cam.nearClipPlane + halfHeight * halfHeight + halfWidth * halfWidth);
            return Mathf.Max(collisionRadius, nearRadius);
        }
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
    /// Cuts straight to the current target, looking along <paramref name="newYaw"/> (degrees
    /// around the world Y axis), with no glide and no follow lag. For teleports such as a
    /// respawn: smoothing would sweep the camera across the whole level to the new spot.
    /// The pitch is kept. Takes effect in this frame's LateUpdate.
    /// </summary>
    public void SnapToTarget(float newYaw)
    {
        yaw = newYaw;

        // A teleport ends any Look At; whoever set it sets it again next frame if it still applies.
        LookAtTarget = null;

        // End any target switch in progress: both ends of the blend become the current target.
        previousTarget = target;
        previousFraming = Resolved(framing);
        switchBlend = 1f;

        // Forget the old speeds, or SmoothDamp would carry them into the next frames.
        followVelocity = Vector3.zero;
        orbitDistanceVelocity = 0f;

        snapNextFrame = true;
    }

    /// <summary>
    /// Like <see cref="SnapToTarget(float)"/>, but also sets the up/down angle
    /// (degrees, positive looks down), clamped to the current look limits.
    /// </summary>
    public void SnapToTarget(float newYaw, float newPitch)
    {
        pitch = Mathf.Clamp(newPitch, -ResolveLookUp(framing.maxLookUp), maxPitch);
        SnapToTarget(newYaw);
    }

    /// <summary>
    /// Glides to a new target and framing instead of cutting to them. Every framing value
    /// (distance, height, shoulder offset, view tilt, look-up limit) blends over the same
    /// glide. Safe to call at any time, including mid-blend.
    /// </summary>
    public void SetTarget(Transform newTarget, CameraFraming newFraming)
    {
        // Hand off from wherever the blend currently is, so an interrupted switch
        // continues from the live framing rather than jumping back to the old one.
        float blend = Mathf.SmoothStep(0f, 1f, switchBlend);
        CameraFraming handoff = CameraFraming.Lerp(previousFraming, Resolved(framing), blend);
        handoff.height = framing.height; // paired with previousTarget = target, as before
        previousFraming = handoff;
        previousTarget = target;

        target = newTarget;
        framing = newFraming;

        switchBlend = targetSwitchTime > 0f ? 0f : 1f;
    }

    /// <summary>
    /// Glides to a new target with plain orbit framing: no shoulder offset, no tilt, default
    /// look-up limit. Any current offset, tilt and limit blend back over the same glide.
    /// </summary>
    public void SetTarget(Transform newTarget, float newDistance, float newTargetHeight)
    {
        SetTarget(newTarget, new CameraFraming(newDistance, newTargetHeight));
    }

    /// <summary>Glides to a new target, keeping the current framing.</summary>
    public void SetTarget(Transform newTarget)
    {
        SetTarget(newTarget, framing);
    }

    /// <summary>
    /// Changes the framing the camera is heading for (or holding) on the current target,
    /// without starting a new glide: a switch in progress keeps its timing and simply ends on
    /// the new values. Meant to be called every frame, e.g. for live Inspector tuning.
    /// </summary>
    public void SetFraming(CameraFraming newFraming)
    {
        framing = newFraming;
    }

    /// <summary>The framing with its look-up limit resolved (default and safety cap applied).</summary>
    private CameraFraming Resolved(CameraFraming f)
    {
        f.maxLookUp = ResolveLookUp(f.maxLookUp);
        return f;
    }

    private float ResolveLookUp(float maxLookUp)
    {
        return Mathf.Clamp(maxLookUp < 0f ? defaultMaxLookUp : maxLookUp, 0f, MaxLookUpLimit);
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

    /// <summary>
    /// Turns yaw and pitch smoothly so the view from the pivot points at the Look At target.
    /// Close to the pivot (horizontally) only the pitch follows. Pitch limits are applied by the caller.
    /// </summary>
    private void TurnTowardLookAt(Vector3 pivot)
    {
        Vector3 toTarget = lookAtTarget.position + Vector3.up * lookAtHeight - pivot;
        Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
        float flatDistance = flat.magnitude;
        if (toTarget.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float wantedPitch = -Mathf.Atan2(toTarget.y, Mathf.Max(flatDistance, 0.0001f)) * Mathf.Rad2Deg;
        pitch = Mathf.SmoothDampAngle(pitch, wantedPitch, ref lookAtPitchVelocity, lookAtSmoothTime);

        if (flatDistance >= lookAtMinDistance)
        {
            float wantedYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            yaw = Mathf.SmoothDampAngle(yaw, wantedYaw, ref lookAtYawVelocity, lookAtSmoothTime);
        }
        else
        {
            lookAtYawVelocity = 0f;
        }
    }

    /// <summary>Adds this frame's look input to yaw and pitch. The pitch limits are applied by the caller.</summary>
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
            float step = stickSensitivity * LookSettings.StickMultiplier * Time.deltaTime;
            yaw += look.x * step;
            pitch += ((invertStickY ^ LookSettings.InvertY) ? look.y : -look.y) * step;
        }
        else if (Cursor.lockState == CursorLockMode.Locked)
        {
            // Mouse: already a per-frame movement, so no deltaTime.
            yaw += look.x * sensitivity * LookSettings.MouseMultiplier;
            pitch += ((invertY ^ LookSettings.InvertY) ? look.y : -look.y) * sensitivity * LookSettings.MouseMultiplier;
        }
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
