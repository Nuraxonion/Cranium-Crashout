using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Drives the player's Animator from the existing gameplay scripts. Lives on the root of
/// Assets/Resources/PlayerBodyRig.prefab, which PlayerItemsSetup puts under Player > Body in every
/// level at runtime (no scene is edited). Built by Tools > Cranium Crashout > Setup Player Animation.
///
/// Parameters (PlayerAnimator.controller):
/// - Speed: horizontal ground speed (m/s), Idle below 0.1, Walk above.
/// - WalkSpeedMul: speed of the walk clip, Speed / Walk Clip Speed, capped (the walk is sped up for moveSpeed 8).
/// - Blocking, Aiming, Headless (bools); Hit, Dead, Throw, UseItem (triggers).
/// - Attack1/2/3 are set by PlayerCombat itself (its animator field is filled in here).
/// Hit, Dead, Throw, Aiming and Headless have no clips yet: they are set but nothing plays.
///
/// The head: each frame the Head Socket is moved onto the rig's head bone, so the attached head
/// moves with the animation. The socket stays where it is in the hierarchy, so throwing,
/// picking up and knock-off work as before.
/// </summary>
[DisallowMultipleComponent]
public class PlayerAnimator : MonoBehaviour
{
    private const string SpeedParam = "Speed";
    private const string WalkSpeedMulParam = "WalkSpeedMul";
    private const string BlockingParam = "Blocking";
    private const string AimingParam = "Aiming";
    private const string HeadlessParam = "Headless";
    private const string HitTrigger = "Hit";
    private const string DeadTrigger = "Dead";
    private const string ThrowTrigger = "Throw";
    private const string UseItemTrigger = "UseItem";

    [SerializeField] private Animator animator;

    [Header("Walk")]
    [Tooltip("Ground speed (m/s) at which the walk clip plays at its normal speed. Faster movement speeds the clip up.")]
    [Min(0.1f)] [SerializeField] private float walkClipSpeed = 3f;
    [Tooltip("The walk clip never plays faster than this (x normal speed).")]
    [Min(1f)] [SerializeField] private float maxWalkSpeedMul = 3f;
    [Tooltip("Smoothing of the Speed parameter (s).")]
    [Min(0f)] [SerializeField] private float speedDampTime = 0.08f;

    [Header("Head")]
    [Tooltip("Move the Head Socket onto the head bone every frame, so the head follows the animation.")]
    [SerializeField] private bool followHeadBone = true;
    [SerializeField] private string headBoneName = "QuickRigCharacter_Head";
    [Tooltip("On: the head keeps the distance to the head bone it has when the rig is added (old body proportions). Off: it sits Head Offset from the bone.")]
    [SerializeField] private bool autoHeadOffset = false;
    [Tooltip("Auto Head Offset off: the head sits this far from the head bone (m, in the body's axes: y = up, z = forward).")]
    [SerializeField] private Vector3 headOffset = new Vector3(0f, 0.2f, 0f);

    [Header("Look")]
    [Tooltip("Give the animated body the old static body's material.")]
    [SerializeField] private bool useOldBodyMaterial = true;

    private CharacterController characterController;
    private Health health;
    private HeadLauncher launcher;
    private HeadController head;
    private ConsumableManager items;
    private Transform headSocket;
    private Transform headBone;
    private Vector3 socketLocalPosition;   // socket position in head-bone space (auto offset)
    private Quaternion socketLocalRotation; // socket rotation in head-bone space
    private bool wasDead;

    private readonly HashSet<string> parameters = new HashSet<string>();
    private readonly Dictionary<string, int> firedTriggers = new Dictionary<string, int>(); // trigger -> frame

