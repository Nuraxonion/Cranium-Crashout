using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Load Game page (Assets/Prefabs/UI/LoadGameMenu.prefab, built by
/// Tools > Cranium Crashout > Build Load Game Menu). Used inside the pause menu and the main menu.
///
/// - A scrollable list of all 20 slots, newest save selected first; empty slots are greyed out.
/// - Choosing a save opens a box with Load / Rename / Delete / Cancel.
/// - Rename asks for a name (may be empty), Delete asks for confirmation, Load optionally too.
/// All panels go on the owner's <see cref="PanelNavigator"/>, so Back (Esc / B) works everywhere.
/// </summary>
public class LoadGameMenu : MonoBehaviour
{
    [SerializeField] private MenuPanel listPanel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private ScrollRect scroll;
    [Tooltip("Inactive row copied once per slot.")]
    [SerializeField] private SaveSlotRow rowTemplate;
    [SerializeField] private Button backButton;
    [SerializeField] private SaveSlotActions actions;
    [SerializeField] private NameDialog nameDialog;
    [SerializeField] private ConfirmDialog confirmDialog;

    [Tooltip("Ask before loading (pause menu: the running game is left).")]
    [SerializeField] private bool askBeforeLoading = true;

    [Header("Texts ({0} = save name)")]
    [SerializeField] private string loadQuestion = "Load \"{0}\"?\nUnsaved progress is lost.";
    [SerializeField] private string deleteQuestion = "Delete \"{0}\"?\nThis can't be undone.";
    [SerializeField] private string renameTitle = "Rename save";
    [SerializeField] private string loadTitle = "Load Game";
    [SerializeField] private string overwriteQuestion = "Overwrite \"{0}\"?\nThis save will be replaced.";

    [Tooltip("Space kept between a selected row and the list edge when scrolling to it.")]
    [SerializeField] private float scrollMargin = 12f;

    private readonly List<SaveSlotRow> rows = new List<SaveSlotRow>();
    private PanelNavigator navigator;
    private bool loading;
    private Action<int> pickHandler; // set = "choose a slot to overwrite" mode

    /// <summary>Raised when a save starts loading (the owner menu stops taking input).</summary>
    public event Action LoadStarted;

    public bool IsOpen => listPanel != null && listPanel.IsOpen;

    /// <summary>The name dialog, also used by the main menu for New Game.</summary>
    public NameDialog NameDialog => nameDialog;

    private void Awake()
    {
        if (backButton != null)
        {
            backButton.onClick.AddListener(() =>
            {
                if (navigator != null && navigator.Top == listPanel)
                {
                    navigator.Back();
                }
            });
        }
    }

    private void OnEnable()
    {
        SaveManager.SlotsChanged += OnSlotsChanged;
    }

    private void OnDisable()
    {
        SaveManager.SlotsChanged -= OnSlotsChanged;
    }

    /// <summary>Opens the page in place of the navigator's current panel.</summary>
    public void Show(PanelNavigator owner) => Open(owner, loadTitle, null);

    /// <summary>
    /// Same list, but choosing a save asks "Overwrite?" and then calls <paramref name="picked"/> with
    /// its slot (New Game when all slots are full). No action box.
    /// </summary>
    public void ShowPicker(PanelNavigator owner, string title, Action<int> picked) => Open(owner, title, picked);

    private void Open(PanelNavigator owner, string title, Action<int> picked)
    {
        if (owner == null || listPanel == null || SaveManager.Instance == null)
        {
            return;
        }
        navigator = owner;
        loading = false;
        pickHandler = picked;
        if (titleText != null)
        {
            titleText.text = title;
        }
        listPanel.SetInteractable(true);
        Refresh();
        if (scroll != null && scroll.content != null)
        {
            // Back to the top; selecting the first row scrolls to it if needed.
            scroll.content.anchoredPosition = new Vector2(scroll.content.anchoredPosition.x, 0f);
        }

        SaveSlotRow first = NewestRow();
        listPanel.FirstSelected = first != null ? first.Button : backButton;
        navigator.Open(listPanel);
    }

    // ------------------------------------------------------------------ List

    private void Refresh()
    {
        CreateRows();
        foreach (SaveSlotRow row in rows)
        {
            SaveFileStore.TryRead(row.Slot, out SaveData data, out bool damaged);
            row.Show(data, damaged);
        }
        LinkNavigation();
    }

    private void CreateRows()
    {
        if (rows.Count > 0 || rowTemplate == null)
        {
            return;
        }
        rowTemplate.gameObject.SetActive(false);
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            SaveSlotRow row = Instantiate(rowTemplate, rowTemplate.transform.parent);
            row.name = "Slot" + slot.ToString("00");
            row.gameObject.SetActive(true);
            row.Init(this, slot);
            rows.Add(row);
        }
    }

    // Up/down only between usable rows, then down to Back.
    private void LinkNavigation()
    {
        var usable = new List<Selectable>();
        foreach (SaveSlotRow row in rows)
        {
            if (row.Button.interactable)
            {
                usable.Add(row.Button);
            }
        }
        if (backButton != null)
        {
            usable.Add(backButton);
        }
        foreach (SaveSlotRow row in rows)
        {
            if (!row.Button.interactable)
            {
                row.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            }
        }
        for (int i = 0; i < usable.Count; i++)
        {
            usable[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? usable[i - 1] : null,
                selectOnDown = i < usable.Count - 1 ? usable[i + 1] : null,
            };
        }
    }

    private SaveSlotRow NewestRow()
    {
        SaveSlotRow newest = null;
        SaveSlotRow firstUsable = null;
        foreach (SaveSlotRow row in rows)
        {
            if (!row.Button.interactable)
            {
                continue;
            }
            if (firstUsable == null)
            {
                firstUsable = row;
            }
            if (row.Data != null && (newest == null || row.Data.SavedAtLocal > newest.Data.SavedAtLocal))
            {
                newest = row;
            }
        }
        return newest != null ? newest : firstUsable;
    }

    private SaveSlotRow RowFor(int slot)
    {
        return slot >= 1 && slot <= rows.Count ? rows[slot - 1] : null;
    }

    private void OnSlotsChanged()
    {
        if (rows.Count > 0 && IsOpen)
        {
            Refresh();
        }
    }

    /// <summary>Scrolls the list so the row is fully visible (keyboard / gamepad selection).</summary>
    public void ScrollTo(RectTransform row)
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null)
        {
            return;
        }
        Canvas.ForceUpdateCanvases();
        RectTransform viewport = scroll.viewport;
        var corners = new Vector3[4];
        row.GetWorldCorners(corners);
        float rowBottom = viewport.InverseTransformPoint(corners[0]).y;
        float rowTop = viewport.InverseTransformPoint(corners[1]).y;
        Rect view = viewport.rect;

        float shift = 0f;
        if (rowTop > view.yMax - scrollMargin)
        {
            shift = rowTop - (view.yMax - scrollMargin);
        }
        else if (rowBottom < view.yMin + scrollMargin)
        {
            shift = rowBottom - (view.yMin + scrollMargin);
        }
        if (Mathf.Abs(shift) > 0.5f)
        {
            scroll.StopMovement();
            scroll.content.anchoredPosition -= new Vector2(0f, shift);
            // ScrollRect clamps the position on its next update.
        }
    }

    // ------------------------------------------------------------------ Actions

    internal void OnRowClicked(SaveSlotRow row)
    {
        if (loading || navigator == null || row.IsEmpty || (actions == null && pickHandler == null))
        {
            return;
        }
        int slot = row.Slot;
        string title = row.Data != null ? row.Data.DisplayTitle : "Damaged save";
        if (pickHandler != null)
        {
            Action<int> picked = pickHandler;
            if (confirmDialog != null)
            {
                confirmDialog.Show(navigator, string.Format(overwriteQuestion, title), () => picked(slot));
            }
            else
            {
                picked(slot);
            }
            return;
        }
        string details = row.Data != null ? SaveSlotRow.Details(row.Data) : "Slot " + slot.ToString("00");
        actions.Show(navigator, title, details, row.Data != null,
            () => AskLoad(slot, title),
            () => AskRename(slot),
            () => AskDelete(slot, title));
    }

    private void AskLoad(int slot, string title)
    {
        if (askBeforeLoading && confirmDialog != null)
        {
            confirmDialog.Show(navigator, string.Format(loadQuestion, title), () => Load(slot));
        }
        else
        {
            Load(slot);
        }
    }

    private void Load(int slot)
    {
        if (loading || SaveManager.Instance == null)
        {
            return;
        }
        // No more input while the loading screen fades in over the menu.
        listPanel.SetInteractable(false);
        loading = SaveManager.Instance.Load(slot);
        if (loading)
        {
            LoadStarted?.Invoke();
        }
        else
        {
            listPanel.SetInteractable(true);
        }
    }

    private void AskRename(int slot)
    {
        SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Read(slot) : null;
        if (data == null || nameDialog == null)
        {
            return;
        }
        nameDialog.Show(navigator, renameTitle, data.name, newName =>
        {
            if (SaveManager.Instance != null && !SaveManager.Instance.Rename(slot, newName))
            {
                Debug.LogWarning($"LoadGameMenu: renaming slot {slot} failed.");
            }
        });
    }

    private void AskDelete(int slot, string title)
    {
        if (confirmDialog == null)
        {
            return;
        }
        confirmDialog.Show(navigator, string.Format(deleteQuestion, title), () => Delete(slot));
    }

    private void Delete(int slot)
    {
        if (SaveManager.Instance == null || !SaveManager.Instance.Delete(slot))
        {
            Debug.LogWarning($"LoadGameMenu: deleting slot {slot} failed.");
            return;
        }
        // The deleted row can't be selected any more: move to the nearest usable one.
        SelectNear(slot);
    }

    private void SelectNear(int slot)
    {
        for (int distance = 1; distance <= rows.Count; distance++)
        {
            foreach (int candidate in new[] { slot + distance, slot - distance })
            {
                SaveSlotRow row = RowFor(candidate);
                if (row != null && row.Button.interactable)
                {
                    UISelection.Select(row.gameObject);
                    return;
                }
            }
        }
        if (backButton != null)
        {
            UISelection.Select(backButton.gameObject);
        }
    }
}
