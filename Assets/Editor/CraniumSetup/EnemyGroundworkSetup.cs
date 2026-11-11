using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// One-click editor setup for enemy testing in Test_Level:
// Enemy layer, Player tag, PlayerCombat references and a TestDummy.
// Safe to run more than once - existing things are skipped.
public static class EnemyGroundworkSetup
{
    const string ScenePath = "Assets/Scenes/Test_Level.unity";
    const string MaterialPath = "Assets/Materials/TestDummy.mat";
    const string EnemyLayerName = "Enemy";
    const string DummyName = "TestDummy";
    const string DummyHeadName = "DummyHead";
    const string LogPrefix = "[EnemyGroundworkSetup] ";

    [MenuItem("Tools/Cranium Crashout/Setup Enemy Groundwork")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError(LogPrefix + "Exit Play mode first.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log(LogPrefix + "Cancelled.");
                return;
            }
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Enemy Groundwork");
        int undoGroup = Undo.GetCurrentGroup();

        // 1. Enemy layer
        bool layerAdded;
        int enemyLayer = EnsureEnemyLayer(out layerAdded);
        if (enemyLayer < 0)
        {
            Debug.LogError(LogPrefix + "No free user layer slot (6-31) for \"" + EnemyLayerName + "\". Nothing else was changed.");
            return;
        }

        // 2. Player tag
        GameObject player = FindInScene(scene, "Player");
        if (player == null)
        {
            Debug.LogError(LogPrefix + "No object named \"Player\" in " + scene.name + ". Stopped after the layer step.");
            return;
        }

        bool tagSet = false;
        if (player.CompareTag("Player"))
        {
            Debug.Log(LogPrefix + "Player tag already set - skipped.");
        }
        else
        {
            Undo.RecordObject(player, "Set Player tag");
            player.tag = "Player";
            tagSet = true;
            Debug.Log(LogPrefix + "Tagged \"" + player.name + "\" as Player.");
        }

        // 3. PlayerCombat, AttackPoint and references
        PlayerCombat combat = player.GetComponent<PlayerCombat>();
        if (combat == null)
        {
            combat = Undo.AddComponent<PlayerCombat>(player);
            Debug.Log(LogPrefix + "Added PlayerCombat to \"" + player.name + "\".");
        }
        else
        {
            Debug.Log(LogPrefix + "PlayerCombat already on Player - skipped.");
        }

        Transform attackPoint = player.transform.Find("AttackPoint");
        if (attackPoint == null)
        {
            attackPoint = CreateAttackPoint(player);
        }
        else
        {
            Debug.Log(LogPrefix + "AttackPoint already present - skipped.");
        }

        bool refsAssigned = AssignCombatReferences(combat, attackPoint, enemyLayer);

        // 4. Test dummy
        bool dummyCreated = false;
        GameObject existingDummy = FindInScene(scene, DummyName);
        if (existingDummy != null)
        {
            Debug.Log(LogPrefix + DummyName + " already present - not recreated.");
            RenameDummyHead(existingDummy);
            EnableDestroyOnDeath(existingDummy.GetComponent<Health>());
        }
        else
        {
            CreateDummy(player, attackPoint, enemyLayer);
            dummyCreated = true;
        }

        Undo.CollapseUndoOperations(undoGroup);

        // 5. Save
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log(LogPrefix + "Setup done: layer " + enemyLayer + (layerAdded ? " (added)" : " (already existed)")
            + ", tag " + (tagSet ? "set" : "already set")
            + ", references " + (refsAssigned ? "assigned" : "already assigned")
            + ", dummy " + (dummyCreated ? "created" : "already present") + ".");
    }

    // Returns the Enemy layer index, adding it to the first free user slot if needed. -1 if all slots are taken.
    static int EnsureEnemyLayer(out bool added)
    {
        added = false;
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        for (int i = 0; i < layers.arraySize; i++)
        {
            if (layers.GetArrayElementAtIndex(i).stringValue == EnemyLayerName)
            {
                Debug.Log(LogPrefix + "Layer \"" + EnemyLayerName + "\" already exists in slot " + i + " - skipped.");
                return i;
            }
        }

        for (int i = 6; i < layers.arraySize; i++)
        {
            SerializedProperty slot = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(slot.stringValue))
            {
                slot.stringValue = EnemyLayerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                added = true;
                Debug.Log(LogPrefix + "Added layer \"" + EnemyLayerName + "\" in slot " + i + ".");
                return i;
            }
        }

