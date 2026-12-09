using UnityEngine;
using UnityEngine.InputSystem;

public class ConsumableManager : MonoBehaviour
{
    public Transform holdPoint;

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

    void UseHeldItem()
    {
        if (heldItem == null) return;

        heldItem.Use(gameObject);
        heldItem = null;
        if (heldModel != null) Destroy(heldModel);
    }
}