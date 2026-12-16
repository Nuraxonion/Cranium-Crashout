using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Outline of the player that shows only where something is between the player and the camera
/// (behind walls), never where the body is visible. Lives on the persistent Systems object, so
/// no level scene needs it: after each scene load it finds the object tagged Player, its Body
/// child and the HeadController, and adds two runtime-only copies of each mesh as children
/// (nothing is saved, no existing material is touched):
/// - "Outline Mask" (Hidden/Cranium/OutlineMask) marks the pixels where the player is visible;
/// - "Outline" (Hidden/Cranium/OccludedOutline) draws the rim where the player is hidden.
///
/// The body is outlined the whole time. The head only while attached: thrown or knocked off, its
/// outline turns off, and it comes back once the head is picked up again. The sword and shield in the
/// hands (<see cref="HeldWeaponView"/>) get copies too, rebuilt when the weapon model changes. Their
/// mask copies also hide the body's outline where they cover it, like an arm in front of the ribs
/// (any visible part of the player marks its pixels in the mask). Everything is hidden
/// while paused (<see cref="PauseController"/>) and while a scene loads (<see cref="SceneLoader"/>).
/// </summary>
public class PlayerOutline : MonoBehaviour
{
    const string MaskObjectName = "Outline Mask";
    const string OutlineObjectName = "Outline";
    // How often to look for the player while there is none (MainMenu, after it was destroyed).
    const float FindInterval = 0.5f;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
    static readonly int SoftnessId = Shader.PropertyToID("_Softness");
    static readonly int FillId = Shader.PropertyToID("_Fill");
    static readonly int DepthOffsetId = Shader.PropertyToID("_DepthOffset");

    [Header("Look")]
    [Tooltip("Outline color.")]
    [SerializeField] private Color color = new Color(1f, 0.92f, 0.016f, 1f);

    [Tooltip("Overall opacity of the outline.")]
    [Range(0f, 1f)] [SerializeField] private float opacity = 0.9f;

    [Tooltip("Width of the rim, from the silhouette inward (0 = none, 1 = the whole body).")]
    [Range(0f, 1f)] [SerializeField] private float thickness = 0.35f;

    [Tooltip("How soft the rim's inner edge is (small = sharp line, large = smooth glow).")]
    [Range(0.01f, 1f)] [SerializeField] private float softness = 0.15f;

    [Tooltip("Opacity of the area inside the rim, as a share of Opacity (0 = rim only).")]
    [Range(0f, 1f)] [SerializeField] private float fill = 0.15f;

    [Tooltip("Moves the outline this far toward the camera (m) before the 'is something in front' test, " +
             "so occluders closer than this to the body don't show it. Leave 0 unless a seam shows up.")]
    [Min(0f)] [SerializeField] private float depthOffset = 0f;

    [Header("Player")]
    [Tooltip("Tag of the player root.")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("Name of the body child under the player root (MeshFilter + MeshRenderer).")]
    [SerializeField] private string bodyName = "Body";

    [Tooltip("Outline the head too, while it is attached.")]
    [SerializeField] private bool includeHead = true;

    [Tooltip("Outline the weapon and shield in the hands too (HeldWeaponView holders).")]
    [SerializeField] private bool includeHeldItems = true;

    [Header("Shaders (keep assigned so builds include them)")]
    [SerializeField] private Shader maskShader;
    [SerializeField] private Shader outlineShader;

    /// <summary>The two copies of one source mesh.</summary>
    private sealed class OutlinedMesh
    {
        public GameObject Mask;
        public GameObject Outline;
        public bool Skinned;
        private bool visible = true;

        public bool Lost => Mask == null || Outline == null;

        public void SetVisible(bool value)
        {
            if (visible == value || Lost)
            {
                return;
            }
            visible = value;
            Mask.SetActive(value);
            Outline.SetActive(value);
        }
    }

