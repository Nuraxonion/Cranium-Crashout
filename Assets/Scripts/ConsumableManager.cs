using UnityEngine;
using UnityEngine.InputSystem;

public class ConsumableManager : MonoBehaviour
{
    public Transform holdPoint;

    [Tooltip("The Player root (holds Health, PlayerCombat, PlayerMovement): the object a used item acts on. Empty = found via the Health component in the parents.")]
    public GameObject itemUser;

    ItemData heldItem;
    GameObject heldModel;

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame)
            UseHeldItem();
    }

    public bool TryPickUp(ItemData item)
    {
        if (item == null || heldItem != null) return false; 

        heldItem = item;

        if (item.modelPrefab != null && holdPoint != null)
        {
            heldModel = Instantiate(item.modelPrefab, holdPoint);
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

        heldItem.Use(ItemUser);
        heldItem = null;
        if (heldModel != null) Destroy(heldModel);
    }
}