using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Black loading screen: a random tip in the centre, a rolling skull with a thin progress bar
/// bottom right. Part of the persistent Systems object; driven by <see cref="SceneLoader"/>.
/// Everything runs on unscaled time. While visible it blocks clicks to the scene below.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class LoadingScreen : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private TMP_Text tipText;
    [Tooltip("The rolling skull (placeholder: any image).")]
    [SerializeField] private RectTransform skull;
    [Tooltip("Bar that grows from left to right. Its pivot X must be 0.")]
    [SerializeField] private RectTransform progressFill;

    [Header("Content")]
    [SerializeField] private TipsData tips;

    [Header("Animation (real time)")]
    [SerializeField, Min(0f)] private float fadeTime = 0.35f;
    [Tooltip("Skull rotation in degrees per second. Negative rolls to the right.")]
    [SerializeField] private float rollSpeed = -240f;
    [Tooltip("How quickly the bar catches up with the real progress (per second).")]
    [SerializeField, Min(0.1f)] private float progressSmoothing = 6f;

    private CanvasGroup group;
    private Canvas canvas;
    private float targetProgress;
    private float shownProgress;
    private string lastTip;

    /// <summary>True while the screen covers anything (fading in, shown or fading out).</summary>
    public bool IsVisible { get; private set; }

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        canvas = GetComponent<Canvas>();
        SetVisibleImmediate(false);
    }

    private void Update()
    {
        if (!IsVisible)
        {
            return;
        }

        if (skull != null)
        {
            skull.Rotate(0f, 0f, rollSpeed * Time.unscaledDeltaTime);
        }

        shownProgress = Mathf.MoveTowards(shownProgress, targetProgress, progressSmoothing * Time.unscaledDeltaTime);
        ApplyProgress();
    }

    /// <summary>Picks a new tip, resets the bar and fades the screen in.</summary>
    public IEnumerator Show()
    {
        if (tipText != null)
        {
            lastTip = tips != null ? tips.GetRandom(lastTip) : string.Empty;
            tipText.text = lastTip;
        }
        targetProgress = 0f;
        shownProgress = 0f;
        ApplyProgress();

        IsVisible = true;
        if (canvas != null)
        {
            canvas.enabled = true;
        }
        group.blocksRaycasts = true;
        yield return UITween.Fade(group, 1f, fadeTime);
    }

    /// <summary>Fades the screen out, revealing the new scene.</summary>
    public IEnumerator Hide()
    {
        targetProgress = 1f;
        yield return UITween.Fade(group, 0f, fadeTime);
        SetVisibleImmediate(false);
    }

    /// <summary>Progress 0..1. The bar moves there smoothly.</summary>
    public void SetProgress(float progress)
    {
        targetProgress = Mathf.Clamp01(progress);
    }

    /// <summary>True once the bar has visibly reached the last value set.</summary>
    public bool ProgressShown => Mathf.Approximately(shownProgress, targetProgress);

    private void SetVisibleImmediate(bool visible)
    {
        IsVisible = visible;
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
        group.interactable = false;
        if (canvas != null)
        {
            // Don't render (or raycast) an invisible full-screen canvas.
            canvas.enabled = visible;
        }
    }

    private void ApplyProgress()
    {
        if (progressFill != null)
        {
            progressFill.localScale = new Vector3(shownProgress, 1f, 1f);
        }
    }
}
