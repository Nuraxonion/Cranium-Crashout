using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Cranium Crashout > Setup Player Animation
///
/// 1. Import settings of the 5 headless clips (Jakob's QuickRig exports): Scale Factor 12 (same as the
///    old static body), Generic rig, the avatar is made from the Idle file and shared by the others,
///    clips renamed (Idle, Walk, Attack, Block, UseHeal), Idle and Walk loop.
/// 2. Assets/Characters/Player/Animation/PlayerAnimator.controller, rebuilt in place (keeps its GUID).
/// 3. Assets/Resources/PlayerBodyRig.prefab: the headless body model with the Animator (root motion off)
///    and PlayerAnimator. PlayerItemsSetup puts it under Player > Body in every level at runtime.
///    Running the tool again keeps the prefab's alignment (position, rotation, scale of the root and
///    the model) and the PlayerAnimator values.
/// </summary>
public static class PlayerAnimationSetup
{
    private const string ModelFolder = "Assets/Characters/Player";
    private const string BodyModelPath = ModelFolder + "/skeleton_Idle_headless_animation_CCO.fbx";
    private const string AnimationFolder = ModelFolder + "/Animation";
    private const string ControllerPath = AnimationFolder + "/PlayerAnimator.controller";
    private const string PrefabPath = "Assets/Resources/PlayerBodyRig.prefab";
    private const float ScaleFactor = 12f;

    // First entry is the body model: it makes the avatar the others copy.
    private static readonly (string file, string clip, bool loop)[] Clips =
    {
        ("skeleton_Idle_headless_animation_CCO.fbx", "Idle", true),
        ("skeleton_Walk_headless_animation_CCO.fbx", "Walk", true),
        ("skeleton_Attack_headless_animation_CCO.fbx", "Attack", false),
        ("skeleton_Block_headless_animation_CCO.fbx", "Block", false),
        ("skeleton_useHeal_headless_animation_CCO.fbx", "UseHeal", false),
    };

    // Starting alignment under Player > Body (CharacterController: height 2, center 0, so the feet are at y -1).
    private static readonly Vector3 DefaultRootPosition = new Vector3(0f, -1f, 0f);

