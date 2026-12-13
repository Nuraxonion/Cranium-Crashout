using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A gamepad-friendly left/right picker ("&lt;  Medium  &gt;") used instead of a Dropdown.
/// Left/right change the value, up/down move to the next row as usual. Submit (Enter / A) or a
/// click on the row steps forward; a click on the left arrow steps back. Wraps around.
/// </summary>
public class OptionSelector : Selectable, IPointerClickHandler, ISubmitHandler
{
    [SerializeField] private TMP_Text valueText;
    [Tooltip("Clicking this graphic steps back. Must be a Raycast Target.")]
    [SerializeField] private Graphic previousArrow;
    [Tooltip("Clicking this graphic steps forward. Must be a Raycast Target.")]
    [SerializeField] private Graphic nextArrow;

    private string[] options = Array.Empty<string>();

    /// <summary>Index of the shown option.</summary>
    public int Index { get; private set; }

    /// <summary>Raised when the player changes the value (not by SetIndexWithoutNotify).</summary>
    public event Action<int> ValueChanged;

    public void SetOptions(string[] newOptions)
    {
        options = newOptions ?? Array.Empty<string>();
        SetIndexWithoutNotify(Index);
    }

    public void SetIndexWithoutNotify(int index)
    {
        Index = options.Length == 0 ? 0 : Mathf.Clamp(index, 0, options.Length - 1);
        if (valueText != null)
        {
            valueText.text = options.Length > 0 ? options[Index] : "";
        }
    }

    /// <summary>Moves by <paramref name="direction"/> (-1 or +1), wrapping around.</summary>
    public void Step(int direction)
    {
        if (!IsInteractable() || options.Length < 2)
        {
            return;
        }
        int next = (Index + direction + options.Length) % options.Length;
        SetIndexWithoutNotify(next);
        UISounds.PlayNavigate();
        ValueChanged?.Invoke(Index);
    }

    public override void OnMove(AxisEventData eventData)
    {
        switch (eventData.moveDir)
        {
            case MoveDirection.Left:
                Step(-1);
                eventData.Use();
                break;
            case MoveDirection.Right:
                Step(1);
                eventData.Use();
                break;
            default:
                base.OnMove(eventData);
                break;
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }
        GameObject hit = eventData.pointerPressRaycast.gameObject;
        bool back = previousArrow != null && hit != null && hit.transform.IsChildOf(previousArrow.transform);
        Step(back ? -1 : 1);
    }

    public void OnSubmit(BaseEventData eventData)
    {
        Step(1);
    }
}
