using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Values for <see cref="ShadowLightManager"/>, set on PlayerItemsSetup (Systems.prefab). Applied live.</summary>
[Serializable]
public class ShadowLightSettings
{
    [Tooltip("Only the closest lights cast shadows; all others have their shadows switched off.")]
    public bool enabled = true;
    [Tooltip("How many lights (closest to the camera) cast shadows at the same time.")]
    [Range(0, 16)] public int shadowedLights = 4;
    [Tooltip("How often per second the closest lights are picked again.")]
    [Range(1f, 20f)] public float updatesPerSecond = 4f;
    [Tooltip("Seconds a shadow takes to fade in or out when a light gains or loses its shadow.")]
    [Range(0f, 2f)] public float fadeTime = 0.5f;
    [Tooltip("A light only takes a shadow slot from another one when it is this much closer (meters). Stops lights at the edge from swapping back and forth.")]
    [Range(0f, 5f)] public float swapMargin = 1f;
    [Tooltip("Lights (that cast shadows in the scene) farther from the camera than this are switched off completely. 0 = off.")]
    [Min(0f)] public float cullDistance = 0f;
}

/// <summary>
/// Too many shadowed torches don't fit in URP's shadow atlas (each point light needs 6 shadow maps),
/// which costs performance and logs "Too many additional punctual lights shadows".
/// This lets only the N lights closest to the camera cast shadows, fading shadows in and out,
/// and lowers their shadow resolution so N (+1 fading) lights fit in the atlas.
///
/// Added to the player by PlayerItemsSetup at scene load (no scene edits). Only touches lights that
/// cast shadows in the scene, and only their shadow settings (and enabled, if culling is on):
/// TorchFlicker keeps intensity/range, lights under a CheckpointLantern are never touched.
/// Everything is put back when this is switched off or destroyed.
/// </summary>
public class ShadowLightManager : MonoBehaviour
{
    private const float RescanInterval = 3f;

    private sealed class Managed
    {
        public Light Light;
        public UniversalAdditionalLightData Data;
        public LightShadows OriginalType;
        public float OriginalStrength;
        public int OriginalTier;
        public bool CulledByUs;
        public bool InSet;      // should cast a shadow
        public float Strength;  // current (fading) shadow strength
        public float Distance;
    }

    public ShadowLightSettings Settings { get; set; } = new ShadowLightSettings();

    private readonly List<Managed> lights = new List<Managed>();
    private readonly HashSet<Light> known = new HashSet<Light>();
    private readonly List<Managed> sorted = new List<Managed>();
    private float nextSelectTime;
    private float nextScanTime;
    private bool active;
    private bool warnedTooMany;

    private void Update()
    {
        if (Settings == null || !Settings.enabled)
        {
            if (active)
            {
                RestoreAll();
            }
            return;
        }
        active = true;

        if (Time.unscaledTime >= nextScanTime)
        {
            nextScanTime = Time.unscaledTime + RescanInterval;
            Scan();
        }
        if (Time.unscaledTime >= nextSelectTime)
        {
            nextSelectTime = Time.unscaledTime + 1f / Mathf.Max(0.1f, Settings.updatesPerSecond);
            Select();
        }
        Fade(Time.unscaledDeltaTime);
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    // ------------------------------------------------------------ scan

    // Finds lights that cast shadows (and are not managed yet). Removes destroyed ones.
    private void Scan()
    {
        lights.RemoveAll(m => m.Light == null);
        known.RemoveWhere(l => l == null);

        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (known.Contains(light) || light.type == LightType.Directional || light.shadows == LightShadows.None)
            {
                continue;
            }
            if (light.GetComponentInParent<CheckpointLantern>(true) != null)
            {
                continue; // the lantern owns its light
            }
            known.Add(light);
            UniversalAdditionalLightData data = light.GetUniversalAdditionalLightData();
            lights.Add(new Managed
            {
                Light = light,
                Data = data,
                OriginalType = light.shadows,
                OriginalStrength = light.shadowStrength,
                OriginalTier = data.additionalLightsShadowResolutionTier,
                InSet = true, // starts with its shadow on; the first Select fades out the far ones
                Strength = light.shadowStrength,
            });
        }
        ApplyResolution();
    }

