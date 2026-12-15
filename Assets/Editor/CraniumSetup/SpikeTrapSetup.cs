using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor helper (not part of the game). Tools -> Cranium Crashout ->
//   Create Spike Trap Prefab:        builds Assets/Prefabs/Traps/SpikeTrap.prefab from SpikeGround + Spikes
//   Create Spike Trap Test Scene:    copies Test_Level to SpikeTrap_Test and places a wave group + a single trap
//   Replace Selected With Spike Traps: swaps selected SpikeGround objects (e.g. 3Hallway(Trap) -> Trap) for the prefab
//                                      and removes their Spikes (child, or a loose Spikes object on the same spot)
public static class SpikeTrapSetup
{
    const string GroundModelPath = "Assets/The Assets/SpikeGround.fbx";
    const string SpikesModelPath = "Assets/The Assets/Spikes.fbx";
    const string GroundMaterialPath = "Assets/The Assets/Mats/Trap.mat";
    const string SpikesMaterialPath = "Assets/The Assets/Mats/TrapSpike.mat";
    const string PrefabFolder = "Assets/Prefabs/Traps";
    const string PrefabPath = PrefabFolder + "/SpikeTrap.prefab";
    const string TestScenePath = "Assets/Scenes/SpikeTrap_Test.unity";
    const string TemplateScenePath = "Assets/Scenes/Test_Level.unity";

    [MenuItem("Tools/Cranium Crashout/Create Spike Trap Prefab")]
    static void CreatePrefabMenu()
    {
        if (CreatePrefab() != null)
        {
            Debug.Log("SpikeTrapSetup: saved " + PrefabPath);
        }
    }

    static GameObject CreatePrefab()
    {
        GameObject groundModel = AssetDatabase.LoadAssetAtPath<GameObject>(GroundModelPath);
        GameObject spikesModel = AssetDatabase.LoadAssetAtPath<GameObject>(SpikesModelPath);
        if (groundModel == null || spikesModel == null)
        {
            Debug.LogError("SpikeTrapSetup: SpikeGround.fbx or Spikes.fbx not found in Assets/The Assets.");
            return null;
        }

        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Traps");
        }

        // Same layout as the trap tiles in Level2 (3Hallway(Trap) -> Trap).
        GameObject root = new GameObject("SpikeTrap");

        GameObject ground = (GameObject)PrefabUtility.InstantiatePrefab(groundModel);
        ground.name = "SpikeGround";
        ground.transform.SetParent(root.transform, false);
        ground.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        ground.transform.localScale = Vector3.one * 2f;
        SetMaterial(ground, GroundMaterialPath);
        BoxCollider plate = ground.AddComponent<BoxCollider>();
        plate.size = new Vector3(2f, 0.1f, 2f);

        GameObject spikes = (GameObject)PrefabUtility.InstantiatePrefab(spikesModel);
        spikes.name = "Spikes";
        spikes.transform.SetParent(ground.transform, false);
        spikes.transform.localPosition = new Vector3(0f, 0.49f, 0f);
        SetMaterial(spikes, SpikesMaterialPath);
        foreach (Collider c in spikes.GetComponentsInChildren<Collider>())
        {
            Object.DestroyImmediate(c); // the hurt zone is checked by the script, the spikes need no collider
        }

