using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Compact list of all controls at the top of the screen. The key/button names come from the
/// Input Actions bindings (GetBindingDisplayString), so they stay correct when bindings change,
/// and switch automatically between keyboard/mouse and gamepad depending on the last device used.
/// Toggle with the ToggleControls action (H / View by default). Visible on start.
///
/// Builds its own Screen Space - Overlay canvas at runtime on its own root object, like the
/// health bar: not affected by the player's transform or deactivation, no raycasts.
/// Uses the legacy UI Text with Unity's built-in font (TextMeshPro resources aren't imported).
/// </summary>
public class ControlsOverlay : MonoBehaviour
{
    [Header("Look (reference pixels at 1920x1080)")]
    [SerializeField, Min(8)] private int fontSize = 18;
    [SerializeField] private float topMargin = 12f;
    [Tooltip("Space between the text and the panel edge (x = left/right, y = top/bottom).")]
    [SerializeField] private Vector2 padding = new Vector2(18f, 8f);
    [SerializeField] private Color textColor = new Color(0.85f, 0.85f, 0.85f, 1f);
    [SerializeField] private Color keyColor = new Color(1f, 0.85f, 0.4f, 1f);
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.55f);

    [Header("Behaviour")]
    [SerializeField] private bool visibleOnStart = true;
    [Tooltip("Draw order against other overlay canvases. Higher = on top.")]
    [SerializeField] private int sortingOrder = 20;
    [Tooltip("Used to show '(toggle)' for Sprint/Crouch on a gamepad. Empty = the PlayerMovement on the object tagged \"Player\".")]
    [SerializeField] private PlayerMovement playerMovement;

    static readonly Vector2 ReferenceResolution = new Vector2(1920f, 1080f);
    const string Separator = "     ";

    private GameObject canvasRoot;
    private RectTransform panel;
    private Image panelImage;
    private Text text;
    private bool visible;

    /// <summary>True while the overlay is shown.</summary>
    public bool IsVisible => visible;

    private void Awake()
    {
        BuildUI();
        visible = visibleOnStart;
        panel.gameObject.SetActive(visible);
    }

    private void OnEnable()
    {
        GameInput.SchemeChanged += HandleSchemeChanged;
        GameInput.BindingsChanged += Refresh;
        if (canvasRoot != null)
        {
            canvasRoot.SetActive(true);
        }
        Refresh();
    }

    private void Start()
    {
        if (playerMovement == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                playerMovement = player.GetComponentInParent<PlayerMovement>();
            }
        }
        Refresh();
    }

    private void OnDisable()
    {
        GameInput.SchemeChanged -= HandleSchemeChanged;
        GameInput.BindingsChanged -= Refresh;

        // Component switched off on purpose: hide. GameObject deactivated: keep showing.
        if (canvasRoot != null && gameObject.activeInHierarchy)
        {
            canvasRoot.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        GameInput.SchemeChanged -= HandleSchemeChanged;
        GameInput.BindingsChanged -= Refresh;
        if (canvasRoot != null)
        {
            Destroy(canvasRoot);
        }
    }

    private void Update()
    {
        if (GameInput.ToggleControls.WasPressedThisFrame())
        {
            visible = !visible;
            panel.gameObject.SetActive(visible);
            if (visible)
            {
                Refresh();
            }
        }
    }

#if UNITY_EDITOR
    // Lets the look be tweaked in the Inspector during Play mode.
    private void OnValidate()
    {
        if (Application.isPlaying && text != null)
        {
            ApplyStyle();
            Refresh();
        }
    }
#endif

    private void HandleSchemeChanged(InputScheme scheme)
    {
        Refresh();
    }

    /// <summary>Rebuilds the text for the current device and resizes the panel to fit.</summary>
    public void Refresh()
    {
        if (text == null)
        {
            return;
        }

        string group = GameInput.CurrentGroup;
        bool gamepad = GameInput.CurrentScheme == InputScheme.Gamepad;
        bool toggles = gamepad && (playerMovement == null || playerMovement.GamepadTogglesSprintCrouch);
        string key = "#" + ColorUtility.ToHtmlStringRGBA(keyColor);

        var lines = new List<List<string>>
        {
            new List<string>
            {
                Entry("Move", Label(GameInput.Move, group), key),
                Entry("Look", Label(GameInput.Look, group), key),
                Entry("Jump", Label(GameInput.Jump, group), key),
                Entry(toggles ? "Sprint (toggle)" : "Sprint", Label(GameInput.Sprint, group), key),
                Entry(toggles ? "Crouch (toggle)" : "Crouch", Label(GameInput.Crouch, group), key),
            },
            new List<string>
            {
                Entry("Attack", Label(GameInput.Attack, group), key),
                Entry("Block", Label(GameInput.Block, group), key, hold: true),
                ThrowEntry(group, key),
                Entry("Throw force", Pair(Label(GameInput.ThrowForceUp, group), Label(GameInput.ThrowForceDown, group)), key),
                Entry("Respawn head", Label(GameInput.RespawnHead, group), key),
            },
            new List<string>
            {
                Entry("Hide controls", Label(GameInput.ToggleControls, group), key),
                Entry("Debug lines", Label(GameInput.ToggleDebug, group), key),
                Entry("Free cursor", Label(GameInput.UnlockCursor, group), key),
            },
        };

        var sb = new StringBuilder();
        foreach (List<string> line in lines)
        {
            line.RemoveAll(string.IsNullOrEmpty);
            if (line.Count == 0)
            {
                continue;
            }
            if (sb.Length > 0)
            {
                sb.Append('\n');
            }
            sb.Append(string.Join(Separator, line));
        }

        text.text = sb.ToString();
        ResizePanel();
    }

    /// <summary>"Aim + throw head: hold F + LMB" as one combined entry.</summary>
    private static string ThrowEntry(string group, string keyColorHex)
    {
        string aim = Label(GameInput.AimHead, group);
        string fire = Label(GameInput.Attack, group);
        if (aim.Length == 0 || fire.Length == 0)
        {
            return null;
        }
        return $"Aim + throw head: hold <color={keyColorHex}><b>{aim}</b></color> + <color={keyColorHex}><b>{fire}</b></color>";
    }

    /// <summary>"Name: KEY" (or "Name: hold KEY"), or null if the action has no binding for this device.</summary>
    private static string Entry(string name, string keys, string keyColorHex, bool hold = false)
    {
        if (string.IsNullOrEmpty(keys))
        {
            return null;
        }
        return $"{name}: {(hold ? "hold " : "")}<color={keyColorHex}><b>{keys}</b></color>";
    }

    private static string Pair(string a, string b)
    {
        if (a.Length == 0) return b;
        if (b.Length == 0) return a;
        return a + " / " + b;
    }

    /// <summary>The action's bindings for one control scheme, as the Input System names them.</summary>
    private static string Label(InputAction action, string group)
    {
        if (action == null)
        {
            return string.Empty;
        }
        return action.GetBindingDisplayString(InputBinding.MaskByGroup(group));
    }

    private void ResizePanel()
    {
        // Overflow mode: preferred size is the longest line and the line count, in canvas units.
        float width = text.preferredWidth;
        float height = text.preferredHeight;
        panel.sizeDelta = new Vector2(width + padding.x * 2f, height + padding.y * 2f);
    }

    private void BuildUI()
    {
        canvasRoot = new GameObject("ControlsOverlay (runtime UI)");

        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        // No GraphicRaycaster: the overlay never catches clicks.

        var panelObject = new GameObject("Panel", typeof(RectTransform));
        panelObject.transform.SetParent(canvasRoot.transform, false);
        panel = (RectTransform)panelObject.transform;
        panel.anchorMin = new Vector2(0.5f, 1f);
        panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panelImage = panelObject.AddComponent<Image>();
        panelImage.raycastTarget = false;

        var textObject = new GameObject("Text", typeof(RectTransform));
        textObject.transform.SetParent(panel, false);
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = true;
        text.raycastTarget = false;
        text.lineSpacing = 1.15f;

        ApplyStyle();
    }

    private void ApplyStyle()
    {
        canvasRoot.GetComponent<Canvas>().sortingOrder = sortingOrder;
        panel.anchoredPosition = new Vector2(0f, -topMargin);
        panelImage.color = backgroundColor;
        text.fontSize = fontSize;
        text.color = textColor;
        RectTransform textRect = text.rectTransform;
        textRect.offsetMin = new Vector2(padding.x, padding.y);
        textRect.offsetMax = new Vector2(-padding.x, -padding.y);
    }
}
