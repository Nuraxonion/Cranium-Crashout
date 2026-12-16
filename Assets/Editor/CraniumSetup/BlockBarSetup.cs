using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Cranium Crashout > Setup Block Bar
///
/// Builds Assets/Resources/UI/BlockBar.prefab: an overlay canvas (scaled for 1920x1080) with the
/// block energy bar (background > slot > fill), laid out by BlockBarView. PlayerHealthBar creates it
/// at runtime. Running the tool again keeps the BlockBarView values tuned on the prefab (size,
/// margin, colours).
/// </summary>
public static class BlockBarSetup
{
    private const string PrefabFolder = "Assets/Resources/UI";
    private const string PrefabPath = PrefabFolder + "/BlockBar.prefab";

    [MenuItem("Tools/Cranium Crashout/Setup Block Bar")]
    public static void Setup()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "UI");
        }
        BuildPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("Setup Block Bar: " + PrefabPath + " built.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static void BuildPrefab()
    {
        // Keep the values tuned on an earlier prefab.
        string viewJson = null;
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (old != null && old.GetComponent<BlockBarView>() != null)
        {
            viewJson = EditorJsonUtility.ToJson(old.GetComponent<BlockBarView>());
        }

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("BlockBar", typeof(RectTransform));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, previewScene);
        try
        {
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            // No GraphicRaycaster: the bar never catches clicks.

            Image background = CreateImage("Background", root.transform);
            RectTransform slot = CreateRect("Slot", background.transform);
            Image fill = CreateImage("Fill", slot);

            BlockBarView view = root.AddComponent<BlockBarView>();
            if (viewJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(viewJson, view);
            }
            var serialized = new SerializedObject(view);
            serialized.FindProperty("background").objectReferenceValue = background.rectTransform;
            serialized.FindProperty("slot").objectReferenceValue = slot;
            serialized.FindProperty("backgroundImage").objectReferenceValue = background;
            serialized.FindProperty("fillImage").objectReferenceValue = fill;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }

    private static RectTransform CreateRect(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image CreateImage(string objectName, Transform parent)
    {
        RectTransform rect = CreateRect(objectName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
}
