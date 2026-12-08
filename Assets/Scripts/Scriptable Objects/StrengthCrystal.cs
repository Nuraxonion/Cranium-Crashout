// StrengthCrystal.cs
using UnityEngine;

[CreateAssetMenu(fileName = "StrengthCrystal", menuName = "Cranium Crashout/Items/ StrengthCrystal Crystal")]
public class StrengthCrystal : ItemData
{
    public float multplier = 1.3f;
    public int duration = 5;

    public override void Use(GameObject user) =>
        user.GetComponent<PlayerCombat>().IncreaseAttackSpeed(multplier,duration);
}