    // Each managed light gets the largest shadow resolution tier at which N (+1 fading) lights fit in the atlas.
    private void ApplyResolution()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp))
        {
            return;
        }
        int slots = Settings.shadowedLights + 1;
        int maxFaces = 1;
        foreach (Managed m in lights)
        {
            if (m.Light.type == LightType.Point)
            {
                maxFaces = 6;
            }
        }
        int slicesNeeded = slots * maxFaces;
        int atlas = urp.additionalLightsShadowmapResolution;

        int[] tierResolution =
        {
            urp.additionalLightsShadowResolutionTierLow,
            urp.additionalLightsShadowResolutionTierMedium,
            urp.additionalLightsShadowResolutionTierHigh,
        };
        int fitTier = -1;
        for (int tier = tierResolution.Length - 1; tier >= 0; tier--)
        {
            int perRow = atlas / Mathf.Max(1, tierResolution[tier]);
            if (perRow * perRow >= slicesNeeded)
            {
                fitTier = tier;
                break;
            }
        }
        if (fitTier < 0)
        {
            fitTier = 0;
            if (!warnedTooMany)
            {
                warnedTooMany = true;
                Debug.LogWarning($"ShadowLightManager: {Settings.shadowedLights} shadowed lights don't fit in the {atlas}px shadow atlas even at the lowest resolution. Lower 'Shadowed Lights' on Systems > PlayerItemsSetup.");
            }
        }

        foreach (Managed m in lights)
        {
            // Never raise a light above what it had; a Custom tier (-1) is left alone.
            int original = m.OriginalTier;
            if (original < 0)
            {
                continue;
            }
            int target = Mathf.Min(original, fitTier);
            if (m.Data.additionalLightsShadowResolutionTier != target)
            {
                m.Data.additionalLightsShadowResolutionTier = target;
            }
        }
    }

    // ------------------------------------------------------------ select

    private void Select()
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            return;
        }
        Vector3 view = cam.transform.position;
        float cull = Settings.cullDistance;

        sorted.Clear();
        foreach (Managed m in lights)
        {
            if (m.Light == null)
            {
                continue;
            }
            m.Distance = Vector3.Distance(view, m.Light.transform.position);

            // Culling: only lights we switched off are switched on again.
            if (cull > 0f && m.Distance > cull)
            {
                if (m.Light.enabled)
                {
                    m.Light.enabled = false;
                    m.CulledByUs = true;
                }
            }
            else if (m.CulledByUs)
            {
                m.Light.enabled = true;
                m.CulledByUs = false;
                m.Strength = 0f; // comes back without its shadow and fades it in if chosen
                m.Light.shadows = LightShadows.None;
            }

            if (m.Light.isActiveAndEnabled)
            {
                sorted.Add(m);
            }
            else
            {
                m.InSet = false;
            }
        }

        // Closest first; lights that already have a slot count as "swapMargin" closer, so they keep it.
        float margin = Settings.swapMargin;
        sorted.Sort((a, b) => (a.Distance - (a.InSet ? margin : 0f)).CompareTo(b.Distance - (b.InSet ? margin : 0f)));
        int n = Mathf.Max(0, Settings.shadowedLights);
        for (int i = 0; i < sorted.Count; i++)
        {
            sorted[i].InSet = i < n;
        }

        // Budget: at most N+1 lights with a shadow (the extra one for fading). After a jump (respawn)
        // many lights swap at once: the fading-out ones with the weakest shadow are cut off right away.
        int withShadow = 0;
        foreach (Managed m in lights)
        {
            if (m.Light != null && m.Light.shadows != LightShadows.None)
            {
                withShadow++;
            }
        }
        int over = withShadow - (n + 1);
        if (over > 0)
        {
            sorted.Clear();
            foreach (Managed m in lights)
            {
                if (m.Light != null && !m.InSet && m.Light.shadows != LightShadows.None)
                {
                    sorted.Add(m);
                }
            }
            sorted.Sort((a, b) => a.Strength.CompareTo(b.Strength));
            for (int i = 0; i < sorted.Count && over > 0; i++, over--)
            {
                sorted[i].Strength = 0f;
                sorted[i].Light.shadowStrength = 0f;
                sorted[i].Light.shadows = LightShadows.None;
            }
        }
        ApplyResolution();
    }

    // ------------------------------------------------------------ fade

    private void Fade(float deltaTime)
    {
        foreach (Managed m in lights)
        {
            if (m.Light == null)
            {
                continue;
            }
            float target = m.InSet ? m.OriginalStrength : 0f;
            if (Mathf.Approximately(m.Strength, target) && (m.InSet ? m.Light.shadows != LightShadows.None : m.Light.shadows == LightShadows.None))
            {
                continue;
            }
            if (m.InSet && m.Light.shadows == LightShadows.None)
            {
                m.Light.shadows = m.OriginalType; // starts at the current (0) strength
            }
            float step = Settings.fadeTime > 0f ? m.OriginalStrength / Settings.fadeTime * deltaTime : float.MaxValue;
            m.Strength = Mathf.MoveTowards(m.Strength, target, step);
            m.Light.shadowStrength = m.Strength;
            if (!m.InSet && m.Strength <= 0f)
            {
                m.Light.shadows = LightShadows.None;
            }
        }
    }

    // ------------------------------------------------------------ restore

    private void RestoreAll()
    {
        active = false;
        foreach (Managed m in lights)
        {
            if (m.Light == null)
            {
                continue;
            }
            m.Light.shadows = m.OriginalType;
            m.Light.shadowStrength = m.OriginalStrength;
            if (m.Data != null && m.OriginalTier >= 0 && Application.isPlaying)
            {
                m.Data.additionalLightsShadowResolutionTier = m.OriginalTier;
            }
            if (m.CulledByUs)
            {
                m.Light.enabled = true;
            }
        }
        lights.Clear();
        known.Clear();
        nextScanTime = 0f;
        nextSelectTime = 0f;
    }
}
