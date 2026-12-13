using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "AttackSpeedCrystal", menuName = "Cranium Crashout/Items/Attack Speed Crystal")]
public class AttackSpeedCrystal : ConsumableData
{
    [Tooltip("Attack cooldown is divided by this.")]
    [FormerlySerializedAs("multplier")] public float multiplier = 1.2f;
    [Tooltip("Seconds. Using another one while active restarts the time.")] public float duration = 4f;

    public override void Use(GameObject user)
    {
        if (Require<PlayerCombat>(user) != null)
        {
            PlayerBuffs.For(user).Apply(BuffType.AttackSpeed, multiplier, duration);
        }
    }
}
