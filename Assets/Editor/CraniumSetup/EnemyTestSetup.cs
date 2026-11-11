using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// One-click editor setup for testing the enemy AI in Test_Level:
// SwordsmanData asset, Swordsman placeholder prefab, PlayerHitReaction on the Player,
// an AttackCoordinator, 3 swordsmen and a baked NavMesh.
// Safe to run more than once - existing things are skipped, including an existing NavMesh.
// Run "Setup Enemy Groundwork" first (it creates the Enemy layer).
public static class EnemyTestSetup
{
    const string ScenePath = "Assets/Scenes/Test_Level.unity";
    const string DataFolder = "Assets/ScriptableObject/Enemies";
    const string DataPath = DataFolder + "/SwordsmanData.asset";
    const string PrefabFolder = "Assets/Prefabs/Enemies";
    const string PrefabPath = PrefabFolder + "/Swordsman.prefab";
    const string MaterialPath = "Assets/Materials/Swordsman.mat";
    const string VisorMaterialPath = "Assets/Materials/Eye.mat";
    const string NavMeshFolder = "Assets/Scenes/Test_Level";
    const string NavMeshPath = NavMeshFolder + "/NavMesh-Plane.asset";
    const string EnemyLayerName = "Enemy";
    const string FloorName = "Plane";
    const string CoordinatorName = "AttackCoordinator";
    const string SwordsmanName = "Swordsman";
    const string LogPrefix = "[EnemyTestSetup] ";

    // Placeholder body: Unity's default capsule is 2 m tall with the pivot in the middle.
    const float CapsuleHalfHeight = 1f;
    const float AgentRadius = 0.5f;
    static readonly Vector3 AttackPointLocal = new Vector3(0f, 0f, 1f);
    static readonly Vector3 VisorLocalPosition = new Vector3(0f, 0.55f, 0.42f);
    static readonly Vector3 VisorLocalScale = new Vector3(0.6f, 0.15f, 0.2f);
    static readonly Color SwordsmanColor = new Color(0.25f, 0.32f, 0.45f);
    const float CorpseDestroyDelay = 5f;

    // Test positions (x, z): two close together (group alert), the third 7.5 m away - outside
    // their group alert radius, but near enough that the player can stand within the leash
    // radius of all three (max-attackers test). All far enough from the player start that
    // they don't see it even after wandering, and away from the TestDummy and DamageBox enemy.
    static readonly Vector2[] SwordsmanSpots =
    {
        new Vector2(-14f, 16f),
        new Vector2(-12.5f, 17f),
        new Vector2(-5f, 18f),
    };

    [MenuItem("Tools/Cranium Crashout/Setup Enemy Test")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError(LogPrefix + "Exit Play mode first.");
            return;
        }

        int enemyLayer = LayerMask.NameToLayer(EnemyLayerName);
        if (enemyLayer < 0)
        {
            Debug.LogError(LogPrefix + "No \"" + EnemyLayerName + "\" layer. Run Tools/Cranium Crashout/Setup Enemy Groundwork first.");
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

        // 1. Assets
        EnemyData data = GetOrCreateData();
        GameObject prefab = GetOrCreatePrefab(data, enemyLayer);

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Enemy Test");
        int undoGroup = Undo.GetCurrentGroup();

        // 2. Player
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            Debug.LogError(LogPrefix + "No object tagged Player in " + scene.name + ". Stopped before changing the scene.");
            return;
        }
        if (player.GetComponent<PlayerHitReaction>() == null)
        {
            Undo.AddComponent<PlayerHitReaction>(player);
            Debug.Log(LogPrefix + "Added PlayerHitReaction to \"" + player.name + "\".");
        }
        else
        {
            Debug.Log(LogPrefix + "PlayerHitReaction already on Player - skipped.");
        }

        // 3. AttackCoordinator
        if (FindComponentInScene<AttackCoordinator>(scene) == null)
        {
            GameObject coordinator = new GameObject(CoordinatorName);
            Undo.RegisterCreatedObjectUndo(coordinator, "Create " + CoordinatorName);
            coordinator.AddComponent<AttackCoordinator>();
            Debug.Log(LogPrefix + "Created " + CoordinatorName + ".");
        }
        else
        {
            Debug.Log(LogPrefix + "AttackCoordinator already in the scene - skipped.");
        }

        // 4. Swordsmen
        GameObject floor = FindInScene(scene, FloorName);
        float floorY = floor != null ? floor.transform.position.y : 0f;
        for (int i = 0; i < SwordsmanSpots.Length; i++)
        {
            PlaceSwordsman(scene, prefab, SwordsmanName + " " + (i + 1), SwordsmanSpots[i], floorY);
        }

        // 5. NavMesh
        if (floor == null)
        {
            Debug.LogError(LogPrefix + "No \"" + FloorName + "\" in the scene - NavMesh not baked.");
        }
        else
        {
            BakeNavMesh(floor, enemyLayer);
        }

        Undo.CollapseUndoOperations(undoGroup);

