using System.Collections;
using UnityEngine;

public enum ChestContent { Fixed, LootTable }

// A chest (Zelda style). Walk into it: the lid opens and the item lies inside.
// Then walk onto the item to take it.
// What is inside is chosen when the chest opens for the first time,
// but always the same for the same chest (seeded random), so reloading doesn't change it.
// The chest needs a Collider with "Is Trigger" turned on (a bit bigger than the chest).
public class LootChest : MonoBehaviour
{
    [Header("What is inside")]
    public ChestContent contentMode = ChestContent.LootTable;
    public ItemData fixedItem;   // used when Content Mode = Fixed (a key, a story item, a weapon)
    public LootTable lootTable;  // used when Content Mode = Loot Table

    [Header("Chest parts")]
    public Transform lid;                  // the lid that swings open (optional)
    public Transform itemAnchor;           // empty object inside the chest where the item lies
    public WeaponPickup weaponPickupPrefab; // used when the item is a weapon
    public float openTime = 0.6f;          // how long the lid takes to open (s)
    public float lidOpenAngle = -110f;     // how far the lid swings open (degrees)

    [Header("Filled automatically - don't change")]
    public string chestId;

    // Same seed = same items in all chests. Later the save system can set this.
    public static int runSeed = 12345;

    public bool IsOpened { get { return opened; } }
    bool opened = false;

    // The item lying in the open chest, watched until the player takes it (then the save counts the chest as emptied).
    GameObject spawnedItem;
    WeaponPickup spawnedWeaponPickup;
    WeaponData spawnedWeapon;
    bool watchingItem;

    void Update()
    {
        if (!watchingItem)
        {
            return;
        }
        // taken = picked up (destroyed), or a weapon swapped for the player's old one
        bool taken = spawnedItem == null || (spawnedWeaponPickup != null && spawnedWeaponPickup.weapon != spawnedWeapon);
        if (taken)
        {
            watchingItem = false;
            ItemProgress.MarkChestEmptied(this);
        }
    }

