using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Simple vertical player health bar, bottom-left of the screen. Red fill that shrinks from the
/// top down, on a dark background.
///
/// By default it builds its own UI at runtime: a Screen Space - Overlay canvas on its own root
/// object (not a child of this one, so the player's transform, scale or being deactivated don't
/// affect it), scaled with the screen resolution. Assign Fill Image to use an existing, designed
/// UI instead; then nothing is built.
///
/// Disabling this component hides the built bar; deactivating its GameObject (e.g. the player)
/// does not. Destroying the component destroys the built bar.
/// </summary>
public class PlayerHealthBar : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("The player's Health. Empty = the Health on the object tagged \"Player\".")]
    [SerializeField] private Health health;

    [Header("Layout (reference pixels at 1920x1080)")]
    [Tooltip("Width and height of the bar.")]
    [SerializeField] private Vector2 barSize = new Vector2(30f, 300f);

    [Tooltip("Distance from the bottom-left corner of the screen.")]
    [SerializeField] private Vector2 margin = new Vector2(40f, 40f);

    [Header("Colours")]
    [SerializeField] private Color fillColor = new Color(0.85f, 0.1f, 0.1f, 1f);
    [SerializeField] private Color backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.75f);

    [Header("Animation")]
    [Tooltip("How fast the bar follows a change, in full bar heights per second. 0 = instant.")]
    [SerializeField, Min(0f)] private float smoothingSpeed = 2f;

    [Header("Canvas")]
    [Tooltip("Draw order against other overlay canvases. Higher = on top.")]
    [SerializeField] private int sortingOrder = 10;

    [Header("Use an existing UI (optional)")]
    [Tooltip("Assign to use your own bar instead of the built one. An Image with Image Type 'Filled' uses fillAmount; any other Image is shrunk by its top anchor, so anchor it inside its background.")]
    [SerializeField] private Image fillImage;

    // Reference resolution for the Canvas Scaler; all sizes above are in these pixels.
    static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);

    private GameObject builtCanvas;      // only set when this script built the UI
    private RectTransform builtBackground;
    private Image builtBackgroundImage;
    private Image builtFill;
    private Health subscribedTo;
    private float targetFraction = 1f;
    private float shownFraction = 1f;

    /// <summary>The fraction of HP the bar currently shows (0..1).</summary>
    public float ShownFraction => shownFraction;

    private void Awake()
    {
        if (fillImage == null)
        {
            BuildUI();
        }
    }

    private void OnEnable()
    {
        // On the very first enable the tag lookup hasn't run yet (that's in Start).
        Subscribe();
        if (builtCanvas != null)
        {
            builtCanvas.SetActive(true);
        }
    }

    private void Start()
    {
        if (health == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                health = player.GetComponentInParent<Health>();
            }
        }
        if (health == null)
        {
            Debug.LogWarning(name + ": PlayerHealthBar found no Health (field empty and no object tagged \"Player\" with a Health). The bar stays full.", this);
        }

        Subscribe();

        // Health sets its HP in Awake, so it is valid by Start. Show it without animating.
        if (health != null)
        {
            targetFraction = Fraction(health.CurrentHealth, health.MaxHealth);
        }
        shownFraction = targetFraction;
        ApplyFraction();
    }

    private void OnDisable()
    {
        Unsubscribe();

        // Component switched off on purpose (its GameObject is still active): hide the bar.
        // GameObject deactivated (e.g. the player): keep showing the last value.
        if (builtCanvas != null && gameObject.activeInHierarchy)
        {
            builtCanvas.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (builtCanvas != null)
        {
            Destroy(builtCanvas);
        }
    }

    private void Update()
    {
        if (shownFraction == targetFraction) // MoveTowards lands exactly on the target
        {
            return;
        }
        shownFraction = smoothingSpeed > 0f
            ? Mathf.MoveTowards(shownFraction, targetFraction, smoothingSpeed * Time.deltaTime)
            : targetFraction;
        ApplyFraction();
    }

#if UNITY_EDITOR
    // Lets size, margin and colours be tweaked in the Inspector during Play mode.
    private void OnValidate()
    {
        if (Application.isPlaying && builtBackground != null)
        {
            ApplyLayout();
        }
    }
#endif

    private void Subscribe()
    {
        if (health == null || subscribedTo == health)
        {
            return;
        }
        Unsubscribe();
        health.OnHealthChanged += HandleHealthChanged;
        subscribedTo = health;
    }

    private void Unsubscribe()
    {
        if (subscribedTo != null)
        {
            subscribedTo.OnHealthChanged -= HandleHealthChanged;
        }
        subscribedTo = null;
    }

    private void HandleHealthChanged(float current, float max)
    {
        targetFraction = Fraction(current, max);
    }

    private static float Fraction(float current, float max)
    {
        return max > 0f ? Mathf.Clamp01(current / max) : 0f;
    }

    private void ApplyFraction()
    {
        Image fill = fillImage != null ? fillImage : builtFill;
        if (fill == null)
        {
            return;
        }

        if (fill.type == Image.Type.Filled && fill.sprite != null)
        {
            fill.fillAmount = shownFraction;
            return;
        }

        // A sprite-less Image ignores Filled, so shrink it from the top instead: bottom stays
        // pinned to the bottom of its parent, top follows the fraction.
        RectTransform rect = fill.rectTransform;
        Vector2 anchorMax = rect.anchorMax;
        anchorMax.y = shownFraction;
        rect.anchorMax = anchorMax;
    }

    private void BuildUI()
    {
        // Own root object: a child of the player would be deactivated with it.
        builtCanvas = new GameObject("PlayerHealthBar (runtime UI)");

        Canvas canvas = builtCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = builtCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // No GraphicRaycaster: the bar never catches clicks.

        Image background = CreateImage("Background", builtCanvas.transform);
        builtBackground = background.rectTransform;
        builtBackground.anchorMin = Vector2.zero;
        builtBackground.anchorMax = Vector2.zero;
        builtBackground.pivot = Vector2.zero;

        builtFill = CreateImage("Fill", builtBackground);
        RectTransform fillRect = builtFill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        builtBackgroundImage = background;
        ApplyLayout();
        ApplyFraction();
    }

    private void ApplyLayout()
    {
        builtBackground.anchoredPosition = margin;
        builtBackground.sizeDelta = barSize;
        builtBackgroundImage.color = backgroundColor;
        builtFill.color = fillColor;
        builtCanvas.GetComponent<Canvas>().sortingOrder = sortingOrder;
    }

    private static Image CreateImage(string objectName, Transform parent)
    {
        var go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image image = go.AddComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
}
