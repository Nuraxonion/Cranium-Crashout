// ItemData.cs
using UnityEngine;

public abstract class ItemData : ScriptableObject
{
    public string itemName;
    public Sprite icon;
    public abstract void Use(GameObject user);
    public GameObject modelPrefab;
}