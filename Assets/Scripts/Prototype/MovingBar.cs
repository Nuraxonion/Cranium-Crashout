using UnityEngine;

/// <summary>
/// A bar that sweeps back and forth at head height and knocks the head off the body.
/// Kinematic and moved with MovePosition, so it both reports contacts and shoves a
/// detached head around like any other physics obstacle.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class MovingBar : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("How far the bar travels from its placed position, in each direction.")]
    [SerializeField] private float travelDistance = 3f;

    [Tooltip("Travel speed in units per second.")]
    [SerializeField] private float speed = 2f;

    [Tooltip("Travel axis, in the bar's local space. Rotating the bar rotates its path.")]
    [SerializeField] private Vector3 axis = Vector3.right;

    [Header("Knock-off")]
    [Tooltip("Impulse along the bar's travel direction when it hits an attached head.")]
    [SerializeField] private float knockForce = 6f;

    [Tooltip("Extra upward impulse, so the head pops up rather than skidding.")]
    [SerializeField] private float knockUpForce = 3f;

    private Rigidbody body;
    private Vector3 startPosition;
    private Vector3 worldAxis;
    private Vector3 moveDirection;
    private float travel;
    private int direction = 1;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        startPosition = transform.position;

        worldAxis = transform.TransformDirection(axis);
        worldAxis = worldAxis.sqrMagnitude > 0.0001f ? worldAxis.normalized : Vector3.right;

        // Seeded so a contact on the very first frame still has a direction to knock along.
        moveDirection = worldAxis;
    }

    private void FixedUpdate()
    {
        float step = speed * Time.fixedDeltaTime * direction;

        // Captured before the end-of-travel flip below, so a head struck at the end of a
        // swing is knocked the way the bar was actually going, not the way it is about to go.
        moveDirection = worldAxis * Mathf.Sign(step);

        travel += step;
        if (travel > travelDistance)
        {
            travel = travelDistance;
            direction = -1;
        }
        else if (travel < -travelDistance)
        {
            travel = -travelDistance;
            direction = 1;
        }

        body.MovePosition(startPosition + worldAxis * travel);
    }

    private void OnTriggerEnter(Collider other)
    {
        TryKnockOff(other);
    }

    // Also on Stay, so walking into an overlap that is already in progress still connects.
    private void OnTriggerStay(Collider other)
    {
        TryKnockOff(other);
    }

    private void TryKnockOff(Collider other)
    {
        // The callback arrives with the head's HitZone child, so look up to find the head.
        HeadController head = other.GetComponentInParent<HeadController>();
        if (head == null || !head.IsAttached)
        {
            return;
        }

        head.Detach(moveDirection * knockForce + Vector3.up * knockUpForce);
    }
}
