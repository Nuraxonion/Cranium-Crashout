using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Short message that appears and fades out by itself, e.g. "Game saved" in the pause menu.
/// Real time, so it also works while the game is paused.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class SaveToast : MonoBehaviour
{
    [SerializeField] private TMP_Text text;
    [Tooltip("Seconds fully visible.")]
    [SerializeField, Min(0f)] private float holdTime = 1.2f;
    [Tooltip("Seconds to fade out.")]
    [SerializeField, Min(0f)] private float fadeTime = 0.4f;

    private CanvasGroup group;
    private Coroutine routine;

    private CanvasGroup Group => group != null ? group : group = GetComponent<CanvasGroup>();

    private void OnEnable()
    {
        HideNow();
    }

    private void OnDisable()
    {
        routine = null;
        HideNow();
    }

    public void Show(string message)
    {
        if (text != null)
        {
            text.text = message;
        }
        if (routine != null)
        {
            StopCoroutine(routine);
        }
        if (!isActiveAndEnabled)
        {
            return;
        }
        routine = StartCoroutine(ShowRoutine());
    }

    public void HideNow()
    {
        Group.alpha = 0f;
        Group.blocksRaycasts = false;
        Group.interactable = false;
    }

    private IEnumerator ShowRoutine()
    {
        Group.alpha = 1f;
        yield return new WaitForSecondsRealtime(holdTime);
        yield return UITween.Fade(Group, 0f, fadeTime);
        routine = null;
    }
}
