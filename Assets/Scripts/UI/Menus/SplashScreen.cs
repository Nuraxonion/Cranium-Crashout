using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

/// <summary>
/// First scene: the studio name fades in, holds, fades out, then the main menu loads.
/// Any key, mouse click or gamepad button skips ahead. The persistent systems already exist
/// at this point (see <see cref="Bootstrap"/>), so saved settings are applied before the menu.
/// </summary>
public class SplashScreen : MonoBehaviour
{
    [Tooltip("What fades: the studio name / logo.")]
    [SerializeField] private CanvasGroup content;

    [Header("Timing (seconds, real time)")]
    [SerializeField, Min(0f)] private float startDelay = 0.3f;
    [SerializeField, Min(0f)] private float fadeInTime = 1f;
    [SerializeField, Min(0f)] private float holdTime = 1.5f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.8f;
    [Tooltip("Fade-out time after a skip.")]
    [SerializeField, Min(0f)] private float skipFadeOutTime = 0.25f;
    [Tooltip("Input in the first moment is ignored, so a key still held from launching the game doesn't skip.")]
    [SerializeField, Min(0f)] private float ignoreInputTime = 0.2f;

    private IDisposable anyButtonListener;
    private Coroutine sequence;
    private float startTime;
    private bool skipping;
    private bool finished;

    private void OnEnable()
    {
        anyButtonListener = InputSystem.onAnyButtonPress.Call(_ => Skip());
    }

    private void OnDisable()
    {
        anyButtonListener?.Dispose();
        anyButtonListener = null;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        startTime = Time.unscaledTime;
        if (content != null)
        {
            content.alpha = 0f;
        }
        sequence = StartCoroutine(Sequence());
    }

    private IEnumerator Sequence()
    {
        yield return WaitReal(startDelay);
        yield return FadeContent(1f, fadeInTime);
        yield return WaitReal(holdTime);
        yield return FadeContent(0f, fadeOutTime);
        Finish();
    }

    private void Skip()
    {
        if (skipping || finished || Time.unscaledTime - startTime < ignoreInputTime)
        {
            return;
        }
        skipping = true;
        if (sequence != null)
        {
            StopCoroutine(sequence);
        }
        StartCoroutine(SkipRoutine());
    }

    private IEnumerator SkipRoutine()
    {
        yield return FadeContent(0f, skipFadeOutTime);
        Finish();
    }

    private void Finish()
    {
        if (finished)
        {
            return;
        }
        finished = true;

        if (SceneLoader.Instance != null)
        {
            // The splash is already black: switch directly, no loading screen.
            SceneLoader.Instance.Load(SceneNames.MainMenu, useLoadingScreen: false);
        }
        else
        {
            Debug.LogError("SplashScreen: no SceneLoader. Is Assets/Resources/Systems.prefab set up?");
        }
    }

    private IEnumerator FadeContent(float target, float duration)
    {
        if (content != null)
        {
            yield return UITween.Fade(content, target, duration);
        }
    }

    private static IEnumerator WaitReal(float seconds)
    {
        if (seconds > 0f)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }
    }
}
