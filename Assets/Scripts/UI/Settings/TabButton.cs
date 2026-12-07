using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One tab in the settings tab bar. Mouse click switches to it; keys/gamepad use LB/RB (Q/E)
/// instead, so its Button has Navigation: None and is never selected.
/// </summary>
[RequireComponent(typeof(Button))]
public class TabButton : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [Tooltip("Line under the active tab.")]
    [SerializeField] private Graphic underline;
    [SerializeField] private Color normalColor = new Color(0.6f, 0.57f, 0.52f, 1f);
    [Tooltip("Torch amber.")]
    [SerializeField] private Color activeColor = new Color(1f, 0.69f, 0.28f, 1f);

    public Button Button => GetComponent<Button>();

    public void SetText(string text)
    {
        if (label != null)
        {
            label.text = text;
        }
    }

    public void SetActive(bool active)
    {
        if (label != null)
        {
            label.color = active ? activeColor : normalColor;
        }
        if (underline != null)
        {
            underline.enabled = active;
        }
    }
}
