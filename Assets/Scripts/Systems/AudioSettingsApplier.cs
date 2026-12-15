using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Applies the audio settings to Assets/Audio/MainMixer.mixer and handles the pause sound.
///
/// - Volumes: slider 0–1 is converted to decibels (20·log10, so the slider feels even);
///   0 mutes (-80 dB). Written to the exposed mixer parameters below.
/// - Pause: <see cref="SetPaused"/> fades the music down and muffles the effects (low-pass)
///   on real time, so it also works at timeScale 0. Done here in code, not with mixer
///   snapshots: a snapshot can't move a parameter that is exposed and set from a script.
/// - Routing: every AudioSource in a newly loaded scene that has no Output group is sent to
///   the SFX group at runtime, so it follows the effects volume and the pause low-pass.
///   Scene files are not changed.
/// </summary>
public class AudioSettingsApplier : MonoBehaviour
{
    public static AudioSettingsApplier Instance { get; private set; }

    // Exposed parameter names in MainMixer. Must match the mixer exactly.
    public const string MasterParam = "MasterVolume";
    public const string MusicParam = "MusicVolume";
    public const string SfxParam = "SfxVolume";
    public const string SfxLowpassParam = "SfxLowpass";

    private const float MinDecibels = -80f;

    [SerializeField] private AudioMixer mixer;
    [Tooltip("AudioSources in loaded scenes without an Output group are routed here.")]
    [SerializeField] private AudioMixerGroup sfxGroup;

    [Header("Pause")]
    [Tooltip("Music is this many dB quieter while paused.")]
    [SerializeField] private float pausedMusicOffsetDb = -8f;
    [Tooltip("Effects low-pass cutoff while paused (Hz).")]
    [SerializeField] private float pausedLowpassHz = 800f;
    [Tooltip("Low-pass cutoff when not paused (Hz). 22000 = no audible filtering.")]
    [SerializeField] private float openLowpassHz = 22000f;
    [Tooltip("Seconds for the pause fade in and out (real time).")]
    [SerializeField, Min(0f)] private float pauseFadeTime = 0.3f;

    private float pauseAmount; // 0 = normal, 1 = fully paused sound
    private Coroutine pauseFade;
    private bool warnedNoMixer;

    /// <summary>True between SetPaused(true) and SetPaused(false).</summary>
    public bool IsPaused { get; private set; }

    /// <summary>The mixer's SFX group, for AudioSources created in code (see GameSfx).</summary>
    public AudioMixerGroup SfxGroup => sfxGroup;

    /// <summary>Slider value 0–1 to decibels. 0 (or less) = -80 dB (silent).</summary>
    public static float LinearToDecibels(float value)
    {
        if (value <= 0.0001f)
        {
            return MinDecibels;
        }
        return Mathf.Max(MinDecibels, 20f * Mathf.Log10(value));
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("AudioSettingsApplier: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;

        // The first scene loads after this (Systems is created before it), so it gets routed too.
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Mixer values can't be set in Awake (Unity ignores them there), so the first apply is in Start.
    private void Start()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.AudioChanged += Apply;
        }
        else
        {
            Debug.LogWarning("AudioSettingsApplier: no SettingsManager on Systems; using mixer defaults.");
        }
        Apply();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.AudioChanged -= Apply;
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Fades the pause sound in (music quieter, effects muffled) or back out.</summary>
    public void SetPaused(bool paused)
    {
        if (IsPaused == paused)
        {
            return;
        }
        IsPaused = paused;

        if (pauseFade != null)
        {
            StopCoroutine(pauseFade);
        }
        pauseFade = StartCoroutine(FadePause(paused ? 1f : 0f));
    }

    private IEnumerator FadePause(float target)
    {
        float start = pauseAmount;
        yield return UITween.Run(pauseFadeTime, t =>
        {
            pauseAmount = Mathf.Lerp(start, target, t);
            Apply();
        });
        pauseAmount = target;
        Apply();
        pauseFade = null;
    }

    /// <summary>Writes the current settings (and pause state) to the mixer.</summary>
    private void Apply()
    {
        if (mixer == null)
        {
            if (!warnedNoMixer)
            {
                warnedNoMixer = true;
                Debug.LogWarning("AudioSettingsApplier: no AudioMixer assigned on Systems. Volume settings do nothing.", this);
            }
            return;
        }

        SettingsManager settings = SettingsManager.Instance;
        float master = settings != null ? settings.MasterVolume : SettingsManager.Defaults.MasterVolume;
        float music = settings != null ? settings.MusicVolume : SettingsManager.Defaults.MusicVolume;
        float sfx = settings != null ? settings.SfxVolume : SettingsManager.Defaults.SfxVolume;

        SetParam(MasterParam, LinearToDecibels(master));
        SetParam(MusicParam, Mathf.Max(MinDecibels, LinearToDecibels(music) + pausedMusicOffsetDb * pauseAmount));
        SetParam(SfxParam, LinearToDecibels(sfx));

        // Interpolate the cutoff on a log scale so the muffling sounds even.
        float lowpass = openLowpassHz * Mathf.Pow(pausedLowpassHz / openLowpassHz, pauseAmount);
        SetParam(SfxLowpassParam, lowpass);
    }

    private void SetParam(string parameter, float value)
    {
        if (!mixer.SetFloat(parameter, value))
        {
            Debug.LogWarning($"AudioSettingsApplier: '{mixer.name}' has no exposed parameter '{parameter}'.", this);
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (sfxGroup == null)
        {
            return;
        }

        int routed = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true))
            {
                if (source.outputAudioMixerGroup == null)
                {
                    source.outputAudioMixerGroup = sfxGroup;
                    routed++;
                }
            }
        }

        if (routed > 0)
        {
            Debug.Log($"AudioSettingsApplier: routed {routed} AudioSource(s) without an Output group in '{scene.name}' to {sfxGroup.name}.");
        }
    }

    // ---------------------------------------------------------------- Test helpers
    // Right-click the component header in Play Mode.

    [ContextMenu("Test: Toggle paused sound")]
    private void TestTogglePaused()
    {
        SetPaused(!IsPaused);
        Debug.Log("AudioSettingsApplier: paused sound " + (IsPaused ? "ON" : "OFF"));
    }

    [ContextMenu("Test: Log mixer values")]
    private void TestLogMixer()
    {
        if (mixer == null)
        {
            Debug.Log("AudioSettingsApplier: no mixer assigned.");
            return;
        }
        Debug.Log($"Mixer: master {Get(MasterParam):0.0} dB, music {Get(MusicParam):0.0} dB, sfx {Get(SfxParam):0.0} dB, sfx low-pass {Get(SfxLowpassParam):0} Hz");
    }

    private float Get(string parameter)
    {
        return mixer.GetFloat(parameter, out float value) ? value : float.NaN;
    }

    // Domain reload is off: forget the instance between Play sessions.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
