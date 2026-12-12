using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Small box shown when a save is chosen in the Load Game list: Load, Rename, Delete, Cancel.
/// Each button closes the box first and then runs its action. A damaged save can only be deleted.
/// Back (Esc / B) counts as Cancel.
/// </summary>
[RequireComponent(typeof(MenuPanel))]
public class SaveSlotActions : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text detailsText;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button renameButton;
    [SerializeField] private Button deleteButton;
    [SerializeField] private Button cancelButton;

    private MenuPanel panel;
    private PanelNavigator navigator;
    private Action onLoad, onRename, onDelete;

    private void Awake()
    {
        panel = GetComponent<MenuPanel>();
        Listen(loadButton, () => Choose(onLoad));
        Listen(renameButton, () => Choose(onRename));
        Listen(deleteButton, () => Choose(onDelete));
        Listen(cancelButton, () => Choose(null));
    }

    /// <summary>Shows the box on top of the navigator's current panel.</summary>
    public void Show(PanelNavigator owner, string title, string details, bool readable, Action load, Action rename, Action delete)
    {
        if (panel == null)
        {
            panel = GetComponent<MenuPanel>();
        }
        navigator = owner;
        onLoad = load;
        onRename = rename;
        onDelete = delete;

        if (titleText != null)
        {
            titleText.text = title;
        }
        if (detailsText != null)
        {
            detailsText.text = details;
        }
        if (loadButton != null)
        {
            loadButton.interactable = readable;
        }
        if (renameButton != null)
        {
            renameButton.interactable = readable;
        }
        panel.FirstSelected = readable ? loadButton : deleteButton;
        navigator.OpenOverlay(panel);
    }

    private void Choose(Action action)
    {
        onLoad = onRename = onDelete = null;
        if (navigator != null)
        {
            navigator.Back();
        }
        action?.Invoke();
    }

    private static void Listen(Button button, UnityEngine.Events.UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }
}
