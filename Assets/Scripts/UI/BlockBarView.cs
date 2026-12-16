using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The block energy bar: a vertical bar in the bottom-right screen corner. The blue fill
/// shrinks from the top down as the block energy drains, and turns grey during the empty-bar lock.
///
/// Lives on the root of Assets/Resources/UI/BlockBar.prefab (built by Tools > Cranium Crashout >
/// Setup Block Bar). PlayerHealthBar creates it at runtime next to the health bar and calls
/// <see cref="Bind"/>; from then on it is driven only by PlayerCombat's BlockEnergyChanged and
/// BlockLockChanged events.
///
/// Size, Corner Margin, Border and the colours are the layout values: change them on the prefab.
/// </summary>
[ExecuteAlways]
public class BlockBarView : MonoBehaviour
{
    [Header("Layout (reference pixels at 1920x1080)")]
    [Tooltip("Size of the bar's inside (the fill area): x = width, y = height.")]
    [SerializeField] private Vector2 size = new Vector2(18f, 250f);

    [Tooltip("Gap between the bar (incl. its border) and the screen edges: x = from the right edge, y = from the bottom edge.")]
    [SerializeField] private Vector2 cornerMargin = new Vector2(60f, 60f);

    [Tooltip("Width of the dark background visible around the fill.")]
    [Min(0f)] [SerializeField] private float border = 3f;

    [Header("Colours")]
    [SerializeField] private Color fillColor = new Color(0.2f, 0.55f, 1f, 1f);
    [Tooltip("Fill colour during the lock after the bar ran empty.")]
    [SerializeField] private Color lockedColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.8f);

    [Header("Parts (set by the setup tool)")]
    [SerializeField] private RectTransform background;
    [SerializeField] private RectTransform slot;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private Image fillImage;

    private PlayerCombat combat;
    private float fraction = 1f;
    private bool locked;

    /// <summary>Starts following <paramref name="source"/>'s block energy (null = stop).</summary>
    public void Bind(PlayerCombat source)
    {
        Unbind();
        combat = source;
        if (combat == null)
        {
            return;
        }
        combat.BlockEnergyChanged += HandleEnergyChanged;
        combat.BlockLockChanged += HandleLockChanged;

        // The starting state, once; after this only the events update the bar.
        fraction = combat.BlockEnergy01;
        locked = combat.IsBlockLocked;
        ApplyFill();
    }

    private void Unbind()
    {
        if (combat != null)
        {
            combat.BlockEnergyChanged -= HandleEnergyChanged;
            combat.BlockLockChanged -= HandleLockChanged;
        }
        combat = null;
    }

    private void HandleEnergyChanged(float current, float max)
    {
        fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        ApplyFill();
    }

    private void HandleLockChanged(bool isLocked)
    {
        locked = isLocked;
        ApplyFill();
    }

    private void Awake()
    {
        ApplyLayout();
        ApplyFill();
    }

    private void OnDestroy()
    {
        Unbind();
    }

    private void Update()
    {
        // Edit mode only: show prefab changes at once. In Play mode the events drive the bar.
        if (!Application.isPlaying)
        {
            ApplyLayout();
            ApplyFill();
        }
    }

    private void OnValidate()
    {
        ApplyLayout();
        ApplyFill();
    }

    private void ApplyLayout()
    {
        if (background != null)
        {
            // Bottom-right anchored, so the bar keeps its distance to both edges at any aspect ratio.
            background.anchorMin = new Vector2(1f, 0f);
            background.anchorMax = new Vector2(1f, 0f);
            background.pivot = new Vector2(1f, 0f);
            background.sizeDelta = size + Vector2.one * (border * 2f);
            background.anchoredPosition = new Vector2(-cornerMargin.x, cornerMargin.y);
        }
        if (slot != null)
        {
            slot.anchorMin = Vector2.zero;
            slot.anchorMax = Vector2.one;
            slot.offsetMin = Vector2.one * border;
            slot.offsetMax = -Vector2.one * border;
        }
        if (backgroundImage != null)
        {
            backgroundImage.color = backgroundColor;
        }
    }

    private void ApplyFill()
    {
        if (fillImage == null)
        {
            return;
        }
        // Bottom-anchored: the top edge moves down as the energy drains.
        RectTransform rect = fillImage.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(1f, fraction);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        fillImage.color = locked ? lockedColor : fillColor;
        fillImage.enabled = fraction > 0f;
    }
}
