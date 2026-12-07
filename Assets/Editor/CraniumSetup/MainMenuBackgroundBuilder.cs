using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Audio;

// Generates Assets/Prefabs/MainMenu/MainMenuBackground.prefab: a small greybox dungeon corner
// (floor, walls, pillars), two flickering torches, a cold fill light, floating dust, the knight
// mockup (model + Animator with a placeholder controller, no Player scripts) and the menu music
// source. Framed for the MainMenu camera at (0, 1.6, -4), rotation (5, 0, 0): the knight stands on
// the right half, the left half stays calm behind the menu buttons.
//
// Safe to run again: the prefab root is kept (scene instance stays connected), everything below
// it is rebuilt. Materials are updated in place; the knight's Animator Controller is only created
// if missing, so an idle clip assigned to it later is never overwritten.
// Never touches an open scene.
public static class MainMenuBackgroundBuilder
{
    const string Folder = "Assets/Prefabs/MainMenu";
    const string PrefabPath = Folder + "/MainMenuBackground.prefab";
    const string MaterialFolder = Folder + "/Materials";
    const string ControllerPath = Folder + "/MenuKnight.controller";
    const string KnightModelPath = "Assets/Characters/Player/Apose_skeleton_CCO.fbx";
    const string MixerPath = "Assets/Audio/MainMixer.mixer";
    const string ParticleMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";
    const string LogPrefix = "[MainMenuBackgroundBuilder] ";

    const float KnightHeight = 1.9f;
    static readonly Vector3 KnightPosition = new Vector3(2.0f, 0f, 1.0f);
    const float KnightYaw = 200f; // facing the camera, turned slightly towards the menu

    static readonly Color StoneColor = new Color(0.22f, 0.2f, 0.19f);
    static readonly Color FloorColor = new Color(0.14f, 0.13f, 0.12f);
    static readonly Color WoodColor = new Color(0.18f, 0.11f, 0.06f);
    static readonly Color FlameColor = new Color(1f, 0.62f, 0.22f);
    static readonly Color TorchLightColor = new Color(1f, 0.55f, 0.22f);
    static readonly Color FillLightColor = new Color(0.45f, 0.55f, 0.85f);

    static Material stone, floor, wood, flame;

