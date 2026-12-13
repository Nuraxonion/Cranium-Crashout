using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every item a save can point to (weapons, crystals). Saves store an item's asset name
/// (<see cref="IdOf"/>); loading looks it up here. A new weapon or crystal must be added to the
/// list, or it can't be restored from a save (right-click the component header → "Fill with all
/// items in the project"). Renaming an item asset breaks saves that hold it.
/// </summary>
[CreateAssetMenu(fileName = "ItemRegistry", menuName = "Cranium Crashout/Item Registry")]
public class ItemRegistry : ScriptableObject
{
    public List<ItemData> items = new List<ItemData>();

    /// <summary>The ID a save stores for an item: its asset name. Empty for none.</summary>
    public static string IdOf(ItemData item)
    {
        return item != null ? item.name : "";
    }

    /// <summary>The item with this ID and type, or null.</summary>
    public T Find<T>(string id) where T : ItemData
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }
        foreach (ItemData item in items)
        {
            if (item != null && item.name == id && item is T typed)
            {
                return typed;
            }
        }
        return null;
    }

#if UNITY_EDITOR
    [ContextMenu("Fill with all items in the project")]
    private void FillFromProject()
    {
        items.Clear();
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:ItemData"))
        {
            ItemData item = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            if (item != null)
            {
                items.Add(item);
            }
        }
        items.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log("ItemRegistry: " + items.Count + " items.", this);
    }

    private void OnValidate()
    {
        var seen = new HashSet<string>();
        foreach (ItemData item in items)
        {
            if (item != null && !seen.Add(item.name))
            {
                Debug.LogWarning("ItemRegistry: two items are called '" + item.name + "'; saves can't tell them apart. Rename one.", this);
            }
        }
    }
#endif
}
