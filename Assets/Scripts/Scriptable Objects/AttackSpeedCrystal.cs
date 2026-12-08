// AttackSpeedCrystal.cs
using UnityEngine;

[CreateAssetMenu(fileName = "AttackSpeedCrystal", menuName = "Cranium Crashout/Items/ AttackSpeed Crystal")]
public class AttackSpeedCrystal : ItemData
{
    public float multplier = 1.2f;
    public int duration = 4;

    public override void Use(GameObject user) =>
        user.GetComponent<PlayerCombat>().IncreaseAttackSpeed(multplier,duration);
}