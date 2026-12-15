using UnityEngine;

/// <summary>
/// Throw indicator: a row of camera-facing dots along the exact path the thrown head will fly.
///
/// The path is stepped exactly like the physics engine moves the head: fixed time step
/// (Time.fixedDeltaTime), Physics.gravity, velocity first and then position, the head's
/// damping. Between steps a sphere cast with the head's radius finds the first thing the
/// head would touch, using only the layers the head collides with and skipping the player.
/// The dots are particles in one ParticleSystem, so drawing them costs one draw call and no
/// GameObjects are created or destroyed while aiming.
/// </summary>
public class TrajectoryPredictor : MonoBehaviour
{
    // Particles live until overwritten; the lifetime only has to outlast one frame.
    const float ParticleLifetime = 1000f;
    // Pixels of the circle texture used when no material is assigned.
    const int FallbackTextureSize = 64;
    // Sphere cast hits per step; more than this many colliders in one 0.02 s step is unrealistic.
    const int MaxCastHits = 16;
    // A deviation above this is reported as a warning by Verify Prediction (m).
    const float VerifyWarnThreshold = 0.01f;
    // How long the Verify Prediction lines stay in the Scene view (s).
    const float VerifyDrawDuration = 10f;

    [Header("Path")]
    [Tooltip("Distance between two dots along the path (m).")]
    [SerializeField, Min(0.05f)] private float dotSpacing = 0.35f;

    [Tooltip("Most dots drawn. Together with Dot Spacing this caps how long the dotted path can get.")]
    [SerializeField, Range(1, 200)] private int maxDots = 40;

    [Tooltip("How far ahead the flight is simulated (s). The path also ends at the first thing the head would hit.")]
    [SerializeField, Range(0.5f, 10f)] private float maxSimulationTime = 3f;

    [Tooltip("Distance along the path before the first dot (m), so it doesn't sit inside the head.")]
    [SerializeField, Min(0f)] private float startOffset = 0.4f;

    [Tooltip("Extra layers the path passes through. Only for things the real head should ignore too, " +
             "otherwise path and flight won't match. The player is always skipped.")]
    [SerializeField] private LayerMask extraIgnoreLayers = 0;

    [Header("Dot size")]
    [Tooltip("Diameter of the first dot (m).")]
    [SerializeField, Min(0f)] private float startDotSize = 0.12f;

    [Tooltip("Diameter of the last possible dot (m). Dots shrink with distance along the path, " +
             "so the same spot on a long or short arc has the same size.")]
    [SerializeField, Min(0f)] private float endDotSize = 0.06f;

    [Header("Look")]
    [Tooltip("Dot colour. Its alpha is multiplied with Base Opacity.")]
    [SerializeField] private Color dotColor = Color.white;

    [Tooltip("Opacity of the dots before the fade starts.")]
    [SerializeField, Range(0f, 1f)] private float baseOpacity = 0.8f;

    [Tooltip("Distance along the path where the dots start to fade out (m).")]
    [SerializeField, Min(0f)] private float fadeStartDistance = 6f;

    [Tooltip("How fast the dots fade after Fade Start Distance (fade progress per metre). " +
             "0.25 = fully transparent 4 m after the fade starts.")]
    [SerializeField, Min(0.001f)] private float fadeSpeed = 0.25f;