    [MenuItem("Tools/Cranium Crashout/Setup Player Animation")]
    public static void Setup()
    {
        // 1. Import settings. The body model first: the others copy its avatar.
        if (!ConfigureModel(BodyModelPath, Clips[0].clip, Clips[0].loop, null))
        {
            return;
        }
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(BodyModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null)
        {
            Debug.LogError("Setup Player Animation: no avatar was made from " + BodyModelPath + ".");
            return;
        }
        for (int i = 1; i < Clips.Length; i++)
        {
            ConfigureModel(ModelFolder + "/" + Clips[i].file, Clips[i].clip, Clips[i].loop, avatar);
        }

        // 2. Controller.
        AnimatorController controller = BuildController();
        if (controller == null)
        {
            return;
        }

        // 3. Prefab.
        BuildPrefab(controller, avatar);

        AssetDatabase.SaveAssets();
        Debug.Log($"Setup Player Animation: {Clips.Length} clips imported (scale {ScaleFactor}), {ControllerPath} and {PrefabPath} built.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static bool ConfigureModel(string path, string clipName, bool loop, Avatar sourceAvatar)
    {
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
        {
            Debug.LogError("Setup Player Animation: model not found: " + path);
            return false;
        }

        importer.globalScale = ScaleFactor;
        importer.useFileScale = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        if (sourceAvatar == null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }
        else
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
        }
        importer.importAnimation = true;

        // Keep clip settings made by hand (events, ranges) if there are any; only the name and loop are set.
        ModelImporterClipAnimation[] clips = importer.clipAnimations;
        if (clips == null || clips.Length == 0)
        {
            clips = importer.defaultClipAnimations;
        }
        if (clips.Length == 0)
        {
            Debug.LogWarning("Setup Player Animation: no animation in " + path + ".");
        }
        for (int i = 0; i < clips.Length; i++)
        {
            clips[i].name = i == 0 ? clipName : clipName + i;
            clips[i].loopTime = loop;
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    private static AnimationClip LoadClip(string file)
    {
        return AssetDatabase.LoadAllAssetsAtPath(ModelFolder + "/" + file)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimatorController BuildController()
    {
        if (!AssetDatabase.IsValidFolder(AnimationFolder))
        {
            AssetDatabase.CreateFolder(ModelFolder, "Animation");
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        // Rebuild in place, so the asset keeps its GUID.
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        foreach (AnimatorStateTransition t in sm.anyStateTransitions.ToArray())
        {
            sm.RemoveAnyStateTransition(t);
        }
        foreach (ChildAnimatorState s in sm.states.ToArray())
        {
            sm.RemoveState(s.state);
        }
        foreach (AnimatorControllerParameter p in controller.parameters.ToArray())
        {
            controller.RemoveParameter(p);
        }

        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("WalkSpeedMul", AnimatorControllerParameterType.Float);
        controller.AddParameter("Blocking", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Aiming", AnimatorControllerParameterType.Bool);   // no clip yet
        controller.AddParameter("Headless", AnimatorControllerParameterType.Bool); // no clip yet
        controller.AddParameter("Attack1", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack2", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Attack3", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("UseItem", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);   // no clip yet
        controller.AddParameter("Dead", AnimatorControllerParameterType.Trigger);  // no clip yet
        controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger); // no clip yet
        // WalkSpeedMul must start at 1, or Walk would stand still until the first update.
        AnimatorControllerParameter[] parameters = controller.parameters;
        foreach (AnimatorControllerParameter p in parameters)
        {
            if (p.name == "WalkSpeedMul")
            {
                p.defaultFloat = 1f;
            }
        }
        controller.parameters = parameters;

        AnimatorState idle = AddState(sm, "Idle", "skeleton_Idle_headless_animation_CCO.fbx", new Vector3(300, 0));
        AnimatorState walk = AddState(sm, "Walk", "skeleton_Walk_headless_animation_CCO.fbx", new Vector3(300, 100));
        AnimatorState attack = AddState(sm, "Attack", "skeleton_Attack_headless_animation_CCO.fbx", new Vector3(600, -100));
        AnimatorState block = AddState(sm, "Block", "skeleton_Block_headless_animation_CCO.fbx", new Vector3(600, 0));
        AnimatorState useHeal = AddState(sm, "UseHeal", "skeleton_useHeal_headless_animation_CCO.fbx", new Vector3(600, 100));
        if (idle == null || walk == null || attack == null || block == null || useHeal == null)
        {
            return null;
        }
        sm.defaultState = idle;
        walk.speedParameterActive = true;
        walk.speedParameter = "WalkSpeedMul";

        // Idle <-> Walk
        AnimatorStateTransition t1 = idle.AddTransition(walk);
        Configure(t1, false, 0f, 0.15f);
        t1.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        AnimatorStateTransition t2 = walk.AddTransition(idle);
        Configure(t2, false, 0f, 0.15f);
        t2.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // Attack: every combo step restarts the one attack clip.
        for (int i = 1; i <= 3; i++)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(attack);
            Configure(t, false, 0f, 0.05f);
            t.canTransitionToSelf = true;
            t.AddCondition(AnimatorConditionMode.If, 0f, "Attack" + i);
        }
        Configure(attack.AddTransition(idle), true, 0.9f, 0.1f);

        // Block while the block button is held (the clip holds its last frame).
        AnimatorStateTransition toBlock = sm.AddAnyStateTransition(block);
        Configure(toBlock, false, 0f, 0.1f);
        toBlock.canTransitionToSelf = false;
        toBlock.AddCondition(AnimatorConditionMode.If, 0f, "Blocking");
        AnimatorStateTransition fromBlock = block.AddTransition(idle);
        Configure(fromBlock, false, 0f, 0.15f);
        fromBlock.AddCondition(AnimatorConditionMode.IfNot, 0f, "Blocking");

        // Use a crystal.
        AnimatorStateTransition toUse = sm.AddAnyStateTransition(useHeal);
        Configure(toUse, false, 0f, 0.1f);
        toUse.canTransitionToSelf = false;
        toUse.AddCondition(AnimatorConditionMode.If, 0f, "UseItem");
        Configure(useHeal.AddTransition(idle), true, 0.9f, 0.15f);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string stateName, string file, Vector3 position)
    {
        AnimationClip clip = LoadClip(file);
        if (clip == null)
        {
            Debug.LogError("Setup Player Animation: no clip in " + ModelFolder + "/" + file + ".");
            return null;
        }
        AnimatorState state = sm.AddState(stateName, position);
        state.motion = clip;
        state.writeDefaultValues = true;
        return state;
    }

    private static void Configure(AnimatorStateTransition t, bool hasExitTime, float exitTime, float duration)
    {
        t.hasExitTime = hasExitTime;
        t.exitTime = exitTime;
        t.duration = duration;
        t.hasFixedDuration = true;
    }

    private static void BuildPrefab(AnimatorController controller, Avatar avatar)
    {
        // Keep the alignment and values from an earlier run.
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Vector3 rootPosition = DefaultRootPosition;
        Quaternion rootRotation = Quaternion.identity;
        Vector3 rootScale = Vector3.one;
        Vector3 modelPosition = Vector3.zero;
        Quaternion modelRotation = Quaternion.identity;
        Vector3 modelScale = Vector3.one;
        string driverJson = null;
        if (old != null)
        {
            rootPosition = old.transform.localPosition;
            rootRotation = old.transform.localRotation;
            rootScale = old.transform.localScale;
            Animator oldAnimator = old.GetComponentInChildren<Animator>(true);
            if (oldAnimator != null && oldAnimator.transform != old.transform)
            {
                modelPosition = oldAnimator.transform.localPosition;
                modelRotation = oldAnimator.transform.localRotation;
                modelScale = oldAnimator.transform.localScale;
            }
            PlayerAnimator oldDriver = old.GetComponent<PlayerAnimator>();
            if (oldDriver != null)
            {
                driverJson = EditorJsonUtility.ToJson(oldDriver);
            }
        }

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("PlayerBodyRig");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, previewScene);
        try
        {
            root.transform.localPosition = rootPosition;
            root.transform.localRotation = rootRotation;
            root.transform.localScale = rootScale;

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BodyModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
            model.name = "Model";
            model.transform.localPosition = modelPosition;
            model.transform.localRotation = modelRotation;
            model.transform.localScale = modelScale;

            Animator animator = model.GetComponent<Animator>();
            if (animator == null)
            {
                animator = model.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the head follows the bones

            foreach (SkinnedMeshRenderer skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skinned.updateWhenOffscreen = true; // bounds follow the pose (outline, culling)
            }

            PlayerAnimator driver = root.AddComponent<PlayerAnimator>();
            if (driverJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(driverJson, driver);
            }
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("animator").objectReferenceValue = animator;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }
}
