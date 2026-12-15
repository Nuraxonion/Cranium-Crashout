using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The bone health bar: the bone (Assets/Textures/UI/Healthbar.png) hangs from the top-left
/// screen edge by its chains, and the HP fill sits in the bone's inner slot. Lives on the root of
/// Assets/Resources/UI/BoneHealthBar.prefab (built by Tools > Cranium Crashout > Setup Bone Health
/// Bar); PlayerHealthBar creates it at runtime and sets the HP with <see cref="SetFraction"/>.
///
/// Layers, back to front: black slot background, damage trail, red fill, bone frame. The slot is
/// transparent in the PNG, so the frame on top gives the fill its clean edges.
///
/// All rects come from the measured pixel positions in the PNG (see the constants), so Width and
/// Margin are the only layout values: change them on the prefab and everything stays aligned.
/// </summary>
[ExecuteAlways]
public class BoneHealthBarView : MonoBehaviour
{
    // Pixel positions in Healthbar.png (836 x 915, y counted from the top).
    private const float TextureWidth = 836f;
    private const float TextureHeight = 915f;
    private const float VisibleLeft = 11f;   // leftmost opaque pixel
    private const float ChainTop = 296f;     // topmost opaque pixel: the chain tops
    private const float SlotLeft = 144f;
    private const float SlotRight = 690f;
    private const float SlotTop = 441f;
    private const float SlotBottom = 508f;
    private const float BackgroundPadding = 4f; // black reaches this far under the frame

    [Header("Layout (reference pixels at 1920x1080)")]
    [Tooltip("Width of the bone on screen.")]
    [Min(50f)] [SerializeField] private float width = 420f;
    [Tooltip("x: distance of the bone from the left screen edge. y: distance of the chain tops from the top edge (0 = hanging from it).")]
    [SerializeField] private Vector2 margin = new Vector2(20f, 0f);

    [Header("Colours")]
    [SerializeField] private Color fillColor = new Color(0.8f, 0.07f, 0.07f, 1f);
    [SerializeField] private Color backgroundColor = Color.black;
    [SerializeField] private Color trailColor = new Color(1f, 0.85f, 0.85f, 1f);

    [Header("Damage trail")]
    [Tooltip("After damage, a lighter bar shows the lost HP for a moment, then slides down to the red.")]
    [SerializeField] private bool showTrail = true;
    [Tooltip("Seconds the trail waits before it starts to follow.")]
    [Min(0f)] [SerializeField] private float trailDelay = 0.4f;
    [Tooltip("How fast the trail follows, in full bars per second.")]
    [Min(0.01f)] [SerializeField] private float trailSpeed = 1f;

    [Header("Parts (set by the menu tool)")]
    [SerializeField] private RectTransform bone;
    [SerializeField] private RectTransform slotBackground;
    [SerializeField] private RectTransform slot;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image trailImage;
    [SerializeField] private Image fillImage;

    private float fraction = 1f;
    private float trailFraction = 1f;
    private float trailWaitUntil;

    /// <summary>Shows this share of HP (0..1). Damage leaves the trail behind; healing doesn't.</summary>
    public void SetFraction(float value)
    {
        value = Mathf.Clamp01(value);
        if (value < fraction && trailFraction <= fraction)
        {
            trailWaitUntil = Time.time + trailDelay; // a new hit: the trail waits before following
        }
        fraction = value;
        if (trailFraction < fraction || !showTrail)
        {
            trailFraction = fraction;
        }
        ApplyFill();
    }

    /// <summary>Jumps to the value without a trail (level start, respawn).</summary>
    public void SetFractionInstant(float value)
    {
        fraction = trailFraction = Mathf.Clamp01(value);
        ApplyFill();
    }

    private void Awake()
    {
        ApplyLayout();
        ApplyFill();
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            ApplyLayout(); // live preview while tuning the prefab
            return;
        }
        if (trailFraction > fraction && Time.time >= trailWaitUntil)
        {
            trailFraction = Mathf.MoveTowards(trailFraction, fraction, trailSpeed * Time.deltaTime);
            ApplyFill();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplyLayout();
            ApplyFill();
        }
    }
#endif

    private void ApplyLayout()
    {
        if (bone == null || slot == null || slotBackground == null)
        {
            return;
        }

        // Screen units per texture pixel.
        float s = width / TextureWidth;

        // The whole image, moved so the visible bone starts at the margin and the chain tops
        // touch the top edge; the empty part above lies off screen.
        SetTopLeft(bone, new Vector2(margin.x - VisibleLeft * s, ChainTop * s - margin.y),
            new Vector2(TextureWidth * s, TextureHeight * s));

        SetTopLeft(slot, new Vector2(SlotLeft * s, -SlotTop * s),
            new Vector2((SlotRight - SlotLeft) * s, (SlotBottom - SlotTop) * s));

        float pad = BackgroundPadding * s;
        SetTopLeft(slotBackground, new Vector2(SlotLeft * s - pad, -SlotTop * s + pad),
            new Vector2((SlotRight - SlotLeft) * s + pad * 2f, (SlotBottom - SlotTop) * s + pad * 2f));

        if (backgroundImage != null) backgroundImage.color = backgroundColor;
        if (fillImage != null) fillImage.color = fillColor;
        if (trailImage != null) trailImage.color = trailColor;
    }

    // Fill and trail grow from the slot's left end: their right edge is at the fraction.
    private void ApplyFill()
    {
        SetRightEdge(fillImage, fraction);
        if (trailImage != null)
        {
            trailImage.enabled = showTrail && trailFraction > fraction;
            SetRightEdge(trailImage, trailFraction);
        }
    }

    private static void SetRightEdge(Image image, float value)
    {
        if (image == null)
        {
            return;
        }
        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(value, 1f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void SetTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
