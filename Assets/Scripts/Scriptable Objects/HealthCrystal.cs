using UnityEngine;

[CreateAssetMenu(fileName = "HealthCrystal", menuName = "Cranium Crashout/Items/Health Crystal")]
public class HealthCrystal : ConsumableData
{
    public int healAmount = 25;

    public override void Use(GameObject user)
    {
        Health health = Require<Health>(user);
        if (health != null)
        {
            health.Heal(healAmount);
        }
    }
}
