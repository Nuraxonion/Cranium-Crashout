using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Applies the video settings.
///
/// - VSync: immediately.
/// - Display mode and resolution: only in a build (the Editor's Game view sizes itself), and
///   only after the value has stopped changing for a moment, so cycling through resolutions in
///   the menu doesn't switch the screen mode for every step.
/// - Gamma: URP Lift Gamma Gain on a global Volume this component creates under Systems at
///   runtime, with a profile made in code (no asset is ever written). Post-processing is
///   switched on at runtime on every camera in each loaded scene, because Lift Gamma Gain is a
///   post-processing effect. Scene files are not changed.
/// </summary>
public class VideoSettingsApplier : MonoBehaviour
{
    public static VideoSettingsApplier Instance { get; private set; }

    /// <summary>Resolutions narrower than this are not offered.</summary>
    private const int MinResolutionWidth = 1024;

    [Header("Gamma volume")]
    [Tooltip("Below every Volume placed in a scene (default 0), above the URP asset's own profile.")]
    [SerializeField] private float volumePriority = -100f;
    [Tooltip("Turning post-processing on would also show the PC URP asset's profile " +
             "(SampleSceneProfile: Neutral tonemapping, bloom 0.25, vignette 0.2). " +
             "On = cancel those so the game looks as it did without post-processing. " +
             "Off = show them. See AddKeepCurrentLookOverrides.")]
    [SerializeField] private bool keepCurrentLook = true;

    [Header("Display")]
    [Tooltip("Seconds without further changes before display mode/resolution are applied (real time).")]
    [SerializeField, Min(0f)] private float displayApplyDelay = 0.6f;

    private VolumeProfile runtimeProfile;
    private LiftGammaGain liftGammaGain;
    private Coroutine pendingDisplayApply;
    private bool loggedEditorSkip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("VideoSettingsApplier: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;

        CreateGammaVolume();
        // Systems exists before the first scene, so the first scene's cameras are handled too.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        if (SettingsManager.Instance == null)
        {
            Debug.LogWarning("VideoSettingsApplier: no SettingsManager on Systems; video settings not applied.");
            return;
        }
        SettingsManager.Instance.VideoChanged += OnVideoChanged;
        ApplyImmediate();
        ApplyDisplay();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.VideoChanged -= OnVideoChanged;
        }
        if (runtimeProfile != null)
        {
            foreach (VolumeComponent component in runtimeProfile.components)
            {
                Destroy(component);
            }
            Destroy(runtimeProfile);
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // ---------------------------------------------------------------- Resolutions

    /// <summary>The monitor's own resolution.</summary>
    public static Vector2Int NativeResolution
    {
        get
        {
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            if (display.width > 0 && display.height > 0)
            {
                return new Vector2Int(display.width, display.height);
            }
            Resolution current = Screen.currentResolution;
            return new Vector2Int(current.width, current.height);
        }
    }

    /// <summary>
    /// Offered resolutions: the monitor's list without duplicates (refresh rates merged),
    /// at least <see cref="MinResolutionWidth"/> wide, native always included, smallest first.
    /// </summary>
    public static List<Vector2Int> GetResolutions()
    {
        var list = new List<Vector2Int>();
        foreach (Resolution resolution in Screen.resolutions)
        {
            var size = new Vector2Int(resolution.width, resolution.height);
            if (size.x >= MinResolutionWidth && !list.Contains(size))
            {
                list.Add(size);
            }
        }
        Vector2Int native = NativeResolution;
        if (native.x > 0 && !list.Contains(native))
        {
            list.Add(native);
        }
        list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return list;
    }

    /// <summary>Unity's mode for a menu choice.</summary>
    public static FullScreenMode ToFullScreenMode(DisplayModeSetting mode)
    {
        switch (mode)
        {
            case DisplayModeSetting.Fullscreen: return FullScreenMode.ExclusiveFullScreen;
            case DisplayModeSetting.Windowed: return FullScreenMode.Windowed;
            default: return FullScreenMode.FullScreenWindow;
        }
    }

    // ---------------------------------------------------------------- Gamma volume

    private void CreateGammaVolume()
    {
        runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        runtimeProfile.name = "GammaVolumeProfile (runtime)";

        liftGammaGain = runtimeProfile.Add<LiftGammaGain>();
        liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, 0f));

