using UnityEngine;
using System;
using UnityEngine.InputSystem;
public class CameraControl : MonoBehaviour
{
    public Camera playerCamera;
    [SerializeField] Transform target;
    [SerializeField]private float _distanceToPlayer;
    [SerializeField] PlayerSettings playerSettings;
    private CameraRotation _cameraRotation;    
    [SerializeField] private CameraAngle _cameraAngle; 
    
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _cameraAngle.max = 60;
        _cameraAngle.min = 25;
        
        _distanceToPlayer = Vector3.Distance(target.position, playerCamera.transform.position) + 10f;
    }

    // Update is called once per frame
    void Update()
    {
        // Camera control
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        _cameraRotation.Yaw += mouseDelta.x * playerSettings.lookSensitivity.x * Time.deltaTime;
        _cameraRotation.Pitch += mouseDelta.y * playerSettings.lookSensitivity.y * Time.deltaTime;
        _cameraRotation.Pitch = Mathf.Clamp(_cameraRotation.Pitch, _cameraAngle.min, _cameraAngle.max);
       
        
    }
    private void LateUpdate()
    {
        // Update Player Camera Position
        playerCamera.transform.eulerAngles = new  Vector3(_cameraRotation.Pitch, _cameraRotation.Yaw, 0.0f);
        playerCamera.transform.position = target.position - playerCamera.transform.forward * _distanceToPlayer;
    }
    
 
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
