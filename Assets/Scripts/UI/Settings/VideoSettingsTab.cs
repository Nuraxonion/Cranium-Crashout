using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Video tab: display mode, resolution, VSync and gamma. Display mode and resolution only take
/// effect in a build (see <see cref="VideoSettingsApplier"/>).
/// </summary>
public class VideoSettingsTab : SettingsTab
{
    private static readonly string[] DisplayModeNames = { "Fullscreen", "Borderless", "Windowed" };

    [SerializeField] private OptionRow displayMode;
    [SerializeField] private OptionRow resolution;
    [SerializeField] private OptionRow vSync;
    [SerializeField] private SliderRow gamma;

    private List<Vector2Int> resolutions;
    private Vector2Int native;

    /// <summary>Gamma -0.5..0.5 shown as -5..+5.</summary>
    public static string FormatGamma(float value)
    {
        int steps = Mathf.RoundToInt(value * 10f);
        return steps > 0 ? "+" + steps : steps.ToString();
    }

    protected override void Bind(SettingsManager settings)
    {
        if (displayMode != null)
        {
            displayMode.BindEnum(DisplayModeNames, () => settings.DisplayMode, v => settings.DisplayMode = v);
        }

        if (resolution != null)
        {
            resolutions = VideoSettingsApplier.GetResolutions();
            native = VideoSettingsApplier.NativeResolution;
            var names = new string[resolutions.Count];
            for (int i = 0; i < resolutions.Count; i++)
            {
                Vector2Int size = resolutions[i];
                names[i] = size.x + " x " + size.y + (size == native ? " (native)" : "");
            }
            resolution.Bind(names, () => ResolutionIndex(settings), i => SetResolution(settings, i));
        }

        if (vSync != null)
        {
            vSync.BindBool(() => settings.VSync, v => settings.VSync = v);
        }

        if (gamma != null)
        {
            gamma.Bind(() => settings.Gamma, v => settings.Gamma = v,
                SettingsManager.MinGamma, SettingsManager.MaxGamma, FormatGamma);
        }
    }

    protected override void Refresh()
    {
        if (displayMode != null) displayMode.Refresh();
        if (resolution != null) resolution.Refresh();
        if (vSync != null) vSync.Refresh();
        if (gamma != null) gamma.Refresh();
    }

    /// <summary>Index of the saved resolution; native (0 x 0) or an unavailable one shows native.</summary>
    private int ResolutionIndex(SettingsManager settings)
    {
        var saved = new Vector2Int(settings.ResolutionWidth, settings.ResolutionHeight);
        int index = saved.x > 0 ? resolutions.IndexOf(saved) : -1;
        if (index < 0)
        {
            index = resolutions.IndexOf(native);
        }
        return Mathf.Max(0, index);
    }

    private void SetResolution(SettingsManager settings, int index)
    {
        Vector2Int size = resolutions[index];
        // Native is stored as 0 x 0, so it stays "native" on another monitor.
        if (size == native)
        {
            settings.SetResolution(0, 0);
        }
        else
        {
            settings.SetResolution(size.x, size.y);
        }
    }
}
