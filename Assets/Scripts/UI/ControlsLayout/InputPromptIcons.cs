using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Button/key pictures for input control paths, e.g. "&lt;Gamepad&gt;/buttonSouth" → the A button.
/// Used by the <see cref="ControlsLayoutOverlay"/>. A path without a picture is shown as text.
///
/// Filled by Tools > Cranium Crashout > Build Controls Layout from the Kenney Input Prompts
/// (CC0) in Assets/Textures/UI/InputPrompts. Entries can also be added by hand.
/// </summary>
[CreateAssetMenu(fileName = "InputPromptIcons", menuName = "Scriptable Objects/UI/Input Prompt Icons")]
public class InputPromptIcons : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        [Tooltip("Control path as used in bindings, e.g. <Keyboard>/space or <Gamepad>/leftStick.")]
        public string controlPath;
        public Sprite sprite;
    }

    [Tooltip("Shown on the Keyboard & Mouse tab.")]
    public Sprite keyboardMouseIcon;
    [Tooltip("Shown on the Controller tab.")]
    public Sprite gamepadIcon;
    public List<Entry> entries = new List<Entry>();

    private Dictionary<string, Sprite> lookup;

    /// <summary>The picture for a control path (case doesn't matter), or null.</summary>
    public Sprite Get(string controlPath)
    {
        if (string.IsNullOrEmpty(controlPath))
        {
            return null;
        }
        if (lookup == null)
        {
            lookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (Entry entry in entries)
            {
                if (entry != null && !string.IsNullOrEmpty(entry.controlPath) && entry.sprite != null)
                {
                    lookup[entry.controlPath] = entry.sprite;
                }
            }
        }
        return lookup.TryGetValue(controlPath, out Sprite sprite) ? sprite : null;
    }

    // Rebuilt on the next Get after the list was edited in the Inspector.
    private void OnValidate()
    {
        lookup = null;
    }
}
