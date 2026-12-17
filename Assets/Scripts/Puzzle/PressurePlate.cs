using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum PlateMode
{
    /// <summary>Stays active once the thrown head has touched it (until <see cref="PressurePlate.ResetPlate"/>).</summary>
    Latch,
    /// <summary>Active only while the thrown head lies on it.</summary>
    Hold
}

/// <summary>
/// A plate that is pressed by the thrown head. Needs a trigger collider on the same GameObject.
///
/// Detection: only the head's solid sphere counts (non-trigger collider with a detached
/// <see cref="HeadController"/> in its parents). That excludes the head's pickup bubble and
/// hit zone (both triggers), the player body (HeadController sits on a child of the body, not
/// a parent) and enemies. The detached head has a dynamic Rigidbody, so a static trigger
/// without its own Rigidbody gets the trigger messages.
///
/// Make the trigger reach 0.3-0.5 m above the plate surface: continuous collision detection
/// doesn't apply to triggers, but a head touching the plate is then always inside it.
/// </summary>
[DisallowMultipleComponent]
public class PressurePlate : MonoBehaviour
{
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
    static readonly int ColorId = Shader.PropertyToID("_Color");         // fallback for other shaders

    [Header("Behaviour")]
    [Tooltip("Latch: stays active once the head hits it. Hold: active only while the head lies on it.")]
    [SerializeField] private PlateMode mode = PlateMode.Latch;

    [Header("Pressed visual (optional)")]
    [Tooltip("Child transform that moves down while the plate is active. Keep the trigger on this object, not on the moving child.")]
    [SerializeField] private Transform pressedVisual;

    [Tooltip("How far the visual moves down when pressed (m, in its parent's space).")]
    [SerializeField] private float pressedOffset = 0.05f;

    [Tooltip("How long the press / release movement takes (s).")]
    [SerializeField, Min(0.01f)] private float pressDuration = 0.1f;

    [Tooltip("Renderer whose colour shows the state. Uses a MaterialPropertyBlock, the material asset is not changed.")]
    [SerializeField] private Renderer colorRenderer;

    [SerializeField] private Color inactiveColor = new Color(0.8f, 0.1f, 0.1f);
    [SerializeField] private Color activeColor = new Color(0.15f, 0.85f, 0.25f);

    [Header("Sound (optional)")]
    [Tooltip("Plays Activated Clip (or the source's own clip if that is empty) when the plate activates.")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip activatedClip;

    [Header("Events")]
    public UnityEvent OnActivated = new UnityEvent();
    public UnityEvent OnDeactivated = new UnityEvent();

    [Header("Debug")]
    [Tooltip("Log every state change to the Console.")]
    [SerializeField] private bool debugLogs;

    /// <summary>True while the plate counts as pressed.</summary>
    public bool IsActive { get; private set; }

    public PlateMode Mode => mode;

    /// <summary>Raised on every state change: the plate and its new IsActive value.</summary>
    public event Action<PressurePlate, bool> StateChanged;

    // Head colliders currently inside the trigger (needed for Hold).
    private readonly HashSet<Collider> headsInside = new HashSet<Collider>();

    private Vector3 visualRestPosition;
    private MaterialPropertyBlock propertyBlock;

    private void Awake()
    {
        Collider trigger = GetComponent<Collider>();
        if (trigger == null)
        {
            Debug.LogError(name + ": PressurePlate needs a Collider with 'Is Trigger' on the same GameObject. The plate can't be pressed.", this);
        }
        else if (!trigger.isTrigger)
        {
            Debug.LogWarning(name + ": the plate's collider is not set to 'Is Trigger'. The head will only bounce off it and never press it.", this);
        }

        if (pressedVisual != null)
        {
            visualRestPosition = pressedVisual.localPosition;
        }
        ApplyColor();
    }

    private void OnDisable()
    {
        // Exit messages don't arrive while disabled, so forget what was inside. No events here
        // (this also runs on scene unload); a Hold plate turns itself off in its next Update
        // if the head isn't back inside by then.
        headsInside.Clear();
    }

    private void OnTriggerEnter(Collider other) => TryAdd(other);

    // Stay as well as Enter: after ResetPlate, or if the head was already lying here,
    // there is no new Enter. The detached head never sleeps (HeadController), so Stay keeps coming.
    private void OnTriggerStay(Collider other) => TryAdd(other);

    private void OnTriggerExit(Collider other)
    {
        if (headsInside.Remove(other) && mode == PlateMode.Hold && headsInside.Count == 0)
        {
            SetActive(false);
        }
    }

    private void Update()
    {
        // Picking the head up (or the R respawn) switches its collider off and moves it to the
        // body, which doesn't reliably send OnTriggerExit. Re-check what we think is inside.
        if (mode == PlateMode.Hold && IsActive)
        {
            headsInside.RemoveWhere(c => !IsDetachedHead(c));
            if (headsInside.Count == 0)
            {
                SetActive(false);
            }
        }

        UpdatePressedVisual();
    }

    /// <summary>Turns the plate off and forgets the head. For checkpoints or level resets.</summary>
    public void ResetPlate()
    {
        headsInside.Clear();
        SetActive(false);
    }

    private void TryAdd(Collider other)
    {
        if (!IsDetachedHead(other))
        {
            return;
        }
        headsInside.Add(other);
        SetActive(true);
    }

    /// <summary>True only for the solid collider of a head that has been thrown or knocked off.</summary>
    private static bool IsDetachedHead(Collider c)
    {
        if (c == null || c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy)
        {
            return false;
        }
        HeadController head = c.GetComponentInParent<HeadController>();
        return head != null && head.isActiveAndEnabled && !head.IsAttached;
    }

    private void SetActive(bool active)
    {
        if (IsActive == active)
        {
            return;
        }
        IsActive = active;
        ApplyColor();

        if (debugLogs)
        {
            Debug.Log($"[PressurePlate] {name}: {(active ? "activated" : "deactivated")} ({mode})", this);
        }

        if (active)
        {
            PlaySound();
        }

        StateChanged?.Invoke(this, active);
        if (active)
        {
            OnActivated.Invoke();
        }
        else
        {
            OnDeactivated.Invoke();
        }
    }

    private void UpdatePressedVisual()
    {
        if (pressedVisual == null)
        {
            return;
        }
        Vector3 target = visualRestPosition + (IsActive ? Vector3.down * pressedOffset : Vector3.zero);
        float step = Mathf.Abs(pressedOffset) / pressDuration * Time.deltaTime;
        pressedVisual.localPosition = Vector3.MoveTowards(pressedVisual.localPosition, target, step);
    }

    private void ApplyColor()
    {
        if (colorRenderer == null)
        {
            return;
        }
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }
        Color color = IsActive ? activeColor : inactiveColor;
        colorRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        propertyBlock.SetColor(ColorId, color);
        colorRenderer.SetPropertyBlock(propertyBlock);
    }

    private void PlaySound()
    {
        // No own AudioSource set up: use the shared plate sound from the SfxLibrary.
        if (audioSource == null)
        {
            GameSfx.Play(SfxId.PressurePlate, transform.position);
            return;
        }
        if (activatedClip != null)
        {
            audioSource.PlayOneShot(activatedClip);
        }
        else if (audioSource.clip != null)
        {
            audioSource.Play();
        }
    }
}
