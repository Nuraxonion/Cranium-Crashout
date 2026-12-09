using System.Collections;
using UnityEngine;

/// <summary>
/// Main menu music. Fades in when the menu starts and fades out as soon as a scene load starts
/// (Start button), so the music doesn't cut off under the loading screen. No clip = silent.
/// The AudioSource's Output should be the Music group of MainMixer, so the Music volume applies.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    [SerializeField, Min(0f)] private float fadeInTime = 1.5f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.8f;

    private AudioSource source;
    private float targetVolume;
    private Coroutine fade;
    private SceneLoader subscribedLoader;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        targetVolume = source.volume;
        source.loop = true;
        source.playOnAwake = false;
    }

    private void Start()
    {
        subscribedLoader = SceneLoader.Instance;
        if (subscribedLoader != null)
        {
            subscribedLoader.LoadStarted += OnLoadStarted;
        }

        if (source.clip == null)
        {
            return;
        }
        source.volume = fadeInTime > 0f ? 0f : targetVolume;
        source.Play();
        FadeTo(targetVolume, fadeInTime, stopAtEnd: false);
    }

    private void OnDestroy()
    {
        if (subscribedLoader != null)
        {
            subscribedLoader.LoadStarted -= OnLoadStarted;
        }
    }

    private void OnLoadStarted(string sceneName)
    {
        if (source.isPlaying)
        {
            FadeTo(0f, fadeOutTime, stopAtEnd: true);
        }
    }

    private void FadeTo(float volume, float duration, bool stopAtEnd)
    {
        if (fade != null)
        {
            StopCoroutine(fade);
        }
        fade = StartCoroutine(FadeRoutine(volume, duration, stopAtEnd));
    }

    private IEnumerator FadeRoutine(float volume, float duration, bool stopAtEnd)
    {
        float start = source.volume;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            source.volume = Mathf.Lerp(start, volume, t / duration);
            yield return null;
        }
        source.volume = volume;
        if (stopAtEnd)
        {
            source.Stop();
        }
        fade = null;
    }
}
