using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Which kind of device the player used last.</summary>
public enum InputScheme
{
    KeyboardMouse,
    Gamepad
}

/// <summary>
/// Central access to the player's input actions. All gameplay scripts read input through here
/// instead of Keyboard.current / Mouse.current / Gamepad.current.
///
/// The actions live in the project-wide Input Actions asset (Assets/InputSystem_Actions.inputactions,
/// registered under Project Settings > Input System Package), map "Player". Edit bindings there;
/// nothing here needs to change. Also tracks the last used device for the controls overlay and
/// for gamepad-only behaviour (stick camera).
/// </summary>
public static class GameInput
{
    /// <summary>Binding group (control scheme) names used in the asset.</summary>
    public const string KeyboardMouseGroup = "Keyboard&Mouse";
    public const string GamepadGroup = "Gamepad";

    const string MapName = "Player";

    // Mouse movement below this (pixels per frame) doesn't count as "using the mouse",
    // so a mouse nudged on the desk doesn't steal the overlay from the controller.
    const float MouseLookSwitchThreshold = 3f;

    static bool initialized;
    static InputActionMap map;

    static InputAction move, look, jump, attack, block, aimHead,
        respawnHead, useItem, throwStronger, throwWeaker, skipCutscene, interact, toggleControls, toggleDebug, unlockCursor, pause;

    public static InputAction Move => Get(ref move);
    public static InputAction Look => Get(ref look);
    public static InputAction Jump => Get(ref jump);
    /// <summary>Sword attack; also throws the head while aiming.</summary>
    public static InputAction Attack => Get(ref attack);
    public static InputAction Block => Get(ref block);
    public static InputAction AimHead => Get(ref aimHead);
    public static InputAction RespawnHead => Get(ref respawnHead);
    /// <summary>Uses the held consumable (crystal): 1 / gamepad West (X, Square).</summary>
    public static InputAction UseItem => Get(ref useItem);
    /// <summary>While aiming: one throw mode stronger (mouse wheel up / D-pad up).</summary>
    public static InputAction ThrowStronger => Get(ref throwStronger);
    /// <summary>While aiming: one throw mode weaker (mouse wheel down / D-pad down).</summary>
    public static InputAction ThrowWeaker => Get(ref throwWeaker);
    /// <summary>Held to skip a memory cutscene (Space / A).</summary>
    public static InputAction SkipCutscene => Get(ref skipCutscene);
    /// <summary>Interact with something nearby, e.g. open or close a door (E / B).</summary>
    public static InputAction Interact => Get(ref interact);
    public static InputAction ToggleControls => Get(ref toggleControls);
    public static InputAction ToggleDebug => Get(ref toggleDebug);
    public static InputAction UnlockCursor => Get(ref unlockCursor);
    /// <summary>Opens the pause menu (Esc / Start). Closing it is done by the menu (UI map).</summary>
    public static InputAction Pause => Get(ref pause);

    /// <summary>
    /// Turns all gameplay input on or off (the whole Player map), e.g. off while paused.
    /// Menus keep working: they use the UI map.
    /// </summary>
    public static void SetPlayerInputEnabled(bool enabled)
    {
        if (!initialized)
        {
            Initialize();
        }
        if (map == null)
        {
            return;
        }
        if (enabled)
        {
            map.Enable();
        }
        else
        {
            map.Disable();
        }
    }

    /// <summary>The device type the player used last.</summary>
    public static InputScheme CurrentScheme { get; private set; }

    /// <summary>The binding group of <see cref="CurrentScheme"/>, for GetBindingDisplayString.</summary>
    public static string CurrentGroup => CurrentScheme == InputScheme.Gamepad ? GamepadGroup : KeyboardMouseGroup;

    /// <summary>Raised when the player switches between keyboard/mouse and gamepad.</summary>
    public static event Action<InputScheme> SchemeChanged;

    /// <summary>Raised when bindings change (e.g. rebinding), so labels can be rebuilt.</summary>
    public static event Action BindingsChanged;

