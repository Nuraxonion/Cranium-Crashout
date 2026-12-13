using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "MovementSpeedCrystal", menuName = "Cranium Crashout/Items/Movement Speed Crystal")]
public class MovementSpeedCrystal : ConsumableData
{
    [FormerlySerializedAs("multplier")] public float multiplier = 1.3f;
    [Tooltip("Seconds. Using another one while active restarts the time.")] public float duration = 5f;

    public override void Use(GameObject user)
    {
        if (Require<PlayerMovement>(user) != null)
        {
            PlayerBuffs.For(user).Apply(BuffType.MoveSpeed, multiplier, duration);
        }
    }
}
