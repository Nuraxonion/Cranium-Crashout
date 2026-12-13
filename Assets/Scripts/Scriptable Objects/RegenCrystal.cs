using UnityEngine;

[CreateAssetMenu(fileName = "RegenCrystal", menuName = "Cranium Crashout/Items/Regen Crystal")]
public class RegenCrystal : ConsumableData
{
    public int healPerTick = 5;
    public float tickInterval = 1f;
    [Tooltip("Number of heals. Using another one while active restarts the ticks.")] public int tickCount = 7;

    public override void Use(GameObject user)
    {
        if (Require<Health>(user) != null)
        {
            PlayerBuffs.For(user).StartRegen(healPerTick, tickInterval, tickCount);
        }
    }
}
