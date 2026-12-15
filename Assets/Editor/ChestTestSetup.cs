#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor helper (not part of the game): Tools -> Cranium Crashout -> Create Test Chests.
// Builds two placeholder chests in the open scene:
//   Chest_Key  - Fixed mode, holds a "Boss Key"
//   Chest_Loot - Loot Table mode, Sword 60 / Axe 40
// and creates the assets they need if they don't exist yet.
public static class ChestTestSetup
{
    const string WeaponsFolder = "Assets/ScriptableObject/Weapons";
    const string PickupPrefabPath = "Assets/Prefabs/Weapons/WeaponPickup.prefab";

    [MenuItem("Tools/Cranium Crashout/Create Test Chests")]
    static void CreateTestChests()
    {
        WeaponData sword = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/Sword.asset");
        WeaponData axe = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/Axe.asset");
        WeaponPickup pickupPrefab = AssetDatabase.LoadAssetAtPath<WeaponPickup>(PickupPrefabPath);

        if (sword == null || axe == null || pickupPrefab == null)
        {
            Debug.LogError("ChestTestSetup: Sword, Axe or the WeaponPickup prefab was not found.");
            return;
        }

        // key item asset
        KeyItemData key = AssetDatabase.LoadAssetAtPath<KeyItemData>(WeaponsFolder + "/BossKey.asset");
        if (key == null)
        {
            key = ScriptableObject.CreateInstance<KeyItemData>();
            key.itemName = "Boss Key";
            key.description = "Test key from a chest";
            AssetDatabase.CreateAsset(key, WeaponsFolder + "/BossKey.asset");
        }

        // loot table asset
        LootTable table = AssetDatabase.LoadAssetAtPath<LootTable>(WeaponsFolder + "/TestLootTable.asset");
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<LootTable>();
            table.entries = new LootTable.Entry[]
            {
                new LootTable.Entry { item = sword, weight = 60 },
                new LootTable.Entry { item = axe, weight = 40 },
            };
            AssetDatabase.CreateAsset(table, WeaponsFolder + "/TestLootTable.asset");
        }
        AssetDatabase.SaveAssets();

        MakeChest("Chest_Key", new Vector3(-3f, 0f, 3f), ChestContent.Fixed, key, null, pickupPrefab);
        MakeChest("Chest_Loot", new Vector3(3f, 0f, 3f), ChestContent.LootTable, null, table, pickupPrefab);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("ChestTestSetup: created Chest_Key and Chest_Loot. Save the scene (Ctrl+S).");
    }

    [MenuItem("Tools/Cranium Crashout/Create Test Weapon Rack")]
    static void CreateTestWeaponRack()
    {
        WeaponData sword = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/Sword.asset");
        WeaponData axe = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponsFolder + "/Axe.asset");
        WeaponPickup pickupPrefab = AssetDatabase.LoadAssetAtPath<WeaponPickup>(PickupPrefabPath);

        if (sword == null || axe == null || pickupPrefab == null)
        {
            Debug.LogError("ChestTestSetup: Sword, Axe or the WeaponPickup prefab was not found.");
            return;
        }

        GameObject root = new GameObject("WeaponRack");
        root.transform.position = new Vector3(-5f, 0f, -1f);

        // back board
        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.name = "Board";
        board.transform.SetParent(root.transform, false);
        board.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        board.transform.localScale = new Vector3(2.6f, 1.2f, 0.1f);

        // two slots in front of the board
        Transform[] slots = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            GameObject slot = new GameObject("Slot" + (i + 1));
            slot.transform.SetParent(root.transform, false);
            slot.transform.localPosition = new Vector3(i == 0 ? -0.7f : 0.7f, 0.8f, 0.6f);
            slots[i] = slot.transform;
        }

        WeaponRack rack = root.AddComponent<WeaponRack>();
        rack.pickupPrefab = pickupPrefab;
        rack.slots = slots;
        rack.weapons = new WeaponData[] { sword, axe };

        Undo.RegisterCreatedObjectUndo(root, "Create WeaponRack");
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("ChestTestSetup: created WeaponRack. Save the scene (Ctrl+S).");
    }

    static void MakeChest(string name, Vector3 position, ChestContent mode, ItemData fixedItem, LootTable table, WeaponPickup pickupPrefab)
    {
        // root: trigger zone + LootChest
        GameObject root = new GameObject(name);
        root.transform.position = position;
        BoxCollider zone = root.AddComponent<BoxCollider>();
        zone.isTrigger = true;
        zone.center = new Vector3(0f, 0.75f, 0f);
        zone.size = new Vector3(2.2f, 1.5f, 2.2f);

        // body
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        body.transform.localScale = new Vector3(1f, 0.6f, 0.7f);

        // lid: the pivot sits on the back top edge, so it swings open backwards
        GameObject lidPivot = new GameObject("Lid");
        lidPivot.transform.SetParent(root.transform, false);
        lidPivot.transform.localPosition = new Vector3(0f, 0.6f, -0.35f);

        GameObject lidMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lidMesh.name = "LidMesh";
        Object.DestroyImmediate(lidMesh.GetComponent<BoxCollider>());
        lidMesh.transform.SetParent(lidPivot.transform, false);
        lidMesh.transform.localPosition = new Vector3(0f, 0.05f, 0.35f);
        lidMesh.transform.localScale = new Vector3(1.05f, 0.1f, 0.75f);

        // where the item appears (just above the open chest)
        GameObject anchor = new GameObject("ItemAnchor");
        anchor.transform.SetParent(root.transform, false);
        anchor.transform.localPosition = new Vector3(0f, 0.9f, 0f);

        LootChest chest = root.AddComponent<LootChest>();
        chest.contentMode = mode;
        chest.fixedItem = fixedItem;
        chest.lootTable = table;
        chest.lid = lidPivot.transform;
        chest.lidOpenAngle = -110f;
        chest.itemAnchor = anchor.transform;
        chest.weaponPickupPrefab = pickupPrefab;
        chest.chestId = System.Guid.NewGuid().ToString();

        Undo.RegisterCreatedObjectUndo(root, "Create " + name);
    }
}
#endif
