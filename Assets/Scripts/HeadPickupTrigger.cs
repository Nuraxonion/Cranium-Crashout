using UnityEngine;

/// <summary>
/// Relays pickup overlaps to the head. Lives on the trigger collider itself, because
/// Unity delivers OnTrigger* to the GameObject holding the collider, not to its parent.
/// </summary>
[RequireComponent(typeof(Collider))]
public class HeadPickupTrigger : MonoBehaviour
{
    [Tooltip("The head this trigger picks up.")]
    [SerializeField] private HeadController headController;

    [Tooltip("The only collider allowed to trigger a pickup.")]
    [SerializeField] private CharacterController bodyController;

    /// <summary>The head to pick up. Settable so the scene builder can wire it up.</summary>
    public HeadController HeadController
    {
        get => headController;
        set => headController = value;
    }

    /// <summary>The body that picks the head up. Settable so the scene builder can wire it up.</summary>
    public CharacterController BodyController
    {
        get => bodyController;
        set => bodyController = value;
    }

    private void OnTriggerEnter(Collider other)
    {
        TryPickUp(other);
    }

    // Stay matters as much as Enter: throw the head at your feet and the body is already
    // inside the trigger before the cooldown expires, so no fresh Enter event ever arrives.
    private void OnTriggerStay(Collider other)
    {
        TryPickUp(other);
    }

    private void TryPickUp(Collider other)
    {
        // The head carries a Rigidbody, so this trigger also reports the ground and the
        // obstacle cubes. Matching the exact body collider is what keeps the head from
        // reattaching the instant it lands.
        if (headController != null && other == (Collider)bodyController)
        {
            headController.TryPickUp();
        }
    }
}
