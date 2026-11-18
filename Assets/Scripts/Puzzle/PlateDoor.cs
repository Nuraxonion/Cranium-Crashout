using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A door that slides open when enough <see cref="PressurePlate"/>s are active.
///
/// Opening: when ActiveCount reaches RequiredCount the door slides by openOffset over
/// openDuration. If the requirement is lost again (a Hold plate released) it slides back,
/// unless it has already opened fully and stayOpenOnceOpened is on.
///
/// Movement: if the door has a collider, it moves through a kinematic Rigidbody
/// (MovePosition in FixedUpdate). One is added at runtime if missing, but adding it in the
/// Inspector is clearer. Without any collider it simply moves its transform.
/// </summary>
[DisallowMultipleComponent]
public class PlateDoor : MonoBehaviour
{
    [Header("Plates")]
    [SerializeField] private List<PressurePlate> plates = new List<PressurePlate>();

    [Tooltip("How many plates must be active at once. 0 = all assigned plates.")]
    [SerializeField, Min(0)] private int requiredCount = 0;

    [Header("Movement")]
    [Tooltip("The part that moves. Empty = this GameObject.")]
    [SerializeField] private Transform door;

    [Tooltip("Where the open door sits relative to the closed one, in the door's parent space (added to its local position). E.g. (0, 3, 0) = 3 m up.")]
    [SerializeField] private Vector3 openOffset = new Vector3(0f, 3f, 0f);

    [Tooltip("Seconds for a full open or close.")]
    [SerializeField, Min(0.01f)] private float openDuration = 1.5f;

    [Tooltip("Once fully open, the door never closes again, even if plates deactivate.")]
    [SerializeField] private bool stayOpenOnceOpened = true;

