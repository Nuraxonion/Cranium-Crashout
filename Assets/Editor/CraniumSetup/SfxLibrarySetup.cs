using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Cranium Crashout > Setup SFX Library
///
/// - Creates Assets/Resources/SfxLibrary.asset if it doesn't exist, with one entry per SfxId and
///   starting values for volume, pitch, 3D, interval and skipped start.
/// - Fills empty clip slots from Assets/Audio/SFX by file name (see FileNames). Clips and values
///   already set are kept, so running it again never undoes tuning done in the Inspector.
/// - Sets the import settings of every clip in Assets/Audio/SFX: mono, decompress on load,
///   preloaded, Vorbis 70%, 44.1 kHz. Clips already set that way aren't reimported.
/// </summary>
public static class SfxLibrarySetup
{
    private const string SfxFolder = "Assets/Audio/SFX";
    private const string LibraryFolder = "Assets/Resources";
    private const string LibraryPath = LibraryFolder + "/SfxLibrary.asset";

    // File name without extension, per sound.
    private static readonly Dictionary<SfxId, string> FileNames = new Dictionary<SfxId, string>
    {
        { SfxId.Attack, "attack" },
        { SfxId.Block, "block" },
        { SfxId.Checkpoint, "checkpoint" },
        { SfxId.Crystal, "crystal" },
        { SfxId.Door, "door" },
        { SfxId.EnemyDeath, "enemydeath" },
        { SfxId.Spikes, "spikes" },
        { SfxId.EnemySwing, "swinging sword" },
        { SfxId.Footstep, "walkingingame" },
        { SfxId.PressurePlate, "plate" },
    };

    [MenuItem("Tools/Cranium Crashout/Setup SFX Library")]
    public static void Setup()
    {
        int reimported = ApplyImportSettings();

        SfxLibrary library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
        bool created = false;
        if (library == null)
        {
            if (!AssetDatabase.IsValidFolder(LibraryFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }
            library = ScriptableObject.CreateInstance<SfxLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
            created = true;
        }

        Undo.RecordObject(library, "Setup SFX Library");
        int added = 0;
        int filled = 0;
        var missing = new List<string>();
        foreach (SfxId id in System.Enum.GetValues(typeof(SfxId)))
        {
            SfxLibrary.Entry entry = library.Get(id);
            if (entry == null)
            {
                entry = DefaultEntry(id);
                library.entries.Add(entry);
                added++;
            }

            if (entry.clip == null)
            {
                AudioClip clip = FindClip(id);
                if (clip != null)
                {
                    entry.clip = clip;
                    filled++;
                }
                else
                {
                    missing.Add(id.ToString());
                }
            }
        }

        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        Selection.activeObject = library;

        string summary = $"Setup SFX Library: {(created ? "created" : "updated")} {LibraryPath}, {added} entries added, {filled} clips assigned, {reimported} clips reimported.";
        if (missing.Count > 0)
        {
            Debug.LogWarning(summary + " No clip found for: " + string.Join(", ", missing), library);
        }
        else
        {
            Debug.Log(summary, library);
        }
    }

    private static AudioClip FindClip(SfxId id)
    {
        if (!FileNames.TryGetValue(id, out string fileName))
        {
            return null;
        }
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), fileName, System.StringComparison.OrdinalIgnoreCase))
            {
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
        }
        return null;
    }

    // Starting values; tune them in the library's Inspector afterwards.
    private static SfxLibrary.Entry DefaultEntry(SfxId id)
    {
        var e = new SfxLibrary.Entry { id = id };
        switch (id)
        {
            case SfxId.Attack:
                e.volume = 0.8f; e.pitchVariation = 0.08f; e.minInterval = 0.05f;
                break;
            case SfxId.Block:
                e.volume = 0.9f; e.pitchVariation = 0.05f;
                break;
            case SfxId.Checkpoint:
                e.volume = 0.8f; e.pitchVariation = 0f;
                break;
            case SfxId.Crystal:
                e.volume = 0.8f; e.pitchVariation = 0.03f; e.skipStart = 0.35f;
                break;
            case SfxId.Door:
                e.volume = 0.9f; e.pitchVariation = 0.05f; e.spatial = true; e.maxDistance = 20f;
                break;
            case SfxId.EnemyDeath:
                e.volume = 0.9f; e.pitchVariation = 0.08f; e.spatial = true; e.maxDistance = 25f;
                break;
            case SfxId.Spikes:
                e.volume = 1f; e.pitchVariation = 0.08f; e.spatial = true; e.maxDistance = 20f;
                e.minInterval = 0.15f; e.skipStart = 0.18f;
                break;
            case SfxId.EnemySwing:
                e.volume = 0.8f; e.pitchVariation = 0.08f; e.spatial = true; e.maxDistance = 20f;
                break;
            case SfxId.Footstep:
                e.volume = 0.5f; e.pitchVariation = 0.05f;
                break;
            case SfxId.PressurePlate:
                e.volume = 0.9f; e.pitchVariation = 0.05f; e.spatial = true; e.maxDistance = 20f;
                break;
        }
        return e;
    }

    private static int ApplyImportSettings()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { SfxFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer))
            {
                continue;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool changed = !importer.forceToMono
                || settings.loadType != AudioClipLoadType.DecompressOnLoad
                || !settings.preloadAudioData
                || settings.compressionFormat != AudioCompressionFormat.Vorbis
                || !Mathf.Approximately(settings.quality, 0.7f)
                || settings.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate
                || settings.sampleRateOverride != 44100;
            if (!changed)
            {
                continue;
            }

            importer.forceToMono = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.preloadAudioData = true;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 44100;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            count++;
        }
        return count;
    }
}
