using UnityEngine;

// Stats of one weapon. Make one asset per weapon:
// Create -> Cranium Crashout -> Weapon
[CreateAssetMenu(fileName = "NewWeapon", menuName = "Cranium Crashout/Weapon")]
public class WeaponData : ItemData
{
    public string weaponName = "Sword";
    public int damage = 20;              // damage of one hit
    public float attackRange = 1.2f;     // how far the hit reaches (m)
    public float attackCooldown = 0.6f;  // time between hits (s)
    public Color color = Color.white;    // colour of the weapon lying on the ground

    [Tooltip("Model shown in the player's right hand (a prefab whose origin is the grip; Assets/Prefabs/Weapons/HandSword.prefab for the sword). Empty = the sword model is shown as a fallback.")]
    public GameObject handModel;
}
