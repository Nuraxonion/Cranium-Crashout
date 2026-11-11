using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Throws the head along the camera's aim and hands the camera over to it.
/// Lives on the body, so ThirdPersonCamera stays a plain orbit camera that
/// knows nothing about heads.
/// </summary>
[RequireComponent(typeof(TrajectoryPredictor))]
public class HeadLauncher : MonoBehaviour
{
    TrajectoryPredictor trajectoryPredictor;
    
    [Header("Throw")]
    [Tooltip("Impulse magnitude applied to the head on launch.")]
    [SerializeField] private float launchForce = 8f;

    private float _additionalForce;
    
    [SerializeField] private float forceIncreaseRate = 0.5f;
    [SerializeField] private float maxForce = 4f;
    [Tooltip("Degrees of upward bias added to the aim direction.")]
    [SerializeField] private float launchAngle = 20f;

    [Tooltip("On: looking up throws high and looking down throws low. Off: always the same arc.")]
    [SerializeField] private bool useCameraPitch = true;

    [Header("Camera framing: body")]
    [SerializeField] private float bodyDistance = 4.5f;
    [SerializeField] private float bodyHeight = 1.4f;
    
    [Header("Camera framing: throw")]
    [SerializeField] private float throwCamDistance = 4.5f;
    [SerializeField] private float throwCamHeight = 1.4f;

    [Header("Camera framing: head")]
    [Tooltip("Shorter than the body distance, so the view sits down near the skull.")]
    [SerializeField] private Rigidbody Head;
    [SerializeField] private float headDistance = 1.5f;
    [SerializeField] private float headHeight = 0.4f;

    [Header("References")]
    [SerializeField] private HeadController headController;
    [SerializeField] private ThirdPersonCamera cameraRig;
    private bool toggleLine = false;
    [Tooltip("What the camera returns to when the head is back on. Usually the body root.")]
    [SerializeField] private Transform bodyTarget;
    [SerializeField] private Transform headSocket;
    [SerializeField] private Transform throwCam;
    [SerializeField] private Transform throwSocket;

    /// <summary>The head this launcher throws. Settable so the scene builder can wire it up.</summary>
    public HeadController HeadController
    {
        get => headController;
        set => headController = value;
    }

    /// <summary>The camera that follows the throw. Settable so the scene builder can wire it up.</summary>
    public ThirdPersonCamera CameraRig
    {
        get => cameraRig;
        set => cameraRig = value;
    }

    /// <summary>What the camera frames while the head is attached.</summary>
    public Transform BodyTarget
    {
        get => bodyTarget;
        set => bodyTarget = value;
    }

    /// <summary>True while F is held and the head is still attached (aiming a throw).</summary>
    public bool IsAiming { get; private set; }

    private void OnEnable()
    {
        trajectoryPredictor = GetComponent<TrajectoryPredictor>();
        
        if (headController != null)
        {
            headController.OnDetached += FocusHead;
            headController.OnReattached += FocusBody;
        }
    }

    private void OnDisable()
    {
        if (headController != null)
        {
            headController.OnDetached -= FocusHead;
            headController.OnReattached -= FocusBody;
        }
    }

    private void Start()
    {
        // Make the camera's live values agree with these presets from frame one.
        if (cameraRig !=  null && bodyTarget != null  && headController != null && headController.IsAttached)
        {
            cameraRig.SetTarget(bodyTarget, bodyDistance, bodyHeight);
        }
    }

    private void Update()
    {
        
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null || headController == null)
        {
            IsAiming = false;
            return;
        }
        float scroll = mouse.scroll.ReadValue().y;

        // Set before a possible throw, so it stays true for the whole frame of the throw click.
        IsAiming = keyboard.fKey.isPressed && headController.IsAttached && Head;

        // Throw only. Once the head is off, you walk the body over to it to get it back.
        if (IsAiming)
        {
            // Change to Throw Camera & Show Prediction line
            if (Head.transform.parent != throwCam) FocusThrow();
            Predict();
            if (!toggleLine) TogglePredictLine(); 
            if (scroll > 0f)
            {

                _additionalForce += forceIncreaseRate;
            }
            else if (scroll < 0f)
            {
                _additionalForce -= forceIncreaseRate;
            }
            _additionalForce= Mathf.Clamp(_additionalForce,0f,maxForce);
            
            
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Throw();
                if (toggleLine) TogglePredictLine(); 
                _additionalForce = 0f; // reset force
            }
        }
        // put Head back to body and  Change Cam to body , turn off prediction line
        if (!keyboard.fKey.isPressed)
        {
            if(headController.IsAttached)FocusBody();
            if (toggleLine) TogglePredictLine(); 
            _additionalForce = 0f; // reset force
        }

        // Respawn. Deliberately Reattach rather than TryPickUp, so it bypasses the pickup
        // cooldown and always works — it exists to rescue a demo, not to be balanced.
        if (keyboard.rKey.wasPressedThisFrame)
        {
            headController.Reattach();
        }
    }

    /// <summary>Launches the head along the current aim.</summary>
    public void Throw()
    {
        headController.Detach(ComputeLaunchDirection() * (launchForce+_additionalForce));
    }

    /// <summary>
    /// Aim direction: the camera's facing, biased upward by <see cref="launchAngle"/>.
    /// </summary>
    private Vector3 ComputeLaunchDirection()
    {
        Transform cam = cameraRig  ? cameraRig.transform : transform;

        if (useCameraPitch)
        {
            // Negative angle around the right axis pitches the direction up in Unity.
            return Quaternion.AngleAxis(-launchAngle, cam.right) * cam.forward;
        }

        Vector3 flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up);

        // Straight down (or up) flattens to nothing; fall back to the body's own facing.
        flat = flat.sqrMagnitude > 0.0001f ? flat.normalized : transform.forward;

        float radians = launchAngle * Mathf.Deg2Rad;
        return flat * Mathf.Cos(radians) + Vector3.up * Mathf.Sin(radians);
    }

    private void FocusHead()
    {
        if (cameraRig != null)
        {
            cameraRig.SetTarget(headController.transform, headDistance, headHeight);
        }
    }

    private void FocusBody()
    {
        
        if (cameraRig != null && bodyTarget != null)
        {
            Head.transform.SetParent(headSocket,worldPositionStays:false);
            cameraRig.SetTarget(bodyTarget, bodyDistance, bodyHeight);
        }
    }
    private void FocusThrow()
    {
        
        if (cameraRig != null && bodyTarget != null )
        {
            Head.transform.SetParent(throwSocket,worldPositionStays:false);
            cameraRig.SetTarget(throwCam, throwCamDistance, throwCamHeight);
        }
    }

    void Predict()
    {
        trajectoryPredictor.PredictTrajectory(ProjectileData());
    }

    void TogglePredictLine()
    {
        toggleLine = !toggleLine;
        trajectoryPredictor.SetTrajectoryVisible(toggleLine);
    }
 
    ProjectileProperties ProjectileData()
    {
        
        ProjectileProperties properties = new ProjectileProperties();

        properties.direction = ComputeLaunchDirection();
        properties.initialPosition = Head.position;
        properties.initialSpeed = launchForce+_additionalForce;
        properties.mass = Head.mass;
        properties.LinearDamping = Head.linearDamping;

        return properties;
    }
}
