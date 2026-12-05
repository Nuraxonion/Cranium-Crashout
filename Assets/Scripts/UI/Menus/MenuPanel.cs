using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One screen of a menu (button list, settings, credits, ...). Opened and closed by a
/// <see cref="PanelNavigator"/>. Fades with a CanvasGroup on unscaled time and is
/// deactivated while closed.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class MenuPanel : MonoBehaviour
{
    [Tooltip("Selected when the panel opens.")]
    [SerializeField] private Selectable firstSelected;
    [Tooltip("Fade time in seconds (real time). 0 = instant.")]
    [SerializeField, Min(0f)] private float fadeTime = 0.15f;

    private CanvasGroup group;
    private Coroutine fade;

    /// <summary>Raised when the panel starts to open.</summary>
    public event Action Opened;

    /// <summary>Raised when the panel starts to close (also when closed instantly).</summary>
    public event Action Closed;

    public bool IsOpen { get; private set; }

    public Selectable FirstSelected
    {
        get => firstSelected;
        set => firstSelected = value;
    }

    private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();

    private void Awake()
    {
        // Awake only runs once the object is active: a panel active at scene start is open.
        IsOpen = true;
    }

    /// <summary>Shows the panel. Does not change the selection (the navigator does that).</summary>
    public void Open(bool instant = false)
    {
        if (!gameObject.activeSelf)
        {
            // Hidden panels keep alpha 1 in the Editor; start the fade-in from invisible.
            Group.alpha = 0f;
        }
        IsOpen = true;
        gameObject.SetActive(true);
        Group.interactable = true;
        Group.blocksRaycasts = true;
        StartFade(1f, instant);
        Opened?.Invoke();
    }

    /// <summary>Hides the panel. It stops taking input immediately and deactivates after the fade.</summary>
    public void Close(bool instant = false)
    {
        bool wasOpen = IsOpen;
        IsOpen = false;
        Group.interactable = false;
        Group.blocksRaycasts = false;
        StartFade(0f, instant);
        if (wasOpen)
        {
            Closed?.Invoke();
        }
    }

    /// <summary>
    /// Keeps the panel visible but stops (or restores) input to it, e.g. while a dialog is
    /// open on top. Selectables inside respect this through the CanvasGroup.
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        Group.interactable = interactable;
        Group.blocksRaycasts = interactable;
    }

    /// <summary>Sets the open/closed state without animation or events (initial setup).</summary>
    public void SetOpenSilently(bool open)
    {
        IsOpen = open;
        StopFade();
        Group.alpha = open ? 1f : 0f;
        Group.interactable = open;
        Group.blocksRaycasts = open;
        gameObject.SetActive(open);
    }

    private void StartFade(float target, bool instant)
    {
        StopFade();
        if (instant || fadeTime <= 0f || !isActiveAndEnabled)
        {
            Group.alpha = target;
            if (target <= 0f)
            {
                gameObject.SetActive(false);
            }
            return;
        }
        fade = StartCoroutine(FadeRoutine(target));
    }

    private IEnumerator FadeRoutine(float target)
    {
        yield return UITween.Fade(Group, target, fadeTime);
        fade = null;
        if (target <= 0f)
        {
            gameObject.SetActive(false);
        }
    }

    private void StopFade()
    {
        if (fade != null)
        {
            StopCoroutine(fade);
            fade = null;
        }
    }
}
