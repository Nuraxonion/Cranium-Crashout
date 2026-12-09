using UnityEngine;

[RequireComponent(typeof(CapsuleCollider))]
public class ConsumablePickup : MonoBehaviour
{
    [SerializeField] ConsumableManager consumableManager;
    void OnTriggerEnter(Collider other)
    {
        
        Debug.Log($"entered: {other.name}, has item script: {other.GetComponentInParent<ConsumableItem>() != null}");
        ConsumableItem pickup = other.GetComponentInParent<ConsumableItem>();
        Debug.Log($"item : {pickup}");
        if (pickup == null) return;

        if (consumableManager.TryPickUp(pickup.item))
            Destroy(pickup.gameObject);
    }
}