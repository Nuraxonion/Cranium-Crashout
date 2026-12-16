using UnityEngine;

// Put on the player.
// Holds the player's current weapon and gives its stats to PlayerCombat.
public class PlayerWeapon : MonoBehaviour
{
    public WeaponData currentWeapon; // weapon at the start (can be empty)

    /// <summary>Raised by Equip / Swap with the new weapon (can be null). HeldWeaponView swaps the hand model on it.</summary>
    public event System.Action<WeaponData> WeaponChanged;

    PlayerCombat combat;

    void Start()
    {
        combat = GetComponentInChildren<PlayerCombat>();
        if (combat == null)
        {
            Debug.LogWarning("PlayerWeapon: no PlayerCombat found on the player!");
        }

        if (currentWeapon != null)
        {
            ApplyStats();
        }
    }

    // Takes the new weapon and gives back the old one (can be null)
    public WeaponData Swap(WeaponData newWeapon)
    {
        WeaponData oldWeapon = currentWeapon;
        Equip(newWeapon);

        Debug.Log("Picked up: " + newWeapon.weaponName);
        return oldWeapon;
    }

    // Sets the current weapon and gives its stats to PlayerCombat (start weapon, pickups, later a loaded save).
    // Works before and after Start.
    public void Equip(WeaponData weapon)
    {
        currentWeapon = weapon;
        if (combat == null)
        {
            combat = GetComponentInChildren<PlayerCombat>();
        }
        ApplyStats();
        WeaponChanged?.Invoke(weapon);
    }

    // copy the weapon's numbers into PlayerCombat
    void ApplyStats()
    {
        if (combat == null || currentWeapon == null)
        {
            return;
        }

        combat.damage = currentWeapon.damage;
        combat.attackRange = currentWeapon.attackRange;
        combat.attackCooldown = currentWeapon.attackCooldown;
    }
}