    void WatchItem(GameObject item)
    {
        spawnedItem = item;
        spawnedWeaponPickup = item != null ? item.GetComponent<WeaponPickup>() : null;
        spawnedWeapon = spawnedWeaponPickup != null ? spawnedWeaponPickup.weapon : null;
        watchingItem = item != null;
        if (item == null)
        {
            ItemProgress.MarkChestEmptied(this); // nothing inside: nothing to bring back
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (opened)
        {
            return;
        }

        // only the player can open chests
        if (other.GetComponentInParent<PlayerWeapon>() == null)
        {
            return;
        }

        StartCoroutine(Open());
    }

    IEnumerator Open()
    {
        opened = true;
        ItemProgress.MarkChestOpened(this); // stays open after loading a save; empty only once the item is taken

        ItemData item = ChooseItem();
        GameObject spawned = null;
        if (item != null)
        {
            spawned = SpawnItem(item);
            Debug.Log(name + " opened: " + item.itemName);
        }
        else
        {
            Debug.Log(name + " opened: empty");
        }
        WatchItem(spawned);

        // the item can't be picked up while the lid is still opening
        Collider[] itemColliders = new Collider[0];
        if (spawned != null)
        {
            itemColliders = spawned.GetComponentsInChildren<Collider>();
        }
        foreach (Collider c in itemColliders)
        {
            c.enabled = false;
        }

        // swing the lid open
        if (lid != null)
        {
            Quaternion closed = lid.localRotation;
            Quaternion open = closed * Quaternion.Euler(lidOpenAngle, 0f, 0f);
            float t = 0f;
            while (t < openTime)
            {
                t += Time.deltaTime;
                lid.localRotation = Quaternion.Slerp(closed, open, t / openTime);
                yield return null;
            }
        }

        // now the item can be taken
        foreach (Collider c in itemColliders)
        {
            if (c != null)
            {
                c.enabled = true;
            }
        }
    }

    ItemData ChooseItem()
    {
        if (contentMode == ChestContent.Fixed)
        {
            return fixedItem;
        }

        if (lootTable == null)
        {
            Debug.LogWarning(name + ": no Loot Table assigned!");
            return null;
        }

        // seeded random: run seed + this chest's ID always gives the same result
        System.Random rng = new System.Random(runSeed + StableHash(chestId));
        return lootTable.Roll(rng);
    }

    GameObject SpawnItem(ItemData item)
    {
        Vector3 position = transform.position + Vector3.up * 0.5f;
        if (itemAnchor != null)
        {
            position = itemAnchor.position;
        }

        // weapons use the normal weapon pickup, so the Isaac swap works
        WeaponData weapon = item as WeaponData;
        if (weapon != null)
        {
            if (weaponPickupPrefab != null)
            {
                WeaponPickup pickup = Instantiate(weaponPickupPrefab, position, Quaternion.identity);
                pickup.weapon = weapon;
                return pickup.gameObject;
            }

            // no prefab assigned: still give the weapon, as a placeholder cube that swaps like the real pickup
            Debug.LogWarning(name + ": Weapon Pickup Prefab is not assigned, so " + item.itemName +
                             " appears as a placeholder cube. Assign Assets/Prefabs/Weapons/WeaponPickup.prefab on this chest.", this);
            GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "WeaponPickup (placeholder)";
            placeholder.transform.position = position;
            placeholder.transform.localScale = Vector3.one * 0.4f;
            placeholder.GetComponent<Collider>().isTrigger = true;
            placeholder.AddComponent<WeaponPickup>().weapon = weapon;
            return placeholder;
        }

        // keys and story items: their model, or a small yellow cube for now
        GameObject go;
        if (item.model != null)
        {
            go = Instantiate(item.model, position, Quaternion.identity);
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.3f;
            go.GetComponent<Renderer>().material.color = Color.yellow;
        }

        Collider col = go.GetComponent<Collider>();
        if (col == null)
        {
            col = go.AddComponent<BoxCollider>();
        }
        col.isTrigger = true;

        KeyItemPickup keyPickup = go.AddComponent<KeyItemPickup>();
        keyPickup.item = item;
        return go;
    }

    // ---------------- save hook (for a future save system) ----------------

    // Call this after loading a save: an opened chest stays open. If its item wasn't taken yet,
    // it lies in the chest again (same item: the choice is seeded), otherwise the chest is empty.
    public void LoadState(bool wasOpened, bool itemTaken = true)
    {
        if (!wasOpened || opened)
        {
            return;
        }
        opened = true;
        if (lid != null)
        {
            lid.localRotation = lid.localRotation * Quaternion.Euler(lidOpenAngle, 0f, 0f);
        }
        if (!itemTaken)
        {
            ItemData item = ChooseItem();
            WatchItem(item != null ? SpawnItem(item) : null);
        }
    }

    // Turns the chest ID text into a number that is the same on every run.
    // (string.GetHashCode() can change between runs, so we don't use it.)
    static int StableHash(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }
        unchecked
        {
            int hash = 17;
            foreach (char c in text)
            {
                hash = hash * 31 + c;
            }
            return hash;
        }
    }

#if UNITY_EDITOR
    // Runs in the editor: gives every chest its own ID,
    // and a new one if the chest was copied with Ctrl+D (copies would share the ID).
    void OnValidate()
    {
        if (!gameObject.scene.IsValid())
        {
            return; // this is the prefab file itself, not a chest in a scene
        }

        if (string.IsNullOrEmpty(chestId) || HasDuplicateId())
        {
            chestId = System.Guid.NewGuid().ToString();
            UnityEditor.EditorUtility.SetDirty(this);
        }
    }

    bool HasDuplicateId()
    {
        LootChest[] chests = FindObjectsByType<LootChest>(FindObjectsInactive.Include);
        foreach (LootChest other in chests)
        {
            if (other != this && other.chestId == chestId)
            {
                return true;
            }
        }
        return false;
    }
#endif
}
