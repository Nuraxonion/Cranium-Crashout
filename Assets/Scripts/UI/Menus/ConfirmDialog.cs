using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Are you sure?" box shown on top of a menu (the menu stays visible but inactive).
/// No is selected first, so a quick double press can't confirm by accident.
/// Back (Esc / B) counts as No.
/// </summary>
[RequireComponent(typeof(MenuPanel))]
public class ConfirmDialog : MonoBehaviour
{
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private Button yesButton;
    [SerializeField] private Button noButton;

    private MenuPanel panel;
    private PanelNavigator navigator;
    private Action onYes;

    private void Awake()
    {
        panel = GetComponent<MenuPanel>();
        if (yesButton != null)
        {
            yesButton.onClick.AddListener(Confirm);
        }
        if (noButton != null)
        {
            noButton.onClick.AddListener(Cancel);
        }
    }

    /// <summary>Shows the question on top of the navigator's current panel.</summary>
    public void Show(PanelNavigator owner, string message, Action yes)
    {
        if (panel == null)
        {
            panel = GetComponent<MenuPanel>();
        }
        navigator = owner;
        onYes = yes;
        if (messageText != null)
        {
            messageText.text = message;
        }
        if (noButton != null)
        {
            panel.FirstSelected = noButton;
        }
        navigator.OpenOverlay(panel);
    }

    private void Confirm()
    {
        Action action = onYes;
        onYes = null;
        if (navigator != null)
        {
            navigator.Back();
        }
        action?.Invoke();
    }

    private void Cancel()
    {
        onYes = null;
        if (navigator != null)
        {
            navigator.Back();
        }
    }
}
