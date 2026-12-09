using System.Collections;
using UnityEngine;

/// <summary>
/// "Saving…" with a rolling skull in the bottom-right corner, shown for a moment after an
/// autosave (checkpoint, new game). Saves made in the pause menu show "Game saved" there instead.
/// Part of the persistent pause menu canvas, so it works in every level. Real time.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class SaveIndicator : MonoBehaviour
{
    [Tooltip("Rotates while visible (placeholder skull).")]
    [SerializeField] private RectTransform skull;
    [SerializeField] private float rollSpeed = -240f;
    [SerializeField, Min(0f)] private float fadeInTime = 0.2f;
    [SerializeField, Min(0f)] private float holdTime = 1.5f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.4f;

    private CanvasGroup group;
    private Coroutine routine;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    private void OnEnable()
    {
        SaveManager.Saved += OnSaved;
    }

    private void OnDisable()
    {
        SaveManager.Saved -= OnSaved;
        routine = null;
        if (group != null)
        {
            group.alpha = 0f;
        }
    }

    private void Update()
    {
        if (skull != null && group.alpha > 0f)
        {
            skull.Rotate(0f, 0f, rollSpeed * Time.unscaledDeltaTime);
        }
    }

    private void OnSaved(SaveData data)
    {
        if (PauseController.IsPausedNow)
        {
            return; // the pause menu shows "Game saved" itself
        }
        if (routine != null)
        {
            StopCoroutine(routine);
        }
        routine = StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        yield return UITween.Fade(group, 1f, fadeInTime);
        yield return new WaitForSecondsRealtime(holdTime);
        yield return UITween.Fade(group, 0f, fadeOutTime);
        routine = null;
    }
}
