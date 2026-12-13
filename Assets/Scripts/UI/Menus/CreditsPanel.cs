using TMPro;
using UnityEngine;

/// <summary>
/// Fills the credits panel from <see cref="CreditsData"/> each time it opens, so edits to the
/// asset show up without touching the scene. Static: no scrolling. Opening/closing and Back
/// are handled by the <see cref="MenuPanel"/> on the same object and the menu's PanelNavigator.
/// </summary>
public class CreditsPanel : MonoBehaviour
{
    [SerializeField] private CreditsData data;

    [Header("Texts")]
    [Tooltip("Gets CreditsData.studioName.")]
    [SerializeField] private TMP_Text subheading;
    [Tooltip("Gets CreditsData.footer.")]
    [SerializeField] private TMP_Text footer;

    [Header("Rows")]
    [Tooltip("Parent of the generated rows (with a Vertical Layout Group).")]
    [SerializeField] private RectTransform rowContainer;
    [SerializeField] private CreditsRow rowPrefab;
    [Tooltip("Optional. Used for section headings (e.g. \"Music\"). Empty = headings are skipped.")]
    [SerializeField] private TMP_Text sectionHeadingPrefab;

    private void OnEnable()
    {
        Rebuild();
    }

    [ContextMenu("Rebuild")]
    public void Rebuild()
    {
        if (!Application.isPlaying)
        {
            // Rows are generated at runtime only; nothing is saved into the scene.
            return;
        }
        if (data == null)
        {
            Debug.LogWarning("CreditsPanel: no CreditsData assigned.", this);
            return;
        }

        if (subheading != null)
        {
            subheading.text = data.studioName;
        }
        if (footer != null)
        {
            footer.text = data.footer;
        }

        if (rowContainer == null || rowPrefab == null)
        {
            return;
        }

        // Old rows: deactivate first so the layout ignores them this frame, then destroy.
        for (int i = rowContainer.childCount - 1; i >= 0; i--)
        {
            GameObject child = rowContainer.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }

        foreach (CreditsData.Section section in data.sections)
        {
            if (section == null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(section.heading) && sectionHeadingPrefab != null)
            {
                TMP_Text heading = Instantiate(sectionHeadingPrefab, rowContainer);
                heading.text = section.heading;
            }

            foreach (CreditsData.Entry entry in section.entries)
            {
                if (entry == null)
                {
                    continue;
                }
                CreditsRow row = Instantiate(rowPrefab, rowContainer);
                row.Set(entry.role, entry.name);
            }
        }
    }
}
