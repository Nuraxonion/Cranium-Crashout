using UnityEngine;

/// <summary>
/// Applies the video settings: VSync, display mode and resolution.
/// Display mode and resolution only exist in a build; in the Editor they are skipped (the Game
/// view decides its own size). Gamma is stored by <see cref="SettingsManager"/> already and gets
/// applied here in a later step (URP Lift Gamma Gain).
/// </summary>
public class VideoSettingsApplier : MonoBehaviour
{
    public static VideoSettingsApplier Instance { get; private set; }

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
    }

    private void Start()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.VideoChanged += Apply;
        }
        else
        {
            Debug.LogWarning("VideoSettingsApplier: no SettingsManager on Systems; video settings not applied.");
            return;
        }
        Apply();
    }

    private void OnDestroy()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.VideoChanged -= Apply;
        }
        if (Instance == this)
        {
            Instance = null;
        }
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

    private void Apply()
    {
        SettingsManager settings = SettingsManager.Instance;
        if (settings == null)
        {
            return;
        }

        QualitySettings.vSyncCount = settings.VSync ? 1 : 0;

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
            // Native: the monitor's own resolution (not the current mode, which may be lower).
            DisplayInfo display = Screen.mainWindowDisplayInfo;
            width = display.width;
            height = display.height;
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
