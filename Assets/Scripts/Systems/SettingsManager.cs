using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Holds the player's settings. Loads them from PlayerPrefs when the persistent Systems object
/// is created (before the first scene), raises a change event per category whenever a value
/// changes, and saves only when <see cref="Save"/> is called (the settings panel does that when
/// it closes).
///
/// It applies nothing itself: <see cref="AudioSettingsApplier"/> and
/// <see cref="VideoSettingsApplier"/> listen to the events. The camera reads the look values
/// every frame, and the (future) dialogue system listens to <see cref="AccessibilityChanged"/>.
///
/// Sensitivities are multipliers on the camera's own Inspector values (1 = unchanged), so the
/// PlayerSettings ScriptableObject is never written to at runtime.
///
/// Changed keys (<see cref="BindingRebinder"/>) are stored as the Input System's binding overrides (JSON)
/// with the Controls settings, loaded at startup, and removed by the Controls tab's "Reset to defaults".
/// </summary>
public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance { get; private set; }

    /// <summary>Current save format. Raise it if a key's meaning changes.</summary>
    private const int SaveVersion = 1;

    public const float MinSensitivity = 0.1f;
    public const float MaxSensitivity = 3f;
    public const float MinGamma = -0.5f;
    public const float MaxGamma = 0.5f;

    /// <summary>Default values. "Reset to defaults" goes back to these.</summary>
    public static class Defaults
    {
        public const float MouseSensitivity = 1f;
        public const float StickSensitivity = 1f;
        public const bool InvertY = false;
        public const bool HeadCameraLooksAtBody = false;

        public const DisplayModeSetting DisplayMode = DisplayModeSetting.Borderless;
        /// <summary>0 = the monitor's native resolution.</summary>
        public const int ResolutionWidth = 0;
        public const int ResolutionHeight = 0;
        public const bool VSync = true;
        public const float Gamma = 0f;

        public const float MasterVolume = 1f;
        public const float MusicVolume = 0.8f;
        public const float SfxVolume = 1f;

        public const bool SubtitlesEnabled = true;
        public const SubtitleSize SubtitleSize = global::SubtitleSize.Medium;
        public const float SubtitleBackgroundOpacity = 0.6f;
        public const bool ShowSpeakerName = true;
    }

    public event Action ControlsChanged;
    public event Action VideoChanged;
    public event Action AudioChanged;
    public event Action AccessibilityChanged;

    /// <summary>Raised together with the category event above, with the category that changed.</summary>
    public event Action<SettingsCategory> CategoryChanged;

    // Controls
    private float mouseSensitivity;
    private float stickSensitivity;
    private bool invertY;
    private bool headCameraLooksAtBody;
    // Video
    private DisplayModeSetting displayMode;
    private int resolutionWidth;
    private int resolutionHeight;
    private bool vSync;
    private float gamma;
    // Audio
    private float masterVolume;
    private float musicVolume;
    private float sfxVolume;
    // Accessibility
    private bool subtitlesEnabled;
    private SubtitleSize subtitleSize;
    private float subtitleBackgroundOpacity;
    private bool showSpeakerName;

    /// <summary>True if something changed since the last load or save.</summary>
    public bool HasUnsavedChanges { get; private set; }

    // ---------------------------------------------------------------- Controls

    /// <summary>Mouse look multiplier (1 = the camera's Inspector value).</summary>
    public float MouseSensitivity
    {
        get => mouseSensitivity;
        set => SetFloat(ref mouseSensitivity, Mathf.Clamp(value, MinSensitivity, MaxSensitivity), SettingsCategory.Controls);
    }

    /// <summary>Gamepad stick look multiplier (1 = the camera's Inspector value).</summary>
    public float StickSensitivity
    {
        get => stickSensitivity;
        set => SetFloat(ref stickSensitivity, Mathf.Clamp(value, MinSensitivity, MaxSensitivity), SettingsCategory.Controls);
    }

    /// <summary>Flips the camera's vertical look (on top of the camera's own invert settings).</summary>
    public bool InvertY
    {
        get => invertY;
        set => SetBool(ref invertY, value, SettingsCategory.Controls);
    }

    /// <summary>While the head is detached and has landed, its camera looks at the body (no free look).</summary>
    public bool HeadCameraLooksAtBody
    {
        get => headCameraLooksAtBody;
        set => SetBool(ref headCameraLooksAtBody, value, SettingsCategory.Controls);
    }

    // ---------------------------------------------------------------- Video

    public DisplayModeSetting DisplayMode
    {
        get => displayMode;
        set
        {
            if (displayMode != value)
            {
                displayMode = value;
                Changed(SettingsCategory.Video);
            }
        }
    }

    /// <summary>Saved resolution width; 0 = native.</summary>
    public int ResolutionWidth => resolutionWidth;

    /// <summary>Saved resolution height; 0 = native.</summary>
    public int ResolutionHeight => resolutionHeight;

    /// <summary>Sets both resolution values at once (one change event). 0, 0 = native.</summary>
    public void SetResolution(int width, int height)
    {
        width = Mathf.Max(0, width);
        height = Mathf.Max(0, height);
        if (width == resolutionWidth && height == resolutionHeight)
        {
            return;
        }
        resolutionWidth = width;
        resolutionHeight = height;
        Changed(SettingsCategory.Video);
    }

    public bool VSync
    {
        get => vSync;
        set => SetBool(ref vSync, value, SettingsCategory.Video);
    }

    /// <summary>Gamma offset for URP Lift Gamma Gain, -0.5 to 0.5 (0 = unchanged).</summary>
    public float Gamma
    {
        get => gamma;
        set => SetFloat(ref gamma, Mathf.Clamp(value, MinGamma, MaxGamma), SettingsCategory.Video);
    }

    // ---------------------------------------------------------------- Audio

    /// <summary>0 to 1 (0 = muted).</summary>
    public float MasterVolume
    {
        get => masterVolume;
        set => SetFloat(ref masterVolume, Mathf.Clamp01(value), SettingsCategory.Audio);
    }

    /// <summary>0 to 1 (0 = muted).</summary>
    public float MusicVolume
    {
        get => musicVolume;
        set => SetFloat(ref musicVolume, Mathf.Clamp01(value), SettingsCategory.Audio);
    }

    /// <summary>Effects volume, 0 to 1 (0 = muted).</summary>
    public float SfxVolume
    {
        get => sfxVolume;
        set => SetFloat(ref sfxVolume, Mathf.Clamp01(value), SettingsCategory.Audio);
    }

    // ---------------------------------------------------------------- Accessibility

    public bool SubtitlesEnabled
    {
        get => subtitlesEnabled;
        set => SetBool(ref subtitlesEnabled, value, SettingsCategory.Accessibility);
    }

    public SubtitleSize SubtitleSize
    {
        get => subtitleSize;
        set
        {
            if (subtitleSize != value)
            {
                subtitleSize = value;
                Changed(SettingsCategory.Accessibility);
            }
        }
    }

    /// <summary>Opacity of the box behind subtitles, 0 to 1.</summary>
    public float SubtitleBackgroundOpacity
    {
        get => subtitleBackgroundOpacity;
        set => SetFloat(ref subtitleBackgroundOpacity, Mathf.Clamp01(value), SettingsCategory.Accessibility);
    }

    public bool ShowSpeakerName
    {
        get => showSpeakerName;
        set => SetBool(ref showSpeakerName, value, SettingsCategory.Accessibility);
    }

    // ---------------------------------------------------------------- Lifecycle

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("SettingsManager: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;
        Load();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // ---------------------------------------------------------------- Load / save / reset

    /// <summary>Reads every value from PlayerPrefs (defaults for missing keys) and raises all events.</summary>
    public void Load()
    {
        mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SettingsKeys.MouseSensitivity, Defaults.MouseSensitivity), MinSensitivity, MaxSensitivity);
        stickSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SettingsKeys.StickSensitivity, Defaults.StickSensitivity), MinSensitivity, MaxSensitivity);
        invertY = GetBool(SettingsKeys.InvertY, Defaults.InvertY);
        headCameraLooksAtBody = GetBool(SettingsKeys.HeadCameraLooksAtBody, Defaults.HeadCameraLooksAtBody);

        displayMode = GetEnum(SettingsKeys.DisplayMode, Defaults.DisplayMode);
        resolutionWidth = Mathf.Max(0, PlayerPrefs.GetInt(SettingsKeys.ResolutionWidth, Defaults.ResolutionWidth));
        resolutionHeight = Mathf.Max(0, PlayerPrefs.GetInt(SettingsKeys.ResolutionHeight, Defaults.ResolutionHeight));
        vSync = GetBool(SettingsKeys.VSync, Defaults.VSync);
        gamma = Mathf.Clamp(PlayerPrefs.GetFloat(SettingsKeys.Gamma, Defaults.Gamma), MinGamma, MaxGamma);

        masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SettingsKeys.MasterVolume, Defaults.MasterVolume));
        musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SettingsKeys.MusicVolume, Defaults.MusicVolume));
        sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SettingsKeys.SfxVolume, Defaults.SfxVolume));

        subtitlesEnabled = GetBool(SettingsKeys.SubtitlesEnabled, Defaults.SubtitlesEnabled);
        subtitleSize = GetEnum(SettingsKeys.SubtitleSize, Defaults.SubtitleSize);
        subtitleBackgroundOpacity = Mathf.Clamp01(PlayerPrefs.GetFloat(SettingsKeys.SubtitleBackgroundOpacity, Defaults.SubtitleBackgroundOpacity));
        showSpeakerName = GetBool(SettingsKeys.ShowSpeakerName, Defaults.ShowSpeakerName);

        LoadBindings();

        HasUnsavedChanges = false;
        RaiseAll();
    }

    /// <summary>Writes every value to PlayerPrefs and flushes to disk.</summary>
    public void Save()
    {
        PlayerPrefs.SetInt(SettingsKeys.Version, SaveVersion);

        PlayerPrefs.SetFloat(SettingsKeys.MouseSensitivity, mouseSensitivity);
        PlayerPrefs.SetFloat(SettingsKeys.StickSensitivity, stickSensitivity);
        SetBoolPref(SettingsKeys.InvertY, invertY);
        SetBoolPref(SettingsKeys.HeadCameraLooksAtBody, headCameraLooksAtBody);
        SaveBindings();

        PlayerPrefs.SetInt(SettingsKeys.DisplayMode, (int)displayMode);
        PlayerPrefs.SetInt(SettingsKeys.ResolutionWidth, resolutionWidth);
        PlayerPrefs.SetInt(SettingsKeys.ResolutionHeight, resolutionHeight);
        SetBoolPref(SettingsKeys.VSync, vSync);
        PlayerPrefs.SetFloat(SettingsKeys.Gamma, gamma);

        PlayerPrefs.SetFloat(SettingsKeys.MasterVolume, masterVolume);
        PlayerPrefs.SetFloat(SettingsKeys.MusicVolume, musicVolume);
        PlayerPrefs.SetFloat(SettingsKeys.SfxVolume, sfxVolume);

        SetBoolPref(SettingsKeys.SubtitlesEnabled, subtitlesEnabled);
        PlayerPrefs.SetInt(SettingsKeys.SubtitleSize, (int)subtitleSize);
        PlayerPrefs.SetFloat(SettingsKeys.SubtitleBackgroundOpacity, subtitleBackgroundOpacity);
        SetBoolPref(SettingsKeys.ShowSpeakerName, showSpeakerName);

        PlayerPrefs.Save();
        HasUnsavedChanges = false;
    }

    /// <summary>Sets one category back to its defaults (one tab's "Reset to defaults"). Not saved yet.</summary>
    public void ResetCategory(SettingsCategory category)
    {
        switch (category)
        {
            case SettingsCategory.Controls:
                mouseSensitivity = Defaults.MouseSensitivity;
                stickSensitivity = Defaults.StickSensitivity;
                invertY = Defaults.InvertY;
                headCameraLooksAtBody = Defaults.HeadCameraLooksAtBody;
                ResetBindings();
                break;
            case SettingsCategory.Video:
                displayMode = Defaults.DisplayMode;
                resolutionWidth = Defaults.ResolutionWidth;
                resolutionHeight = Defaults.ResolutionHeight;
                vSync = Defaults.VSync;
                gamma = Defaults.Gamma;
                break;
            case SettingsCategory.Audio:
                masterVolume = Defaults.MasterVolume;
                musicVolume = Defaults.MusicVolume;
                sfxVolume = Defaults.SfxVolume;
                break;
            case SettingsCategory.Accessibility:
                subtitlesEnabled = Defaults.SubtitlesEnabled;
                subtitleSize = Defaults.SubtitleSize;
                subtitleBackgroundOpacity = Defaults.SubtitleBackgroundOpacity;
                showSpeakerName = Defaults.ShowSpeakerName;
                break;
        }
        Changed(category);
    }

    /// <summary>A key was changed (BindingRebinder): counts as an unsaved Controls change.</summary>
    public void MarkBindingsChanged()
    {
        Changed(SettingsCategory.Controls);
    }

    /// <summary>Raises the change event of every category (e.g. after loading).</summary>
    public void RaiseAll()
    {
        foreach (SettingsCategory category in Enum.GetValues(typeof(SettingsCategory)))
        {
            Raise(category);
        }
    }

    // ---------------------------------------------------------------- Helpers

    // ---------------------------------------------------------------- Key bindings

    // The project-wide actions asset (the one GameInput uses), so overrides apply everywhere.
    private static InputActionAsset BindingAsset => InputSystem.actions;

    private static void LoadBindings()
    {
        InputActionAsset asset = BindingAsset;
        if (asset == null)
        {
            return;
        }
        asset.RemoveAllBindingOverrides();
        string json = PlayerPrefs.GetString(SettingsKeys.Bindings, "");
        if (!string.IsNullOrEmpty(json))
        {
            try
            {
                asset.LoadBindingOverridesFromJson(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"SettingsManager: saved key bindings couldn't be read, using the defaults. ({exception.Message})");
                asset.RemoveAllBindingOverrides();
            }
        }
        GameInput.NotifyBindingsChanged();
    }

    private static void SaveBindings()
    {
        InputActionAsset asset = BindingAsset;
        if (asset != null)
        {
            PlayerPrefs.SetString(SettingsKeys.Bindings, asset.SaveBindingOverridesAsJson());
        }
    }

    private static void ResetBindings()
    {
        InputActionAsset asset = BindingAsset;
        if (asset != null)
        {
            asset.RemoveAllBindingOverrides();
        }
        GameInput.NotifyBindingsChanged();
    }

    private void Changed(SettingsCategory category)
    {
        HasUnsavedChanges = true;
        Raise(category);
    }

    private void Raise(SettingsCategory category)
    {
        switch (category)
        {
            case SettingsCategory.Controls: ControlsChanged?.Invoke(); break;
            case SettingsCategory.Video: VideoChanged?.Invoke(); break;
            case SettingsCategory.Audio: AudioChanged?.Invoke(); break;
            case SettingsCategory.Accessibility: AccessibilityChanged?.Invoke(); break;
        }
        CategoryChanged?.Invoke(category);
    }

    private void SetFloat(ref float field, float value, SettingsCategory category)
    {
        if (Mathf.Approximately(field, value))
        {
            return;
        }
        field = value;
        Changed(category);
    }

    private void SetBool(ref bool field, bool value, SettingsCategory category)
    {
        if (field == value)
        {
            return;
        }
        field = value;
        Changed(category);
    }

    private static bool GetBool(string key, bool defaultValue) => PlayerPrefs.GetInt(key, defaultValue ? 1 : 0) != 0;

    private static void SetBoolPref(string key, bool value) => PlayerPrefs.SetInt(key, value ? 1 : 0);

    private static T GetEnum<T>(string key, T defaultValue) where T : Enum
    {
        int raw = PlayerPrefs.GetInt(key, Convert.ToInt32(defaultValue));
        return Enum.IsDefined(typeof(T), raw) ? (T)Enum.ToObject(typeof(T), raw) : defaultValue;
    }

    // ---------------------------------------------------------------- Test helpers
    // Right-click the component header in Play Mode.

    [ContextMenu("Test: Set test values")]
    private void TestSetValues()
    {
        MouseSensitivity = 1.5f;
        StickSensitivity = 0.5f;
        InvertY = true;
        VSync = false;
        Gamma = 0.2f;
        MasterVolume = 0.25f;
        MusicVolume = 0f;
        SfxVolume = 0.5f;
        SubtitleSize = SubtitleSize.Large;
        SubtitleBackgroundOpacity = 0.3f;
        ShowSpeakerName = false;
        TestLogValues();
    }

    [ContextMenu("Test: Save")]
    private void TestSave()
    {
        Save();
        Debug.Log("SettingsManager: saved.");
    }

    [ContextMenu("Test: Reset Audio only")]
    private void TestResetAudio()
    {
        ResetCategory(SettingsCategory.Audio);
        TestLogValues();
    }

    [ContextMenu("Test: Reset all categories")]
    private void TestResetAll()
    {
        foreach (SettingsCategory category in Enum.GetValues(typeof(SettingsCategory)))
        {
            ResetCategory(category);
        }
        TestLogValues();
    }

    [ContextMenu("Test: Delete saved settings")]
    private void TestDeleteSaved()
    {
        foreach (string key in SettingsKeys.All)
        {
            PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.Save();
        Debug.Log("SettingsManager: saved settings deleted (current values unchanged until the next Play).");
    }

    [ContextMenu("Test: Log values")]
    private void TestLogValues()
    {
        Debug.Log(
            $"Settings{(HasUnsavedChanges ? " (unsaved)" : "")}\n" +
            $"Controls: mouse {mouseSensitivity:0.00}, stick {stickSensitivity:0.00}, invertY {invertY}\n" +
            $"Video: {displayMode}, resolution {(resolutionWidth > 0 ? resolutionWidth + "x" + resolutionHeight : "native")}, vsync {vSync}, gamma {gamma:0.00}\n" +
            $"Audio: master {masterVolume:0.00}, music {musicVolume:0.00}, sfx {sfxVolume:0.00}\n" +
            $"Accessibility: subtitles {subtitlesEnabled}, size {subtitleSize}, background {subtitleBackgroundOpacity:0.00}, speaker name {showSpeakerName}");
    }

    // Domain reload is off: forget the instance between Play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
