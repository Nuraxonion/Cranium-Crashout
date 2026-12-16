using System;
using UnityEngine;

/// <summary>
/// Shows the equipped weapon in the player's right hand. Lives on the root of
/// Assets/Resources/PlayerBodyRig.prefab, built by Tools > Cranium Crashout > Setup Player Animation,
/// together with the two holders under the hand bones:
/// - Weapon Holder (right hand): gets the equipped weapon's Hand Model (WeaponData), or the fallback
///   (the sword) if that weapon has none yet. Swapped whenever PlayerWeapon.WeaponChanged fires
///   (start weapon, pickup, loaded save). No weapon at all = empty hand.
/// - Shield Holder (left hand): the shield, always there (part of the prefab).
///
/// The holders' position, rotation and scale are the grip alignment: tune them once on the prefab.
/// Each hand model's own offset (its grip) is set in its prefab, e.g. HandSword.prefab.
///
/// Using a crystal: an "Item Holder" is created at runtime under the right hand bone. When a crystal is
/// used (ConsumableManager.ItemUsed), a small copy of its model appears there and the weapon (with its
/// outline) is hidden. At Press Time of the use animation (the crystal pressed to the chest), or when
/// the animation is cut short, the crystal disappears and ConsumableManager.FinishUse lets the gem leave
/// the HUD slot. The weapon comes back when the use animation blends out. The Use Crystal values below
/// are read live, so they can be tuned in Play mode on the PlayerBodyRig prefab instance.
/// </summary>
[DisallowMultipleComponent]
public class HeldWeaponView : MonoBehaviour
{
    private const string ItemHolderName = "Item Holder";
    private const float StateStartTimeout = 0.5f; // the use animation must start within this, else clean up

    [Header("Holders (set by the setup tool)")]
    [SerializeField] private Transform weaponHolder;
    [SerializeField] private Transform shieldHolder;

    [Header("Models")]
    [Tooltip("Shown for a weapon without a Hand Model (e.g. the Axe until it has one). Empty = nothing.")]
    [SerializeField] private GameObject fallbackWeaponModel;

    [Header("Use Crystal")]
    [Tooltip("Animator state that plays when a crystal is used.")]
    [SerializeField] private string useStateName = "UseHeal";
    [Tooltip("When in the use animation (0 = start, 1 = end) the crystal is pressed to the chest: it disappears from the hand and the gem leaves the HUD slot.")]
    [SerializeField, Range(0f, 1f)] private float pressTime = 0.6f;
    [Tooltip("Size of the crystal in the hand, relative to the crystal lying in the level.")]
    [SerializeField, Min(0.01f)] private float crystalHandScale = 0.3f;
    [Tooltip("Crystal position relative to the right hand bone (meters, in the hand's space).")]
    [SerializeField] private Vector3 crystalHandPosition = Vector3.zero;
    [Tooltip("Crystal rotation relative to the right hand bone.")]
    [SerializeField] private Vector3 crystalHandRotation = Vector3.zero;
    [Tooltip("Hide the weapon (and its outline) while the crystal is in the hand.")]
    [SerializeField] private bool hideWeaponDuringUse = true;

    private PlayerWeapon playerWeapon;
    private GameObject current;   // the model instance in the Weapon Holder
    private GameObject shownPrefab;

    private ConsumableManager items;
    private Animator animator;
    private Transform itemHolder;
    private GameObject crystal;        // the crystal copy in the hand
    private bool useRunning;           // from ItemUsed until the use animation is left
    private bool useStateSeen;
    private float useStartTime;
    private bool weaponHidden;
    private bool weaponSwappedWhileHidden;

    /// <summary>Right-hand holder (the weapon model is its child).</summary>
    public Transform WeaponHolder => weaponHolder;

    /// <summary>Left-hand holder (the shield is its child).</summary>
    public Transform ShieldHolder => shieldHolder;

