using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Cranium Crashout > Setup Checkpoint Lantern
///
/// Builds Assets/Prefabs/Checkpoint/CheckpointLantern.prefab: Dingle04's The Assets/Lantern/LanternCheckPoint.fbx ("Model"),
/// a point light without shadows ("Light", at the middle of the lantern) and the CheckpointLantern
/// component. Place the prefab as a child of a Checkpoint in the level; it is dark until the checkpoint
/// is reached, then fades in green.
///
/// Running the tool again keeps the model's and the light's position, rotation and scale and the
/// CheckpointLantern values (tune them once on the prefab). On the first run the model is scaled to
/// <see cref="DefaultHeight"/>.
/// </summary>
public static class CheckpointLanternSetup
{
    private const string LogPrefix = "Setup Checkpoint Lantern: ";
    // Found by GUID first (survives the file being moved or renamed), the path is the fallback.
    private const string ModelGuid = "9153877b2c8c30449be796306863cba6";
    private const string ModelPath = "Assets/The Assets/Lantern/LanternCheckPoint.fbx";
    private const string PrefabFolder = "Assets/Prefabs/Checkpoint";
    private const string PrefabPath = PrefabFolder + "/CheckpointLantern.prefab";
    private const string ModelName = "Model";
    private const string LightName = "Light";
    // Starting height of the lantern (m) on the first run; tune the Model's scale afterwards.
    private const float DefaultHeight = 0.6f;

    [MenuItem("Tools/Cranium Crashout/Setup Checkpoint Lantern")]
    public static void Setup()
    {
        GameObject modelAsset = LoadModel();
        if (modelAsset == null)
        {
            Debug.LogError(LogPrefix + "model not found (GUID " + ModelGuid + ", path " + ModelPath + ").");
            return;
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Checkpoint");
        }

        // Keep the tuning from an earlier run.
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Transform oldModel = old != null ? old.transform.Find(ModelName) : null;
        Transform oldLight = old != null ? old.transform.Find(LightName) : null;
        CheckpointLantern oldLantern = old != null ? old.GetComponent<CheckpointLantern>() : null;
        string lanternJson = oldLantern != null ? EditorJsonUtility.ToJson(oldLantern) : null;

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("CheckpointLantern");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, previewScene);
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = ModelName;
            Renderer modelRenderer = model.GetComponentInChildren<Renderer>(true);
            if (oldModel != null)
            {
                CopyPose(oldModel, model.transform);
            }
            else if (modelRenderer != null && modelRenderer.bounds.size.y > 1e-4f)
            {
                model.transform.localScale *= DefaultHeight / modelRenderer.bounds.size.y;
                // Bottom of the lantern at the prefab's origin.
                model.transform.localPosition -= Vector3.up * (modelRenderer.bounds.min.y - root.transform.position.y);
            }

            var lightObject = new GameObject(LightName);
            lightObject.transform.SetParent(root.transform, false);
            if (oldLight != null)
            {
                CopyPose(oldLight, lightObject.transform);
            }
            else if (modelRenderer != null)
            {
                lightObject.transform.position = modelRenderer.bounds.center;
            }
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            light.color = new Color(0.22f, 1f, 0.62f);
            light.range = 5f;
            light.intensity = 1.5f;
            light.enabled = false; // dark until the checkpoint is reached (CheckpointLantern drives it)

            CheckpointLantern lantern = root.AddComponent<CheckpointLantern>();
            if (lanternJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(lanternJson, lantern);
            }
            var serialized = new SerializedObject(lantern);
            serialized.FindProperty("lanternLight").objectReferenceValue = light;
            serialized.FindProperty("glowRenderer").objectReferenceValue = modelRenderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            if (modelRenderer != null)
            {
                string glowName = serialized.FindProperty("glowMaterialName").stringValue;
                bool found = false;
                foreach (Material m in modelRenderer.sharedMaterials)
                {
                    found |= m != null && m.name.IndexOf(glowName, System.StringComparison.OrdinalIgnoreCase) >= 0;
                }
                if (!found)
                {
                    Debug.LogWarning(LogPrefix + "no material named like '" + glowName + "' on the model: only the light will turn on.");
                }
            }
            else
            {
                Debug.LogWarning(LogPrefix + "the model has no renderer: only the light will turn on.");
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log(LogPrefix + PrefabPath + " built" + (old != null ? " (tuning kept)." : ".") +
            " Place it as a child of a Checkpoint in the level.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    // LanternCheckPoint.fbx by GUID, so moving it (as into The Assets/Lantern) doesn't break the tool.
    private static GameObject LoadModel()
    {
        string path = AssetDatabase.GUIDToAssetPath(ModelGuid);
        GameObject model = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return model != null ? model : AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
    }

    private static void CopyPose(Transform from, Transform to)
    {
        to.localPosition = from.localPosition;
        to.localRotation = from.localRotation;
        to.localScale = from.localScale;
    }
}
