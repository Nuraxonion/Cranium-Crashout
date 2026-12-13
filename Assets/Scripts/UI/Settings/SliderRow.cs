using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Connects a slider row to one setting: shows the value, writes changes straight to the
/// setting (live preview). Bound in code by the tab (see <see cref="SettingsTab"/>).
/// </summary>
[RequireComponent(typeof(Slider))]
public class SliderRow : MonoBehaviour
{
    [Tooltip("Shows the value, e.g. \"80%\".")]
    [SerializeField] private TMP_Text valueText;

    // Slider ticks: keyboard/stick steps make a sound, dragging doesn't spam it.
    private const float SoundInterval = 0.06f;
    private static float lastSoundTime;

    private Slider slider;
    private Func<float> getter;
    private Action<float> setter;
    private Func<float, string> format;

    /// <summary>Formats 0–1 as a percentage.</summary>
    public static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

    /// <param name="wholeNumbers">Whole steps of 1 (keys/stick move by 1) instead of 10% of the range.</param>
    public void Bind(Func<float> get, Action<float> set, float min = 0f, float max = 1f, Func<float, string> formatValue = null, bool wholeNumbers = false)
    {
        if (slider == null)
        {
            slider = GetComponent<Slider>();
            slider.onValueChanged.AddListener(OnSliderChanged);
        }
        getter = get;
        setter = set;
        format = formatValue ?? Percent;
        slider.wholeNumbers = wholeNumbers;
        slider.minValue = min;
        slider.maxValue = max;
        Refresh();
    }

    /// <summary>Shows the setting's current value without raising a change.</summary>
    public void Refresh()
    {
        if (slider == null || getter == null)
        {
            return;
        }
        float value = getter();
        slider.SetValueWithoutNotify(value);
        ShowValue(value);
    }

    private void OnSliderChanged(float value)
    {
        if (setter == null)
        {
            return;
        }
        setter(value);
        ShowValue(getter());

        if (Time.unscaledTime - lastSoundTime > SoundInterval)
        {
            lastSoundTime = Time.unscaledTime;
            UISounds.PlayNavigate();
        }
    }

    private void ShowValue(float value)
    {
        if (valueText != null)
        {
            valueText.text = format(value);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lastSoundTime = 0f;
    }
}
