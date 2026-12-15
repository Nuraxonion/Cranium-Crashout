using System.Collections;
using UnityEngine;

/// <summary>
/// A hinged door the player opens and closes with Interact (E / gamepad B) while standing in its
/// trigger zone. Put this on the trigger zone object (Box Collider with "Is Trigger" ticked); the zone
/// should cover both sides of the door.
///
/// - Swings away from the player: the side the player stands on decides the direction, Open Angle is
///   only the size of the swing. Closing always returns to the closed pose.
/// - Ignores Interact while paused, while the player is dead and while the door is still swinging.
/// - The door leaf (under the hinge) carries the collider and a carving NavMeshObstacle, so a closed
///   door blocks the player, the head and enemies.
/// </summary>
public class Door : MonoBehaviour
{
    const string PlayerTag = "Player";

    [Tooltip("Parent of the door leaf; it turns around its own Y axis.")]
    [SerializeField] private Transform hinge;

    [Tooltip("Size of the swing (degrees). The direction is picked automatically: away from the player.")]
    [SerializeField] private float openAngle = 90f;

    [Tooltip("Seconds to open or close.")]
    [SerializeField, Min(0.01f)] private float duration = 1f;

    private Quaternion closedRotation;
    private Transform player;
    private Health playerHealth;
    private bool isOpen;
    private bool isMoving;

    /// <summary>True while the door is open or opening.</summary>
    public bool IsOpen => isOpen;

    private void Awake()
    {
        if (hinge == null)
        {
            Debug.LogWarning($"Door '{name}': no Hinge assigned, so it can't open. Assign the door leaf's parent.", this);
            enabled = false;
            return;
        }
        closedRotation = hinge.localRotation;
    }

    private void Update()
    {
        if (player == null || isMoving || PauseController.IsPausedNow)
        {
            return;
        }
        if (playerHealth != null && playerHealth.IsDead)
        {
            return;
        }
        if (GameInput.Interact != null && GameInput.Interact.WasPressedThisFrame())
        {
            StartCoroutine(MoveDoor(isOpen ? closedRotation : closedRotation * Quaternion.Euler(0f, SwingAngle(), 0f)));
            isOpen = !isOpen;
            GameSfx.Play(SfxId.Door, hinge.position); // opening and closing
        }
    }

    // Open Angle with the sign that moves the leaf away from the player.
    private float SwingAngle()
    {
        float angle = Mathf.Abs(openAngle);
        Vector3 leaf = LeafCenter() - hinge.position;
        leaf.y = 0f;
        if (leaf.sqrMagnitude < 0.0001f)
        {
            return openAngle; // can't tell where the leaf is: keep the Inspector direction
        }
        // A positive turn around Y moves the leaf toward Cross(up, leaf).
        Vector3 positiveSide = Vector3.Cross(hinge.up, leaf);
        Vector3 toPlayer = player.position - hinge.position;
        return Vector3.Dot(toPlayer, positiveSide) > 0f ? -angle : angle;
    }

    // The middle of the door leaf: its collider, else its mesh, else a bit in front of the hinge.
    private Vector3 LeafCenter()
    {
        foreach (Collider leafCollider in hinge.GetComponentsInChildren<Collider>())
        {
            if (!leafCollider.isTrigger && leafCollider.enabled)
            {
                return leafCollider.bounds.center;
            }
        }
        Renderer leafRenderer = hinge.GetComponentInChildren<Renderer>();
        return leafRenderer != null ? leafRenderer.bounds.center : hinge.position + hinge.forward;
    }

    private IEnumerator MoveDoor(Quaternion to)
    {
        isMoving = true;
        Quaternion from = hinge.localRotation;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            hinge.localRotation = Quaternion.Slerp(from, to, t / duration);
            yield return null;
        }

        hinge.localRotation = to;
        isMoving = false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(PlayerTag))
        {
            player = other.transform;
            playerHealth = other.GetComponentInParent<Health>();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(PlayerTag) && other.transform == player)
        {
            player = null;
            playerHealth = null;
        }
    }
}