        if (keepCurrentLook)
        {
            AddKeepCurrentLookOverrides(runtimeProfile);
        }

        var volumeObject = new GameObject("GammaVolume");
        volumeObject.transform.SetParent(transform, false);
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = volumePriority;
        volume.weight = 1f;
        volume.sharedProfile = runtimeProfile;
    }

    // ===================================================================================
    // KEEP-CURRENT-LOOK OVERRIDES: the only place that cancels the URP asset's profile.
    // To use the SampleSceneProfile look instead (Neutral tonemapping, bloom, vignette):
    // untick "Keep Current Look" on Systems > Video Settings Applier, or delete this method
    // and its one call in CreateGammaVolume.
    // ===================================================================================
    private static void AddKeepCurrentLookOverrides(VolumeProfile profile)
    {
        Tonemapping tonemapping = profile.Add<Tonemapping>();
        tonemapping.mode.Override(TonemappingMode.None);

        Bloom bloom = profile.Add<Bloom>();
        bloom.intensity.Override(0f);

        Vignette vignette = profile.Add<Vignette>();
        vignette.intensity.Override(0f);
    }

    /// <summary>Post-processing must be on for gamma to show. Runtime only; scenes are not saved.</summary>
    private static void EnablePostProcessing(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera sceneCamera in root.GetComponentsInChildren<Camera>(true))
            {
                UniversalAdditionalCameraData data = sceneCamera.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = true;
                }
            }
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnablePostProcessing(scene);
    }

    // ---------------------------------------------------------------- Applying

    private void OnVideoChanged()
    {
        ApplyImmediate();

        if (pendingDisplayApply != null)
        {
            StopCoroutine(pendingDisplayApply);
        }
        pendingDisplayApply = StartCoroutine(ApplyDisplayLater());
    }

    /// <summary>VSync and gamma: cheap, applied on every change.</summary>
    private void ApplyImmediate()
    {
        SettingsManager settings = SettingsManager.Instance;
        if (settings == null)
        {
            return;
        }

        QualitySettings.vSyncCount = settings.VSync ? 1 : 0;

        if (liftGammaGain != null)
        {
            // w = gamma offset: +0.5 brightens mid-tones, -0.5 darkens them; black stays black.
            liftGammaGain.gamma.Override(new Vector4(1f, 1f, 1f, settings.Gamma));
        }
    }

    private IEnumerator ApplyDisplayLater()
    {
        yield return new WaitForSecondsRealtime(displayApplyDelay);
        pendingDisplayApply = null;
        ApplyDisplay();
    }

    /// <summary>Display mode and resolution (build only).</summary>
    private void ApplyDisplay()
    {
        SettingsManager settings = SettingsManager.Instance;
        if (settings == null)
        {
            return;
        }

        if (Application.isEditor)
        {
            if (!loggedEditorSkip)
            {
                loggedEditorSkip = true;
                Debug.Log("VideoSettingsApplier: display mode and resolution are only applied in a build.");
            }
            return;
        }

        FullScreenMode mode = ToFullScreenMode(settings.DisplayMode);
        int width = settings.ResolutionWidth;
        int height = settings.ResolutionHeight;
        if (width <= 0 || height <= 0)
        {
            Vector2Int native = NativeResolution;
            width = native.x;
            height = native.y;
        }

        if (Screen.width != width || Screen.height != height || Screen.fullScreenMode != mode)
        {
            Screen.SetResolution(width, height, mode);
        }
    }

    // Domain reload is off: forget the instance between Play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
