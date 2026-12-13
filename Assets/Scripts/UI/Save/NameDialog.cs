using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Asks for a save name (Rename now, New Game later). The name may stay empty: the save then
/// shows its date and time. Keyboard: typing starts right away, Enter confirms. Gamepad: OK is
/// selected (no on-screen keyboard). Back (Esc / B) cancels.
/// </summary>
[RequireComponent(typeof(MenuPanel))]
public class NameDialog : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_InputField input;
    [SerializeField] private Button okButton;
    [SerializeField] private Button cancelButton;

    private MenuPanel panel;
    private PanelNavigator navigator;
    private Action<string> onOk;

    private void Awake()
    {
        panel = GetComponent<MenuPanel>();
        if (okButton != null)
        {
            okButton.onClick.AddListener(Confirm);
        }
        if (cancelButton != null)
        {
            cancelButton.onClick.AddListener(Cancel);
        }
        if (input != null)
        {
            input.characterLimit = SaveManager.MaxNameLength;
            input.onSubmit.AddListener(_ => Confirm());
        }
    }

    /// <summary>Shows the dialog on top of the navigator's current panel.</summary>
    public void Show(PanelNavigator owner, string title, string initialName, Action<string> ok)
    {
        if (panel == null)
        {
            panel = GetComponent<MenuPanel>();
        }
        navigator = owner;
        onOk = ok;
        if (titleText != null)
        {
            titleText.text = title;
        }

        bool typing = input != null && GameInput.CurrentScheme != InputScheme.Gamepad;
        if (input != null)
        {
            input.text = initialName ?? "";
        }
        panel.FirstSelected = typing ? input : okButton;
        navigator.OpenOverlay(panel);
        if (typing)
        {
            input.ActivateInputField();
        }
    }

    private void Confirm()
    {
        if (onOk == null)
        {
            return; // already closed (Enter can arrive twice)
        }
        Action<string> action = onOk;
        onOk = null;
        string name = input != null ? input.text : "";
        Close();
        action(name);
    }

    private void Cancel()
    {
        onOk = null;
        Close();
    }

    private void Close()
    {
        if (input != null)
        {
            input.DeactivateInputField();
        }
        if (navigator != null && navigator.Top == panel)
        {
            navigator.Back();
        }
    }

    private void OnDisable()
    {
        // Closed with Back (Esc / B): no answer.
        onOk = null;
    }
}
