using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A full-screen colour overlay for fading to black and back (used by RespawnManager).
/// It builds its own canvas at runtime with <see cref="Create"/>, so no scene setup is needed.
/// The overlay is a normal scene object: a scene reload destroys it, and the new
/// RespawnManager creates a fresh one, so there are never two.
/// </summary>
public class ScreenFade : MonoBehaviour
{
    // Above the HUD: PlayerHealthBar uses 10 and ControlsOverlay 20 by default.
    const int SortingOrder = 100;

    private Canvas canvas;
    private Image image;

    /// <summary>0 = fully clear, 1 = fully covered.</summary>
    public float Alpha => image != null ? image.color.a : 0f;

    /// <summary>Builds the overlay canvas and returns it, fully clear.</summary>
    public static ScreenFade Create(Color color)
    {
        // Own root object: as a child of the player it would move and deactivate with it.
        GameObject root = new GameObject("ScreenFade (runtime UI)");

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        // No GraphicRaycaster: the overlay never catches clicks.

        // An Image stretched over the whole screen.
        GameObject imageObject = new GameObject("Overlay", typeof(RectTransform));
        imageObject.transform.SetParent(root.transform, false);
        RectTransform rect = (RectTransform)imageObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = imageObject.AddComponent<Image>();
        image.raycastTarget = false;

        ScreenFade fade = root.AddComponent<ScreenFade>();
        fade.canvas = canvas;
        fade.image = image;
        fade.SetColor(color);
        fade.SetAlpha(0f);
        return fade;
    }

    /// <summary>Changes the colour, keeping the current alpha.</summary>
    public void SetColor(Color color)
    {
        if (image == null) return;
        color.a = Alpha;
        image.color = color;
    }

    public void SetAlpha(float alpha)
    {
        // Destroyed mid-fade (e.g. scene change): a running fade just stops having an effect.
        if (image == null || canvas == null) return;

        Color color = image.color;
        color.a = Mathf.Clamp01(alpha);
        image.color = color;

        // A fully clear overlay is switched off, so it costs nothing while unused.
        canvas.enabled = color.a > 0f;
    }

    /// <summary>Removes the overlay at once.</summary>
    public void Clear()
    {
        SetAlpha(0f);
    }

    /// <summary>
    /// Fades from the CURRENT alpha to <paramref name="targetAlpha"/> over
    /// <paramref name="duration"/> seconds. Starting from the current value means an
    /// interrupted fade continues smoothly instead of jumping. Use with yield return.
    /// </summary>
    public IEnumerator FadeTo(float targetAlpha, float duration)
    {
        float startAlpha = Alpha;

        if (duration <= 0f)
        {
            SetAlpha(targetAlpha);
            yield break;
        }

        // Scaled time, like the respawn delay and the invulnerability: a pause
        // (Time.timeScale = 0) freezes the whole respawn in one consistent state.
        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            SetAlpha(Mathf.Lerp(startAlpha, targetAlpha, time / duration));
            yield return null;
        }

        SetAlpha(targetAlpha);
    }
}
