using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen "Controls" overview with button/key pictures: one view for keyboard & mouse,
/// one for the controller. Lives once on the persistent Systems object
/// (Assets/Prefabs/UI/ControlsLayoutOverlay.prefab, built by Tools > Cranium Crashout >
/// Build Controls Layout), so the pause menu and the settings panel in any scene can open it
/// with <see cref="Show"/>.
///
/// - Opens on the view of the device used last (<see cref="GameInput.CurrentScheme"/>).
/// - Q/E/Tab or LB/RB, or clicking a tab, switches the view. Esc/B or Back closes it.
/// - Generated from the "Player" action map, so it always matches the real bindings. Actions
///   with no binding for a device don't appear in that device's view.
///
/// (Named ControlsLayoutOverlay because ControlsOverlay is the in-game controls strip.)
/// </summary>
public class ControlsLayoutOverlay : MonoBehaviour
{
    [Serializable]
    public class NameOverride
    {
        public string action;
        public string label;
    }

    public static ControlsLayoutOverlay Instance { get; private set; }

    [Tooltip("The visible overlay (inactive while closed). Opened as an overlay by the caller's navigator.")]
    [SerializeField] private MenuPanel panel;
    [SerializeField] private InputPromptIcons icons;
    [SerializeField] private Button backButton;

    [Header("Views")]
    [SerializeField] private TabButton keyboardMouseTab;
    [SerializeField] private TabButton gamepadTab;
    [Tooltip("Grid the keyboard & mouse entries are created in.")]
    [SerializeField] private RectTransform keyboardMouseGrid;
    [SerializeField] private RectTransform gamepadGrid;
    [Tooltip("Inactive entry, copied once per action and view.")]
    [SerializeField] private ControlsLayoutEntry entryTemplate;

    [Header("Actions")]
    [SerializeField] private string actionMapName = "Player";
    [Tooltip("Actions not shown (debug and dev tools).")]
    [SerializeField] private List<string> hiddenActions = new List<string> { "ToggleDebug", "UnlockCursor" };
    [Tooltip("Nicer names. Actions not listed here get their name split into words (AimHead -> Aim head).")]
    [SerializeField] private List<NameOverride> nameOverrides = new List<NameOverride>
    {
        new NameOverride { action = "AimHead", label = "Aim head (Attack throws)" },
        new NameOverride { action = "ToggleControls", label = "Show / hide controls" },
    };

    private readonly List<ControlsLayoutEntry> entries = new List<ControlsLayoutEntry>();
    private PanelNavigator navigator;
    private InputScheme shownScheme;
    private bool dirty = true;
    private int openedFrame = -1;

    public bool IsOpen => panel != null && panel.IsOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("ControlsLayoutOverlay: a second instance was found and removed.");
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (panel != null)
        {
            panel.Opened += OnOpened;
        }
        if (backButton != null)
        {
            backButton.onClick.AddListener(Back);
        }
        if (keyboardMouseTab != null)
        {
            keyboardMouseTab.Button.onClick.AddListener(() => ShowView(InputScheme.KeyboardMouse));
        }
        if (gamepadTab != null)
        {
            gamepadTab.Button.onClick.AddListener(() => ShowView(InputScheme.Gamepad));
        }
        if (entryTemplate != null)
        {
            entryTemplate.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        GameInput.BindingsChanged += MarkDirty;
    }

