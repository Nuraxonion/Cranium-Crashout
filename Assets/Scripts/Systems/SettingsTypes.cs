/// <summary>The four settings tabs. "Reset to defaults" works per category.</summary>
public enum SettingsCategory
{
    Controls,
    Video,
    Audio,
    Accessibility
}

/// <summary>Display mode as offered in the Video tab.</summary>
public enum DisplayModeSetting
{
    /// <summary>Exclusive fullscreen.</summary>
    Fullscreen,
    /// <summary>Borderless fullscreen window (Unity's default; fast alt-tab).</summary>
    Borderless,
    Windowed
}

/// <summary>Subtitle text size. The dialogue system maps these to font sizes.</summary>
public enum SubtitleSize
{
    Small,
    Medium,
    Large
}
