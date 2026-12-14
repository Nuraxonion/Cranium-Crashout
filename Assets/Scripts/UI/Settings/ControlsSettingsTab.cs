using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls tab: mouse and controller look sensitivity, invert camera Y, a button that opens the
/// controls overview with pictures (<see cref="ControlsLayoutOverlay"/>), and the generated list
/// of all controls below. The camera reads these values every frame (see <see cref="LookSettings"/>),
/// so changes apply immediately, also from the pause menu.
///
/// Navigation on this tab is linked explicitly (row by row, then into the list, then down to
/// Reset), because the list scrolls and its hidden rows would confuse position-based navigation.
/// </summary>
public class ControlsSettingsTab : SettingsTab
{
    // Sliders run 1..30 in whole steps = multiplier 0.1x .. 3.0x in 0.1 steps.
    private const float SliderScale = 10f;

    [SerializeField] private SliderRow mouseSensitivity;
    [SerializeField] private SliderRow stickSensitivity;
    [SerializeField] private OptionRow invertY;
    [Tooltip("On/Off: once a detached head has landed, its camera looks at the body (no free look).")]
    [SerializeField] private OptionRow headCameraLooksAtBody;
    [Tooltip("Opens the controls overview with button pictures (ControlsLayoutOverlay).")]
    [SerializeField] private Button showLayoutButton;
    [SerializeField] private BindingListView bindingList;

    private IReadOnlyList<BindingRow> bindingRows;

    private void Awake()
    {
        if (showLayoutButton != null)
        {
            showLayoutButton.onClick.AddListener(ShowLayout);
        }
    }

    private void ShowLayout()
    {
        ControlsLayoutOverlay overlay = ControlsLayoutOverlay.Instance;
        PanelNavigator navigator = GetComponentInParent<PanelNavigator>(true);
        if (overlay == null || navigator == null)
        {
            Debug.LogWarning("ControlsSettingsTab: no ControlsLayoutOverlay (Systems) or no PanelNavigator in the parents.", this);
            return;
        }
        overlay.Show(navigator);
    }

    /// <summary>Multiplier as text, e.g. "1.0x".</summary>
    public static string FormatMultiplier(float sliderValue) => (sliderValue / SliderScale).ToString("0.0") + "x";

    public override Selectable BottomSelectable
    {
        get
        {
            if (bindingRows != null && bindingRows.Count > 0)
            {
                return bindingRows[bindingRows.Count - 1].Selectable;
            }
            return base.BottomSelectable;
        }
    }

    protected override void Bind(SettingsManager settings)
    {
        float min = SettingsManager.MinSensitivity * SliderScale;
        float max = SettingsManager.MaxSensitivity * SliderScale;

        if (mouseSensitivity != null)
        {
            mouseSensitivity.Bind(() => settings.MouseSensitivity * SliderScale, v => settings.MouseSensitivity = v / SliderScale,
                min, max, FormatMultiplier, wholeNumbers: true);
        }
        if (stickSensitivity != null)
        {
            stickSensitivity.Bind(() => settings.StickSensitivity * SliderScale, v => settings.StickSensitivity = v / SliderScale,
                min, max, FormatMultiplier, wholeNumbers: true);
        }
        if (invertY != null)
        {
            invertY.BindBool(() => settings.InvertY, v => settings.InvertY = v);
        }
        if (headCameraLooksAtBody != null)
        {
            headCameraLooksAtBody.BindBool(() => settings.HeadCameraLooksAtBody, v => settings.HeadCameraLooksAtBody = v);
        }

        bindingRows = bindingList != null ? bindingList.Build() : null;
        LinkNavigation();
    }

    protected override void Refresh()
    {
        if (mouseSensitivity != null) mouseSensitivity.Refresh();
        if (stickSensitivity != null) stickSensitivity.Refresh();
        if (invertY != null) invertY.Refresh();
        if (headCameraLooksAtBody != null) headCameraLooksAtBody.Refresh();
    }

    /// <summary>Up/down chain: settings rows, then the list rows, then the Reset button.</summary>
    private void LinkNavigation()
    {
        var chain = new List<Selectable>();
        AddIfPresent(chain, mouseSensitivity);
        AddIfPresent(chain, stickSensitivity);
        AddIfPresent(chain, invertY);
        AddIfPresent(chain, headCameraLooksAtBody);
        AddIfPresent(chain, showLayoutButton);
        if (bindingRows != null)
        {
            foreach (BindingRow row in bindingRows)
            {
                chain.Add(row.Selectable);
            }
        }

        SettingsPanel panel = GetComponentInParent<SettingsPanel>(true);
        Selectable below = panel != null ? panel.ResetButton : null;

        for (int i = 0; i < chain.Count; i++)
        {
            // Left/right stay empty: sliders and pickers use them to change their value.
            chain[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? chain[i - 1] : null,
                selectOnDown = i < chain.Count - 1 ? chain[i + 1] : below,
            };
        }
    }

    private static void AddIfPresent(List<Selectable> chain, Component row)
    {
        Selectable selectable = row != null ? row.GetComponent<Selectable>() : null;
        if (selectable != null)
        {
            chain.Add(selectable);
        }
    }
}
