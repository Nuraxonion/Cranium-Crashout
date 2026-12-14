using UnityEngine;

// A key or story item lying in an opened chest.
// Walk onto it = you take it. There is no inventory yet,
// so for now it only writes a message and disappears.
public class KeyItemPickup : MonoBehaviour
{
    public ItemData item;
    public float spinSpeed = 90f;

    void Update()
    {
        transform.Rotate(0, spinSpeed * Time.deltaTime, 0);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerWeapon>() == null)
        {
            return;
        }

        string itemName = item != null ? item.itemName : "(no item assigned)";
        Debug.Log("Picked up: " + itemName + " (inventory comes later)");
        Destroy(gameObject);
    }
}
