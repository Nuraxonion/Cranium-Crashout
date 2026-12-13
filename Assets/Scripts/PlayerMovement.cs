
using UnityEngine;
/// <summary>
/// Camera-relative movement with combat-aware rotation:
/// free movement turns toward the walk direction; aiming the head, blocking and attacking
/// face the camera's yaw instead, so WASD strafes and walks backwards during them.
/// Standing still outside combat never turns the body, so the camera can orbit freely.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Rotation")]
    [Tooltip("Input below this length (0..1) counts as no input, so stick drift neither moves nor turns the character.")]
    [SerializeField, Range(0f, 0.5f)] private float moveDeadzone = 0.15f;

    [Tooltip("Turn speed (degrees per second) toward the camera direction while aiming the head, blocking or attacking. On an attack the turn also speeds up if needed, so the body always faces the camera when the hit check runs.")]
    [SerializeField] private float combatTurnSpeed = 1080f;

    [Tooltip("How long the body keeps facing the camera direction after an attack's hit check (s).")]
    [SerializeField] private float attackFacingHold = 0.3f;

    [Header("Gamepad")]
    [Tooltip("On a gamepad, Sprint (L3) and Crouch (B) toggle instead of having to be held: your thumbs are on the sticks. Sprint switches off when you stop moving. Keyboard keys are always held.")]
    [SerializeField] private bool gamepadToggleSprintCrouch = true;

    public float walkSpeed = 6f;
    public float runSpeed = 12f;
    public float jumpPower = 7f;
    [SerializeField] private float coyoteTime = 0.12f;
    [SerializeField] private float groundedStick = -2f;
    public float gravity = 10f;
    public float defaultHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchSpeed = 3f;
    [SerializeField] private float rotationspeed = 500f;
    [SerializeField] Camera _camera;
    [Tooltip("How fast a knockback fades out (m/s lost per second).")]
    [SerializeField] private float knockbackDecay = 10f;
    private Vector3 _knockback;

    
    
    private float lastGroundedTime = float.NegativeInfinity;
    private Vector3 _moveDirection = Vector3.zero;
    private CharacterController _characterController;
    private Health _health;
    private PlayerBuffs _buffs; // crystal buffs (movement speed), added on first use
    private HeadLauncher _headLauncher; // optional: while it aims, the body faces the camera
    private PlayerCombat _playerCombat; // optional: during an attack, the body faces the camera

    private bool _canMove = true;
    private bool _sprintToggled; // gamepad toggle state
    private bool _crouchToggled; // gamepad toggle state

    /// <summary>True if Sprint/Crouch toggle on a gamepad (for the controls overlay).</summary>
    public bool GamepadTogglesSprintCrouch => gamepadToggleSprintCrouch;

    void Awake()
    {
        _playerCombat = GetComponent<PlayerCombat>();
    }

    void OnEnable()
    {
        if (_playerCombat != null) _playerCombat.HitCheckStarting += FaceCameraNow;
    }

    void OnDisable()
    {
        if (_playerCombat != null) _playerCombat.HitCheckStarting -= FaceCameraNow;
    }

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
        
        // Dead: ignore all input until the RespawnManager revives us. Update keeps running
        // (instead of disabling this script) so gravity still pulls the body to the ground.
        bool isDead = _health != null && _health.IsDead;

        Vector3 input = isDead ? Vector3.zero : ReadMoveInput();
        bool isMoving = input.magnitude > moveDeadzone;
        if (!isMoving) input = Vector3.zero;

        Vector3 worldDirection = input;
        if (_camera)
            worldDirection = Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f) * input;

        // Read once, used for both the block itself (CheckInput) and the facing (ApplyRotation).
        bool blockHeld = _health != null && !isDead && GameInput.Block.IsPressed();

        if (!isDead) ApplyRotation(worldDirection, isMoving, blockHeld);
        UpdateGamepadToggles(isMoving);
        CheckInput(worldDirection,blockHeld);
        
        // Apply movement after all calculations
        _characterController.Move((_moveDirection + _knockback) * Time.deltaTime);
        _knockback = Vector3.MoveTowards(_knockback, Vector3.zero, knockbackDecay * Time.deltaTime);

      
    }
