using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Calibration symbol next to the gamma slider: a very dark gray symbol on black. The menu UI
/// is drawn after post-processing, so the real gamma effect can't reach it; instead this
/// applies the same curve URP's Lift Gamma Gain uses (linear ^ 1/(1 + gamma)) to the symbol's
/// color, so the symbol brightens and darkens exactly like dark areas of the game do.
/// </summary>
public class GammaPreview : MonoBehaviour
{
    [SerializeField] private Graphic symbol;
    [Tooltip("Symbol brightness at gamma 0 (0 = black, 1 = white). Should be barely visible on black.")]
    [SerializeField, Range(0f, 0.3f)] private float baseBrightness = 0.05f;

    private void OnEnable()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.VideoChanged += UpdateSymbol;
        }
        UpdateSymbol();
    }

    private void OnDisable()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.VideoChanged -= UpdateSymbol;
        }
    }

    private void UpdateSymbol()
    {
        if (symbol == null)
        {
            return;
        }
        float gamma = SettingsManager.Instance != null ? SettingsManager.Instance.Gamma : 0f;
        float linear = Mathf.GammaToLinearSpace(baseBrightness);
        float adjusted = Mathf.Pow(linear, 1f / Mathf.Max(1f + gamma, 0.001f));
        float shown = Mathf.LinearToGammaSpace(adjusted);
        symbol.color = new Color(shown, shown, shown, 1f);
    }
}
