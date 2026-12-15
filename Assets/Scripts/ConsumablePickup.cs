using UnityEngine;

/// <summary>
/// Picks up crystals (anything with a <see cref="ConsumableItem"/>) when they enter this trigger.
/// Lives on the trigger collider itself, because Unity delivers OnTrigger* to the GameObject
/// holding the collider. The crystal needs a (kinematic) Rigidbody: this trigger has none, and
/// two colliders without a Rigidbody never report touching each other.
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
public class ConsumablePickup : MonoBehaviour
{
    [SerializeField] ConsumableManager consumableManager;

    void Awake()
    {
        if (consumableManager == null) consumableManager = GetComponentInParent<ConsumableManager>();
    }

    void OnTriggerEnter(Collider other)
    {
        ConsumableItem pickup = other.GetComponentInParent<ConsumableItem>();
        if (pickup == null || consumableManager == null) return;

        // The crystal shown in the hand is a copy of the same prefab: never pick up our own.
        if (pickup.transform.IsChildOf(consumableManager.transform.root)) return;

        if (consumableManager.TryPickUp(pickup.item))
        {
            ItemProgress.MarkCollected(pickup); // stays gone after loading a save
            GameSfx.Play(SfxId.Crystal, pickup.transform.position);
            Destroy(pickup.gameObject);
        }
    }
}