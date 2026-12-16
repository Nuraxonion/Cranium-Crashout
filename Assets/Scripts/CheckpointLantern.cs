using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The lantern of a checkpoint (Assets/Prefabs/Checkpoint/CheckpointLantern.prefab, built by
/// Tools > Cranium Crashout > Setup Checkpoint Lantern). Dark until its <see cref="Checkpoint"/> is
/// reached, then the light and the glass (the model's glow material only) fade in green and stay on.
///
/// Place the prefab as a child of a Checkpoint: the checkpoint finds it by itself.
/// The glow uses a MaterialPropertyBlock on a runtime copy of the glow material with emission
/// switched on (one copy shared by all lanterns), so no material asset is changed.
/// </summary>
public class CheckpointLantern : MonoBehaviour
{
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    const string EmissionKeyword = "_EMISSION";
    // Glow materials with emission switched on, one copy per original material.
    static readonly Dictionary<Material, Material> emissiveCopies = new Dictionary<Material, Material>();

    [Tooltip("The lantern's point light (filled in by the setup tool; empty = the first Light among the children).")]
    [SerializeField] private Light lanternLight;
    [Tooltip("The lantern model's renderer (filled in by the setup tool; empty = the first Renderer among the children).")]
    [SerializeField] private Renderer glowRenderer;
    [Tooltip("Part of the name of the model's material that glows (only that one lights up, not the frame).")]
    [SerializeField] private string glowMaterialName = "lanternGlow";

    [Header("When reached")]
    [Tooltip("Colour of the light and the glow.")]
    [SerializeField, ColorUsage(false, true)] private Color color = new Color(0.22f, 1f, 0.62f);
    [Tooltip("Intensity of the light when fully on.")]
    [SerializeField, Min(0f)] private float lightIntensity = 1.5f;
    [Tooltip("Range of the light (m).")]
    [SerializeField, Min(0f)] private float lightRange = 5f;
    [Tooltip("Brightness of the glass glow (x Color). Above 1 it glows where the level has bloom.")]
    [SerializeField, Min(0f)] private float emissionIntensity = 2f;
    [Tooltip("Seconds to fade in when the checkpoint is reached (a loaded save lights it at once).")]
    [SerializeField, Min(0f)] private float fadeDuration = 0.5f;

    private int glowIndex = -1;
    private MaterialPropertyBlock block;
    private bool isOn;
    private float onSince;

    public bool IsOn => isOn;

    private void Awake()
    {
        if (lanternLight == null)
        {
            lanternLight = GetComponentInChildren<Light>(true);
        }
        if (glowRenderer == null)
        {
            glowRenderer = GetComponentInChildren<Renderer>(true);
        }
        if (lanternLight != null)
        {
            lanternLight.shadows = LightShadows.None; // many small lights: no shadows (performance)
        }
        block = new MaterialPropertyBlock();
        SetUpGlowMaterial();
        Apply(0f);
    }

    /// <summary>Lights the lantern (no-op if it already is). Instant: no fade (used after loading a save).</summary>
    public void TurnOn(bool instant)
    {
        if (isOn)
        {
            return;
        }
        isOn = true;
        onSince = instant ? float.NegativeInfinity : Time.time;
        Apply(Amount());
    }

    // Keeps updating while on, so Inspector changes show up live in Play Mode.
    private void Update()
    {
        if (isOn)
        {
            Apply(Amount());
        }
    }

    private float Amount()
    {
        if (!isOn)
        {
            return 0f;
        }
        if (fadeDuration <= 0f)
        {
            return 1f;
        }
        return Mathf.SmoothStep(0f, 1f, (Time.time - onSince) / fadeDuration);
    }

    private void Apply(float amount)
    {
        if (lanternLight != null)
        {
            lanternLight.enabled = amount > 0f;
            lanternLight.color = color;
            lanternLight.intensity = lightIntensity * amount;
            lanternLight.range = lightRange;
        }
        if (glowRenderer != null && glowIndex >= 0)
        {
            glowRenderer.GetPropertyBlock(block, glowIndex);
            block.SetColor(EmissionColorId, color * (emissionIntensity * amount));
            glowRenderer.SetPropertyBlock(block, glowIndex);
        }
    }

    // Finds the glow material slot and swaps in the emissive copy.
    private void SetUpGlowMaterial()
    {
        if (glowRenderer == null)
        {
            Debug.LogWarning($"CheckpointLantern '{name}': no renderer, so only the light turns on.", this);
            return;
        }
        Material[] materials = glowRenderer.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            Material original = materials[i];
            if (original == null || original.name.IndexOf(glowMaterialName, System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                continue;
            }
            Material copy = EmissiveCopy(original);
            if (copy == null)
            {
                Debug.LogWarning($"CheckpointLantern '{name}': material '{original.name}' has no emission colour, so the glass can't glow.", this);
                return;
            }
            materials[i] = copy;
            glowRenderer.sharedMaterials = materials;
            glowIndex = i;
            return;
        }
        Debug.LogWarning($"CheckpointLantern '{name}': no material named like '{glowMaterialName}' on '{glowRenderer.name}', so only the light turns on.", this);
    }

    private static Material EmissiveCopy(Material original)
    {
        if (!original.HasProperty(EmissionColorId))
        {
            return null;
        }
        // "!= null" also catches a copy Unity destroyed (e.g. between Play sessions without a domain reload).
        if (emissiveCopies.TryGetValue(original, out Material copy) && copy != null)
        {
            return copy;
        }
        copy = new Material(original) { name = original.name + " (Lantern)" };
        copy.EnableKeyword(EmissionKeyword);
        copy.SetColor(EmissionColorId, Color.black);
        copy.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        emissiveCopies[original] = copy;
        return copy;
    }
}