    [Header("Sound (optional)")]
    [Tooltip("Plays Open Clip (or the source's own clip if that is empty) when the door starts to open.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;

    [Header("Events")]
    public UnityEvent OnOpened = new UnityEvent();
    public UnityEvent OnClosed = new UnityEvent();

    [Header("Debug")]
    [Tooltip("Log progress and open/close to the Console.")]
    [SerializeField] private bool debugLogs;

    /// <summary>Assigned plates that are currently active.</summary>
    public int ActiveCount { get; private set; }

    /// <summary>Plates needed to open: requiredCount, or all assigned plates if that is 0.</summary>
    public int RequiredCount
    {
        get
        {
            int assigned = AssignedPlateCount();
            return requiredCount <= 0 ? assigned : Mathf.Min(requiredCount, assigned);
        }
    }

    /// <summary>ActiveCount / RequiredCount, 0..1. For a HUD.</summary>
    public float Progress => RequiredCount == 0 ? 0f : Mathf.Clamp01((float)ActiveCount / RequiredCount);

    /// <summary>True when the door has fully opened.</summary>
    public bool IsOpen => openAmount >= 1f;

    /// <summary>Raised when ActiveCount changes: (active, required).</summary>
    public event Action<int, int> ProgressChanged;

    private Vector3 closedLocalPosition;
    private Rigidbody body;
    private float openAmount;       // 0 = closed, 1 = open (linear; eased when applied)
    private bool requirementMet;
    private bool latchedOpen;       // fully opened with stayOpenOnceOpened
    private bool isOpening;         // for the sound: play once per opening
    private bool reportedOpen;
    private bool reportedClosed = true;

    private Transform Door => door != null ? door : transform;

    private void Awake()
    {
        closedLocalPosition = Door.localPosition;

        body = Door.GetComponent<Rigidbody>();
        if (body == null && Door.GetComponentInChildren<Collider>() != null)
        {
            // A collider moved by its transform every frame is expensive and pushes the
            // head badly; a kinematic Rigidbody moved with MovePosition does both properly.
            body = Door.gameObject.AddComponent<Rigidbody>();
            if (debugLogs)
            {
                Debug.Log($"[PlateDoor] {name}: added a kinematic Rigidbody to '{Door.name}'. Add it in the Inspector to make it explicit.", this);
            }
        }
        if (body != null)
        {
            if (!body.isKinematic)
            {
                Debug.LogWarning($"[PlateDoor] {name}: the door's Rigidbody was not kinematic; making it kinematic so the door follows its path.", this);
            }
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        int empty = plates.Count - AssignedPlateCount();
        if (empty > 0)
        {
            Debug.LogWarning($"[PlateDoor] {name}: {empty} empty plate slot(s) in the list; they are ignored.", this);
        }
        if (AssignedPlateCount() == 0)
        {
            Debug.LogWarning($"[PlateDoor] {name}: no plates assigned, the door will never open.", this);
        }
    }

    private void OnEnable()
    {
        foreach (PressurePlate plate in plates)
        {
            if (plate != null)
            {
                plate.StateChanged += HandlePlateChanged;
            }
        }
        Recount(force: true);
    }

    private void OnDisable()
    {
        foreach (PressurePlate plate in plates)
        {
            if (plate != null)
            {
                plate.StateChanged -= HandlePlateChanged;
            }
        }
    }

    private void Update()
    {
        if (body == null)
        {
            Step(Time.deltaTime);
        }
    }

    private void FixedUpdate()
    {
        if (body != null)
        {
            Step(Time.fixedDeltaTime);
        }
    }

    private void HandlePlateChanged(PressurePlate plate, bool active)
    {
        Recount(force: false);
    }

    private void Recount(bool force)
    {
        int active = 0;
        foreach (PressurePlate plate in plates)
        {
            if (plate != null && plate.IsActive)
            {
                active++;
            }
        }

        bool changed = active != ActiveCount;
        ActiveCount = active;
        int required = RequiredCount;
        requirementMet = required > 0 && ActiveCount >= required;

        if (changed || force)
        {
            if (debugLogs && changed)
            {
                Debug.Log($"[PlateDoor] {name}: {ActiveCount}/{required} plates active" + (requirementMet ? " - opening" : ""), this);
            }
            ProgressChanged?.Invoke(ActiveCount, required);
        }
    }

    private void Step(float deltaTime)
    {
        float goal = requirementMet || latchedOpen ? 1f : 0f;
        if (openAmount == goal) // MoveTowards lands exactly on the goal
        {
            isOpening = false;
            return;
        }

        if (goal > openAmount && !isOpening)
        {
            isOpening = true;
            PlaySound();
        }
        else if (goal < openAmount)
        {
            isOpening = false;
        }

        openAmount = Mathf.MoveTowards(openAmount, goal, deltaTime / openDuration);
        ApplyPosition();

        if (openAmount > 0f)
        {
            reportedClosed = false;
        }
        if (openAmount < 1f)
        {
            reportedOpen = false;
        }

        if (openAmount >= 1f && !reportedOpen)
        {
            reportedOpen = true;
            if (stayOpenOnceOpened)
            {
                latchedOpen = true;
            }
            if (debugLogs)
            {
                Debug.Log($"[PlateDoor] {name}: opened" + (latchedOpen ? " (stays open)" : ""), this);
            }
            OnOpened.Invoke();
        }
        else if (openAmount <= 0f && !reportedClosed)
        {
            reportedClosed = true;
            if (debugLogs)
            {
                Debug.Log($"[PlateDoor] {name}: closed", this);
            }
            OnClosed.Invoke();
        }
    }

    private void ApplyPosition()
    {
        Vector3 local = closedLocalPosition + openOffset * Mathf.SmoothStep(0f, 1f, openAmount);
        if (body != null)
        {
            Transform parent = Door.parent;
            body.MovePosition(parent != null ? parent.TransformPoint(local) : local);
        }
        else
        {
            Door.localPosition = local;
        }
    }

    private void PlaySound()
    {
        if (audioSource == null)
        {
            return;
        }
        if (openClip != null)
        {
            audioSource.PlayOneShot(openClip);
        }
        else if (audioSource.clip != null)
        {
            audioSource.Play();
        }
    }

    private int AssignedPlateCount()
    {
        int count = 0;
        foreach (PressurePlate plate in plates)
        {
            if (plate != null)
            {
                count++;
            }
        }
        return count;
    }

    private void OnDrawGizmos()
    {
        Transform d = Door;
        Vector3 from = d.position;
        int empty = 0;

        // Plate links: green = active, red = inactive (always red outside Play mode).
        foreach (PressurePlate plate in plates)
        {
            if (plate == null)
            {
                empty++;
                continue;
            }
            Gizmos.color = plate.IsActive ? Color.green : Color.red;
            Gizmos.DrawLine(from, plate.transform.position);
        }

        // Open position.
        Vector3 closedLocal = Application.isPlaying ? closedLocalPosition : d.localPosition;
        Vector3 openLocal = closedLocal + openOffset;
        Vector3 closedWorld = d.parent != null ? d.parent.TransformPoint(closedLocal) : closedLocal;
        Vector3 openWorld = d.parent != null ? d.parent.TransformPoint(openLocal) : openLocal;
        Renderer r = d.GetComponentInChildren<Renderer>();
        Vector3 size = r != null ? r.bounds.size : Vector3.one;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(closedWorld, openWorld);
        Gizmos.DrawWireCube(openWorld + (r != null ? r.bounds.center - d.position : Vector3.zero), size);

#if UNITY_EDITOR
        if (empty > 0)
        {
            UnityEditor.Handles.color = Color.red;
            UnityEditor.Handles.Label(from + Vector3.up * 1.5f, $"PlateDoor: {empty} empty plate slot(s)");
        }
#endif
    }
}
