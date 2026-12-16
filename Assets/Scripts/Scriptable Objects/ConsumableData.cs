using UnityEngine;

/// <summary>
/// A consumable item (the buff crystals): picked up into the hand, used with the Use Item action.
/// Builds on the shared <see cref="ItemData"/> (name + model), so chests and loot tables can hold
/// it too. <see cref="ItemData.model"/> is the prefab that lies in the level and is shown in the hand.
/// </summary>
public abstract class ConsumableData : ItemData
{
    [Tooltip("Gem shown in the HUD crystal slot while this crystal is held. Empty = the default green gem (set on Resources/UI/CrystalSlot.prefab).")]
    public Sprite icon;

    /// <summary>Applies the item's effect to the user (the Player root).</summary>
    public abstract void Use(GameObject user);

    /// <summary>The user's component T, or null with a warning naming this item.</summary>
    protected T Require<T>(GameObject user) where T : Component
    {
        T component = user != null ? user.GetComponent<T>() : null;
        if (component == null)
        {
            Debug.LogWarning(itemName + ": " + (user != null ? user.name : "no user") + " has no " + typeof(T).Name + ", the item does nothing.", this);
        }
        return component;
    }
}
