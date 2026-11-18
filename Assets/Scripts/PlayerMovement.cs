
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>How the character turns while walking.</summary>
public enum RotationMode
{
    /// <summary>Face the camera's horizontal direction while moving; strafe with A/D, walk backwards with S.</summary>
    FaceCamera,
    /// <summary>Turn toward the direction of movement (the old behaviour).</summary>
    FaceMovement
}

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Rotation")]
    [Tooltip("FaceCamera: face the camera yaw while moving and stand still otherwise. FaceMovement: turn toward the walk direction. Aiming the head always faces the camera, whatever this is set to.")]
    [SerializeField] private RotationMode rotationMode = RotationMode.FaceCamera;

    [Tooltip("Input below this length (0..1) counts as no input, so stick drift neither moves nor turns the character.")]
    [SerializeField, Range(0f, 0.5f)] private float moveDeadzone = 0.15f;

    public float walkSpeed = 6f;
    public float runSpeed = 12f;
    public float jumpPower = 7f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float groundedStick = -2f;
    public float gravity = 10f;
    public float lookXLimit = 45f;
    public float defaultHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchSpeed = 3f;
    [SerializeField] private float rotationspeed = 500f;
    [SerializeField] Camera _camera;
    [SerializeField] PlayerSettings playerSettings;
    [Tooltip("How fast a knockback fades out (m/s lost per second).")]
    [SerializeField] private float knockbackDecay = 10f;
    private Vector3 _knockback;

    
    
    private float lastGroundedTime = float.NegativeInfinity;
    private Vector3 _moveDirection = Vector3.zero;
    private CharacterController _characterController;
    private Health _health;
    private HeadLauncher _headLauncher; // optional: while it aims, the body faces the camera

    private bool _canMove = true;

    void Start()
    {
        _characterController = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _health = GetComponent<Health>();
        _headLauncher = GetComponent<HeadLauncher>();
    }

    void Update()
    {

        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        Vector3 input = ReadMoveInput(keyboard, Gamepad.current);
        bool isMoving = input.magnitude > moveDeadzone;
        if (!isMoving) input = Vector3.zero;

        Vector3 worldDirection = input;
        if (_camera)
            worldDirection = Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f) * input;

        ApplyRotation(worldDirection, isMoving);
        CheckInput(worldDirection,keyboard,mouse);
        
        // Apply movement after all calculations
        _characterController.Move((_moveDirection + _knockback) * Time.deltaTime);
        _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, knockbackDecay * Time.deltaTime);

      
    }
private void CheckInput(Vector3 input, Keyboard keyboard,Mouse mouse)
    {
        
        // Keyboard and mouse may be missing (gamepad only): treat their buttons as not pressed.
        bool isRunning = keyboard != null && keyboard.leftShiftKey.isPressed;
        float speed = _canMove ? (isRunning ? runSpeed : walkSpeed) : 0f;

        float y = _moveDirection.y;
        _moveDirection = input * speed;
        _moveDirection.y = y;
        
        if (keyboard != null && keyboard.spaceKey.isPressed && _canMove && _characterController.isGrounded && canJump())
            _moveDirection.y = jumpPower;
            lastGroundedTime = float.NegativeInfinity; 

            
            if (_characterController.isGrounded)
            {
                lastGroundedTime = Time.time;

                if (_moveDirection.y < 0f)
                {
                    _moveDirection.y = groundedStick;
                }
            }
        else _moveDirection.y -= gravity * Time.deltaTime;

        if (keyboard != null && keyboard.leftCtrlKey.isPressed && _canMove)
        {
            _characterController.height = crouchHeight;
            walkSpeed = crouchSpeed;
            runSpeed = crouchSpeed;
        }
        else
        {
            _characterController.height = defaultHeight;
            walkSpeed = 6f;
            runSpeed = 12f;
        }

        if (!_health) return;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            _health.Blocking();
        }
        else _health.NotBlocking();
    }

    /// <summary>
    /// WASD plus the gamepad's left stick, as a camera-local direction (x = right, z = forward),
    /// clamped to length 1. The deadzone is applied by the caller.
    /// </summary>
    private static Vector3 ReadMoveInput(Keyboard keyboard, Gamepad gamepad)
    {
        Vector2 move = Vector2.zero;

        if (keyboard != null)
        {
            move.y += (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
            move.x += (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        }

        if (gamepad != null)
        {
            move += gamepad.leftStick.ReadValue();
        }

        return Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.y), 1f);
    }

    /// <param name="worldDirection">Camera-relative move direction (zero when not moving).</param>
    /// <param name="isMoving">True if the input is outside the deadzone.</param>
    private void ApplyRotation(Vector3 worldDirection, bool isMoving)
    {
        if (!_camera) return;

        Vector3 facing;

        // Aiming the head overrides the rotation mode: the throw socket and the throw camera
        // sit on the body's right shoulder, so the body must face where the camera aims.
        bool isAiming = _headLauncher != null && _headLauncher.IsAiming;

        if (isAiming || (rotationMode == RotationMode.FaceCamera && isMoving))
        {
            // Camera yaw only: flatten the forward vector so pitch never tilts the body.
            facing = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up);
        }
        else if (rotationMode == RotationMode.FaceMovement && isMoving)
        {
            facing = worldDirection;
        }
        else
        {
            // Standing still: don't turn, so the camera can orbit freely around the character.
            return;
        }

        if (facing.sqrMagnitude < 0.0001f) return;

        var targetRotation = Quaternion.LookRotation(facing, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, targetRotation, rotationspeed * Time.deltaTime);
    }

    /// <summary>Pushes the player horizontally. force is a velocity (m/s) that fades out.</summary>
    public void AddKnockback(Vector3 force)
    {
        force.y = 0f;
        _knockback += force;
    }

    private bool canJump()
    {
        return Time.time - lastGroundedTime <= coyoteTime;
    }

   
}
