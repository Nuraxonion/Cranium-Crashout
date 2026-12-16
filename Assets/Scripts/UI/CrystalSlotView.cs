using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The crystal slot: a bone frame in the bottom-left screen corner. While a crystal is held (and until
/// a used one is pressed to the chest) its gem shows in the middle of the frame; otherwise the frame
/// is empty. The gem is the crystal's Icon (ConsumableData), or the Default Gem if it has none.
///
/// Lives on the root of Assets/Resources/UI/CrystalSlot.prefab (built by Tools > Cranium Crashout >
/// Setup Crystal Slot). PlayerHealthBar creates it at runtime next to the health and block bars and
/// calls <see cref="Bind"/>; from then on it follows ConsumableManager.ShownItemChanged.
///
/// Size, Corner Margin and the gem values are the layout: change them on the prefab (in edit mode
/// the gem is shown, so it can be lined up with the frame).
/// </summary>
[ExecuteAlways]
public class CrystalSlotView : MonoBehaviour
{
    [Header("Layout (reference pixels at 1920x1080)")]
    [Tooltip("Size of the bone frame: x = width, y = height.")]
    [SerializeField] private Vector2 size = new Vector2(128f, 140f);
    [Tooltip("Distance of the frame from the left and bottom screen edges.")]
    [SerializeField] private Vector2 cornerMargin = new Vector2(60f, 60f);
    [Tooltip("Gem size as a fraction of the frame's width.")]
    [SerializeField, Range(0.1f, 1f)] private float gemSize = 0.55f;
    [Tooltip("Moves the gem from the frame's centre (reference pixels), if the frame art isn't centred.")]
    [SerializeField] private Vector2 gemOffset = Vector2.zero;

    [Header("Gem")]
    [Tooltip("Shown for a crystal without its own Icon (all of them for now).")]
    [SerializeField] private Sprite defaultGem;

    [Header("Parts (set by the setup tool)")]
    [SerializeField] private RectTransform frame;
    [SerializeField] private Image gemImage;

    private ConsumableManager source;

    /// <summary>Follows this player's crystal (null = empty slot).</summary>
    public void Bind(ConsumableManager manager)
    {
        Unbind();
        source = manager;
        if (source != null)
        {
            source.ShownItemChanged += Show;
        }
        Show(source != null ? source.ShownItem : null);
    }

    /// <summary>True once bound to a ConsumableManager.</summary>
    public bool IsBound => source != null;

    private void Unbind()
    {
        if (source != null)
        {
            source.ShownItemChanged -= Show;
        }
        source = null;
    }

    private void Show(ConsumableData item)
    {
        if (gemImage == null)
        {
            return;
        }
        Sprite sprite = item == null ? null : (item.icon != null ? item.icon : defaultGem);
        gemImage.sprite = sprite;
        gemImage.enabled = sprite != null;
    }

    private void Awake()
    {
        ApplyLayout();
        if (Application.isPlaying)
        {
            Show(null); // empty until bound
        }
    }

    private void OnDestroy()
    {
        Unbind();
    }

    private void Update()
    {
        // Edit mode only: show prefab changes at once, with the default gem as a preview.
        if (!Application.isPlaying)
        {
            ApplyLayout();
            if (gemImage != null)
            {
                gemImage.sprite = defaultGem;
                gemImage.enabled = defaultGem != null;
            }
        }
    }

    private void OnValidate()
    {
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        if (frame != null)
        {
            // Bottom-left anchored, so the slot keeps its distance to both edges at any aspect ratio.
            frame.anchorMin = Vector2.zero;
            frame.anchorMax = Vector2.zero;
            frame.pivot = Vector2.zero;
            frame.sizeDelta = size;
            frame.anchoredPosition = cornerMargin;
        }
        if (gemImage != null)
        {
            RectTransform gem = gemImage.rectTransform;
            gem.anchorMin = new Vector2(0.5f, 0.5f);
            gem.anchorMax = new Vector2(0.5f, 0.5f);
            gem.pivot = new Vector2(0.5f, 0.5f);
            gem.sizeDelta = Vector2.one * (size.x * gemSize);
            gem.anchoredPosition = gemOffset;
            gemImage.preserveAspect = true;
        }
    }
}
