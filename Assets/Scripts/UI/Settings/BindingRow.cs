using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One line of the controls list: action name, keyboard/mouse keys, controller buttons.
/// Read-only for now. It is a Selectable and keeps its <see cref="Action"/>, so it can become a
/// rebind button later without changing the list.
/// </summary>
[RequireComponent(typeof(Selectable))]
public class BindingRow : MonoBehaviour
{
    [SerializeField] private TMP_Text actionText;
    [SerializeField] private TMP_Text keyboardText;
    [SerializeField] private TMP_Text gamepadText;

    private const string NoBinding = "-";

    public InputAction Action { get; private set; }

    public Selectable Selectable => GetComponent<Selectable>();

    public void Set(InputAction action, string label)
    {
        Action = action;
        if (actionText != null)
        {
            actionText.text = label;
        }
        Refresh();
    }

    /// <summary>Re-reads the key names (e.g. after bindings changed).</summary>
    public void Refresh()
    {
        if (Action == null)
        {
            return;
        }
        if (keyboardText != null)
        {
            keyboardText.text = Display(GameInput.KeyboardMouseGroup);
        }
        if (gamepadText != null)
        {
            gamepadText.text = Display(GameInput.GamepadGroup);
        }
    }

    private string Display(string group)
    {
        // Composites (W/A/S/D) come out as one entry; several bindings are joined with " | ".
        string text = Action.GetBindingDisplayString(InputBinding.MaskByGroup(group));
        return string.IsNullOrEmpty(text) ? NoBinding : text;
    }
}
