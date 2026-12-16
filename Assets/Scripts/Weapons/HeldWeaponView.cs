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
/// </summary>
[DisallowMultipleComponent]
public class HeldWeaponView : MonoBehaviour
{
    [Header("Holders (set by the setup tool)")]
    [SerializeField] private Transform weaponHolder;
    [SerializeField] private Transform shieldHolder;

    [Header("Models")]
    [Tooltip("Shown for a weapon without a Hand Model (e.g. the Axe until it has one). Empty = nothing.")]
    [SerializeField] private GameObject fallbackWeaponModel;

    private PlayerWeapon playerWeapon;
    private GameObject current;   // the model instance in the Weapon Holder
    private GameObject shownPrefab;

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
    }

    private void OnDestroy()
    {
        if (playerWeapon != null)
        {
            playerWeapon.WeaponChanged -= Show;
        }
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
