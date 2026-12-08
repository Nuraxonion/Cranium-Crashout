// MovementSpeedCrystal .cs
using UnityEngine;

[CreateAssetMenu(fileName = "MovementSpeedCrystal", menuName = "Cranium Crashout/Items/ MovementSpeed Crystal")]
public class MovementSpeedCrystal : ItemData
{
    public float multplier = 1.3f;
    public int duration = 5;

    public override void Use(GameObject user) =>
        user.GetComponent<PlayerMovement>().IncreaseMovementSpeed(multplier,duration);
}