        return -1;
    }

    // Returns true if anything was changed.
    static bool AssignCombatReferences(PlayerCombat combat, Transform attackPoint, int enemyLayer)
    {
        SerializedObject so = new SerializedObject(combat);
        SerializedProperty attackPointProp = so.FindProperty("attackPoint");
        SerializedProperty enemyLayersProp = so.FindProperty("enemyLayers");
        int enemyMask = 1 << enemyLayer;
        bool changed = false;

        if (attackPointProp.objectReferenceValue == attackPoint)
        {
            Debug.Log(LogPrefix + "PlayerCombat.attackPoint already assigned - skipped.");
        }
        else
        {
            attackPointProp.objectReferenceValue = attackPoint;
            changed = true;
            Debug.Log(LogPrefix + "Assigned PlayerCombat.attackPoint = AttackPoint.");
        }

        if (enemyLayersProp.intValue == enemyMask)
        {
            Debug.Log(LogPrefix + "PlayerCombat.enemyLayers already Enemy - skipped.");
        }
        else
        {
            enemyLayersProp.intValue = enemyMask;
            changed = true;
            Debug.Log(LogPrefix + "Set PlayerCombat.enemyLayers = Enemy only.");
        }

        // animator is left as it is on purpose
        so.ApplyModifiedProperties();
        return changed;
    }

    // Empty child about 1 m in front of the player at chest height. Local space, so it turns with the player.
    static Transform CreateAttackPoint(GameObject player)
    {
        float chestY = 0.5f;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            chestY = cc.center.y + cc.height * 0.25f;
        }

        GameObject point = new GameObject("AttackPoint");
        Undo.RegisterCreatedObjectUndo(point, "Create AttackPoint");
        point.transform.SetParent(player.transform, false);
        point.transform.localPosition = new Vector3(0f, chestY, 1f);

        Debug.Log(LogPrefix + "Created AttackPoint at local " + point.transform.localPosition + ".");
        return point.transform;
    }

    // Older dummies had a child called "Head", which is easy to confuse with the player's Head.
    static void RenameDummyHead(GameObject dummy)
    {
        Transform oldHead = dummy.transform.Find("Head");
        if (oldHead == null)
        {
            Debug.Log(LogPrefix + DummyName + " has no \"Head\" child to rename - skipped.");
            return;
        }

        Undo.RecordObject(oldHead.gameObject, "Rename DummyHead");
        oldHead.name = DummyHeadName;
        Debug.Log(LogPrefix + "Renamed " + DummyName + "/Head to " + DummyHeadName + ".");
    }

    static void EnableDestroyOnDeath(Health health)
    {
        if (health == null)
        {
            Debug.LogWarning(LogPrefix + DummyName + " has no Health - destroyOnDeath not set.");
            return;
        }

        SerializedObject so = new SerializedObject(health);
        SerializedProperty destroyOnDeath = so.FindProperty("destroyOnDeath");
        if (destroyOnDeath.boolValue)
        {
            Debug.Log(LogPrefix + DummyName + " Health.destroyOnDeath already on - skipped.");
            return;
        }

        destroyOnDeath.boolValue = true;
        so.ApplyModifiedProperties();
        Debug.Log(LogPrefix + "Set " + DummyName + " Health.destroyOnDeath = true.");
    }

    static void CreateDummy(GameObject player, Transform attackPoint, int enemyLayer)
    {
        // 0.5 m in front of AttackPoint along the player's current facing
        // (the player turns while walking, so this is whatever rotation is saved in the scene),
        // feet on the same level as the player's feet
        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        forward.Normalize();
        Vector3 position = attackPoint.position + forward * 0.5f;

        float feetY = player.transform.position.y - 1f;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            feetY = cc.bounds.min.y;
        }
        position.y = feetY + 1f; // default capsule is 2 m tall, pivot in the middle

        GameObject dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummy.name = DummyName;
        dummy.transform.position = position;
        dummy.transform.rotation = Quaternion.LookRotation(-forward); // facing the player
        Undo.RegisterCreatedObjectUndo(dummy, "Create " + DummyName);

        // second collider without its own Health, to test the parent lookup and one hit per swing
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = DummyHeadName;
        Undo.RegisterCreatedObjectUndo(head, "Create " + DummyHeadName);
        head.transform.SetParent(dummy.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        head.transform.localScale = Vector3.one * 0.6f;

        Health health = Undo.AddComponent<Health>(dummy); // default values (100 HP)
        EnableDestroyOnDeath(health);

        dummy.layer = enemyLayer;
        foreach (Collider col in dummy.GetComponentsInChildren<Collider>(true))
        {
            col.gameObject.layer = enemyLayer;
        }

        Material mat = GetOrCreateDummyMaterial();
        if (mat != null)
        {
            dummy.GetComponent<Renderer>().sharedMaterial = mat;
            head.GetComponent<Renderer>().sharedMaterial = mat;
        }

        Debug.Log(LogPrefix + "Created " + DummyName + " (with " + DummyHeadName + " collider) at " + position + " on layer " + LayerMask.LayerToName(enemyLayer) + ".");
    }

    static Material GetOrCreateDummyMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null)
        {
            Debug.Log(LogPrefix + "Material " + MaterialPath + " already exists - reused.");
            return mat;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning(LogPrefix + "URP Lit shader not found - dummy keeps the default material.");
            return null;
        }

        mat = new Material(shader);
        mat.SetColor("_BaseColor", new Color(0.85f, 0.1f, 0.1f));
        AssetDatabase.CreateAsset(mat, MaterialPath);
        AssetDatabase.SaveAssets();
        Debug.Log(LogPrefix + "Created material " + MaterialPath + ".");
        return mat;
    }

    // Finds an object by name anywhere in the scene, including inactive ones.
    static GameObject FindInScene(Scene scene, string objectName)
    {
        List<GameObject> stack = new List<GameObject>(scene.GetRootGameObjects());
        while (stack.Count > 0)
        {
            GameObject go = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            if (go.name == objectName)
            {
                return go;
            }
            foreach (Transform child in go.transform)
            {
                stack.Add(child.gameObject);
            }
        }
        return null;
    }
}
