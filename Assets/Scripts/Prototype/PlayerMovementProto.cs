using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Camera-relative WASD movement for a CharacterController body.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovementProto : MonoBehaviour
{
    [Header("Movement")]
    [Tooltip("Horizontal speed in units per second.")]
    [SerializeField] private float moveSpeed = 6f;

    [Tooltip("How quickly the body swivels toward its movement direction.")]
    [SerializeField] private float turnSpeed = 12f;

    [Header("Jump")]
    [Tooltip("Peak height of a jump, in units. Converted to launch velocity using gravity.")]
    [SerializeField] private float jumpHeight = 1.2f;

    [Tooltip("Grace period after leaving the ground during which a jump still counts.")]
    [SerializeField] private float coyoteTime = 0.12f;

    [Header("Gravity")]
    [Tooltip("Downward acceleration. Keep it negative.")]
    [SerializeField] private float gravity = -20f;

    [Tooltip("Downward velocity held while grounded, so the controller stays glued to the floor.")]
    [SerializeField] private float groundedStick = -2f;

    [Header("References")]
    [Tooltip("Movement is interpreted relative to this transform's facing. Usually the Main Camera.")]
    [SerializeField] private Transform cameraTransform;

    private CharacterController controller;
    private float verticalVelocity;
    private float lastGroundedTime = float.NegativeInfinity;

    /// <summary>Lets other scripts retarget the movement frame of reference at runtime.</summary>
    public Transform CameraTransform
    {
        get => cameraTransform;
        set => cameraTransform = value;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;

        Vector2 input = ReadMoveInput(keyboard);
        Vector3 direction = ToWorldDirection(input);

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        bool jumpPressed = keyboard != null && keyboard.spaceKey.wasPressedThisFrame;
        ApplyVerticalMotion(jumpPressed);

        Vector3 velocity = direction * moveSpeed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private static Vector2 ReadMoveInput(Keyboard keyboard)
    {
        if (keyboard == null)
        {
            return Vector2.zero;
        }

        Vector2 input = Vector2.zero;
        if (keyboard.wKey.isPressed) input.y += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.aKey.isPressed) input.x -= 1f;

        // Normalizing keeps diagonals from being faster than cardinals.
        return input.sqrMagnitude > 1f ? input.normalized : input;
    }

    /// <summary>
    /// Turns raw input into a world direction flattened onto the ground plane,
    /// so "forward" always means "away from the camera".
    /// </summary>
    private Vector3 ToWorldDirection(Vector2 input)
    {
        if (input == Vector2.zero)
        {
            return Vector3.zero;
        }

        Vector3 forward = Vector3.forward;
        Vector3 right = Vector3.right;

        if (cameraTransform != null)
        {
            forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            right = Vector3.ProjectOnPlane(cameraTransform.right, Vector3.up);

            // Looking straight down flattens forward to nothing; fall back to the camera's up axis.
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            }

            forward = forward.normalized;
            right = right.normalized;
        }

        return forward * input.y + right * input.x;
    }

    private void ApplyVerticalMotion(bool jumpPressed)
    {
        bool grounded = controller.isGrounded;
        if (grounded)
        {
            lastGroundedTime = Time.time;

            if (verticalVelocity < 0f)
            {
                verticalVelocity = groundedStick;
            }
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        if (jumpPressed && CanJump())
        {
            verticalVelocity = JumpVelocity();
            lastGroundedTime = float.NegativeInfinity; // Consume the grace period so one press is one jump.
        }
    }

    /// <summary>Grounded, or recently enough grounded that the player meant it.</summary>
    private bool CanJump()
    {
        return Time.time - lastGroundedTime <= coyoteTime;
    }

    /// <summary>
    /// Velocity needed to coast up to <see cref="jumpHeight"/> under the current gravity,
    /// from v = sqrt(2 * g * h). Tuning gravity keeps the jump height honest.
    /// </summary>
    private float JumpVelocity()
    {
        return gravity < 0f ? Mathf.Sqrt(-2f * gravity * jumpHeight) : 0f;
    }
}
