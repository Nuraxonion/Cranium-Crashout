using System;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public Camera playerCamera;
    public float walkSpeed = 6f;
    public float runSpeed = 12f;
    public float jumpPower = 7f;
    public float gravity = 10f;
    public float lookSpeed = 2f;
    public float lookXLimit = 45f;
    public float defaultHeight = 2f;
    public float crouchHeight = 1f;
    public float crouchSpeed = 3f;
    public float _distanceToPlayer;
    
        
    [SerializeField] private MouseSensitivity _mouseSensitivity;
    
    private CameraRotation _cameraRotation;    
    [SerializeField] private CameraAngle _cameraAngle;    
    
    private Vector3 moveDirection = Vector3.zero;
    private float rotationX = 0;
    private CharacterController characterController;

    private Vector2 _input;

    private bool canMove = true;
    
    void Start()
    {
        _cameraAngle.max = 60;
        _cameraAngle.min = 25;
        
        _mouseSensitivity.horizontal = 20f;
        _mouseSensitivity.vertical = 20f;
        
        characterController = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _distanceToPlayer = Vector3.Distance(transform.position, playerCamera.transform.position) + 10f;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;
        if (keyboard == null || mouse == null) return;

        Vector3 forward = transform.TransformDirection(Vector3.forward);
        Vector3 right = transform.TransformDirection(Vector3.right);

        // Replaces Input.GetAxis("Vertical") / ("Horizontal")
        float vertical = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        float horizontal = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);

        bool isRunning = keyboard.leftShiftKey.isPressed;
        float curSpeedX = canMove ? (isRunning ? runSpeed : walkSpeed) * vertical : 0;
        float curSpeedY = canMove ? (isRunning ? runSpeed : walkSpeed) * horizontal : 0;
        float movementDirectionY = moveDirection.y;
        moveDirection = (forward * curSpeedX) + (right * curSpeedY);

        if (keyboard.spaceKey.isPressed && canMove && characterController.isGrounded)
        {
            moveDirection.y = jumpPower;
        }
        else
        {
            moveDirection.y = movementDirectionY;
        }

        if (!characterController.isGrounded)
        {
            moveDirection.y -= gravity * Time.deltaTime;
        }

        if (keyboard.rKey.isPressed && canMove)
        {
            characterController.height = crouchHeight;
            walkSpeed = crouchSpeed;
            runSpeed = crouchSpeed;
        }
        else
        {
            characterController.height = defaultHeight;
            walkSpeed = 6f;
            runSpeed = 12f;
        }

        characterController.Move(moveDirection * Time.deltaTime);
        // Camera control
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        _cameraRotation.Yaw += mouseDelta.x * _mouseSensitivity.horizontal * Time.deltaTime;
        _cameraRotation.Pitch += mouseDelta.y * _mouseSensitivity.vertical * Time.deltaTime;
        _cameraRotation.Pitch = Mathf.Clamp(_cameraRotation.Pitch, _cameraAngle.min, _cameraAngle.max);
      
    }

    private void LateUpdate()
    {
        // Update Player Camera Position
        playerCamera.transform.eulerAngles = new  Vector3(_cameraRotation.Pitch, _cameraRotation.Yaw, 0.0f);
        playerCamera.transform.position = transform.position - playerCamera.transform.forward * _distanceToPlayer;
    }

    public void Look(InputAction.CallbackContext context)
    {
        _input = context.ReadValue<Vector2>(); // Everytime mouse is move Vec2 Input gets updated
    }
    
}
[Serializable]
public struct MouseSensitivity
{
    public float horizontal;
    public float vertical;
}

public struct CameraRotation
{
    public float Pitch;
    public float Yaw;
}
[Serializable]
public struct CameraAngle
{
    public float min;
    public float max;

   
}
