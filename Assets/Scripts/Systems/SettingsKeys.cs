/// <summary>
/// Every PlayerPrefs key the settings use, in one place. Never type a key anywhere else.
/// Renaming a key loses the player's saved value for it.
/// </summary>
public static class SettingsKeys
{
    /// <summary>Format of the saved settings, for migrating old saves later.</summary>
    public const string Version = "settings.version";

    // Controls
    public const string MouseSensitivity = "settings.controls.mouseSensitivity";
    public const string StickSensitivity = "settings.controls.stickSensitivity";
    public const string InvertY = "settings.controls.invertY";
    public const string HeadCameraLooksAtBody = "settings.controls.headCameraLooksAtBody";
    /// <summary>Changed keys (Input System binding overrides as JSON). Empty = all default.</summary>
    public const string Bindings = "settings.controls.bindings";

    // Video
    public const string DisplayMode = "settings.video.displayMode";
    public const string ResolutionWidth = "settings.video.resolutionWidth";
    public const string ResolutionHeight = "settings.video.resolutionHeight";
    public const string VSync = "settings.video.vsync";
    public const string Gamma = "settings.video.gamma";

    // Audio
    public const string MasterVolume = "settings.audio.master";
    public const string MusicVolume = "settings.audio.music";
    public const string SfxVolume = "settings.audio.sfx";

    // Accessibility
    public const string SubtitlesEnabled = "settings.access.subtitles";
    public const string SubtitleSize = "settings.access.subtitleSize";
    public const string SubtitleBackgroundOpacity = "settings.access.subtitleBackground";
    public const string ShowSpeakerName = "settings.access.speakerName";

    /// <summary>All keys, e.g. to delete only our own saved settings.</summary>
    public static readonly string[] All =
    {
        Version,
        MouseSensitivity, StickSensitivity, InvertY, HeadCameraLooksAtBody, Bindings,
        DisplayMode, ResolutionWidth, ResolutionHeight, VSync, Gamma,
        MasterVolume, MusicVolume, SfxVolume,
        SubtitlesEnabled, SubtitleSize, SubtitleBackgroundOpacity, ShowSpeakerName,
    };
}
