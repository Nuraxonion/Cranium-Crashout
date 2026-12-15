using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Cranium Crashout > Setup Bone Health Bar
///
/// 1. Import settings of Assets/Textures/UI/Healthbar.png: Sprite (2D and UI), alpha is transparency,
///    no compression, no mipmaps, bilinear, max size 1024.
/// 2. Builds Assets/Resources/UI/BoneHealthBar.prefab: an overlay canvas (scaled for 1920x1080) with
///    the bone and its slot layers, laid out by BoneHealthBarView. PlayerHealthBar creates it at runtime.
///    Running the tool again keeps the BoneHealthBarView values tuned on the prefab (width, margin,
///    colours, trail).
/// </summary>
public static class BoneHealthBarSetup
{
    private const string TexturePath = "Assets/Textures/UI/Healthbar.png";
    private const string PrefabFolder = "Assets/Resources/UI";
    private const string PrefabPath = PrefabFolder + "/BoneHealthBar.prefab";

    [MenuItem("Tools/Cranium Crashout/Setup Bone Health Bar")]
    public static void Setup()
    {
        Sprite sprite = ImportSprite();
        if (sprite == null)
        {
            return;
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "UI");
        }
        BuildPrefab(sprite);
        AssetDatabase.SaveAssets();
        Debug.Log("Setup Bone Health Bar: " + TexturePath + " imported as a sprite, " + PrefabPath + " built.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static Sprite ImportSprite()
    {
        if (!(AssetImporter.GetAtPath(TexturePath) is TextureImporter importer))
        {
            Debug.LogError("Setup Bone Health Bar: texture not found: " + TexturePath);
            return null;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TexturePath);
        if (sprite == null)
        {
            Debug.LogError("Setup Bone Health Bar: " + TexturePath + " did not import as a sprite.");
        }
        return sprite;
    }

    private static void BuildPrefab(Sprite sprite)
    {
        // Keep the values tuned on an earlier prefab.
        string viewJson = null;
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (old != null && old.GetComponent<BoneHealthBarView>() != null)
        {
            viewJson = EditorJsonUtility.ToJson(old.GetComponent<BoneHealthBarView>());
        }

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("BoneHealthBar", typeof(RectTransform));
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

            RectTransform bone = CreateRect("Bone", root.transform);
            Image background = CreateImage("Slot Background", bone, null);
            RectTransform slot = CreateRect("Slot", bone);
            Image trail = CreateImage("Trail", slot, null);
            Image fill = CreateImage("Fill", slot, null);
            Image frame = CreateImage("Frame", bone, sprite);
            RectTransform frameRect = frame.rectTransform;
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;

            BoneHealthBarView view = root.AddComponent<BoneHealthBarView>();
            if (viewJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(viewJson, view);
            }
            var serialized = new SerializedObject(view);
            serialized.FindProperty("bone").objectReferenceValue = bone;
            serialized.FindProperty("slotBackground").objectReferenceValue = background.rectTransform;
            serialized.FindProperty("slot").objectReferenceValue = slot;
            serialized.FindProperty("backgroundImage").objectReferenceValue = background;
            serialized.FindProperty("trailImage").objectReferenceValue = trail;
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

    private static Image CreateImage(string objectName, Transform parent, Sprite sprite)
    {
        RectTransform rect = CreateRect(objectName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }
}
