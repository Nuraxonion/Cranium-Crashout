using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A Slider that fills a whole settings row. Left/right (keys, D-pad, stick) change the value in
/// 10% steps, as with any Slider. The mouse only drags when pressed on the track; a click on
/// the row's label just selects the row instead of jumping the value to 0.
///
/// The track is the child of this object that contains the handle (or the fill).
/// </summary>
public class SettingsSlider : Slider
{
    private bool dragFromTrack;

    public override void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        RectTransform track = FindTrack();
        dragFromTrack = track == null
            || RectTransformUtility.RectangleContainsScreenPoint(track, eventData.position, eventData.pressEventCamera);

        if (dragFromTrack)
        {
            base.OnPointerDown(eventData);
        }
        else if (IsInteractable())
        {
            UISelection.Select(gameObject, silent: true);
        }
    }

    public override void OnDrag(PointerEventData eventData)
    {
        if (dragFromTrack)
        {
            base.OnDrag(eventData);
        }
    }

    /// <summary>The direct child of this slider that holds the handle or fill.</summary>
    private RectTransform FindTrack()
    {
        Transform part = handleRect != null ? handleRect : fillRect;
        while (part != null && part.parent != transform)
        {
            part = part.parent;
        }
        return part as RectTransform;
    }
}
