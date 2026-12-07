using System.Collections.Generic;
using UnityEngine;

// Debug lines for the player's attack and block. Visible in the Game view (no Gizmos needed).
// Add to the player (same object as PlayerCombat and Health). Only drawn in the Sandbox
// (Test_Level); toggle there with the ToggleDebug input action (F3 / right stick press).
// See DebugVisuals. "Show Debug" off hides them for this object everywhere.
// Only runs in the Editor and in Development Builds (Debug.isDebugBuild); in release builds
// the component switches itself off in Awake and creates nothing.
[DisallowMultipleComponent]
public class CombatDebugDraw : MonoBehaviour
{
    [Header("Toggle")]
    public bool showDebug = true;
    public bool showAttack = true;
    public bool showBlock = true;

    [Header("Look")]
    public float lineWidth = 0.03f;
    [Tooltip("How long the attack sphere stays visible after the hit check.")]
    public float attackDisplayTime = 0.4f;
    [Tooltip("How long the block cone flashes after a blocked hit.")]
    public float blockFlashTime = 0.3f;
    [Tooltip("Length of the block cone on the ground.")]
    public float blockConeLength = 2f;

    public Color attackMissColor = Color.red;
    public Color attackHitColor = Color.yellow;
    public Color blockColor = new Color(0.2f, 0.4f, 1f);
    public Color blockFlashColor = Color.cyan;

    const int CircleSegments = 32;

    PlayerCombat combat;
    Health health;

    // last attack
    Vector3 attackCenter;
    float attackRadius;
    readonly List<Health> attackHits = new List<Health>();
    float attackTime = -999f;

    float blockTime = -999f;

    // line pool, reset every frame
    readonly List<LineRenderer> pool = new List<LineRenderer>();
    int used;
    Material lineMaterial;
    Transform poolRoot;

    void Awake()
    {
        // Release build: do nothing at all (no material, no line objects, no event hooks).
        if (!Debug.isDebugBuild)
        {
            enabled = false;
            return;
        }

        combat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        if (combat == null) Debug.LogWarning("CombatDebugDraw: no PlayerCombat on " + name + ", attack lines disabled.", this);
        if (health == null) Debug.LogWarning("CombatDebugDraw: no Health on " + name + ", block lines disabled.", this);

        // always included in builds and uses vertex colors
        lineMaterial = new Material(Shader.Find("Hidden/Internal-Colored"));
        lineMaterial.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always); // draw on top of everything

        poolRoot = new GameObject("CombatDebugLines").transform; // not parented, so the player's scale/rotation don't affect it
        poolRoot.gameObject.hideFlags = HideFlags.DontSave;
    }

    void OnEnable()
    {
        if (combat != null) combat.OnAttackResolved += HandleAttack;
        if (health != null) health.OnBlocked += HandleBlocked;
    }

    void OnDisable()
    {
        if (combat != null) combat.OnAttackResolved -= HandleAttack;
        if (health != null) health.OnBlocked -= HandleBlocked;
        if (poolRoot != null) poolRoot.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (poolRoot != null) Destroy(poolRoot.gameObject);
        if (lineMaterial != null) Destroy(lineMaterial);
    }

    void HandleAttack(Vector3 center, float radius, List<Health> hits)
    {
        attackCenter = center;
        attackRadius = radius;
        attackHits.Clear();
        attackHits.AddRange(hits);
        attackTime = Time.time;
    }

    void HandleBlocked(DamageInfo info)
    {
        blockTime = Time.time;
    }

    void LateUpdate()
    {
        if (poolRoot == null) return; // release build (re-enabled by hand): nothing was set up

        used = 0;
        // Sandbox only, toggled with ToggleDebug, hidden while loading: see DebugVisuals.
        bool visible = showDebug && DebugVisuals.Visible;
        poolRoot.gameObject.SetActive(visible);

        if (visible)
        {
            if (showAttack && combat != null) DrawAttack();
            if (showBlock && health != null) DrawBlock();
        }

        for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
    }

    void DrawAttack()
    {
        if (Time.time - attackTime > attackDisplayTime) return;

        bool hitSomething = attackHits.Count > 0;
        Color c = hitSomething ? attackHitColor : attackMissColor;

        // wire sphere = three circles
        DrawCircle(attackCenter, Vector3.up, attackRadius, c);
        DrawCircle(attackCenter, Vector3.right, attackRadius, c);
        DrawCircle(attackCenter, Vector3.forward, attackRadius, c);

        // line to every target that was hit
        foreach (Health h in attackHits)
        {
            if (h == null) continue;
            DrawLine(attackCenter, h.transform.position + Vector3.up, attackHitColor);
        }
    }

    void DrawBlock()
    {
        bool flashing = Time.time - blockTime < blockFlashTime;
        if (!health.IsBlocking && !flashing) return;

        Color c = flashing ? blockFlashColor : blockColor;
        Vector3 origin = transform.position + Vector3.up * 0.05f;

        // same direction Health uses for its check (flattened forward)
        Vector3 forward = transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) return;
        forward.Normalize();

        float half = health.BlockConeAngle * 0.5f;
        int steps = Mathf.Max(2, Mathf.CeilToInt(health.BlockConeAngle / 5f));

        // fan: origin -> arc -> origin
        var points = new Vector3[steps + 3];
        points[0] = origin;
        for (int i = 0; i <= steps; i++)
        {
            float a = Mathf.Lerp(-half, half, i / (float)steps);
            points[i + 1] = origin + Quaternion.AngleAxis(a, Vector3.up) * forward * blockConeLength;
        }
        points[steps + 2] = origin;
        DrawPolyline(points, c, false);

        // center line
        DrawLine(origin, origin + forward * blockConeLength, c);
    }

    // ---- line helpers ----

    void DrawLine(Vector3 a, Vector3 b, Color c)
    {
        DrawPolyline(new[] { a, b }, c, false);
    }

    void DrawCircle(Vector3 center, Vector3 normal, float radius, Color c)
    {
        Vector3 axisA = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        Vector3 axisB = Vector3.Cross(normal, axisA);
        var points = new Vector3[CircleSegments];
        for (int i = 0; i < CircleSegments; i++)
        {
            float t = i / (float)CircleSegments * Mathf.PI * 2f;
            points[i] = center + (axisA * Mathf.Cos(t) + axisB * Mathf.Sin(t)) * radius;
        }
        DrawPolyline(points, c, true);
    }

    void DrawPolyline(Vector3[] points, Color c, bool loop)
    {
        LineRenderer lr = GetLine();
        lr.loop = loop;
        lr.startColor = c;
        lr.endColor = c;
        lr.startWidth = lineWidth;
        lr.endWidth = lineWidth;
        lr.positionCount = points.Length;
        lr.SetPositions(points);
        lr.enabled = true;
    }

    LineRenderer GetLine()
    {
        if (used < pool.Count) return pool[used++];

        var go = new GameObject("Line");
        go.transform.SetParent(poolRoot, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.sharedMaterial = lineMaterial;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.numCapVertices = 0;
        pool.Add(lr);
        used++;
        return lr;
    }
}