    /// <summary>Raises <see cref="BindingsChanged"/> by hand, e.g. after a rebind, a reset or loading saved bindings, so every key name refreshes.</summary>
    public static void NotifyBindingsChanged()
    {
        BindingsChanged?.Invoke();
    }

    /// <summary>True if the action's current input comes from a gamepad.</summary>
    public static bool IsFromGamepad(InputAction action)
    {
        return action != null && action.activeControl != null && action.activeControl.device is Gamepad;
    }

    private static InputAction Get(ref InputAction field)
    {
        if (!initialized)
        {
            Initialize();
        }
        return field;
    }

    private static void Initialize()
    {
        initialized = true;

        InputActionAsset asset = InputSystem.actions;
        if (asset == null)
        {
            Debug.LogError("GameInput: no project-wide Input Actions asset. Assign Assets/InputSystem_Actions.inputactions under Project Settings > Input System Package > Input Actions.");
        }
        else
        {
            map = asset.FindActionMap(MapName);
            if (map == null)
            {
                Debug.LogError($"GameInput: the Input Actions asset '{asset.name}' has no '{MapName}' action map.");
            }
        }

        move = Find("Move");
        look = Find("Look");
        jump = Find("Jump");
        attack = Find("Attack");
        block = Find("Block");
        aimHead = Find("AimHead");
        respawnHead = Find("RespawnHead");
        useItem = Find("UseItem");
        throwStronger = Find("ThrowStronger");
        throwWeaker = Find("ThrowWeaker");
        skipCutscene = Find("SkipCutscene");
        interact = Find("Interact");
        toggleControls = Find("ToggleControls");
        toggleDebug = Find("ToggleDebug");
        unlockCursor = Find("UnlockCursor");
        pause = Find("Pause");

        map?.Enable();

        CurrentScheme = Keyboard.current == null && Gamepad.current != null
            ? InputScheme.Gamepad
            : InputScheme.KeyboardMouse;

        InputSystem.onActionChange += HandleActionChange;
    }

    private static InputAction Find(string actionName)
    {
        InputAction action = map?.FindAction(actionName);
        if (action == null)
        {
            if (map != null)
            {
                Debug.LogError($"GameInput: action '{MapName}/{actionName}' is missing from the Input Actions asset. It will never trigger.");
            }
            // A standalone, never-enabled action: reads as "not pressed" instead of throwing.
            action = new InputAction(actionName);
        }
        return action;
    }

    private static void HandleActionChange(object obj, InputActionChange change)
    {
        if (change == InputActionChange.BoundControlsChanged)
        {
            BindingsChanged?.Invoke();
            return;
        }

        if (change != InputActionChange.ActionPerformed)
        {
            return;
        }

        var action = obj as InputAction;
        if (action == null || action.actionMap != map || action.activeControl == null)
        {
            return;
        }

        InputDevice device = action.activeControl.device;
        InputScheme scheme;
        if (device is Gamepad)
        {
            scheme = InputScheme.Gamepad;
        }
        else if (device is Keyboard || device is Mouse)
        {
            if (action == look && device is Mouse && action.ReadValue<Vector2>().sqrMagnitude < MouseLookSwitchThreshold * MouseLookSwitchThreshold)
            {
                return;
            }
            scheme = InputScheme.KeyboardMouse;
        }
        else
        {
            return;
        }

        if (scheme != CurrentScheme)
        {
            CurrentScheme = scheme;
            SchemeChanged?.Invoke(scheme);
        }
    }

    // Static state survives between Play sessions when domain reload is turned off
    // (Enter Play Mode Options). Start clean every time.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        InputSystem.onActionChange -= HandleActionChange;
        initialized = false;
        map = null;
        move = look = jump = attack = block = aimHead = null;
        respawnHead = useItem = throwStronger = throwWeaker = skipCutscene = interact = toggleControls = toggleDebug = unlockCursor = pause = null;
        CurrentScheme = InputScheme.KeyboardMouse;
        SchemeChanged = null;
        BindingsChanged = null;
    }
}
