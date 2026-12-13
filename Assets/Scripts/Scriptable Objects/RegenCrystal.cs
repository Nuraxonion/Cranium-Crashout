using UnityEngine;

[CreateAssetMenu(fileName = "RegenCrystal", menuName = "Cranium Crashout/Items/Regen Crystal")]
public class RegenCrystal : ConsumableData
{
    public int healPerTick = 5;
    public float tickInterval = 1f;
    public int tickCount = 7;

    public override void Use(GameObject user)
    {
        Health health = Require<Health>(user);
        if (health != null)
        {
            health.HealOverTime(healPerTick, tickInterval, tickCount);
        }
    }
}
