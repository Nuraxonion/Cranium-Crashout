using UnityEngine;

// Base for anything a chest can hold: weapons, keys, story items.
// You never create an ItemData asset directly - you create a WeaponData or KeyItemData.
public abstract class ItemData : ScriptableObject
{
    public string itemName = "Item";
    public GameObject model; // optional: what lies inside the chest (empty = a simple placeholder)
}