    [MenuItem("Tools/Cranium Crashout/Build Main Menu Background")]
    static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError(LogPrefix + "Exit Play mode first.");
            return;
        }
        var knightModel = AssetDatabase.LoadAssetAtPath<GameObject>(KnightModelPath);
        if (knightModel == null)
        {
            Debug.LogError(LogPrefix + "Knight model not found at " + KnightModelPath);
            return;
        }

        EnsureFolder("Assets/Prefabs", "MainMenu");
        EnsureFolder(Folder, "Materials");
        stone = GetOrCreateLit("MenuStone", StoneColor, 0.15f);
        floor = GetOrCreateLit("MenuFloor", FloorColor, 0.25f);
        wood = GetOrCreateLit("MenuWood", WoodColor, 0.1f);
        flame = GetOrCreateUnlit("MenuFlame", FlameColor);
        AnimatorController controller = GetOrCreateController();

        MenuPrefabBuilder.BuildPrefab(PrefabPath, "MainMenuBackground",
            root => BuildInto(root, knightModel, controller), ui: false);
    }

    static void BuildInto(GameObject root, GameObject knightModel, AnimatorController controller)
    {
        root.name = "MainMenuBackground";
        MenuPrefabBuilder.ClearChildren(root);
        root.transform.localPosition = Vector3.zero;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        // Environment (greybox; swap for real dungeon pieces later)
        Transform environment = CreateEmpty("Environment", root.transform, Vector3.zero);
        CreateMesh("Floor", environment, "Cube.fbx", floor, new Vector3(0f, -0.1f, 1f), new Vector3(22f, 0.2f, 14f));
        CreateMesh("BackWall", environment, "Cube.fbx", stone, new Vector3(0f, 4f, 5f), new Vector3(22f, 8f, 0.5f));
        CreateMesh("RightWall", environment, "Cube.fbx", stone, new Vector3(5.5f, 4f, -0.5f), new Vector3(0.5f, 8f, 12f));
        CreateMesh("PillarLeft", environment, "Cylinder.fbx", stone, new Vector3(-3.2f, 2.5f, 3.6f), new Vector3(0.8f, 2.5f, 0.8f));
        CreateMesh("PillarRight", environment, "Cylinder.fbx", stone, new Vector3(4.4f, 2.5f, 3.8f), new Vector3(0.8f, 2.5f, 0.8f));

        // Lights
        Transform lights = CreateEmpty("Lights", root.transform, Vector3.zero);
        CreateTorch("TorchBack", lights, new Vector3(0.9f, 2.3f, 4.6f), new Vector3(0f, 0f, -0.3f), 4f, 9f);
        CreateTorch("TorchRight", lights, new Vector3(5.1f, 2.3f, 1.2f), new Vector3(-0.3f, 0f, 0f), 3f, 7f);
        Light fill = CreateEmpty("FillLight", lights, new Vector3(-2.5f, 3.5f, -2f)).gameObject.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.color = FillLightColor;
        fill.intensity = 0.8f;
        fill.range = 12f;
        fill.shadows = LightShadows.None;

        CreateDust(root.transform);
        CreateKnight(root.transform, knightModel, controller);
        CreateMusic(root.transform);
    }

    // Holder + flame + flickering point light, slightly in front of the wall.
    static void CreateTorch(string name, Transform parent, Vector3 position, Vector3 lightOffset, float intensity, float range)
    {
        Transform torch = CreateEmpty(name, parent, position);
        CreateMesh("Holder", torch, "Cylinder.fbx", wood, Vector3.zero, new Vector3(0.07f, 0.2f, 0.07f));
        Transform flameMesh = CreateMesh("Flame", torch, "Sphere.fbx", flame, new Vector3(0f, 0.28f, 0f), new Vector3(0.14f, 0.22f, 0.14f));
        flameMesh.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // TorchFlicker scales the flame at runtime; static batching would freeze it.
        flameMesh.gameObject.isStatic = false;

        Transform lightObject = CreateEmpty("Light", torch, new Vector3(0f, 0.3f, 0f) + lightOffset);
        Light light = lightObject.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = TorchLightColor;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.Soft;

        TorchFlicker flicker = lightObject.gameObject.AddComponent<TorchFlicker>();
        var so = new SerializedObject(flicker);
        so.FindProperty("flame").objectReferenceValue = flameMesh;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Slow warm specks drifting through the light. Real time, so they also move at timeScale 0.
    static void CreateDust(Transform parent)
    {
        Transform dust = CreateEmpty("Dust", parent, new Vector3(1f, 1.8f, 1.5f));
        ParticleSystem particles = dust.gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        main.startColor = new Color(1f, 0.9f, 0.75f, 0.35f);
        main.maxParticles = 250;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.playOnAwake = true;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 14f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(8f, 3.5f, 5f);

        ParticleSystem.NoiseModule noise = particles.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.25f;
        noise.scrollSpeed = 0.1f;

        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;

        var renderer = dust.GetComponent<ParticleSystemRenderer>();
        var particleMaterial = AssetDatabase.LoadAssetAtPath<Material>(ParticleMaterialPath);
        if (particleMaterial != null)
        {
            renderer.sharedMaterial = particleMaterial;
        }
        else
        {
            Debug.LogWarning(LogPrefix + "URP ParticlesUnlit material not found; dust uses the default particle material.");
        }
    }

    // The model only: Animator with the placeholder controller, no Player scripts.
    static void CreateKnight(Transform parent, GameObject knightModel, AnimatorController controller)
    {
        var knight = (GameObject)PrefabUtility.InstantiatePrefab(knightModel, parent);
        knight.name = "KnightMockup";
        knight.transform.localPosition = Vector3.zero;
        knight.transform.localRotation = Quaternion.Euler(0f, KnightYaw, 0f);
        knight.transform.localScale = Vector3.one;

        // Scale to a fixed height and stand it on the floor.
        Bounds bounds;
        if (TryGetBounds(knight, out bounds) && bounds.size.y > 0.01f)
        {
            float scale = KnightHeight / bounds.size.y;
            knight.transform.localScale = Vector3.one * scale;
            TryGetBounds(knight, out bounds);
            Vector3 offset = knight.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            knight.transform.localPosition = KnightPosition + new Vector3(offset.x, offset.y, offset.z);
        }
        else
        {
            Debug.LogWarning(LogPrefix + "Couldn't measure the knight; check its size and position in the prefab.");
            knight.transform.localPosition = KnightPosition;
        }

        Animator animator = knight.GetComponent<Animator>();
        if (animator == null)
        {
            animator = knight.AddComponent<Animator>();
        }
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    static void CreateMusic(Transform parent)
    {
        Transform music = CreateEmpty("MenuMusic", parent, Vector3.zero);
        AudioSource source = music.gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.volume = 0.8f;
        source.spatialBlend = 0f;

        var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
        AudioMixerGroup[] groups = mixer != null ? mixer.FindMatchingGroups("Music") : null;
        if (groups != null && groups.Length > 0)
        {
            source.outputAudioMixerGroup = groups[0];
        }
        else
        {
            Debug.LogWarning(LogPrefix + "Music group not found in " + MixerPath + "; set MenuMusic's Output by hand.");
        }
        music.gameObject.AddComponent<MenuMusic>();
    }

    static bool TryGetBounds(GameObject target, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }
        return found;
    }

    // ------------------------------------------------------------------ Assets

    // One empty "Idle" state; the artist's idle clip goes into its Motion later.
    static AnimatorController GetOrCreateController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller != null)
        {
            return controller;
        }
        controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.AddState("Idle");
        machine.defaultState = idle;
        AssetDatabase.SaveAssets();
        Debug.Log(LogPrefix + "Created " + ControllerPath + " (empty Idle state).");
        return controller;
    }

    static Material GetOrCreateLit(string name, Color color, float smoothness)
    {
        Material material = GetOrCreateMaterial(name, "Universal Render Pipeline/Lit");
        if (material != null)
        {
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
        }
        return material;
    }

    static Material GetOrCreateUnlit(string name, Color color)
    {
        Material material = GetOrCreateMaterial(name, "Universal Render Pipeline/Unlit");
        if (material != null)
        {
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
        }
        return material;
    }

    static Material GetOrCreateMaterial(string name, string shaderName)
    {
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning(LogPrefix + "Shader " + shaderName + " not found; " + name + " uses the default material.");
            return null;
        }
        material = new Material(shader);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
        {
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    // ------------------------------------------------------------------ Objects

    static Transform CreateEmpty(string name, Transform parent, Vector3 localPosition)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        return go.transform;
    }

    // Mesh object without a collider (the menu needs no physics). Doesn't touch the open scene,
    // unlike GameObject.CreatePrimitive.
    static Transform CreateMesh(string name, Transform parent, string builtinMesh, Material material, Vector3 localPosition, Vector3 localScale)
    {
        Transform t = CreateEmpty(name, parent, localPosition);
        t.localScale = localScale;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>(builtinMesh);
        MeshRenderer renderer = t.gameObject.AddComponent<MeshRenderer>();
        if (material != null)
        {
            renderer.sharedMaterial = material;
        }
        t.gameObject.isStatic = true;
        return t;
    }
}