    /// <summary>The Animator this drives (on the model child).</summary>
    public Animator Animator => animator;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }
        if (animator == null)
        {
            Debug.LogWarning("PlayerAnimator: no Animator under " + name + ".", this);
            enabled = false;
            return;
        }
        animator.applyRootMotion = false;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            parameters.Add(p.name);
        }

        // The rig is put under Player > Body, so everything else is found in the parents.
        characterController = GetComponentInParent<CharacterController>();
        Transform player = characterController != null ? characterController.transform : transform.root;
        health = player.GetComponent<Health>();
        launcher = player.GetComponent<HeadLauncher>();
        head = player.GetComponentInChildren<HeadController>(true);
        items = player.GetComponentInChildren<ConsumableManager>(true);

        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat != null && combat.animator == null)
        {
            combat.animator = animator; // PlayerCombat sets Attack1/2/3 on it
        }

        // Awake runs right after the rig is created, still in its rest pose, so the offset is
        // measured against the same pose the level's Head Socket was placed for.
        headSocket = head != null ? head.HeadSocket : null;
        headBone = FindDeep(transform, headBoneName);
        if (followHeadBone && headSocket != null && headBone != null)
        {
            socketLocalPosition = headBone.InverseTransformPoint(headSocket.position);
            socketLocalRotation = Quaternion.Inverse(headBone.rotation) * headSocket.rotation;
        }
        else if (followHeadBone && player != transform)
        {
            Debug.LogWarning($"PlayerAnimator: head follow is off ({(headSocket == null ? "no Head Socket" : "no bone '" + headBoneName + "'")}).", this);
        }

        wasDead = health != null && health.IsDead;
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDamaged += HandleDamaged;
            health.OnDied += HandleDied;
        }
        if (head != null)
        {
            head.OnDetached += HandleDetached;
        }
        if (items != null)
        {
            items.ItemUsed += HandleItemUsed;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnDied -= HandleDied;
        }
        if (head != null)
        {
            head.OnDetached -= HandleDetached;
        }
        if (items != null)
        {
            items.ItemUsed -= HandleItemUsed;
        }
    }

    /// <summary>Gives the animated body the material of the old static body (called by PlayerItemsSetup).</summary>
    public void UseBodyMaterial(Renderer oldBody)
    {
        if (!useOldBodyMaterial || oldBody == null || oldBody.sharedMaterial == null)
        {
            return;
        }
        foreach (SkinnedMeshRenderer skinned in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            int count = Mathf.Max(1, skinned.sharedMesh != null ? skinned.sharedMesh.subMeshCount : 1);
            var materials = new Material[count];
            for (int i = 0; i < count; i++)
            {
                materials[i] = oldBody.sharedMaterial;
            }
            skinned.sharedMaterials = materials;
        }
    }

    private void Update()
    {
        if (characterController != null)
        {
            Vector3 velocity = characterController.velocity;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            SetFloat(SpeedParam, speed, speedDampTime);
            SetFloat(WalkSpeedMulParam, Mathf.Clamp(speed / walkClipSpeed, 1f, maxWalkSpeedMul), 0f);
        }

        SetBool(BlockingParam, health != null && health.IsBlocking);
        SetBool(AimingParam, launcher != null && launcher.IsAiming);
        SetBool(HeadlessParam, head != null && !head.IsAttached);

        // Respawn: start cleanly from Idle instead of a pose held from before the death.
        bool dead = health != null && health.IsDead;
        if (wasDead && !dead)
        {
            animator.Rebind();
        }
        wasDead = dead;
    }

    private void LateUpdate()
    {
        // Triggers without a matching transition (no clip yet) would stay set and fire much later
        // once a clip is added. The Animator has had one update to use them, so clear the rest.
        if (firedTriggers.Count > 0)
        {
            var done = new List<string>();
            foreach (KeyValuePair<string, int> fired in firedTriggers)
            {
                if (Time.frameCount > fired.Value)
                {
                    animator.ResetTrigger(fired.Key);
                    done.Add(fired.Key);
                }
            }
            foreach (string key in done)
            {
                firedTriggers.Remove(key);
            }
        }

        // After the Animator has posed the bones: put the socket (and the attached head) on the head bone.
        if (followHeadBone && headSocket != null && headBone != null)
        {
            Quaternion rotation = headBone.rotation * socketLocalRotation;
            Vector3 position = autoHeadOffset
                ? headBone.TransformPoint(socketLocalPosition)
                : headBone.position + transform.rotation * headOffset;
            headSocket.SetPositionAndRotation(position, rotation);
        }
    }

    private void HandleDamaged(DamageInfo info) => Fire(HitTrigger);
    private void HandleDied() => Fire(DeadTrigger);
    private void HandleDetached() => Fire(ThrowTrigger);
    private void HandleItemUsed(ConsumableData item) => Fire(UseItemTrigger);

    private void Fire(string trigger)
    {
        if (!parameters.Contains(trigger))
        {
            return;
        }
        animator.SetTrigger(trigger);
        firedTriggers[trigger] = Time.frameCount;
    }

    private void SetFloat(string param, float value, float damp)
    {
        if (!parameters.Contains(param))
        {
            return;
        }
        if (damp > 0f)
        {
            animator.SetFloat(param, value, damp, Time.deltaTime);
        }
        else
        {
            animator.SetFloat(param, value);
        }
    }

    private void SetBool(string param, bool value)
    {
        if (parameters.Contains(param))
        {
            animator.SetBool(param, value);
        }
    }

    private static Transform FindDeep(Transform parent, string childName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                return child;
            }
        }
        return null;
    }
}