        SpikeTrap trap = root.AddComponent<SpikeTrap>();
        trap.spikes = spikes.transform;
        trap.ground = plate;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void SetMaterial(GameObject go, string path)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Renderer r = go.GetComponentInChildren<Renderer>();
        if (mat != null && r != null)
        {
            r.sharedMaterial = mat;
        }
    }

    [MenuItem("Tools/Cranium Crashout/Create Spike Trap Test Scene")]
    static void CreateTestScene()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            prefab = CreatePrefab();
        }
        if (prefab == null)
        {
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) == null)
        {
            AssetDatabase.CopyAsset(TemplateScenePath, TestScenePath);
        }
        EditorSceneManager.OpenScene(TestScenePath);

        // A path of 4 tiles straight ahead of the player start, played as a wave.
        GameObject groupObject = new GameObject("SpikeTrapGroup (Wave)");
        groupObject.transform.position = new Vector3(0f, 0f, 8f);
        for (int i = 0; i < 4; i++)
        {
            GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(prefab, groupObject.transform);
            t.name = "SpikeTrap " + (i + 1);
            t.transform.localPosition = new Vector3(0f, 0f, i * 4f);
        }
        SpikeTrapGroup group = groupObject.AddComponent<SpikeTrapGroup>();
        group.pattern = SpikePattern.Wave;
        group.pingPong = true;

        // One trap on its own, which also hurts enemies.
        GameObject single = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        single.name = "SpikeTrap (Single, hurts enemies)";
        single.transform.position = new Vector3(-6f, 0f, 8f);
        single.GetComponent<SpikeTrap>().hurtsEnemies = true;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("SpikeTrapSetup: created " + TestScenePath);
    }

    // A loose Spikes object counts as belonging to a tile if it is this close to it (horizontally, m).
    const float SpikesMatchRadius = 0.75f;

    [MenuItem("Tools/Cranium Crashout/Replace Selected With Spike Traps")]
    static void ReplaceSelected()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            prefab = CreatePrefab();
        }
        if (prefab == null)
        {
            return;
        }

        Undo.SetCurrentGroupName("Replace with SpikeTrap");
        int undoGroup = Undo.GetCurrentGroup();

        // Loose Spikes in the open scene that are not part of a SpikeTrap yet.
        var looseSpikes = new List<Transform>();
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("Spikes") && t.gameObject.scene == SceneManager.GetActiveScene()
                && t.GetComponentInParent<SpikeTrap>(true) == null
                && (t.parent == null || !t.parent.name.StartsWith("Spikes"))) // the model's root only, not its parts
            {
                looseSpikes.Add(t);
            }
        }

        int replaced = 0;
        int spikesWithTile = 0;
        int spikesRemoved = 0;
        var noSpikes = new List<string>();
        foreach (GameObject old in Selection.gameObjects)
        {
            if (old == null || !old.name.StartsWith("SpikeGround"))
            {
                continue;
            }

            // Spikes under the tile go with it. Otherwise remove the nearest loose Spikes on the tile.
            bool hasChildSpikes = looseSpikes.Exists(s => s != null && s.IsChildOf(old.transform));
            Transform match = null;
            if (!hasChildSpikes)
            {
                float best = SpikesMatchRadius;
                foreach (Transform s in looseSpikes)
                {
                    if (s == null)
                    {
                        continue;
                    }
                    Vector3 d = s.position - old.transform.position;
                    d.y = 0f;
                    if (d.magnitude <= best)
                    {
                        best = d.magnitude;
                        match = s;
                    }
                }
            }

            GameObject trap = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.transform.parent);
            Undo.RegisterCreatedObjectUndo(trap, "Replace with SpikeTrap");
            trap.name = ("SpikeTrap " + old.name.Substring("SpikeGround".Length).Trim()).Trim();
            trap.transform.SetPositionAndRotation(old.transform.position - Vector3.up * 0.02f, old.transform.rotation);
            trap.transform.SetSiblingIndex(old.transform.GetSiblingIndex());

            if (hasChildSpikes)
            {
                spikesWithTile++;
                looseSpikes.RemoveAll(s => s != null && s.IsChildOf(old.transform));
            }
            else if (match != null)
            {
                looseSpikes.Remove(match);
                Undo.DestroyObjectImmediate(match.gameObject);
                spikesRemoved++;
            }
            else
            {
                noSpikes.Add(old.name);
            }

            Undo.DestroyObjectImmediate(old);
            replaced++;
        }
        Undo.CollapseUndoOperations(undoGroup);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"SpikeTrapSetup: replaced {replaced} SpikeGround tile(s). Spikes removed with their tile: {spikesWithTile}, " +
                  $"loose Spikes removed by position: {spikesRemoved}." +
                  (noSpikes.Count > 0 ? " No Spikes found for: " + string.Join(", ", noSpikes) + "." : "") +
                  " Select only SpikeGround objects.");
    }
}
