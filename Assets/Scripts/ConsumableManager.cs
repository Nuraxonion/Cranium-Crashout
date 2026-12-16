using UnityEngine;

/// <summary>
/// Holds one crystal and uses it with the Use Item action.
/// - Pickup: nothing is shown on the player; the HUD slot (CrystalSlotView) shows the gem.
/// - Use: the effect and sound happen right away. The crystal then appears in the right hand during the
///   use animation (HeldWeaponView), which calls <see cref="FinishUse"/> when it is pressed to the chest;
///   only then does the gem leave the HUD slot (<see cref="ShownItem"/>).
/// </summary>
public class ConsumableManager : MonoBehaviour
{
    [Tooltip("The Player root (holds Health, PlayerCombat, PlayerMovement): the object a used item acts on. Empty = found via the Health component in the parents.")]
    public GameObject itemUser;

    [Tooltip("Seconds after a use at most until the gem leaves the HUD slot, in case no animation reports the 'pressed to the chest' moment (e.g. no animated body).")]
    [SerializeField, Min(0f)] private float finishUseTimeout = 3f;

    ConsumableData heldItem;
    ConsumableData usingItem;  // used, but the use animation hasn't pressed it to the chest yet
    float usingSince;

    /// <summary>The crystal held right now (null = none). Saved by ItemProgress.</summary>
    public ConsumableData HeldItem => heldItem;

    /// <summary>What the HUD slot shows: the held crystal, else the one still being used, else null.</summary>
    public ConsumableData ShownItem => heldItem != null ? heldItem : usingItem;

    /// <summary>Raised after the held item was used (PlayerAnimator plays the use animation, HeldWeaponView shows it in the hand).</summary>
    public event System.Action<ConsumableData> ItemUsed;

    /// <summary>Raised whenever <see cref="ShownItem"/> may have changed (pickup, loaded save, use, use finished).</summary>
    public event System.Action<ConsumableData> ShownItemChanged;

    void Update()
    {
        if (usingItem != null && Time.time - usingSince > finishUseTimeout)
        {
            FinishUse();
        }

        // UseItem lives in the Player map, which the pause menu switches off. A scene load does not, so check it here.
        if (!GameInput.UseItem.WasPressedThisFrame()) return;
        if (PauseController.IsPausedNow) return;
        if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return;

        UseHeldItem();
    }

    public bool TryPickUp(ConsumableData item)
    {
        if (item == null || heldItem != null) return false;

        heldItem = item;
        ShownItemChanged?.Invoke(ShownItem);
        return true;
    }

    /// <summary>The used crystal was pressed to the chest (or its animation was cut short): the gem leaves the HUD slot.</summary>
    public void FinishUse()
    {
        if (usingItem == null) return;
        usingItem = null;
        ShownItemChanged?.Invoke(ShownItem);
    }

    // Items act on the Player root, not on this Body object (Health sits on the root).
    GameObject ItemUser
    {
        get
        {
            if (itemUser != null) return itemUser;
            Health health = GetComponentInParent<Health>();
            return health != null ? health.gameObject : gameObject;
        }
    }

    void UseHeldItem()
    {
        if (heldItem == null) return;
        Health health = ItemUser.GetComponent<Health>();
        if (health != null && health.IsDead) return; // keep the item, a dead player can't use it

        ConsumableData used = heldItem;
        heldItem.Use(ItemUser);
        GameSfx.Play(SfxId.Crystal, ItemUser.transform.position); // sound on use, not on pickup
        heldItem = null;

        usingItem = used;
        usingSince = Time.time;
        ItemUsed?.Invoke(used);
        ShownItemChanged?.Invoke(ShownItem);
    }
}