    /// <summary>Raised after the weapon model was swapped, e.g. so PlayerOutline rebuilds its copies.</summary>
    public event Action ModelsChanged;

    private void Awake()
    {
        FindPlayerWeapon();
    }

    private void Start()
    {
        // PlayerItemsSetup may add PlayerWeapon after this rig's Awake.
        FindPlayerWeapon();
        Show(playerWeapon != null ? playerWeapon.currentWeapon : null);

        animator = GetComponentInChildren<Animator>();
        items = GetComponentInParent<ConsumableManager>();
        if (items != null)
        {
            items.ItemUsed += HandleItemUsed;
        }
    }

    private void OnDestroy()
    {
        if (playerWeapon != null)
        {
            playerWeapon.WeaponChanged -= Show;
        }
        if (items != null)
        {
            items.ItemUsed -= HandleItemUsed;
        }
    }

    // ------------------------------------------------------------ use crystal

    private void HandleItemUsed(ConsumableData item)
    {
        // A second use while the first is still running: finish the first one right away.
        if (useRunning)
        {
            EndUse();
        }
        useRunning = true;
        useStateSeen = false;
        useStartTime = Time.time;

        ShowCrystal(item != null ? item.model : null);
        if (hideWeaponDuringUse && weaponHolder != null)
        {
            weaponHolder.gameObject.SetActive(false); // hides the weapon's outline copies too (they are its children)
            weaponHidden = true;
        }
    }

