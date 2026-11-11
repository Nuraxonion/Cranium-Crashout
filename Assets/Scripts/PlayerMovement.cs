
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    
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
    
    
    
    private float lastGroundedTime = float.NegativeInfinity;
    private Vector3 _moveDirection = Vector3.zero;
    private CharacterController _characterController;
    private Health _health;
  
    private bool _canMove = true;
    
    void Start()
    {
        _characterController = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _health = GetComponent<Health>();
    }

    void Update()
    {
        
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        
        if (keyboard == null || mouse == null) return;
        float vertical   = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        float horizontal = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);

        Vector3 input = Vector3.ClampMagnitude(new Vector3(horizontal, 0f, vertical), 1f);
        Vector3 worldDirection = input;
        if (_camera)
            worldDirection = Quaternion.Euler(0f, _camera.transform.eulerAngles.y, 0f) * input;
        
        ApplyRotation(worldDirection);
        CheckInput(worldDirection,keyboard,mouse);
        
        // Apply movement after all calculations
        _characterController.Move(_moveDirection * Time.deltaTime);
       
      
    }
private void CheckInput(Vector3 input, Keyboard keyboard,Mouse mouse)
    {
        
        bool isRunning = keyboard.leftShiftKey.isPressed;
        float speed = _canMove ? (isRunning ? runSpeed : walkSpeed) : 0f;

        float y = _moveDirection.y;
        _moveDirection = input * speed;
        _moveDirection.y = y;
        
        if (keyboard.spaceKey.isPressed && _canMove && _characterController.isGrounded && canJump())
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

        if (keyboard.leftCtrlKey.isPressed && _canMove)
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
        if (mouse.rightButton.isPressed )
        {
            _health.Blocking();
        }
        else _health.NotBlocking();
    }

    private void ApplyRotation(Vector3 input )
    {
        
        if (input.sqrMagnitude == 0f) return;
        if (!_camera) return;
        
        var targetRotation = Quaternion.LookRotation(input, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, targetRotation, rotationspeed * Time.deltaTime);
        
       
       
    }

    private bool canJump()
    {
        return Time.time - lastGroundedTime <= coyoteTime;
    }

   
}
