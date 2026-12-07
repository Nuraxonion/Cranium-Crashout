using UnityEngine;

/// <summary>
/// Accessibility tab: subtitle options. These only store values; the dialogue system reads
/// them from <see cref="SettingsManager"/> (and listens to AccessibilityChanged).
/// </summary>
public class AccessibilitySettingsTab : SettingsTab
{
    private static readonly string[] SizeNames = { "Small", "Medium", "Large" };

    [SerializeField] private OptionRow subtitles;
    [SerializeField] private OptionRow subtitleSize;
    [SerializeField] private SliderRow subtitleBackground;
    [SerializeField] private OptionRow speakerName;

    protected override void Bind(SettingsManager settings)
    {
        if (subtitles != null) subtitles.BindBool(() => settings.SubtitlesEnabled, v => settings.SubtitlesEnabled = v);
        if (subtitleSize != null) subtitleSize.BindEnum(SizeNames, () => settings.SubtitleSize, v => settings.SubtitleSize = v);
        if (subtitleBackground != null) subtitleBackground.Bind(() => settings.SubtitleBackgroundOpacity, v => settings.SubtitleBackgroundOpacity = v);
        if (speakerName != null) speakerName.BindBool(() => settings.ShowSpeakerName, v => settings.ShowSpeakerName = v);
    }

    protected override void Refresh()
    {
        if (subtitles != null) subtitles.Refresh();
        if (subtitleSize != null) subtitleSize.Refresh();
        if (subtitleBackground != null) subtitleBackground.Refresh();
        if (speakerName != null) speakerName.Refresh();
    }
}