    private Material maskMaterial;
    private Material outlineMaterial;
    private Transform player;
    private HeadController head;
    private OutlinedMesh bodyOutline;
    private OutlinedMesh headOutline;
    private readonly System.Collections.Generic.List<OutlinedMesh> heldOutlines = new System.Collections.Generic.List<OutlinedMesh>();
    private HeldWeaponView heldView;
    private bool heldVisible = true;
    private Transform bodySource;
    private float nextFindTime;
    private bool warnedMissingShader;
    private bool warnedMissingBody;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Clear();
    }

    private void OnDestroy()
    {
        DestroyMaterial(ref maskMaterial);
        DestroyMaterial(ref outlineMaterial);
    }

    private void OnValidate()
    {
        ApplyMaterialProperties();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // The copies died with the old scene's player; look for the new one right away.
        Clear();
        nextFindTime = 0f;
    }

    private void LateUpdate()
    {
        // The animated body is added at runtime: if the outline was made from the static body first,
        // make it again from the animated one.
        bool rigAppeared = player != null && bodyOutline != null && !bodyOutline.Skinned
            && Time.frameCount % 15 == 0 && bodySource != null && FindSkinned(bodySource) != null;
        if (player == null || (bodyOutline != null && bodyOutline.Lost) || rigAppeared)
        {
            Clear();
            if (Time.unscaledTime < nextFindTime)
            {
                return;
            }
            nextFindTime = Time.unscaledTime + FindInterval;
            if (!Setup())
            {
                return;
            }
        }

        bool hidden = PauseController.IsPausedNow || (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading);
        bodyOutline?.SetVisible(!hidden);
        headOutline?.SetVisible(!hidden && head != null && head.IsAttached);
        heldVisible = !hidden;
        foreach (OutlinedMesh held in heldOutlines)
        {
            held.SetVisible(heldVisible);
        }
    }

    /// <summary>Finds the player and adds the outline copies. False if there is no usable player.</summary>
    private bool Setup()
    {
        GameObject playerObject = GameObject.FindWithTag(playerTag);
        if (playerObject == null || !EnsureMaterials())
        {
            return false;
        }

        Transform body = playerObject.transform.Find(bodyName);
        bodySource = body;
        bodyOutline = body != null ? CreateOutline(body) : null;
        if (bodyOutline == null)
        {
            if (!warnedMissingBody)
            {
                warnedMissingBody = true;
                Debug.LogWarning("[PlayerOutline] No '" + bodyName + "' child with a MeshFilter and MeshRenderer under " + playerObject.name + ".", playerObject);
            }
            return false;
        }

        player = playerObject.transform;
        head = null;
        if (includeHead)
        {
            // A head that was already thrown is no longer under the player: fall back to the only one.
            head = playerObject.GetComponentInChildren<HeadController>(true);
            if (head == null)
            {
                head = FindAnyObjectByType<HeadController>();
            }
        }
        headOutline = head != null ? CreateOutline(head.transform) : null;

        if (includeHeldItems)
        {
            heldView = playerObject.GetComponentInChildren<HeldWeaponView>(true);
            if (heldView != null)
            {
                heldView.ModelsChanged += RebuildHeldOutlines;
                RebuildHeldOutlines();
            }
        }
        return true;
    }

    /// <summary>Copies for every mesh in the weapon and shield holders (again after a weapon swap).</summary>
    private void RebuildHeldOutlines()
    {
        DestroyHeldOutlines();
        if (heldView == null)
        {
            return;
        }
        AddHeldOutlines(heldView.WeaponHolder);
        AddHeldOutlines(heldView.ShieldHolder);
    }

    private void AddHeldOutlines(Transform holder)
    {
        if (holder == null)
        {
            return;
        }
        // Active, enabled renderers only: a swapped-out model is deactivated before it is destroyed.
        foreach (MeshRenderer meshRenderer in holder.GetComponentsInChildren<MeshRenderer>())
        {
            if (!meshRenderer.enabled || meshRenderer.name == MaskObjectName || meshRenderer.name == OutlineObjectName)
            {
                continue;
            }
            OutlinedMesh outline = CreateOutline(meshRenderer.transform);
            if (outline != null)
            {
                outline.SetVisible(heldVisible);
                heldOutlines.Add(outline);
            }
        }
    }

    private void DestroyHeldOutlines()
    {
        foreach (OutlinedMesh outline in heldOutlines)
        {
            DestroyCopies(outline);
        }
        heldOutlines.Clear();
    }

    /// <summary>
    /// Adds the mask and outline copies of the source's mesh as its children. An animated body (an enabled
    /// SkinnedMeshRenderer below the source, e.g. the PlayerBodyRig) wins over a static MeshFilter: its copies
    /// share its bones, so they move with the animation.
    /// </summary>
    private OutlinedMesh CreateOutline(Transform source)
    {
        SkinnedMeshRenderer skinned = FindSkinned(source);
        if (skinned != null)
        {
            return new OutlinedMesh
            {
                Mask = CreateSkinnedCopy(skinned, MaskObjectName, maskMaterial),
                Outline = CreateSkinnedCopy(skinned, OutlineObjectName, outlineMaterial),
                Skinned = true,
            };
        }

        MeshFilter filter = source.GetComponent<MeshFilter>();
        MeshRenderer sourceRenderer = source.GetComponent<MeshRenderer>();
        if (filter == null || filter.sharedMesh == null || sourceRenderer == null || !sourceRenderer.enabled)
        {
            return null;
        }

        return new OutlinedMesh
        {
            Mask = CreateCopy(source, filter.sharedMesh, MaskObjectName, maskMaterial),
            Outline = CreateCopy(source, filter.sharedMesh, OutlineObjectName, outlineMaterial),
        };
    }

    private static GameObject CreateCopy(Transform source, Mesh mesh, string objectName, Material material)
    {
        var copy = new GameObject(objectName);
        copy.layer = source.gameObject.layer;
        copy.transform.SetParent(source, worldPositionStays: false);
        copy.AddComponent<MeshFilter>().sharedMesh = mesh;
        ApplyCopySettings(copy.AddComponent<MeshRenderer>(), mesh, material);
        return copy;
    }

    // Same mesh, same bones: the copy is skinned exactly like the body, without baking the mesh.
    private static GameObject CreateSkinnedCopy(SkinnedMeshRenderer source, string objectName, Material material)
    {
        var copy = new GameObject(objectName);
        copy.layer = source.gameObject.layer;
        copy.transform.SetParent(source.transform, worldPositionStays: false);

        SkinnedMeshRenderer renderer = copy.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = source.sharedMesh;
        renderer.rootBone = source.rootBone;
        renderer.bones = source.bones;
        renderer.localBounds = source.localBounds;
        renderer.updateWhenOffscreen = source.updateWhenOffscreen;
        renderer.quality = source.quality;
        ApplyCopySettings(renderer, source.sharedMesh, material);
        return copy;
    }

    // The first enabled skinned renderer below the source that isn't one of our own copies.
    private static SkinnedMeshRenderer FindSkinned(Transform source)
    {
        foreach (SkinnedMeshRenderer skinned in source.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skinned.enabled && skinned.sharedMesh != null
                && skinned.name != MaskObjectName && skinned.name != OutlineObjectName)
            {
                return skinned;
            }
        }
        return null;
    }

    private static void ApplyCopySettings(Renderer renderer, Mesh mesh, Material material)
    {
        var materials = new Material[Mathf.Max(1, mesh.subMeshCount)];
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = material;
        }

        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        renderer.allowOcclusionWhenDynamic = false;
    }

    /// <summary>Removes the copies (if their objects still exist) and forgets the player.</summary>
    private void Clear()
    {
        DestroyCopies(bodyOutline);
        DestroyCopies(headOutline);
        DestroyHeldOutlines();
        if (heldView != null)
        {
            heldView.ModelsChanged -= RebuildHeldOutlines;
        }
        heldView = null;
        bodyOutline = null;
        headOutline = null;
        bodySource = null;
        player = null;
        head = null;
    }

    private static void DestroyCopies(OutlinedMesh outline)
    {
        if (outline == null)
        {
            return;
        }
        if (outline.Mask != null)
        {
            Destroy(outline.Mask);
        }
        if (outline.Outline != null)
        {
            Destroy(outline.Outline);
        }
    }

    private bool EnsureMaterials()
    {
        if (maskMaterial != null && outlineMaterial != null)
        {
            return true;
        }

        if (maskShader == null)
        {
            maskShader = Shader.Find("Hidden/Cranium/OutlineMask");
        }
        if (outlineShader == null)
        {
            outlineShader = Shader.Find("Hidden/Cranium/OccludedOutline");
        }
        if (maskShader == null || outlineShader == null)
        {
            if (!warnedMissingShader)
            {
                warnedMissingShader = true;
                Debug.LogError("[PlayerOutline] Outline shaders missing: assign Mask Shader and Outline Shader on " + name + ".", this);
            }
            return false;
        }

        maskMaterial = new Material(maskShader) { name = "PlayerOutline Mask (runtime)", hideFlags = HideFlags.DontSave };
        outlineMaterial = new Material(outlineShader) { name = "PlayerOutline (runtime)", hideFlags = HideFlags.DontSave };
        ApplyMaterialProperties();
        return true;
    }

    /// <summary>Pushes the Inspector values to the outline material (also live while playing).</summary>
    private void ApplyMaterialProperties()
    {
        if (outlineMaterial == null)
        {
            return;
        }
        outlineMaterial.SetColor(ColorId, color);
        outlineMaterial.SetFloat(OpacityId, opacity);
        outlineMaterial.SetFloat(ThicknessId, thickness);
        outlineMaterial.SetFloat(SoftnessId, softness);
        outlineMaterial.SetFloat(FillId, fill);
        outlineMaterial.SetFloat(DepthOffsetId, depthOffset);
    }

    private static void DestroyMaterial(ref Material material)
    {
        if (material != null)
        {
            Destroy(material);
            material = null;
        }
    }
}
