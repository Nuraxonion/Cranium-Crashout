using UnityEngine;

// A weapon rack. At the start of the level it puts a weapon on each slot.
// The player can swap with them like with any weapon on the ground (Isaac-style).
public class WeaponRack : MonoBehaviour
{
    public WeaponPickup pickupPrefab; // the weapon-on-the-ground prefab
    public Transform[] slots;         // empty objects on the rack, one per weapon
    public WeaponData[] weapons;      // which weapon goes on which slot (same order)

    void Start()
    {
        if (pickupPrefab == null)
        {
            Debug.LogWarning(name + ": rack has no pickup prefab!");
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            // more slots than weapons -> leave the rest empty
            if (i >= weapons.Length || weapons[i] == null || slots[i] == null)
            {
                continue;
            }

            WeaponPickup.Spawn(pickupPrefab, weapons[i], slots[i].position);
        }
    }
}