    private void OnDisable()
    {
        GameInput.BindingsChanged -= MarkDirty;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Opens the overlay on top of the navigator's current panel. Back returns there.</summary>
    public void Show(PanelNavigator owner)
    {
        if (owner == null || panel == null || panel.IsOpen)
        {
            return;
        }
        navigator = owner;
        navigator.OpenOverlay(panel);
    }

    private void Update()
    {
        // Not on the frame it opened, and not while something is open on top of it.
        if (!IsOpen || Time.frameCount == openedFrame || !panel.GetComponent<CanvasGroup>().interactable)
        {
            return;
        }
        if (MenuInput.TabPrevious.WasPressedThisFrame() || MenuInput.TabNext.WasPressedThisFrame())
        {
            UISounds.PlayNavigate();
            ShowView(shownScheme == InputScheme.Gamepad ? InputScheme.KeyboardMouse : InputScheme.Gamepad);
        }
    }

    private void OnOpened()
    {
        openedFrame = Time.frameCount;
        if (dirty)
        {
            Build();
        }
        ShowView(GameInput.CurrentScheme);
    }

    private void Back()
    {
        if (navigator != null && IsOpen)
        {
            navigator.Back();
        }
    }

    private void ShowView(InputScheme scheme)
    {
        shownScheme = scheme;
        bool gamepad = scheme == InputScheme.Gamepad;
        if (keyboardMouseGrid != null) keyboardMouseGrid.gameObject.SetActive(!gamepad);
        if (gamepadGrid != null) gamepadGrid.gameObject.SetActive(gamepad);
        if (keyboardMouseTab != null) keyboardMouseTab.SetActive(!gamepad);
        if (gamepadTab != null) gamepadTab.SetActive(gamepad);
    }

    private void MarkDirty()
    {
        dirty = true;
        if (IsOpen)
        {
            Build();
        }
    }

    /// <summary>Creates the entries of both views from the current bindings.</summary>
    private void Build()
    {
        dirty = false;
        foreach (ControlsLayoutEntry entry in entries)
        {
            if (entry != null)
            {
                entry.gameObject.SetActive(false);
                Destroy(entry.gameObject);
            }
        }
        entries.Clear();

        InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(actionMapName) : null;
        if (map == null || entryTemplate == null)
        {
            Debug.LogWarning("ControlsLayoutOverlay: no '" + actionMapName + "' action map or no entry template.", this);
            return;
        }

        foreach (InputAction action in map.actions)
        {
            // Own list (debug actions) plus actions of switched-off features (GameFeatures, e.g. Jump).
            if (hiddenActions.Contains(action.name) || GameFeatures.IsActionHidden(action.name))
            {
                continue;
            }
            string label = LabelFor(action.name);
            AddEntry(keyboardMouseGrid, action, GameInput.KeyboardMouseGroup, label);
            AddEntry(gamepadGrid, action, GameInput.GamepadGroup, label);
        }
    }

    private void AddEntry(RectTransform grid, InputAction action, string group, string label)
    {
        // Switched off for this device (GameFeatures, e.g. head recall on the gamepad): not shown.
        if (grid == null || GameFeatures.IsBindingHidden(action.name, group))
        {
            return;
        }
        List<List<string>> alternatives = CollectPaths(action, group);
        if (alternatives.Count == 0)
        {
            return; // not bound on this device: not shown
        }
        ControlsLayoutEntry entry = Instantiate(entryTemplate, grid);
        entry.name = "Entry_" + action.name;
        entry.gameObject.SetActive(true);
        entry.Set(label, alternatives, icons);
        entries.Add(entry);
    }

    /// <summary>One list of control paths per binding of the group; a composite's parts form one list.</summary>
    private static List<List<string>> CollectPaths(InputAction action, string group)
    {
        var result = new List<List<string>>();
        var bindings = action.bindings;
        for (int i = 0; i < bindings.Count; i++)
        {
            InputBinding binding = bindings[i];
            if (binding.isComposite)
            {
                var parts = new List<InputBinding>();
                int j = i + 1;
                for (; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                {
                    if (InGroup(bindings[j], group) && !string.IsNullOrEmpty(bindings[j].effectivePath))
                    {
                        parts.Add(bindings[j]);
                    }
                }
                i = j - 1;
                if (parts.Count > 0)
                {
                    // W A S D reads better than W S A D.
                    parts.Sort((x, y) => PartRank(x.name).CompareTo(PartRank(y.name)));
                    result.Add(parts.ConvertAll(p => p.effectivePath));
                }
            }
            else if (!binding.isPartOfComposite && InGroup(binding, group) && !string.IsNullOrEmpty(binding.effectivePath))
            {
                result.Add(new List<string> { binding.effectivePath });
            }
        }
        return result;
    }

    private static bool InGroup(InputBinding binding, string group)
    {
        if (string.IsNullOrEmpty(binding.groups))
        {
            return false;
        }
        foreach (string part in binding.groups.Split(';'))
        {
            if (string.Equals(part, group, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int PartRank(string partName)
    {
        switch (partName != null ? partName.ToLowerInvariant() : "")
        {
            case "up": return 0;
            case "left": return 1;
            case "down": return 2;
            case "right": return 3;
            default: return 4;
        }
    }

    private string LabelFor(string actionName)
    {
        foreach (NameOverride entry in nameOverrides)
        {
            if (entry != null && entry.action == actionName && !string.IsNullOrEmpty(entry.label))
            {
                return entry.label;
            }
        }
        return BindingListView.SplitWords(actionName);
    }

    // Domain reload is off: no stale instance from the last Play session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }
}
