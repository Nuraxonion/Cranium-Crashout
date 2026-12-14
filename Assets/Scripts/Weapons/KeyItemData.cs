using UnityEngine;

// A key or story item that can lie in a chest.
// For now it only has a name and a model. What happens when you pick it up
// comes later, when the game has an inventory.
[CreateAssetMenu(fileName = "NewKeyItem", menuName = "Cranium Crashout/Key Item")]
public class KeyItemData : ItemData
{
    [TextArea] public string description; // e.g. "Opens the boss door"
}
