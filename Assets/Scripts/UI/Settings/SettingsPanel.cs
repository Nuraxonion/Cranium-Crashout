using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The settings screen (one prefab, used by the main menu and later the pause menu).
///
/// - Tabs switch with LB/RB (Q/E, Tab = next) or a click on the tab bar; the panel remembers
///   the last tab while the game runs.
/// - Rows change the settings live through <see cref="SettingsManager"/>; nothing else is
///   talked to, so the panel doesn't know which menu opened it.
/// - Saves when the panel closes (Back, Esc/B, or the whole menu closing).
/// - "Reset tab" resets only the shown tab's category.
///
/// Built by Tools > Cranium Crashout > Build Settings Panel (MenuPrefabBuilder).
/// </summary>
[RequireComponent(typeof(MenuPanel))]
public class SettingsPanel : MonoBehaviour
{
    [Tooltip("Pages in tab order. Each has its own SettingsTab component.")]
    [SerializeField] private List<SettingsTab> tabs = new List<SettingsTab>();
    [Tooltip("Tab bar buttons, same order as Tabs.")]
    [SerializeField] private List<TabButton> tabButtons = new List<TabButton>();
    [SerializeField] private Button resetButton;
    [SerializeField] private Button backButton;

    private MenuPanel panel;
    private CanvasGroup group;
    private PanelNavigator navigator;
    private int current;

    /// <summary>Index of the shown tab.</summary>
    public int CurrentTab => current;

    private void Awake()
    {
        panel = GetComponent<MenuPanel>();
        group = GetComponent<CanvasGroup>();
        panel.Opened += OnOpened;
        panel.Closed += OnClosed;

        for (int i = 0; i < tabButtons.Count; i++)
        {
            int index = i;
            if (tabButtons[i] == null)
            {
                continue;
            }
            tabButtons[i].Button.onClick.AddListener(() => ShowTab(index, select: true));
            if (i < tabs.Count && tabs[i] != null)
            {
                tabButtons[i].SetText(tabs[i].Title);
            }
        }

        if (resetButton != null)
        {
            resetButton.onClick.AddListener(ResetCurrentTab);
        }
        if (backButton != null)
        {
            backButton.onClick.AddListener(Back);
        }

        // Panel already open at scene start (unusual): set the tab up now.
        ShowTab(current, select: false);
    }

    private void OnDestroy()
    {
        if (panel != null)
        {
            panel.Opened -= OnOpened;
            panel.Closed -= OnClosed;
        }
    }

    private void Update()
    {
        // Only the panel on top reacts (not while closing or covered by a dialog).
        if (!panel.IsOpen || (group != null && !group.interactable) || tabs.Count < 2 || BindingRebinder.BlocksMenuInput)
        {
            return;
        }

        if (MenuInput.TabPrevious.WasPressedThisFrame())
        {
            ShowTab((current - 1 + tabs.Count) % tabs.Count, select: true);
            UISounds.PlayNavigate();
        }
        else if (MenuInput.TabNext.WasPressedThisFrame())
        {
            ShowTab((current + 1) % tabs.Count, select: true);
            UISounds.PlayNavigate();
        }
    }

    /// <summary>Shows a tab. <paramref name="select"/>: also select its first row.</summary>
    public void ShowTab(int index, bool select)
    {
        if (tabs.Count == 0)
        {
            return;
        }
        current = Mathf.Clamp(index, 0, tabs.Count - 1);

        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i] != null)
            {
                tabs[i].gameObject.SetActive(i == current);
            }
        }
        for (int i = 0; i < tabButtons.Count; i++)
        {
            if (tabButtons[i] != null)
            {
                tabButtons[i].SetActive(i == current);
            }
        }

        SettingsTab tab = tabs[current];
        LinkBottomButtons(tab != null ? tab.BottomSelectable : null);
        if (tab != null)
        {
            // The navigator selects this when the panel opens or when Back returns to it.
            panel.FirstSelected = tab.FirstSelected;
            if (select && tab.FirstSelected != null)
            {
                UISelection.Select(tab.FirstSelected.gameObject);
            }
        }
    }

    /// <summary>The "Reset tab" button, e.g. as the "down" target of a tab's last row.</summary>
    public Selectable ResetButton => resetButton;

    /// <summary>
    /// Fixed links for Reset/Back: left/right to each other, up to the tab's lowest row.
    /// Explicit because a scrolled list's hidden rows could otherwise be picked by position.
    /// </summary>
    private void LinkBottomButtons(Selectable up)
    {
        if (resetButton != null)
        {
            resetButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnRight = backButton,
            };
        }
        if (backButton != null)
        {
            backButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnLeft = resetButton,
            };
        }
    }

    /// <summary>Resets the shown tab's settings to their defaults (not saved until the panel closes).</summary>
    public void ResetCurrentTab()
    {
        if (SettingsManager.Instance != null && current < tabs.Count && tabs[current] != null)
        {
            SettingsManager.Instance.ResetCategory(tabs[current].Category);
        }
    }

    /// <summary>Closes the panel through whichever menu's navigator it sits in.</summary>
    public void Back()
    {
        if (navigator == null)
        {
            navigator = GetComponentInParent<PanelNavigator>(true);
        }
        if (navigator != null)
        {
            navigator.Back();
        }
        else
        {
            Debug.LogWarning("SettingsPanel: no PanelNavigator in the parents; can't go back.", this);
        }
    }

    private void OnOpened()
    {
        // Runs before the navigator selects FirstSelected.
        ShowTab(current, select: false);
    }

    private void OnClosed()
    {
        SettingsManager settings = SettingsManager.Instance;
        if (settings != null && settings.HasUnsavedChanges)
        {
            settings.Save();
            Debug.Log("Settings saved.");
        }
    }
}
