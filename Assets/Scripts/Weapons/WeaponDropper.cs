using UnityEngine;

// Put on an enemy. When the enemy dies, it can drop a random weapon.
[RequireComponent(typeof(Health))]
public class WeaponDropper : MonoBehaviour
{
    public WeaponPickup pickupPrefab;    // the weapon-on-the-ground prefab
    public WeaponData[] possibleWeapons; // one of these is dropped
    [Range(0f, 1f)] public float dropChance = 0.5f; // 0.5 = 50% chance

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
                WeaponPickup.Spawn(pickupPrefab, w, transform.position);
                return;
            }
            pick--;
        }
    }
}
