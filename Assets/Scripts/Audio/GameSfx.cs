using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays the gameplay sound effects: <c>GameSfx.Play(SfxId.Door, transform.position)</c>.
///
/// - Clips and settings come from Assets/Resources/SfxLibrary.asset.
/// - A small pool of AudioSources is created on first use and kept across scenes. Every source
///   is sent to the mixer's SFX group here in code, so the Effects slider and the pause low-pass
///   work (sources created after a scene load aren't routed by AudioSettingsApplier).
/// - Nothing new plays while the game is paused or a scene is loading. Loading a scene stops
///   whatever is still playing.
/// - A missing library or clip is silent, never an error.
/// </summary>
public static class GameSfx
{
    private const string LibraryPath = "SfxLibrary"; // Resources/SfxLibrary.asset
    private const int PoolSize = 12;

    private static SfxLibrary library;
    private static bool triedLoading;
    private static readonly List<AudioSource> pool = new List<AudioSource>();
    private static readonly Dictionary<SfxId, float> lastPlayTime = new Dictionary<SfxId, float>();
    private static int nextSource;

    // Static state survives Play-mode restarts when domain reload is off, so clear it.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        library = null;
        triedLoading = false;
        pool.Clear();
        lastPlayTime.Clear();
        nextSource = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    /// <summary>Plays the sound once. Position is used by 3D sounds only.</summary>
    public static void Play(SfxId id, Vector3 position)
    {
        if (PauseController.IsPausedNow || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading))
        {
            return;
        }

        SfxLibrary.Entry entry = GetEntry(id);
        if (entry == null || entry.clip == null)
        {
            return;
        }

        float now = Time.unscaledTime;
        if (entry.minInterval > 0f && lastPlayTime.TryGetValue(id, out float last) && now - last < entry.minInterval)
        {
            return;
        }
        lastPlayTime[id] = now;

        AudioSource source = NextSource();
        if (source == null)
        {
            return;
        }

        source.outputAudioMixerGroup = SfxGroup();
        source.clip = entry.clip;
        source.volume = entry.volume;
        source.pitch = 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation);
        source.transform.position = position;
        source.spatialBlend = entry.spatial ? 1f : 0f;
        source.minDistance = entry.minDistance;
        source.maxDistance = Mathf.Max(entry.minDistance + 0.1f, entry.maxDistance);
        source.Play();
        // Set after Play: skips the silence at the start of the clip.
        if (entry.skipStart > 0f && entry.skipStart < entry.clip.length)
        {
            source.time = entry.skipStart;
        }
    }

    /// <summary>Plays the sound once, without a position (for 2D sounds).</summary>
    public static void Play(SfxId id) => Play(id, Vector3.zero);

    /// <summary>The library entry for this sound (clip and settings), or null. For looped sounds such as footsteps.</summary>
    public static SfxLibrary.Entry Entry(SfxId id) => GetEntry(id);

    private static SfxLibrary.Entry GetEntry(SfxId id)
    {
        if (!triedLoading)
        {
            triedLoading = true;
            library = Resources.Load<SfxLibrary>(LibraryPath);
            if (library == null)
            {
                Debug.LogWarning("GameSfx: no SfxLibrary in Resources. Run Tools > Cranium Crashout > Setup SFX Library. Gameplay sounds are silent until then.");
            }
        }
        return library != null ? library.Get(id) : null;
    }

    private static AudioMixerGroup SfxGroup()
    {
        return AudioSettingsApplier.Instance != null ? AudioSettingsApplier.Instance.SfxGroup : null;
    }

    // A free source, or (all busy) the one that started longest ago.
    private static AudioSource NextSource()
    {
        if (pool.Count == 0 || pool[0] == null)
        {
            CreatePool();
        }

        for (int i = 0; i < pool.Count; i++)
        {
            AudioSource source = pool[(nextSource + i) % pool.Count];
            if (!source.isPlaying)
            {
                nextSource = (nextSource + i + 1) % pool.Count;
                return source;
            }
        }

        AudioSource oldest = pool[nextSource];
        nextSource = (nextSource + 1) % pool.Count;
        oldest.Stop();
        return oldest;
    }

    private static void CreatePool()
    {
        pool.Clear();
        nextSource = 0;

        var root = new GameObject("GameSfx");
        Object.DontDestroyOnLoad(root);
        for (int i = 0; i < PoolSize; i++)
        {
            var child = new GameObject("Sfx " + i);
            child.transform.SetParent(root.transform, false);
            AudioSource source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
            source.outputAudioMixerGroup = SfxGroup();
            pool.Add(source);
        }

        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Sounds from the old scene (an enemy dying during the fade) stop with it.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
        {
            return;
        }
        foreach (AudioSource source in pool)
        {
            if (source != null)
            {
                source.Stop();
            }
        }
    }
}
