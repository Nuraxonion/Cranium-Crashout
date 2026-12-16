using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Tools > Cranium Crashout > Setup Enemy Animation
///
/// 1. Import settings of the Swordsman model and its clips (Johanna's baked QuickRig exports):
///    Scale Factor 26 (the file is 7.6 cm tall, the enemy about 2 m), Generic rig, the avatar is made
///    from Swordsman.fbx and shared by the clips, clips renamed Idle / Walk / Attack, Idle and Walk loop.
///    Clip files are found by keyword in the Animations folder, so their exact names don't matter.
/// 2. Assets/Characters/Enemy/Swordsman/SwordsmanAnimator.controller, rebuilt in place (keeps its GUID).
/// 3. Assets/Prefabs/Enemies/SwordsmanBodyRig.prefab: the model with the Animator (root motion off) and
///    EnemyAnimator. Running the tool again keeps its alignment (root and model transforms) and the
///    EnemyAnimator values.
/// 4. Swordsman.prefab: the rig is nested under the root (once), and the placeholder capsule and visor
///    renderers are switched off (not deleted). Every level's Swordsmen get it; no scene is edited.
///    Nested in the prefab rather than added at runtime: EnemyBase collects the renderers for the hit
///    flash and the wind-up pulse in Awake.
/// 5. Sword: a "Weapon Holder" under the LEFT-hand bone (the Swordsman's attack clip swings the left
///    arm) with Assets/Prefabs/Weapons/HandSword.prefab nested in it. It is part of the rig prefab, so the
///    hit flash includes it. Running the tool again keeps the holder's position, rotation and scale
///    (tune it once on SwordsmanBodyRig.prefab). The Swordsman's WeaponDropper gets Held Weapon = Sword
///    and Held Weapon Model = the holder, so a dropped Sword leaves the hand empty.
/// 6. Telegraph: the Swordsman's EnemyBase gets Telegraph Model = the holder, so during the wind-up only
///    the sword blinks (the body no longer pulses).
/// </summary>
public static class EnemyAnimationSetup
{
    private const string LogPrefix = "Setup Enemy Animation: ";
    private const string ModelFolder = "Assets/Characters/Enemy/Swordsman";
    private const string ModelPath = ModelFolder + "/Swordsman.fbx";
    private const string ClipFolder = ModelFolder + "/Animations";
    private const string ControllerPath = ModelFolder + "/SwordsmanAnimator.controller";
    private const string RigPrefabPath = "Assets/Prefabs/Enemies/SwordsmanBodyRig.prefab";
    private const string SwordsmanPrefabPath = "Assets/Prefabs/Enemies/Swordsman.prefab";
    private const string VisorName = "Visor";
    private const float ScaleFactor = 26f;

    // Sword in the left hand (measured: the attack clip swings the left arm, the right barely moves).
    private const string SwordHandBone = "QuickRigCharacter_LeftHand";
    private const string WeaponHolderName = "Weapon Holder";
    private const string HandSwordPath = "Assets/Prefabs/Weapons/HandSword.prefab";
    private const string SwordDataPath = "Assets/ScriptableObject/Weapons/Sword.asset";

    // Clip name, keyword in the file name, loop.
    private static readonly (string clip, string keyword, bool loop)[] Clips =
    {
        ("Idle", "idle", true),
        ("Walk", "walk", true),
        ("Attack", "attack", false),
    };

    // Starting alignment under the Swordsman root: its pivot is mid-capsule (agent base offset 1), so the
    // feet are at y -1; the mesh's lowest point is about 0.1 m above the model's origin.
    private static readonly Vector3 DefaultRootPosition = new Vector3(0f, -1f, 0f);
    private static readonly Vector3 DefaultModelPosition = new Vector3(0f, -0.1f, 0f);

