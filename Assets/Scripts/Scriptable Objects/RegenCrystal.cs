// RegenCrystal.cs
using UnityEngine;

[CreateAssetMenu(fileName = "RegenCrystal", menuName = "Cranium Crashout/Items/ Regen Crystal")]
public class RegenCrystal : ItemData
{
    public int healPerTick = 5;
    public float tickInterval = 1f;
    public int tickCount = 7;

    public override void Use(GameObject user) =>
        user.GetComponent<Health>().HealOverTime(healPerTick, tickInterval, tickCount);
}