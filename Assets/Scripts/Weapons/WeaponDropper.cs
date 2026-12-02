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

        WeaponData weapon = possibleWeapons[Random.Range(0, possibleWeapons.Length)];
        WeaponPickup.Spawn(pickupPrefab, weapon, transform.position);
    }
}