private void CheckInput(Vector3 input, bool blockHeld)
    {

        // Keyboard keys are held; with the gamepad toggles on, gamepad presses only flip the toggles.
        bool isRunning = IsHeld(GameInput.Sprint) || _sprintToggled;
        // A dead player can't move, crouch or jump; gravity below still applies.
        bool canMove = _canMove && !(_health != null && _health.IsDead);
        bool isCrouching = (IsHeld(GameInput.Crouch) || _crouchToggled) && canMove;

        // The speed fields are never overwritten, so Inspector values (also changed in Play mode) always apply.
        float speed = !canMove ? 0f
            : isCrouching ? crouchSpeed
            : (isRunning ? runSpeed : walkSpeed) * SpeedBuffMultiplier();

        float y = _moveDirection.y;
        _moveDirection = input * speed;
        _moveDirection.y = y;
        
        bool grounded = _characterController.isGrounded;
        if (grounded)
        {
            lastGroundedTime = Time.time;
        }

        // Coyote time: a jump still counts shortly after walking off a ledge. Clearing
        // lastGroundedTime on the jump is what stops a second jump in the air.
        if (GameInput.Jump.IsPressed() && canMove && canJump())
        {
            _moveDirection.y = jumpPower;
            lastGroundedTime = float.NegativeInfinity;
        }
        else if (grounded)
        {
            if (_moveDirection.y < 0f)
            {
                _moveDirection.y = groundedStick;
            }
        }
        else
        {
            _moveDirection.y -= gravity * Time.deltaTime;
        }

        _characterController.height = isCrouching ? crouchHeight : defaultHeight;

        if (!_health) return;
        if (blockHeld)
        {
            _health.Blocking();
        }
        else _health.NotBlocking();
    }

    /// <summary>
    /// The Move action (WASD / left stick) as a camera-local direction (x = right, z = forward),
    /// clamped to length 1. The deadzone is applied by the caller.
    /// </summary>
    private static Vector3 ReadMoveInput()
    {
        Vector2 move = GameInput.Move.ReadValue<Vector2>();
        return Vector3.ClampMagnitude(new Vector3(move.x, 0f, move.y), 1f);
    }

    /// <summary>
    /// Held in the classic sense: true while the button is down, except for gamepad presses
    /// when the gamepad toggles are on (those only flip the toggle).
    /// </summary>
    private bool IsHeld(UnityEngine.InputSystem.InputAction action)
    {
        return action.IsPressed() && !(gamepadToggleSprintCrouch && GameInput.IsFromGamepad(action));
    }

    private void UpdateGamepadToggles(bool isMoving)
    {
        // Toggles belong to the gamepad: switching to keyboard/mouse (or the setting being off) clears them.
        if (!gamepadToggleSprintCrouch || GameInput.CurrentScheme != InputScheme.Gamepad)
        {
            _sprintToggled = false;
            _crouchToggled = false;
            return;
        }

        if (GameInput.Sprint.WasPressedThisFrame() && GameInput.IsFromGamepad(GameInput.Sprint))
        {
            _sprintToggled = !_sprintToggled;
        }
        if (GameInput.Crouch.WasPressedThisFrame() && GameInput.IsFromGamepad(GameInput.Crouch))
        {
            _crouchToggled = !_crouchToggled;
        }

        // Like Valheim: sprint ends when the stick goes back to the centre.
        if (!isMoving)
        {
            _sprintToggled = false;
        }
    }

    /// <summary>
    /// Rotation priority: aiming the head, blocking, attacking (all face the camera yaw at
    /// combatTurnSpeed), then free movement (faces the walk direction at rotationspeed),
    /// then standing still (no rotation, so the camera can orbit freely).
    /// Applied directly to the transform in Update; the player has no Rigidbody, so child
    /// transforms such as the attack point follow immediately.
    /// </summary>
    /// <param name="worldDirection">Camera-relative move direction (zero when not moving).</param>
    /// <param name="isMoving">True if the input is outside the deadzone.</param>
    /// <param name="blockHeld">True while the block input is held.</param>
    private void ApplyRotation(Vector3 worldDirection, bool isMoving, bool blockHeld)
    {
        if (!_camera) return;

        // The throw socket and throw camera sit on the body's right shoulder, so aiming
        // needs the body to face where the camera aims.
        bool isAiming = _headLauncher != null && _headLauncher.IsAiming;

        if (isAiming || blockHeld || IsInAttackFacing())
        {
            float speed = combatTurnSpeed;

            // Deadline turn: if combatTurnSpeed is too slow to finish before the hit check,
            // speed up just enough to arrive in time. FaceCameraNow is the hard guarantee.
            if (IsInAttackFacing())
            {
                float timeToHit = _playerCombat.AttackStartTime + PlayerCombat.HitDelay - Time.time;
                if (timeToHit > 0f && TryGetCameraYawRotation(out Quaternion target))
                {
                    float remaining = Quaternion.Angle(transform.rotation, target);
                    speed = Mathf.Max(speed, remaining / timeToHit);
                }
            }

            TurnTowardCamera(speed * Time.deltaTime);
            return;
        }

        if (isMoving && worldDirection.sqrMagnitude > 0.0001f)
        {
            var targetRotation = Quaternion.LookRotation(worldDirection, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, rotationspeed * Time.deltaTime);
        }

        // Standing still: don't turn, so the camera can orbit freely around the character.
    }

    /// <summary>True from the attack click until the hit check plus attackFacingHold.</summary>
    private bool IsInAttackFacing()
    {
        return _playerCombat != null
            && Time.time < _playerCombat.AttackStartTime + PlayerCombat.HitDelay + attackFacingHold;
    }

    /// <summary>The body rotation that faces the camera's yaw (pitch ignored).</summary>
    private bool TryGetCameraYawRotation(out Quaternion rotation)
    {
        rotation = transform.rotation;
        if (!_camera) return false;

        Vector3 facing = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up);
        if (facing.sqrMagnitude < 0.0001f) return false;

        rotation = Quaternion.LookRotation(facing, Vector3.up);
        return true;
    }

    private void TurnTowardCamera(float maxDegrees)
    {
        if (TryGetCameraYawRotation(out Quaternion target))
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, maxDegrees);
        }
    }

    /// <summary>
    /// Called by PlayerCombat right before the hit check reads the attack point. Snaps any
    /// angle the deadline turn hasn't covered yet (normally none), so the swing always goes
    /// where the camera looks, whatever order Update and the delayed hit check run in.
    /// </summary>
    private void FaceCameraNow()
    {
        TurnTowardCamera(360f);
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
    public void ResetMovement()
    {
        _moveDirection = Vector3.zero;
        _knockback = Vector3.zero;

        // A fresh life starts walking upright, not still sprinting or crouching from before.
        _sprintToggled = false;
        _crouchToggled = false;
    }

    // Movement Speed crystal: multiplies walk and run speed while active (not crouching).
    private float SpeedBuffMultiplier()
    {
        if (_buffs == null)
        {
            _buffs = GetComponent<PlayerBuffs>(); // added on the first crystal use
        }
        return _buffs != null ? _buffs.Multiplier(BuffType.MoveSpeed) : 1f;
    }
}
