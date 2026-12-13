using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Small tween helpers for menus. Everything runs on unscaled time, so it keeps working
/// while the game is paused (Time.timeScale = 0). Start them with StartCoroutine.
/// </summary>
public static class UITween
{
    /// <summary>
    /// Calls <paramref name="step"/> with an eased 0..1 value over <paramref name="duration"/>
    /// seconds of real time, ending exactly at 1. Duration 0 or less jumps straight to 1.
    /// </summary>
    public static IEnumerator Run(float duration, Action<float> step)
    {
        if (duration > 0f)
        {
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                step(EaseOut(time / duration));
                yield return null;
            }
        }
        step(1f);
    }

    /// <summary>Fades a CanvasGroup's alpha to <paramref name="target"/> over real time.</summary>
    public static IEnumerator Fade(CanvasGroup group, float target, float duration)
    {
        float start = group.alpha;
        yield return Run(duration, t => group.alpha = Mathf.Lerp(start, target, t));
    }

    /// <summary>Quadratic ease-out: fast start, soft landing.</summary>
    public static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    /// <summary>
    /// Moves a value toward <paramref name="target"/> at a rate that covers the full 0..1 range
    /// in <paramref name="duration"/> seconds of real time. For per-frame state animation.
    /// </summary>
    public static float StepToward(float current, float target, float duration)
    {
        return duration > 0f
            ? Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / duration)
            : target;
    }
}