    [Tooltip("Opacity over the fade (x: 0 = fade start, 1 = fade end; y: opacity multiplier). Linear by default.")]
    [SerializeField] private AnimationCurve fadeCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);

    [Tooltip("Material for the dots, e.g. URP Particles/Unlit (Transparent) with a round texture. " +
             "Leave empty to use a built-in transparent shader with a generated circle.")]
    [SerializeField] private Material dotMaterial;

    [Header("Debug")]
    [Tooltip("After each throw, compares the head's real position at every physics step with the prediction " +
             "until it hits something, logs the largest difference and draws both paths in the Scene view " +
             "(cyan = predicted, yellow = real).")]
    [SerializeField] private bool verifyPrediction = false;

    private ParticleSystem dotSystem;
    private ParticleSystemRenderer dotRenderer;
    private ParticleSystem.Particle[] particles;
    private Vector3[] pathPoints;
    private readonly RaycastHit[] castHits = new RaycastHit[MaxCastHits];
    private bool visible;

    // Fallback material, created only when none is assigned.
    private Material generatedMaterial;
    private Texture2D generatedTexture;

    // Verify Prediction
    private Vector3[] verifyPoints;
    private int verifyCount;
    private bool verifyEndsInHit;
    private Rigidbody verifyBody;
    private bool verifying;
    private int verifyFixedSteps;
    private float verifyMaxError;
    private int verifyMaxErrorStep;
    private Vector3 verifyLastReal;

    private void Awake()
    {
        CreateDotSystem();
        SetTrajectoryVisible(false);
    }

    private void OnValidate()
    {
        // Lets the material be swapped in the Inspector during Play mode.
        if (dotRenderer != null && dotMaterial != null)
        {
            dotRenderer.sharedMaterial = dotMaterial;
        }
    }

    private void OnDisable()
    {
        SetTrajectoryVisible(false);
        verifying = false;
    }

    private void OnDestroy()
    {
        if (generatedMaterial != null) Destroy(generatedMaterial);
        if (generatedTexture != null) Destroy(generatedTexture);
    }

    // ------------------------------------------------------------------ public API

    /// <summary>Colour of the dots (its alpha is multiplied with Base Opacity). Starts as Dot Color.</summary>
    public Color DotColor
    {
        get => dotColor;
        set => dotColor = value;
    }

    /// <summary>Shows or hides the dots.</summary>
    public void SetTrajectoryVisible(bool show)
    {
        visible = show;
        if (dotSystem == null)
        {
            return;
        }
        dotRenderer.enabled = show;
        if (!show)
        {
            dotSystem.SetParticles(particles, 0);
        }
    }

    /// <summary>Simulates the throw and places the dots along it. Call every frame while aiming.</summary>
    public void ShowTrajectory(in ProjectileProperties launch)
    {
        if (dotSystem == null)
        {
            return;
        }
        if (!visible)
        {
            SetTrajectoryVisible(true);
        }

        EnsureBuffers();
        int pointCount = Simulate(launch, pathPoints, out _);
        int dotCount = PlaceDots(pathPoints, pointCount);
        dotSystem.SetParticles(particles, dotCount);
    }

    /// <summary>
    /// Call right before the head is launched with <paramref name="launch"/>. With Verify Prediction
    /// on, the real flight is then compared step by step with the predicted one.
    /// </summary>
    public void NotifyThrown(in ProjectileProperties launch, Rigidbody headBody)
    {
        if (!verifyPrediction || headBody == null)
        {
            return;
        }

        int needed = StepCapacity();
        if (verifyPoints == null || verifyPoints.Length != needed)
        {
            verifyPoints = new Vector3[needed];
        }
        verifyCount = Simulate(launch, verifyPoints, out verifyEndsInHit);
        verifyBody = headBody;
        verifyFixedSteps = 0;
        verifyMaxError = 0f;
        verifyMaxErrorStep = 0;
        verifyLastReal = launch.initialPosition;
        verifying = true;

        for (int i = 1; i < verifyCount; i++)
        {
            Debug.DrawLine(verifyPoints[i - 1], verifyPoints[i], Color.cyan, VerifyDrawDuration);
        }
    }

    // ------------------------------------------------------------------ simulation

    /// <summary>
    /// Physics steps of the flight, starting with the launch point. If the head would hit
    /// something, the last point is where its centre is at the moment of contact.
    /// </summary>
    private int Simulate(in ProjectileProperties launch, Vector3[] points, out bool endsInHit)
    {
        float dt = Time.fixedDeltaTime;
        Vector3 gravity = Physics.gravity;
        // Semi-implicit Euler like PhysX: velocity (gravity, then damping), then position.
        // Exact while the head's damping is 0 (as now); with damping, the damping factor is
        // PhysX's linear approximation, and Verify Prediction shows any remaining difference.
        float damping = Mathf.Clamp01(1f - launch.linearDamping * dt);
        int mask = launch.collisionMask & ~extraIgnoreLayers.value;

        Vector3 position = launch.initialPosition;
        Vector3 velocity = launch.initialVelocity;
        points[0] = position;
        int count = 1;
        endsInHit = false;

        while (count < points.Length)
        {
            velocity += gravity * dt;
            velocity *= damping;
            Vector3 next = position + velocity * dt;

            if (CastHead(position, next, launch, mask, out Vector3 contactCentre))
            {
                points[count++] = contactCentre;
                endsInHit = true;
                break;
            }

            points[count++] = next;
            position = next;
        }
        return count;
    }

    /// <summary>Sphere cast with the head's radius from one step to the next. Skips the player and the head.</summary>
    private bool CastHead(Vector3 from, Vector3 to, in ProjectileProperties launch, int mask, out Vector3 contactCentre)
    {
        contactCentre = to;
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < 1e-6f)
        {
            return false;
        }
        Vector3 direction = delta / length;

        int hitCount = Physics.SphereCastNonAlloc(from, launch.radius, direction, castHits, length, mask, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider other = castHits[i].collider;
            if (launch.ignoreBody != null && other.attachedRigidbody == launch.ignoreBody)
            {
                continue;
            }
            if (launch.ignoreRoot != null && other.transform.IsChildOf(launch.ignoreRoot))
            {
                continue;
            }
            // Colliders the sphere already overlaps at the start report distance 0: the path ends right there.
            nearest = Mathf.Min(nearest, castHits[i].distance);
        }

        if (float.IsPositiveInfinity(nearest))
        {
            return false;
        }
        contactCentre = from + direction * nearest;
        return true;
    }

    // ------------------------------------------------------------------ dots

    /// <summary>Puts dots every dotSpacing metres along the path (measured along it). Returns the dot count.</summary>
    private int PlaceDots(Vector3[] points, int pointCount)
    {
        Color32 rgb = dotColor;
        float sizeRange = Mathf.Max(dotSpacing * (maxDots - 1), 0.0001f);
        float travelled = 0f;
        float nextDot = startOffset;
        int dots = 0;

        for (int i = 1; i < pointCount && dots < maxDots; i++)
        {
            Vector3 a = points[i - 1];
            Vector3 b = points[i];
            float segment = Vector3.Distance(a, b);

            while (dots < maxDots && nextDot <= travelled + segment)
            {
                float t = segment > 0f ? (nextDot - travelled) / segment : 0f;
                float alpha = dotColor.a * baseOpacity * FadeAt(nextDot);
                if (alpha > 0.001f)
                {
                    float sizeT = Mathf.Clamp01((nextDot - startOffset) / sizeRange);
                    ref ParticleSystem.Particle p = ref particles[dots];
                    p.position = Vector3.Lerp(a, b, t);
                    p.velocity = Vector3.zero;
                    p.rotation = 0f;
                    p.startSize = Mathf.Lerp(startDotSize, endDotSize, sizeT);
                    p.startColor = new Color32(rgb.r, rgb.g, rgb.b, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                    p.startLifetime = ParticleLifetime;
                    p.remainingLifetime = ParticleLifetime;
                    dots++;
                }
                nextDot += dotSpacing;
            }
            travelled += segment;
        }
        return dots;
    }

    /// <summary>Opacity multiplier at a distance along the path.</summary>
    private float FadeAt(float distance)
    {
        if (distance <= fadeStartDistance)
        {
            return 1f;
        }
        float progress = Mathf.Clamp01((distance - fadeStartDistance) * fadeSpeed);
        return Mathf.Clamp01(fadeCurve != null && fadeCurve.length > 0 ? fadeCurve.Evaluate(progress) : 1f - progress);
    }

    // ------------------------------------------------------------------ setup

    private int StepCapacity()
    {
        return Mathf.CeilToInt(maxSimulationTime / Mathf.Max(Time.fixedDeltaTime, 0.0001f)) + 1;
    }

    /// <summary>Allocates only when a setting changed the needed size, never per frame otherwise.</summary>
    private void EnsureBuffers()
    {
        int steps = StepCapacity();
        if (pathPoints == null || pathPoints.Length != steps)
        {
            pathPoints = new Vector3[steps];
        }
        if (particles == null || particles.Length != maxDots)
        {
            particles = new ParticleSystem.Particle[maxDots];
            ParticleSystem.MainModule main = dotSystem.main;
            main.maxParticles = maxDots;
        }
    }

    /// <summary>One ParticleSystem on a child object that only shows the particles we hand it.</summary>
    private void CreateDotSystem()
    {
        var go = new GameObject("Throw Trajectory Dots");
        go.transform.SetParent(transform, worldPositionStays: false);

        dotSystem = go.AddComponent<ParticleSystem>();
        dotSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dotSystem.main;
        main.loop = true; // keeps the system alive with no emission
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape; // parent scale doesn't change dot size
        main.startSpeed = 0f;
        main.gravityModifier = 0f;
        main.maxParticles = maxDots;

        ParticleSystem.EmissionModule emission = dotSystem.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = dotSystem.shape;
        shape.enabled = false;

        dotRenderer = go.GetComponent<ParticleSystemRenderer>();
        dotRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        dotRenderer.alignment = ParticleSystemRenderSpace.View;
        dotRenderer.sortMode = ParticleSystemSortMode.Distance;
        dotRenderer.minParticleSize = 0f;
        dotRenderer.maxParticleSize = 10f; // screen fraction; don't clamp dots near the camera
        dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dotRenderer.receiveShadows = false;
        dotRenderer.sharedMaterial = dotMaterial != null ? dotMaterial : CreateFallbackMaterial();

        particles = new ParticleSystem.Particle[maxDots];
        dotSystem.Play();
    }

    /// <summary>Sprites/Default (always included in builds) with a soft-edged circle texture.</summary>
    private Material CreateFallbackMaterial()
    {
        generatedTexture = new Texture2D(FallbackTextureSize, FallbackTextureSize, TextureFormat.RGBA32, false)
        {
            name = "Trajectory Dot (generated)",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        float centre = (FallbackTextureSize - 1) * 0.5f;
        float radius = FallbackTextureSize * 0.5f;
        var pixels = new Color32[FallbackTextureSize * FallbackTextureSize];
        for (int y = 0; y < FallbackTextureSize; y++)
        {
            for (int x = 0; x < FallbackTextureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2(centre, centre));
                float alpha = Mathf.Clamp01(radius - distance - 0.5f); // 1-pixel anti-aliased edge
                pixels[y * FallbackTextureSize + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        generatedTexture.SetPixels32(pixels);
        generatedTexture.Apply(false, true);

        generatedMaterial = new Material(Shader.Find("Sprites/Default"))
        {
            name = "Trajectory Dot (generated)",
            mainTexture = generatedTexture
        };
        return generatedMaterial;
    }

    // ------------------------------------------------------------------ verify prediction

    /// <summary>
    /// FixedUpdate runs before each physics step. The first one after the throw still sees the
    /// pre-launch pose (transforms sync to physics inside the step), so from the second call on
    /// Rigidbody.position is predicted point number (calls - 1).
    /// </summary>
    private void FixedUpdate()
    {
        if (!verifying)
        {
            return;
        }
        if (verifyBody == null || verifyBody.isKinematic)
        {
            FinishVerify("the head was picked up or reset first");
            return;
        }

        verifyFixedSteps++;
        if (verifyFixedSteps < 2)
        {
            return;
        }

        int step = verifyFixedSteps - 1;
        // The contact point itself is excluded: the real head stops at the collider's contact offset.
        int lastComparable = verifyEndsInHit ? verifyCount - 2 : verifyCount - 1;
        if (step > lastComparable)
        {
            FinishVerify(verifyEndsInHit ? "predicted contact reached" : "end of simulated time");
            return;
        }

        Vector3 real = verifyBody.position;
        Debug.DrawLine(verifyLastReal, real, Color.yellow, VerifyDrawDuration);
        verifyLastReal = real;

        float error = Vector3.Distance(real, verifyPoints[step]);
        if (error > verifyMaxError)
        {
            verifyMaxError = error;
            verifyMaxErrorStep = step;
        }
    }

    private void FinishVerify(string reason)
    {
        verifying = false;
        int compared = Mathf.Max(0, verifyFixedSteps - 1);
        string message = $"[Throw prediction] {compared} physics steps compared ({reason}). " +
                         $"Largest difference: {verifyMaxError * 1000f:F3} mm at step {verifyMaxErrorStep}.";
        if (verifyMaxError > VerifyWarnThreshold)
        {
            Debug.LogWarning(message + " Prediction and flight differ by more than 1 cm.", this);
        }
        else
        {
            Debug.Log(message, this);
        }
    }
}
