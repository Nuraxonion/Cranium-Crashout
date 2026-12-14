using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Look and sound of every menu button. Put it next to a Button (Transition: None).
///
/// Selected = a skull icon fades in left of the label, the label slides right and turns
/// torch-amber, and the navigate sound plays. Hovering with the mouse selects the button,
/// so mouse, keyboard and gamepad always share one highlight. Animations use unscaled time
/// and work while paused.
/// </summary>
[RequireComponent(typeof(Selectable))]
public class MenuButton : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [Header("Parts")]
    [SerializeField] private TMP_Text label;
    [Tooltip("The skull left of the label. Hidden when not selected.")]
    [SerializeField] private Graphic skull;

    [Header("Look")]
    [SerializeField] private Color normalColor = new Color(0.78f, 0.75f, 0.70f, 1f);
    [Tooltip("Torch amber.")]
    [SerializeField] private Color selectedColor = new Color(1f, 0.69f, 0.28f, 1f);
    [SerializeField] private Color disabledColor = new Color(0.4f, 0.38f, 0.36f, 1f);
    [Tooltip("How far the label moves right when selected (reference pixels).")]
    [SerializeField] private float slideDistance = 8f;
    [Tooltip("Seconds for the select/deselect animation (real time).")]
    [SerializeField, Min(0f)] private float animationTime = 0.12f;

    [Header("Sounds (optional, empty = UISounds default)")]
    [SerializeField] private AudioClip navigateSound;
    [SerializeField] private AudioClip submitSound;

    private Selectable selectable;
    private RectTransform labelRect;
    private Vector2 labelRestPosition;
    private bool selected;
    private float amount; // 0 = normal, 1 = fully selected
    private bool lastInteractable = true;

    private bool IsInteractable => selectable == null || selectable.IsInteractable();

    /// <summary>The label, so menus can set the text from code.</summary>
    public TMP_Text Label => label;

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        if (label != null)
        {
            labelRect = label.rectTransform;
            labelRestPosition = labelRect.anchoredPosition;
        }

        if (selectable is Button button)
        {
            button.onClick.AddListener(PlaySubmitSound);
        }
    }

    private void OnEnable()
    {
        // A panel may be shown with this button already selected (or not): start in the right state.
        selected = UISelection.Current == gameObject;
        amount = selected ? 1f : 0f;
        Apply();
    }

    private void Update()
    {
        float target = selected ? 1f : 0f;
        bool interactable = IsInteractable;
        if (!Mathf.Approximately(amount, target) || interactable != lastInteractable)
        {
            amount = UITween.StepToward(amount, target, animationTime);
            Apply();
        }
    }

    public void OnSelect(BaseEventData eventData)
    {
        selected = true;
        if (!UISelection.IsSilent)
        {
            UISounds.PlayNavigate(navigateSound);
        }
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (IsInteractable)
        {
            UISelection.Select(gameObject, silent: false);
        }
    }

    private void PlaySubmitSound()
    {
        UISounds.PlaySubmit(submitSound);
    }

    private void Apply()
    {
        float eased = UITween.EaseOut(amount);
        bool interactable = IsInteractable;
        lastInteractable = interactable;

        if (label != null)
        {
            label.color = interactable ? Color.Lerp(normalColor, selectedColor, eased) : disabledColor;
            labelRect.anchoredPosition = labelRestPosition + new Vector2(slideDistance * eased, 0f);
        }

        if (skull != null)
        {
            Color c = skull.color;
            c.a = eased;
            skull.color = c;
        }
    }

    private void OnDestroy()
    {
        if (selectable is Button button)
        {
            button.onClick.RemoveListener(PlaySubmitSound);
        }
    }
}
