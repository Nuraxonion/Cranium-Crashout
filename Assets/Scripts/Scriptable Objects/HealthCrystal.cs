// Health Crystal.cs
using UnityEngine;

[CreateAssetMenu(fileName = "HealthCrystal", menuName = "Cranium Crashout/Items/ Health Crystal")]
public class HealthCrystal : ItemData
{
    public int healAmount = 25;

    public override void Use(GameObject user) =>
        user.GetComponent<Health>().Heal(healAmount); 
}