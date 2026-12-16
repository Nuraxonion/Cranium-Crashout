using UnityEngine;

// Put on an enemy. When the enemy dies, it can drop a random weapon.
[RequireComponent(typeof(Health))]
public class WeaponDropper : MonoBehaviour
{
    public WeaponPickup pickupPrefab;    // the weapon-on-the-ground prefab
    public WeaponData[] possibleWeapons; // one of these is dropped
    // Off = this enemy never drops anything. Can be unticked on a single placed enemy in a level.
    [Tooltip("Off: this enemy never drops anything. On: it drops with the Drop Chance below. Untick it on a placed enemy to turn drops off for that enemy only.")]
    public bool dropsItems = true;
    [Range(0f, 1f)] public float dropChance = 0.5f; // 0.5 = 50% chance
    public float groundOffset = 0.3f;    // the weapon lies this high above the ground (m)

    [Header("Held weapon (optional)")]
    [Tooltip("The weapon this enemy visibly holds (Swordsman: Sword, set by Setup Enemy Animation). If exactly this weapon drops, Held Weapon Model is hidden, so it looks like it fell out of the hand.")]
    public WeaponData heldWeapon;
    [Tooltip("The object to hide on that drop (Swordsman: the Weapon Holder in the left hand).")]
    public GameObject heldWeaponModel;

    Health health;

    void Awake()
    {
        health = GetComponent<Health>();
    }

    void OnEnable()
    {
        health.OnDied += Drop; // call Drop() when the enemy dies
    }

    void OnDisable()
    {
        health.OnDied -= Drop;
    }

    void Drop()
    {
        if (!dropsItems)
        {
            return;
        }
        if (pickupPrefab == null || possibleWeapons == null || possibleWeapons.Length == 0)
        {
            return;
        }

        // roll the dice
        if (Random.value > dropChance)
        {
            return;
        }

        // pick among the filled slots only (empty slots in the list are skipped)
        int filled = 0;
        foreach (WeaponData w in possibleWeapons)
        {
            if (w != null)
            {
                filled++;
            }
        }
        if (filled == 0)
        {
            return;
        }

        int pick = Random.Range(0, filled);
        foreach (WeaponData w in possibleWeapons)
        {
            if (w == null)
            {
                continue;
            }
            if (pick == 0)
            {
                WeaponPickup.Spawn(pickupPrefab, w, DropPosition());
                // The held sword "falls out": the dead enemy's hand is empty.
                if (heldWeaponModel != null && w == heldWeapon)
                {
                    heldWeaponModel.SetActive(false);
                }
                return;
            }
            pick--;
        }
    }

    // On the ground below the enemy, not at mid-body. The ray starts inside the enemy's own
    // collider, which a raycast doesn't hit. Nothing below (e.g. over a pit): the old spot.
    Vector3 DropPosition()
    {
        Vector3 start = transform.position + Vector3.up * 0.5f;
        if (Physics.Raycast(start, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * groundOffset;
        }
        return transform.position;
    }
}
