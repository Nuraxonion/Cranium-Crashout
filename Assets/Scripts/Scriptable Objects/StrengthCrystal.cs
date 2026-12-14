using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "StrengthCrystal", menuName = "Cranium Crashout/Items/Strength Crystal")]
public class StrengthCrystal : ConsumableData
{
    [Tooltip("Damage of every hit is multiplied by this.")]
    [FormerlySerializedAs("multplier")] public float multiplier = 1.3f;
    [Tooltip("Seconds. Using another one while active restarts the time.")] public float duration = 5f;

    public override void Use(GameObject user)
    {
        if (Require<PlayerCombat>(user) != null)
        {
            PlayerBuffs.For(user).Apply(BuffType.Damage, multiplier, duration);
        }
    }
}
