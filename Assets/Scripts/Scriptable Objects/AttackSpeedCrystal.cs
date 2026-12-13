using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "AttackSpeedCrystal", menuName = "Cranium Crashout/Items/Attack Speed Crystal")]
public class AttackSpeedCrystal : ConsumableData
{
    [FormerlySerializedAs("multplier")] public float multiplier = 1.2f;
    [Tooltip("Seconds.")] public float duration = 4f;

    public override void Use(GameObject user)
    {
        PlayerCombat combat = Require<PlayerCombat>(user);
        if (combat != null)
        {
            combat.IncreaseAttackSpeed(multiplier, duration);
        }
    }
}