    [MenuItem("Tools/Cranium Crashout/Setup Enemy Animation")]
    public static void Setup()
    {
        // Find the clip files first, so nothing is changed if one is missing or doubled.
        string[] clipPaths = new string[Clips.Length];
        for (int i = 0; i < Clips.Length; i++)
        {
            clipPaths[i] = FindClipFile(Clips[i].keyword);
            if (clipPaths[i] == null)
            {
                return;
            }
        }

        // 1. Import settings. The model first: the clips copy its avatar.
        if (!ConfigureModel(ModelPath, null, false, null))
        {
            return;
        }
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null)
        {
            Debug.LogError(LogPrefix + "no avatar was made from " + ModelPath + ".");
            return;
        }
        for (int i = 0; i < Clips.Length; i++)
        {
            if (!ConfigureModel(clipPaths[i], Clips[i].clip, Clips[i].loop, avatar))
            {
                return;
            }
        }

        // 2. Controller.
        AnimatorController controller = BuildController(clipPaths);
        if (controller == null)
        {
            return;
        }

        // 3. Rig prefab.
        if (!BuildRigPrefab(controller, avatar))
        {
            return;
        }

        // 4. Nest it into Swordsman.prefab.
        if (!NestIntoSwordsman())
        {
            return;
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"{LogPrefix}{Clips.Length} clips imported (scale {ScaleFactor}), {ControllerPath} and {RigPrefabPath} built, rig nested in {SwordsmanPrefabPath}.");
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
    }

    private static string FindClipFile(string keyword)
    {
        string[] matches = AssetDatabase.FindAssets("t:Model", new[] { ClipFolder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(keyword))
            .ToArray();
        if (matches.Length == 1)
        {
            return matches[0];
        }
        if (matches.Length == 0)
        {
            Debug.LogError($"{LogPrefix}no clip file with '{keyword}' in its name in {ClipFolder}. Nothing was changed.");
        }
        else
        {
            Debug.LogError($"{LogPrefix}{matches.Length} clip files with '{keyword}' in their name in {ClipFolder} ({string.Join(", ", matches.Select(Path.GetFileName))}). Remove the old one. Nothing was changed.");
        }
        return null;
    }

    // clipName null = the model itself (avatar source, no clip).
    private static bool ConfigureModel(string path, string clipName, bool loop, Avatar sourceAvatar)
    {
        if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
        {
            Debug.LogError(LogPrefix + "model not found: " + path);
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

        if (clipName == null)
        {
            importer.importAnimation = false;
            importer.SaveAndReimport();
            return true;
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
            Debug.LogError(LogPrefix + "no animation in " + path + ".");
            return false;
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

    private static AnimationClip LoadClip(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimatorController BuildController(string[] clipPaths)
    {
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
        controller.AddParameter("AttackSpeed", AnimatorControllerParameterType.Float);
        // The speed multipliers must start at 1, or the clips would stand still until the first update.
        AnimatorControllerParameter[] parameters = controller.parameters;
        foreach (AnimatorControllerParameter p in parameters)
        {
            if (p.name == "WalkSpeedMul" || p.name == "AttackSpeed")
            {
                p.defaultFloat = 1f;
            }
        }
        controller.parameters = parameters;

        AnimatorState idle = AddState(sm, "Idle", clipPaths[0], new Vector3(300, 0));
        AnimatorState walk = AddState(sm, "Walk", clipPaths[1], new Vector3(300, 100));
        AnimatorState attack = AddState(sm, "Attack", clipPaths[2], new Vector3(600, 50));
        if (idle == null || walk == null || attack == null)
        {
            return null;
        }
        sm.defaultState = idle;
        walk.speedParameterActive = true;
        walk.speedParameter = "WalkSpeedMul";
        // EnemyAnimator starts Attack itself (CrossFade), timed to the wind-up, and sets its speed.
        attack.speedParameterActive = true;
        attack.speedParameter = "AttackSpeed";

        // Idle <-> Walk
        AnimatorStateTransition t1 = idle.AddTransition(walk);
        Configure(t1, false, 0f, 0.15f);
        t1.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        AnimatorStateTransition t2 = walk.AddTransition(idle);
        Configure(t2, false, 0f, 0.15f);
        t2.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

        // After the swing has played out: straight into Walk if moving (recovery step back / strafe), else Idle.
        AnimatorStateTransition toWalk = attack.AddTransition(walk);
        Configure(toWalk, true, 0.95f, 0.15f);
        toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        Configure(attack.AddTransition(idle), true, 0.95f, 0.15f);

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorState AddState(AnimatorStateMachine sm, string stateName, string path, Vector3 position)
    {
        AnimationClip clip = LoadClip(path);
        if (clip == null)
        {
            Debug.LogError(LogPrefix + "no clip in " + path + ".");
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

    private static bool BuildRigPrefab(AnimatorController controller, Avatar avatar)
    {
        // Keep the alignment and values from an earlier run.
        GameObject old = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
        Vector3 rootPosition = DefaultRootPosition;
        Quaternion rootRotation = Quaternion.identity;
        Vector3 rootScale = Vector3.one;
        Vector3 modelPosition = DefaultModelPosition;
        Quaternion modelRotation = Quaternion.identity;
        Vector3 modelScale = Vector3.one;
        string driverJson = null;
        Transform oldHolder = null;
        if (old != null)
        {
            oldHolder = FindDeep(old.transform, WeaponHolderName);
            // A holder from before the skeleton fix sits on the unused leftover skeleton: start it fresh.
            if (oldHolder != null && FindSkinnedBone(old.transform, SwordHandBone) != oldHolder.parent)
            {
                Debug.Log(LogPrefix + "the old Weapon Holder was not on the skinned skeleton's '" + SwordHandBone + "'. It is reset to the start pose: tune it again.");
                oldHolder = null;
            }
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
            EnemyAnimator oldDriver = old.GetComponent<EnemyAnimator>();
            if (oldDriver != null)
            {
                driverJson = EditorJsonUtility.ToJson(oldDriver);
            }
        }

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (modelAsset == null)
        {
            Debug.LogError(LogPrefix + "model not found: " + ModelPath);
            return false;
        }

        int enemyLayer = LayerMask.NameToLayer("Enemy");

        // Built in a preview scene, so the open level is not touched or marked as changed.
        UnityEngine.SceneManagement.Scene previewScene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("SwordsmanBodyRig");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, previewScene);
        try
        {
            root.transform.localPosition = rootPosition;
            root.transform.localRotation = rootRotation;
            root.transform.localScale = rootScale;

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
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            AddSword(root.transform, model.transform, oldHolder);

            // Same layer as the rest of the enemy (no colliders here, but keeps the hierarchy consistent).
            if (enemyLayer >= 0)
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = enemyLayer;
                }
            }

            EnemyAnimator driver = root.AddComponent<EnemyAnimator>();
            if (driverJson != null)
            {
                EditorJsonUtility.FromJsonOverwrite(driverJson, driver);
            }
            var serialized = new SerializedObject(driver);
            serialized.FindProperty("animator").objectReferenceValue = animator;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, RigPrefabPath);
            return true;
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }

    /// <summary>
    /// Weapon Holder under the left-hand bone with HandSword.prefab nested in it. Kept pose from an earlier
    /// run, else at the bone with world scale 1 and the rig root's rotation (HandSword is sized for that).
    /// </summary>
    private static void AddSword(Transform root, Transform model, Transform oldHolder)
    {
        Transform hand = FindSkinnedBone(model, SwordHandBone);
        if (hand == null)
        {
            Debug.LogError(LogPrefix + "hand bone '" + SwordHandBone + "' not found in the SkinnedMeshRenderer's bones. No sword.");
            return;
        }
        var handSword = AssetDatabase.LoadAssetAtPath<GameObject>(HandSwordPath);
        if (handSword == null)
        {
            Debug.LogError(LogPrefix + HandSwordPath + " not found (made by Setup Player Animation). No sword.");
            return;
        }

        var holder = new GameObject(WeaponHolderName).transform;
        holder.SetParent(hand, false);
        if (oldHolder != null)
        {
            holder.localPosition = oldHolder.localPosition;
            holder.localRotation = oldHolder.localRotation;
            holder.localScale = oldHolder.localScale;
        }
        else
        {
            holder.rotation = root.rotation;
            Vector3 s = hand.lossyScale;
            holder.localScale = new Vector3(SafeInverse(s.x), SafeInverse(s.y), SafeInverse(s.z));
        }

        // Nested, so tuning HandSword's grip applies here too; the holder is the enemy's own alignment.
        var sword = (GameObject)PrefabUtility.InstantiatePrefab(handSword, holder);
        sword.name = handSword.name;
    }

    private static float SafeInverse(float value)
    {
        return Mathf.Abs(value) > 1e-6f ? 1f / value : 1f;
    }

    /// <summary>
    /// The bone named <paramref name="boneName"/> from the SkinnedMeshRenderer's bones: the skeleton that
    /// actually deforms the mesh and is animated. Johanna's model has two skeletons
    /// (QuickRigCharacter_Reference, an unanimated leftover, and QuickRigCharacter_Reference1, the skinned
    /// one) with the same bone names, so a plain search by name can pick the wrong one.
    /// </summary>
    private static Transform FindSkinnedBone(Transform model, string boneName)
    {
        SkinnedMeshRenderer skinned = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (skinned == null)
        {
            return null;
        }
        foreach (Transform bone in skinned.bones)
        {
            if (bone != null && bone.name == boneName)
            {
                return bone;
            }
        }
        // A bone without skin weights may be missing from the array: search below the skinned root bone.
        return skinned.rootBone != null ? FindDeep(skinned.rootBone, boneName) : null;
    }

    private static Transform FindDeep(Transform parent, string childName)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
        {
            if (child.name == childName)
            {
                return child;
            }
        }
        return null;
    }

    /// <summary>Swordsman's WeaponDropper: Held Weapon = Sword, Held Weapon Model = the Weapon Holder.</summary>
    private static void LinkHeldWeapon(GameObject contents)
    {
        WeaponDropper dropper = contents.GetComponent<WeaponDropper>();
        Transform holder = FindDeep(contents.transform, WeaponHolderName);
        var swordData = AssetDatabase.LoadAssetAtPath<WeaponData>(SwordDataPath);
        if (dropper == null || holder == null || swordData == null)
        {
            Debug.LogWarning(LogPrefix + "Held weapon not linked on the WeaponDropper (" +
                (dropper == null ? "no WeaponDropper" : holder == null ? "no Weapon Holder" : "no " + SwordDataPath) + ").");
            return;
        }
        var serialized = new SerializedObject(dropper);
        serialized.FindProperty("heldWeapon").objectReferenceValue = swordData;
        serialized.FindProperty("heldWeaponModel").objectReferenceValue = holder.gameObject;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Swordsman's EnemyBase: Telegraph Model = the Weapon Holder (only the sword blinks in the wind-up).</summary>
    private static void LinkTelegraphModel(GameObject contents)
    {
        EnemyBase enemy = contents.GetComponent<EnemyBase>();
        Transform holder = FindDeep(contents.transform, WeaponHolderName);
        if (enemy == null || holder == null)
        {
            Debug.LogWarning(LogPrefix + "Telegraph Model not set (" + (enemy == null ? "no EnemyBase" : "no Weapon Holder") +
                "): the whole body pulses in the wind-up.");
            return;
        }
        var serialized = new SerializedObject(enemy);
        serialized.FindProperty("telegraphModel").objectReferenceValue = holder;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static bool NestIntoSwordsman()
    {
        GameObject rigAsset = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
        if (rigAsset == null || AssetDatabase.LoadAssetAtPath<GameObject>(SwordsmanPrefabPath) == null)
        {
            Debug.LogError(LogPrefix + "missing " + (rigAsset == null ? RigPrefabPath : SwordsmanPrefabPath) + ".");
            return false;
        }

        // Edits the prefab file directly (not through a scene), so no level changes.
        GameObject contents = PrefabUtility.LoadPrefabContents(SwordsmanPrefabPath);
        try
        {
            if (contents.GetComponentInChildren<EnemyAnimator>(true) == null)
            {
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(rigAsset, contents.transform);
                rig.name = rigAsset.name; // keeps the rig prefab's own transform: the alignment lives there
            }

            // Placeholder hidden, not deleted: the capsule collider stays the enemy's body.
            MeshRenderer capsule = contents.GetComponent<MeshRenderer>();
            if (capsule != null)
            {
                capsule.enabled = false;
            }
            Transform visor = contents.transform.Find(VisorName);
            if (visor != null && visor.TryGetComponent(out MeshRenderer visorRenderer))
            {
                visorRenderer.enabled = false;
            }

            LinkHeldWeapon(contents);
            LinkTelegraphModel(contents);

            PrefabUtility.SaveAsPrefabAsset(contents, SwordsmanPrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
