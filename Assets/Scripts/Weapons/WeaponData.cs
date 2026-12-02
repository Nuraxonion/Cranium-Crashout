using UnityEngine;

// Stats of one weapon. Make one asset per weapon:
// Create -> Cranium Crashout -> Weapon
[CreateAssetMenu(fileName = "NewWeapon", menuName = "Cranium Crashout/Weapon")]
public class WeaponData : ScriptableObject
{
    public string weaponName = "Sword";
    public int damage = 20;              // damage of one hit
    public float attackRange = 1.2f;     // how far the hit reaches (m)
    public float attackCooldown = 0.6f;  // time between hits (s)
    public Color color = Color.white;    // colour of the weapon lying on the ground
}
