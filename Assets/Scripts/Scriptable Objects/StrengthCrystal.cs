using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "StrengthCrystal", menuName = "Cranium Crashout/Items/Strength Crystal")]
public class StrengthCrystal : ConsumableData
{
    [FormerlySerializedAs("multplier")] public float multiplier = 1.3f;
    [Tooltip("Seconds.")] public float duration = 5f;

    // Still calls IncreaseAttackSpeed, as before: the Strength fix comes with step 3 (PlayerBuffs).
    public override void Use(GameObject user)
    {
        PlayerCombat combat = Require<PlayerCombat>(user);
        if (combat != null)
        {
            combat.IncreaseAttackSpeed(multiplier, duration);
        }
    }
}
