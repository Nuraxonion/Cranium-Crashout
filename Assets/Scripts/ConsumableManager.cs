using UnityEngine;

public class ConsumableManager : MonoBehaviour
{
    public Transform holdPoint;

    [Tooltip("The Player root (holds Health, PlayerCombat, PlayerMovement): the object a used item acts on. Empty = found via the Health component in the parents.")]
    public GameObject itemUser;

    ConsumableData heldItem;
    GameObject heldModel;

    /// <summary>The crystal held right now (null = none). Saved by ItemProgress.</summary>
    public ConsumableData HeldItem => heldItem;

    /// <summary>Raised after the held item was used (PlayerAnimator plays the use animation).</summary>
    public event System.Action<ConsumableData> ItemUsed;

    void Update()
    {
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

        if (item.model != null && holdPoint != null)
        {
            heldModel = Instantiate(item.model, holdPoint);
            foreach (var col in heldModel.GetComponentsInChildren<Collider>())
                col.enabled = false;
        }
        return true;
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
        if (heldModel != null) Destroy(heldModel);
        ItemUsed?.Invoke(used);
    }
}