    private void Update()
    {
        if (!useRunning)
        {
            return;
        }
        if (crystal != null)
        {
            ApplyItemHolderPose(); // live, so the grip can be tuned in Play mode
        }

        bool inUseState = false;
        bool leavingUseState = false;
        float time = 0f;
        if (animator != null && animator.isActiveAndEnabled)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(useStateName))
            {
                inUseState = true;
                time = state.normalizedTime;
                leavingUseState = animator.IsInTransition(0) && !animator.GetNextAnimatorStateInfo(0).IsName(useStateName);
            }
            else if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(useStateName))
            {
                useStartTime = Time.time; // blending in: the animation has started
            }
        }

        if (inUseState)
        {
            useStateSeen = true;
            if (crystal != null && time >= pressTime)
            {
                PressCrystal();
            }
            if (leavingUseState)
            {
                EndUse(); // blending back out (end of the clip, or cut short by a hit / death)
            }
        }
        else if (useStateSeen || Time.time - useStartTime > StateStartTimeout)
        {
            EndUse(); // left the animation, or it never started (no animator, dead, ...)
        }
    }

    // The crystal is pressed to the chest: gone from the hand, gone from the HUD slot.
    private void PressCrystal()
    {
        if (crystal != null)
        {
            crystal.SetActive(false);
            Destroy(crystal);
            crystal = null;
        }
        if (items != null)
        {
            items.FinishUse();
        }
    }

    private void EndUse()
    {
        PressCrystal();
        useRunning = false;
        if (weaponHidden && weaponHolder != null)
        {
            weaponHolder.gameObject.SetActive(true);
            weaponHidden = false;
            if (weaponSwappedWhileHidden)
            {
                weaponSwappedWhileHidden = false;
                ModelsChanged?.Invoke(); // the outline skipped the inactive new model: rebuild it now
            }
        }
    }

    private void ShowCrystal(GameObject prefab)
    {
        PressCrystal();
        if (prefab == null || !EnsureItemHolder())
        {
            return;
        }
        ApplyItemHolderPose();

        // Built while the holder is inactive, so the copy's own scripts (ConsumableItem, ...) never run:
        // they, its physics and its colliders are removed before it is shown.
        itemHolder.gameObject.SetActive(false);
        crystal = Instantiate(prefab, itemHolder, false);
        crystal.name = prefab.name + " (in hand)";
        crystal.transform.localPosition = Vector3.zero;
        crystal.transform.localRotation = Quaternion.identity;
        foreach (MonoBehaviour script in crystal.GetComponentsInChildren<MonoBehaviour>(true))
        {
            DestroyImmediate(script);
        }
        foreach (Rigidbody body in crystal.GetComponentsInChildren<Rigidbody>(true))
        {
            DestroyImmediate(body);
        }
        foreach (Collider c in crystal.GetComponentsInChildren<Collider>(true))
        {
            DestroyImmediate(c);
        }
        SetLayerRecursively(crystal.transform, itemHolder.gameObject.layer);
        itemHolder.gameObject.SetActive(true);
    }

    // The Item Holder sits under the right hand bone (the Weapon Holder's parent), at world scale 1.
    private bool EnsureItemHolder()
    {
        if (itemHolder != null)
        {
            return true;
        }
        Transform hand = weaponHolder != null ? weaponHolder.parent : null;
        if (hand == null)
        {
            Debug.LogWarning("HeldWeaponView: no right hand (Weapon Holder not set), the used crystal isn't shown in the hand.", this);
            return false;
        }
        itemHolder = new GameObject(ItemHolderName).transform;
        itemHolder.SetParent(hand, false);
        itemHolder.gameObject.layer = weaponHolder.gameObject.layer;
        return true;
    }

    private void ApplyItemHolderPose()
    {
        if (itemHolder == null)
        {
            return;
        }
        Transform hand = itemHolder.parent;
        itemHolder.localPosition = hand != null ? DivideByScale(crystalHandPosition, hand.lossyScale) : crystalHandPosition;
        itemHolder.localRotation = Quaternion.Euler(crystalHandRotation);
        // World scale = Crystal Hand Scale, whatever the bone's own scale is.
        Vector3 boneScale = hand != null ? hand.lossyScale : Vector3.one;
        itemHolder.localScale = DivideByScale(Vector3.one * crystalHandScale, boneScale);
    }

    private static Vector3 DivideByScale(Vector3 v, Vector3 scale)
    {
        return new Vector3(SafeDivide(v.x, scale.x), SafeDivide(v.y, scale.y), SafeDivide(v.z, scale.z));
    }

    private static float SafeDivide(float value, float by)
    {
        return Mathf.Abs(by) > 1e-6f ? value / by : value;
    }

    private void FindPlayerWeapon()
    {
        if (playerWeapon != null)
        {
            return;
        }
        playerWeapon = GetComponentInParent<PlayerWeapon>();
        if (playerWeapon != null)
        {
            playerWeapon.WeaponChanged += Show;
        }
    }

    private void Show(WeaponData weapon)
    {
        if (weaponHolder == null)
        {
            return;
        }

        GameObject prefab = null;
        if (weapon != null)
        {
            prefab = weapon.handModel != null ? weapon.handModel : fallbackWeaponModel;
        }
        if (prefab == shownPrefab && (current != null || prefab == null))
        {
            return; // same model (e.g. Sword -> Axe both show the fallback): keep it
        }

        if (current != null)
        {
            // Inactive first, so anything looking for the holder's renderers this frame (PlayerOutline)
            // no longer sees it; Destroy only happens at the end of the frame.
            current.SetActive(false);
            Destroy(current);
            current = null;
        }
        shownPrefab = prefab;

        if (prefab != null)
        {
            current = Instantiate(prefab, weaponHolder, false);
            current.name = prefab.name;
            // A hand model is only for looks: no colliders (head throw, enemy sight lines, pickups).
            foreach (Collider c in current.GetComponentsInChildren<Collider>(true))
            {
                Destroy(c);
            }
            SetLayerRecursively(current.transform, weaponHolder.gameObject.layer);
        }

        if (weaponHidden)
        {
            weaponSwappedWhileHidden = true; // the outline is rebuilt when the weapon is shown again
        }
        ModelsChanged?.Invoke();
    }

    private static void SetLayerRecursively(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t)
        {
            SetLayerRecursively(child, layer);
        }
    }
}
