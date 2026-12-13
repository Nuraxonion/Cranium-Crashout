using UnityEngine;

/// <summary>
/// Makes a light flicker like a torch flame: intensity (and a little range) follow smooth noise
/// with small fast jitter on top. Optionally scales a flame object along with it. Real time.
/// </summary>
[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    [Tooltip("How far intensity may move away from its starting value (0.25 = ±25%).")]
    [SerializeField, Range(0f, 1f)] private float intensityVariation = 0.25f;
    [Tooltip("How far the range may move away from its starting value.")]
    [SerializeField, Range(0f, 0.5f)] private float rangeVariation = 0.06f;
    [Tooltip("Speed of the slow flicker.")]
    [SerializeField, Min(0f)] private float speed = 2.5f;
    [Tooltip("Optional flame mesh that grows and shrinks with the light.")]
    [SerializeField] private Transform flame;
    [SerializeField, Range(0f, 0.5f)] private float flameScaleVariation = 0.12f;

    private Light torchLight;
    private float baseIntensity;
    private float baseRange;
    private Vector3 baseFlameScale;
    private float seed;

    private void Awake()
    {
        torchLight = GetComponent<Light>();
        baseIntensity = torchLight.intensity;
        baseRange = torchLight.range;
        if (flame != null)
        {
            baseFlameScale = flame.localScale;
        }
        seed = Random.value * 100f;
    }

    private void Update()
    {
        float t = Time.unscaledTime * speed;
        // -1..1: slow noise plus a quieter fast layer.
        float slow = Mathf.PerlinNoise(seed, t) * 2f - 1f;
        float fast = Mathf.PerlinNoise(seed + 37f, t * 4.3f) * 2f - 1f;
        float flicker = Mathf.Clamp(slow * 0.75f + fast * 0.25f, -1f, 1f);

        torchLight.intensity = baseIntensity * (1f + flicker * intensityVariation);
        torchLight.range = baseRange * (1f + flicker * rangeVariation);
        if (flame != null)
        {
            float scale = 1f + flicker * flameScaleVariation;
            flame.localScale = new Vector3(baseFlameScale.x * scale, baseFlameScale.y * (1f + flicker * flameScaleVariation * 1.5f), baseFlameScale.z * scale);
        }
    }
}
