using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// One line of the controls list: action name, keyboard/mouse keys, controller buttons.
/// Click a column to change that key (<see cref="BindingRebinder"/>): with the mouse, the column
/// clicked; with Enter, the keyboard/mouse key; with gamepad A, the controller button.
/// Move, Look and Pause can't be changed; trying it shows "Can't be changed".
/// </summary>
[RequireComponent(typeof(Selectable))]
public class BindingRow : MonoBehaviour, ISubmitHandler, IPointerClickHandler
{
    [SerializeField] private TMP_Text actionText;
    [SerializeField] private TMP_Text keyboardText;
    [SerializeField] private TMP_Text gamepadText;

    private const string NoBinding = "-";
    private const float MessageSeconds = 2f;

    private Coroutine message;
    private TMP_Text messageColumn;   // shows a note; Refresh leaves it alone until the note ends
    private string promptGroup;       // the group being rebound right now, or null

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
        SetColumn(keyboardText, GameInput.KeyboardMouseGroup);
        SetColumn(gamepadText, GameInput.GamepadGroup);
    }

    private void SetColumn(TMP_Text column, string group)
    {
        if (column == null || column == messageColumn)
        {
            return;
        }
        if (group == promptGroup)
        {
            column.text = group == GameInput.GamepadGroup ? "Press a button… (Esc cancels)" : "Press a key… (Esc cancels)";
            return;
        }
        column.text = Display(group);
    }

    private void OnDisable()
    {
        BindingRebinder.Abort(this);
        promptGroup = null;
        StopMessage();
        Refresh();
    }

    // Enter / gamepad A on the selected row.
    public void OnSubmit(BaseEventData eventData)
    {
        Gamepad pad = Gamepad.current;
        bool fromGamepad = pad != null && pad.buttonSouth.wasPressedThisFrame;
        StartRebind(fromGamepad ? GameInput.GamepadGroup : GameInput.KeyboardMouseGroup);
    }

    // Mouse: the column under the pointer.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        StartRebind(IsOverGamepadColumn(eventData) ? GameInput.GamepadGroup : GameInput.KeyboardMouseGroup);
    }

    private void StartRebind(string group)
    {
        if (Action == null || BindingRebinder.BlocksMenuInput)
        {
            return;
        }
        TMP_Text column = TextFor(group);
        if (!BindingRebinder.CanRebind(Action, group))
        {
            ShowMessage(column, "Can't be changed");
            return;
        }
        StopMessage();
        if (!BindingRebinder.Begin(this, Action, group, (result, conflict) => OnRebindDone(group, result, conflict)))
        {
            return;
        }
        UISounds.PlaySubmit();
        promptGroup = group;
        Refresh();
    }

    private void OnRebindDone(string group, BindingRebinder.Result result, InputAction conflict)
    {
        promptGroup = null;
        Refresh();
        if (result == BindingRebinder.Result.Conflict && conflict != null)
        {
            ShowMessage(TextFor(group), "Already used by " + BindingListView.SplitWords(conflict.name));
        }
        else if (result == BindingRebinder.Result.Changed)
        {
            UISounds.PlaySubmit();
        }
        else if (result == BindingRebinder.Result.Cancelled)
        {
            UISounds.PlayBack();
        }
    }

    private bool IsOverGamepadColumn(PointerEventData eventData)
    {
        if (gamepadText == null)
        {
            return false;
        }
        RectTransform column = gamepadText.rectTransform;
        Camera eventCamera = eventData.pressEventCamera != null ? eventData.pressEventCamera : eventData.enterEventCamera;
        // Everything from the gamepad column's left edge to the right counts as that column.
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(column, eventData.position, eventCamera, out Vector2 local)
            && local.x >= column.rect.xMin;
    }

    private TMP_Text TextFor(string group) => group == GameInput.GamepadGroup ? gamepadText : keyboardText;

    // A short note in one column (unscaled time, so it also works in the pause menu), then the keys again.
    private void ShowMessage(TMP_Text column, string text)
    {
        StopMessage();
        if (column == null || !isActiveAndEnabled)
        {
            return;
        }
        message = StartCoroutine(MessageRoutine(column, text));
    }

    private IEnumerator MessageRoutine(TMP_Text column, string text)
    {
        messageColumn = column;
        column.text = text;
        yield return new WaitForSecondsRealtime(MessageSeconds);
        message = null;
        messageColumn = null;
        Refresh();
    }

    private void StopMessage()
    {
        if (message != null)
        {
            StopCoroutine(message);
            message = null;
        }
        messageColumn = null;
    }

    private string Display(string group)
    {
        // Switched off for this device (GameFeatures, e.g. head recall on the gamepad): show as unbound.
        if (GameFeatures.IsBindingHidden(Action.name, group))
        {
            return NoBinding;
        }
        // Composites (W/A/S/D) come out as one entry; several bindings are joined with " | ".
        string text = Action.GetBindingDisplayString(InputBinding.MaskByGroup(group));
        return string.IsNullOrEmpty(text) ? NoBinding : text;
    }
}
