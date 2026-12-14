using UnityEngine;

/// <summary>Audio tab: master, music and effects volume.</summary>
public class AudioSettingsTab : SettingsTab
{
    [SerializeField] private SliderRow master;
    [SerializeField] private SliderRow music;
    [SerializeField] private SliderRow effects;

    protected override void Bind(SettingsManager settings)
    {
        if (master != null) master.Bind(() => settings.MasterVolume, v => settings.MasterVolume = v);
        if (music != null) music.Bind(() => settings.MusicVolume, v => settings.MusicVolume = v);
        if (effects != null) effects.Bind(() => settings.SfxVolume, v => settings.SfxVolume = v);
    }

    protected override void Refresh()
    {
        if (master != null) master.Refresh();
        if (music != null) music.Refresh();
        if (effects != null) effects.Refresh();
    }
}