        // 6. Save
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log(LogPrefix + "Setup done.");
    }

    static EnemyData GetOrCreateData()
    {
        EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);
        if (data != null)
        {
            Debug.Log(LogPrefix + DataPath + " already exists - kept as is.");
            return data;
        }

        EnsureFolder(DataFolder);
        data = ScriptableObject.CreateInstance<EnemyData>(); // field defaults = swordsman defaults
        AssetDatabase.CreateAsset(data, DataPath);
        Debug.Log(LogPrefix + "Created " + DataPath + ".");
        return data;
    }

    static GameObject GetOrCreatePrefab(EnemyData data, int enemyLayer)
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            Debug.Log(LogPrefix + PrefabPath + " already exists - kept as is.");
            return existing;
        }

        EnsureFolder(PrefabFolder);
        Material bodyMaterial = GetOrCreateMaterial();

        GameObject root = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        root.name = SwordsmanName;
        if (bodyMaterial != null)
        {
            root.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
        }

        // Visor: shows which way the enemy faces. No collider.
        GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visor.name = "Visor";
        Object.DestroyImmediate(visor.GetComponent<Collider>());
        visor.transform.SetParent(root.transform, false);
        visor.transform.localPosition = VisorLocalPosition;
        visor.transform.localScale = VisorLocalScale;
        Material visorMaterial = AssetDatabase.LoadAssetAtPath<Material>(VisorMaterialPath);
        if (visorMaterial != null || bodyMaterial != null)
        {
            visor.GetComponent<Renderer>().sharedMaterial = visorMaterial != null ? visorMaterial : bodyMaterial;
        }

        GameObject attackPoint = new GameObject("AttackPoint");
        attackPoint.transform.SetParent(root.transform, false);
        attackPoint.transform.localPosition = AttackPointLocal;

        Health health = root.AddComponent<Health>(); // default 100 HP
        SerializedObject healthSo = new SerializedObject(health);
        healthSo.FindProperty("destroyOnDeath").boolValue = true;
        healthSo.FindProperty("destroyDelay").floatValue = CorpseDestroyDelay;
        healthSo.ApplyModifiedPropertiesWithoutUndo();

        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.radius = AgentRadius;
        agent.height = CapsuleHalfHeight * 2f;
        agent.baseOffset = CapsuleHalfHeight; // pivot is in the middle of the capsule

        SwordsmanEnemy enemy = root.AddComponent<SwordsmanEnemy>();
        SerializedObject enemySo = new SerializedObject(enemy);
        enemySo.FindProperty("data").objectReferenceValue = data;
        enemySo.FindProperty("attackPoint").objectReferenceValue = attackPoint.transform;
        enemySo.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<EnemyOverheadUI>();

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            t.gameObject.layer = enemyLayer;
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log(LogPrefix + "Created " + PrefabPath + ".");
        return prefab;
    }

    static Material GetOrCreateMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null)
        {
            return mat;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning(LogPrefix + "URP Lit shader not found - Swordsman keeps the default material.");
            return null;
        }

        mat = new Material(shader);
        mat.SetColor("_BaseColor", SwordsmanColor);
        AssetDatabase.CreateAsset(mat, MaterialPath);
        Debug.Log(LogPrefix + "Created material " + MaterialPath + ".");
        return mat;
    }

    static void PlaceSwordsman(Scene scene, GameObject prefab, string objectName, Vector2 spot, float floorY)
    {
        if (FindInScene(scene, objectName) != null)
        {
            Debug.Log(LogPrefix + objectName + " already in the scene - not placed again.");
            return;
        }

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        Undo.RegisterCreatedObjectUndo(instance, "Place " + objectName);
        instance.name = objectName;

        Vector3 position = new Vector3(spot.x, floorY + CapsuleHalfHeight, spot.y);
        Vector3 toCenter = new Vector3(-spot.x, 0f, -spot.y); // face the player start
        instance.transform.SetPositionAndRotation(position, Quaternion.LookRotation(toCenter));
        Debug.Log(LogPrefix + "Placed " + objectName + " at " + position + ".");
    }

    static void BakeNavMesh(GameObject floor, int enemyLayer)
    {
        NavMeshSurface surface = floor.GetComponent<NavMeshSurface>();
        if (surface == null)
        {
            surface = Undo.AddComponent<NavMeshSurface>(floor);
            Debug.Log(LogPrefix + "Added NavMeshSurface to \"" + floor.name + "\".");
        }

        // Only the floor and its children (the pillars): the Player, the TestDummy and other
        // loose objects don't cut holes into the NavMesh.
        Undo.RecordObject(surface, "Configure NavMeshSurface");
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~(1 << enemyLayer);

        // Every bake writes slightly different binary data, so only bake once to keep the
        // script idempotent. Re-bake after level changes with the Bake button on the surface.
        if (surface.navMeshData != null)
        {
            Debug.Log(LogPrefix + "NavMesh already baked - skipped. Use the Bake button on \"" + floor.name + "\"'s NavMeshSurface to re-bake.");
            return;
        }

        // BuildNavMesh always creates a new NavMeshData and unloads the old one.
        NavMeshData existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
        surface.BuildNavMesh();
        NavMeshData baked = surface.navMeshData;

        if (existing != null)
        {
            // Keep the asset (and its GUID), only replace its content.
            surface.RemoveData();
            EditorUtility.CopySerialized(baked, existing);
            Object.DestroyImmediate(baked);
            surface.navMeshData = existing;
            surface.AddData();
            EditorUtility.SetDirty(existing);
        }
        else
        {
            EnsureFolder(NavMeshFolder);
            AssetDatabase.CreateAsset(baked, NavMeshPath);
        }

        EditorUtility.SetDirty(surface);
        Debug.Log(LogPrefix + "Baked NavMesh to " + NavMeshPath + ".");
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    static T FindComponentInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
            {
                return found;
            }
        }
        return null;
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
