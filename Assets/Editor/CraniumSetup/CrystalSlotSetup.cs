using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tools > Cranium Crashout > Setup Crystal Slot
///
/// 1. Imports Assets/Textures/UI/Crystal/Itemslot.png (bone frame) and Chrystal.png (green gem) as
///    Sprite (2D and UI).
/// 2. Builds Assets/Resources/UI/CrystalSlot.prefab: an overlay canvas (scaled for 1920x1080) with the
///    frame and the gem in its middle, laid out by CrystalSlotView, the green gem as Default Gem.
///    PlayerHealthBar creates it at runtime. Running the tool again keeps the CrystalSlotView values
///    tuned on the prefab (size, margin, gem size/offset, default gem).
/// </summary>
public static class CrystalSlotSetup
{
    private const string PrefabFolder = "Assets/Resources/UI";
    private const string PrefabPath = PrefabFolder + "/CrystalSlot.prefab";
    private const string FramePath = "Assets/Textures/UI/Crystal/Itemslot.png";
    private const string GemPath = "Assets/Textures/UI/Crystal/Chrystal.png";

    [MenuItem("Tools/Cranium Crashout/Setup Crystal Slot")]
    public static void Setup()
    {
        Sprite frame = ImportSprite(FramePath);
        Sprite gem = ImportSprite(GemPath);
        if (frame == null || gem == null)
        {
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "UI");
        }
        BuildPrefab(frame, gem);
        AssetDatabase.SaveAssets();
        Debug.Log("Setup Crystal Slot: " + FramePath + " and " + GemPath + " imported as sprites, " + PrefabPath + " built.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static Sprite ImportSprite(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
        {
            Debug.LogError("Setup Crystal Slot: texture not found: " + path);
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

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
        {
            Debug.LogError("Setup Crystal Slot: " + path + " did not import as a sprite.");
        }
        return sprite;
    }

    private static void BuildPrefab(Sprite frameSprite, Sprite gemSprite)
    {
        // Keep the values tuned on an earlier prefab.
        string viewJson = null;
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (old != null && old.GetComponent<CrystalSlotView>() != null)
        {
            viewJson = EditorJsonUtility.ToJson(old.GetComponent<CrystalSlotView>());
        }

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("CrystalSlot", typeof(RectTransform));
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
            // No GraphicRaycaster: the slot never catches clicks.

            Image frame = CreateImage("Frame", root.transform);
            frame.sprite = frameSprite;
            frame.preserveAspect = true;
            Image gem = CreateImage("Gem", frame.transform);
            gem.sprite = gemSprite;
            gem.preserveAspect = true;

            CrystalSlotView view = root.AddComponent<CrystalSlotView>();
            if (viewJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(viewJson, view);
            }
            var serialized = new SerializedObject(view);
            serialized.FindProperty("frame").objectReferenceValue = frame.rectTransform;
            serialized.FindProperty("gemImage").objectReferenceValue = gem;
            SerializedProperty defaultGem = serialized.FindProperty("defaultGem");
            if (defaultGem.objectReferenceValue == null)
            {
                defaultGem.objectReferenceValue = gemSprite;
            }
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
