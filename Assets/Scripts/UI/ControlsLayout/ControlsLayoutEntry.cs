using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One action in the <see cref="ControlsLayoutOverlay"/>: its buttons/keys as pictures, then its
/// name. Several bindings are separated by "/"; the keys of a composite (W A S D) stand together.
/// A control without a picture is shown as its key name.
/// </summary>
public class ControlsLayoutEntry : MonoBehaviour
{
    [SerializeField] private TMP_Text label;
    [Tooltip("Row the pictures are placed in (HorizontalLayoutGroup).")]
    [SerializeField] private RectTransform icons;
    [Tooltip("Inactive template for one picture.")]
    [SerializeField] private Image iconTemplate;
    [Tooltip("Inactive template for text: key names without a picture and the '/' separator.")]
    [SerializeField] private TMP_Text textTemplate;

    /// <summary>
    /// Fills the entry. <paramref name="alternatives"/>: one list of control paths per binding
    /// (a composite gives several paths).
    /// </summary>
    public void Set(string actionLabel, List<List<string>> alternatives, InputPromptIcons iconSet)
    {
        if (label != null)
        {
            label.text = actionLabel;
        }
        if (icons == null)
        {
            return;
        }

        for (int i = icons.childCount - 1; i >= 0; i--)
        {
            GameObject child = icons.GetChild(i).gameObject;
            if ((iconTemplate == null || child != iconTemplate.gameObject)
                && (textTemplate == null || child != textTemplate.gameObject))
            {
                child.SetActive(false);
                Destroy(child);
            }
        }

        for (int a = 0; a < alternatives.Count; a++)
        {
            if (a > 0)
            {
                AddText("/");
            }
            foreach (string path in alternatives[a])
            {
                Sprite sprite = iconSet != null ? iconSet.Get(path) : null;
                if (sprite != null && iconTemplate != null)
                {
                    Image image = Instantiate(iconTemplate, icons);
                    image.sprite = sprite;
                    image.gameObject.SetActive(true);
                }
                else
                {
                    AddText(InputControlPath.ToHumanReadableString(path,
                        InputControlPath.HumanReadableStringOptions.OmitDevice | InputControlPath.HumanReadableStringOptions.UseShortNames));
                }
            }
        }
    }

    private void AddText(string text)
    {
        if (textTemplate == null)
        {
            return;
        }
        TMP_Text item = Instantiate(textTemplate, icons);
        item.text = text;
        item.gameObject.SetActive(true);
    }
}
