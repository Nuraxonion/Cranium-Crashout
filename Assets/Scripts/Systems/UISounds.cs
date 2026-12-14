using UnityEngine;

/// <summary>
/// Plays menu sounds through one 2D AudioSource on the persistent Systems object.
/// Every clip is optional: an empty clip (or no UISounds at all) is silent, never an error.
/// Menu components call the static methods; they can pass their own clip to override the default.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class UISounds : MonoBehaviour
{
    public static UISounds Instance { get; private set; }

    [Header("Default clips (all optional)")]
    [Tooltip("Selection moved to another button or row.")]
    [SerializeField] private AudioClip navigateClip;
    [Tooltip("A button was pressed.")]
    [SerializeField] private AudioClip submitClip;
    [Tooltip("Back / close.")]
    [SerializeField] private AudioClip backClip;

    private AudioSource source;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("UISounds: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;

        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        // Menu sounds must keep working while the game is paused.
        source.ignoreListenerPause = true;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Plays the clip once. Does nothing if the clip is null.</summary>
    public static void Play(AudioClip clip)
    {
        if (clip == null || Instance == null || Instance.source == null)
        {
            return;
        }
        Instance.source.PlayOneShot(clip);
    }

    /// <summary>Plays the override if set, else the default navigate clip.</summary>
    public static void PlayNavigate(AudioClip overrideClip = null) => Play(overrideClip != null ? overrideClip : Default(i => i.navigateClip));

    /// <summary>Plays the override if set, else the default submit clip.</summary>
    public static void PlaySubmit(AudioClip overrideClip = null) => Play(overrideClip != null ? overrideClip : Default(i => i.submitClip));

    /// <summary>Plays the override if set, else the default back clip.</summary>
    public static void PlayBack(AudioClip overrideClip = null) => Play(overrideClip != null ? overrideClip : Default(i => i.backClip));

    // Explicit null check: "?." would skip Unity's destroyed-object check.
    private static AudioClip Default(System.Func<UISounds, AudioClip> pick)
    {
        return Instance != null ? pick(Instance) : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
