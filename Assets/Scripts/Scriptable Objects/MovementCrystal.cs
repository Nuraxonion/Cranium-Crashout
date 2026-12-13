using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "MovementSpeedCrystal", menuName = "Cranium Crashout/Items/Movement Speed Crystal")]
public class MovementSpeedCrystal : ConsumableData
{
    [FormerlySerializedAs("multplier")] public float multiplier = 1.3f;
    [Tooltip("Seconds.")] public float duration = 5f;

    public override void Use(GameObject user)
    {
        PlayerMovement movement = Require<PlayerMovement>(user);
        if (movement != null)
        {
            movement.IncreaseMovementSpeed(multiplier, duration);
        }
    }
}
