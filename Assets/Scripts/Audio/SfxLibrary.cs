using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The clips and settings for every <see cref="SfxId"/>. There is one asset, at
/// Assets/Resources/SfxLibrary.asset, created and filled by
/// Tools > Cranium Crashout > Setup SFX Library. Tune the values in its Inspector.
/// </summary>
[CreateAssetMenu(fileName = "SfxLibrary", menuName = "Cranium Crashout/SFX Library")]
public class SfxLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public SfxId id;

        [Tooltip("Empty = this sound is silent.")]
        public AudioClip clip;

        [Range(0f, 1f)] public float volume = 0.8f;

        [Tooltip("Random pitch change per play, plus or minus (0.05 = 95% to 105%).")]
        [Range(0f, 0.3f)] public float pitchVariation = 0.05f;

        [Tooltip("On: comes from where it happens and gets quieter with distance. Off: same volume everywhere (player feedback).")]
        public bool spatial;

        [Tooltip("3D only: full volume up to this distance (m).")]
        [Min(0f)] public float minDistance = 2f;

        [Tooltip("3D only: silent from this distance on (m).")]
        [Min(0.1f)] public float maxDistance = 25f;

        [Tooltip("This sound doesn't play again within this many seconds (stops stacking, e.g. a row of spikes).")]
        [Min(0f)] public float minInterval = 0f;

        [Tooltip("Seconds cut from the start of the clip (silence before the sound).")]
        [Min(0f)] public float skipStart = 0f;
    }

    public List<Entry> entries = new List<Entry>();

    /// <summary>The entry for this id, or null if there is none.</summary>
    public Entry Get(SfxId id)
    {
        foreach (Entry entry in entries)
        {
            if (entry != null && entry.id == id)
            {
                return entry;
            }
        }
        return null;
    }
}
