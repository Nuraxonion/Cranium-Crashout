using UnityEngine;

/// <summary>
/// The player's health bar: a bone hanging from the top-left screen edge, with the HP in its
/// inner slot (see <see cref="BoneHealthBarView"/>).
///
/// The look lives in Assets/Resources/UI/BoneHealthBar.prefab (built by Tools > Cranium Crashout >
/// Setup Bone Health Bar), so every level that has this component on its Player gets the same bar
/// without a scene edit. The prefab is created at runtime as its own root object (not a child of
/// the player, so the player's transform, scale or being deactivated don't affect it).
///
/// Disabling this component hides the bar; deactivating its GameObject (e.g. the player) does not.
/// Destroying the component destroys the bar. Menus have no player, so no bar; the loading
/// screen fade is drawn above it.
///
/// It also creates the block energy bar (Assets/Resources/UI/BlockBar.prefab, built by Tools >
/// Cranium Crashout > Setup Block Bar) and binds it to the player's PlayerCombat, and the crystal slot
/// (Assets/Resources/UI/CrystalSlot.prefab, built by Tools > Cranium Crashout > Setup Crystal Slot),
/// bound to the player's ConsumableManager. All three are shown, hidden and destroyed together.
/// </summary>
public class PlayerHealthBar : MonoBehaviour
{
    private const string PrefabResource = "UI/BoneHealthBar"; // Assets/Resources/UI/BoneHealthBar.prefab
    private const string BlockBarResource = "UI/BlockBar";    // Assets/Resources/UI/BlockBar.prefab
    private const string CrystalSlotResource = "UI/CrystalSlot"; // Assets/Resources/UI/CrystalSlot.prefab
    private const float CrystalBindInterval = 0.5f;

    [Header("Source")]
    [Tooltip("The player's Health. Empty = the Health on the object tagged \"Player\".")]
    [SerializeField] private Health health;

    [Header("Animation")]
    [Tooltip("How fast the red fill follows a change, in full bars per second. 0 = instant.")]
    [SerializeField, Min(0f)] private float smoothingSpeed = 2f;

    [Header("Canvas")]
    [Tooltip("Draw order against other overlay canvases. Higher = on top.")]
    [SerializeField] private int sortingOrder = 10;

    private BoneHealthBarView view; // the created bar
    private BlockBarView blockBar;  // the created block energy bar
    private CrystalSlotView crystalSlot; // the created crystal slot
    private float nextCrystalBindTime;
    private Health subscribedTo;
    private float targetFraction = 1f;
    private float shownFraction = 1f;

    /// <summary>The fraction of HP the bar currently shows (0..1).</summary>
    public float ShownFraction => shownFraction;

    private void Awake()
    {
        CreateBlockBar();
        CreateCrystalSlot();

        BoneHealthBarView prefab = Resources.Load<BoneHealthBarView>(PrefabResource);
        if (prefab == null)
        {
            Debug.LogWarning("PlayerHealthBar: no Resources/" + PrefabResource + ".prefab. Run Tools > Cranium Crashout > Setup Bone Health Bar. No health bar is shown.", this);
            return;
        }
        view = Instantiate(prefab);
        view.name = "BoneHealthBar (runtime UI)";
        Canvas canvas = view.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.sortingOrder = sortingOrder;
        }
    }

    private void CreateBlockBar()
    {
        BlockBarView prefab = Resources.Load<BlockBarView>(BlockBarResource);
        if (prefab == null)
        {
            Debug.LogWarning("PlayerHealthBar: no Resources/" + BlockBarResource + ".prefab. Run Tools > Cranium Crashout > Setup Block Bar. No block bar is shown.", this);
            return;
        }
        blockBar = Instantiate(prefab);
        blockBar.name = "BlockBar (runtime UI)";
        Canvas canvas = blockBar.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.sortingOrder = sortingOrder;
        }
    }

    private void CreateCrystalSlot()
    {
        CrystalSlotView prefab = Resources.Load<CrystalSlotView>(CrystalSlotResource);
        if (prefab == null)
        {
            Debug.LogWarning("PlayerHealthBar: no Resources/" + CrystalSlotResource + ".prefab. Run Tools > Cranium Crashout > Setup Crystal Slot. No crystal slot is shown.", this);
            return;
        }
        crystalSlot = Instantiate(prefab);
        crystalSlot.name = "CrystalSlot (runtime UI)";
        Canvas canvas = crystalSlot.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.sortingOrder = sortingOrder;
        }
    }

    // PlayerItemsSetup adds the ConsumableManager at scene load, so look for it until it's there.
    private void TryBindCrystalSlot()
    {
        if (crystalSlot == null || crystalSlot.IsBound || health == null || Time.unscaledTime < nextCrystalBindTime)
        {
            return;
        }
        nextCrystalBindTime = Time.unscaledTime + CrystalBindInterval;
        ConsumableManager items = health.GetComponentInChildren<ConsumableManager>(true);
        if (items != null)
        {
            crystalSlot.Bind(items);
        }
    }

    private void SetBarsVisible(bool visible)
    {
        if (view != null)
        {
            view.gameObject.SetActive(visible);
        }
        if (blockBar != null)
        {
            blockBar.gameObject.SetActive(visible);
        }
        if (crystalSlot != null)
        {
            crystalSlot.gameObject.SetActive(visible);
        }
    }

    private void OnEnable()
    {
        // On the very first enable the tag lookup hasn't run yet (that's in Start).
        Subscribe();
        SetBarsVisible(true);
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
        if (view != null)
        {
            view.SetFractionInstant(shownFraction);
        }

        // The block bar follows the PlayerCombat on the same player as the Health.
        if (blockBar != null)
        {
            PlayerCombat combat = health != null ? health.GetComponent<PlayerCombat>() : null;
            if (combat == null)
            {
                Debug.LogWarning(name + ": PlayerHealthBar found no PlayerCombat next to the player's Health. The block bar stays full.", this);
            }
            blockBar.Bind(combat);
        }

        // The crystal slot follows the ConsumableManager below the same player.
        TryBindCrystalSlot();
    }

    private void OnDisable()
    {
        Unsubscribe();

        // Component switched off on purpose (its GameObject is still active): hide the bar.
        // GameObject deactivated (e.g. the player): keep showing the last value.
        if (gameObject.activeInHierarchy)
        {
            SetBarsVisible(false);
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
        if (view != null)
        {
            Destroy(view.gameObject);
        }
        if (blockBar != null)
        {
            Destroy(blockBar.gameObject);
        }
        if (crystalSlot != null)
        {
            Destroy(crystalSlot.gameObject);
        }
    }

    private void Update()
    {
        TryBindCrystalSlot();

        if (shownFraction == targetFraction) // MoveTowards lands exactly on the target
        {
            return;
        }
        shownFraction = smoothingSpeed > 0f
            ? Mathf.MoveTowards(shownFraction, targetFraction, smoothingSpeed * Time.deltaTime)
            : targetFraction;
        if (view != null)
        {
            view.SetFraction(shownFraction);
        }
    }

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
}
