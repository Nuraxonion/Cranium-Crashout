using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Credits content, editable in the Inspector (Assets/ScriptableObject/UI/CreditsData.asset).
/// Grouped in sections so music and SFX credits can be added later as their own sections
/// (e.g. heading "Music", entries "Main theme — Name"). A section with an empty heading shows
/// only its rows.
/// </summary>
[CreateAssetMenu(fileName = "CreditsData", menuName = "Scriptable Objects/UI/Credits Data")]
public class CreditsData : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string role;
        public string name;

        public Entry(string role, string name)
        {
            this.role = role;
            this.name = name;
        }
    }

    [Serializable]
    public class Section
    {
        [Tooltip("Optional section title, e.g. \"Music\". Empty = no title.")]
        public string heading;
        public List<Entry> entries = new List<Entry>();
    }

    [Tooltip("Shown under the \"Credits\" heading.")]
    public string studioName = "Blind Dreamers";

    public List<Section> sections = new List<Section>
    {
        new Section
        {
            heading = "",
            entries = new List<Entry>
            {
                new Entry("Producer", "Julius Grosse"),
                new Entry("Lead Artist", "Johanna Meyer"),
                new Entry("VFX Artist", "Jakob Dahlkar"),
                new Entry("Level / Asset Designer", "Benjamin Riese"),
                new Entry("Game Designer", "Joel Hoch"),
                new Entry("Lead Programmer", "Nguyen Anh Le"),
                new Entry("Programmer", "Pantelis Charalambous"),
                new Entry("Programmer", "Alen Rysbek"),
            },
        },
        new Section
        {
            heading = "Supervised by",
            entries = new List<Entry>
            {
                new Entry("Professor", "Heiko Ihde"),
                new Entry("Professor", "Sylvius Laak"),
            },
        },
        new Section
        {
            heading = "Thanks to",
            entries = new List<Entry>
            {
                new Entry("Input prompts", "Kenney (kenney.nl)"),
            },
        },
    };

    [Tooltip("Small line at the bottom of the credits.")]
    public string footer = "A 3rd-semester project at Mediadesign Hochschule Berlin";
}
