using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Generates the read-only controls list from the "Player" action map at runtime, one
/// <see cref="BindingRow"/> per action, in the asset's order. Nothing is hard-coded: a new action
/// shows up by itself. Keeps the selected row scrolled into view (keys/gamepad) and refreshes
/// the key names when bindings change.
/// </summary>
public class BindingListView : MonoBehaviour
{
    [Serializable]
    public class NameOverride
    {
        public string action;
        public string label;
    }

    [SerializeField] private ScrollRect scrollRect;
    [Tooltip("Inactive row inside the content; copied once per action.")]
    [SerializeField] private BindingRow rowTemplate;
    [SerializeField] private string actionMapName = "Player";
    [Tooltip("Actions not listed (debug and dev tools).")]
    [SerializeField] private List<string> hiddenActions = new List<string> { "ToggleDebug", "UnlockCursor" };
    [Tooltip("Nicer names. Actions not listed here get their name split into words (AimHead -> Aim head).")]
    [SerializeField] private List<NameOverride> nameOverrides = new List<NameOverride>
    {
        new NameOverride { action = "AimHead", label = "Aim head (Attack throws)" },
        new NameOverride { action = "ToggleControls", label = "Show / hide controls" },
    };

    private readonly List<BindingRow> rows = new List<BindingRow>();
    private GameObject lastSelected;

    public IReadOnlyList<BindingRow> Rows => rows;

    private void OnEnable()
    {
        GameInput.BindingsChanged += RefreshAll;
    }

    private void OnDisable()
    {
        GameInput.BindingsChanged -= RefreshAll;
    }

    /// <summary>Creates the rows (again). Returns them in order.</summary>
    public IReadOnlyList<BindingRow> Build()
    {
        foreach (BindingRow row in rows)
        {
            if (row != null)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
        }
        rows.Clear();

        if (rowTemplate == null)
        {
            Debug.LogWarning("BindingListView: no row template assigned.", this);
            return rows;
        }
        rowTemplate.gameObject.SetActive(false);

        InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(actionMapName) : null;
        if (map == null)
        {
            Debug.LogWarning($"BindingListView: no '{actionMapName}' action map.", this);
            return rows;
        }

        foreach (InputAction action in map.actions)
        {
            // Own list (debug actions) plus actions of switched-off features (GameFeatures, e.g. Jump).
            if (hiddenActions.Contains(action.name) || GameFeatures.IsActionHidden(action.name))
            {
                continue;
            }
            BindingRow row = Instantiate(rowTemplate, rowTemplate.transform.parent);
            row.name = "Row_" + action.name;
            row.gameObject.SetActive(true);
            row.Set(action, LabelFor(action.name));
            rows.Add(row);
        }

        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 1f;
        }
        return rows;
    }

    private void RefreshAll()
    {
        foreach (BindingRow row in rows)
        {
            if (row != null)
            {
                row.Refresh();
            }
        }
    }

    private string LabelFor(string actionName)
    {
        foreach (NameOverride entry in nameOverrides)
        {
            if (entry != null && entry.action == actionName && !string.IsNullOrEmpty(entry.label))
            {
                return entry.label;
            }
        }
        return SplitWords(actionName);
    }

    /// <summary>"RespawnHead" -> "Respawn head".</summary>
    public static string SplitWords(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(name[i - 1]))
            {
                builder.Append(' ');
                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }

    // Keys/gamepad: scroll so a newly selected row is fully visible. Only when the selection
    // changes, so scrolling with the mouse wheel isn't pulled back.
    private void LateUpdate()
    {
        GameObject selected = UISelection.Current;
        if (selected == lastSelected)
        {
            return;
        }
        lastSelected = selected;

        if (selected == null || scrollRect == null || scrollRect.content == null || scrollRect.viewport == null
            || !selected.transform.IsChildOf(scrollRect.content))
        {
            return;
        }

        RectTransform viewport = scrollRect.viewport;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
        Rect view = viewport.rect;
        float shift = 0f;
        if (bounds.max.y > view.yMax)
        {
            shift = bounds.max.y - view.yMax;
        }
        else if (bounds.min.y < view.yMin)
        {
            shift = bounds.min.y - view.yMin;
        }

        if (shift != 0f)
        {
            scrollRect.StopMovement();
            scrollRect.content.anchoredPosition -= new Vector2(0f, shift);
        }
    }
}
