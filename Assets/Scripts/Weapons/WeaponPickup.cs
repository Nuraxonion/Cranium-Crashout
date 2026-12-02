using UnityEngine;

// A weapon lying on the ground. Walk onto it = pick it up.
// If you already had a weapon, your old weapon stays here instead (like in Isaac).
// The pickup needs a Collider with "Is Trigger" turned on.
public class WeaponPickup : MonoBehaviour
{
    public WeaponData weapon;      // which weapon is lying here
    public float spinSpeed = 90f;  // turns around so it's easy to see

    Renderer rend;
    float canSwapAt; // small pause, so one step doesn't swap twice

    void Start()
    {
        rend = GetComponentInChildren<Renderer>();
        UpdateLook();
    }

    void Update()
    {
        transform.Rotate(0, spinSpeed * Time.deltaTime, 0);
    }

    void OnTriggerEnter(Collider other)
    {
        if (weapon == null || Time.time < canSwapAt)
        {
            return;
        }

        // only the player can pick up weapons
        PlayerWeapon player = other.GetComponentInParent<PlayerWeapon>();
        if (player == null)
        {
            return;
        }

        WeaponData oldWeapon = player.Swap(weapon);
        canSwapAt = Time.time + 0.5f;

        if (oldWeapon == null)
        {
            // player had nothing -> the weapon is gone from the ground
            Destroy(gameObject);
        }
        else
        {
            // player's old weapon is now lying here
            weapon = oldWeapon;
            UpdateLook();
        }
    }

    void UpdateLook()
    {
        if (rend != null && weapon != null)
        {
            rend.material.color = weapon.color;
        }
    }

    // Enemies (and later chests / weapon racks) use this to drop a weapon
    public static void Spawn(WeaponPickup prefab, WeaponData weapon, Vector3 position)
    {
        WeaponPickup pickup = Instantiate(prefab, position, Quaternion.identity);
        pickup.weapon = weapon;
    }
}
