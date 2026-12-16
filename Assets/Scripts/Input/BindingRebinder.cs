using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Changes one key of a Player action interactively (Unity Input System rebinding), for the
/// controls list in Settings (<see cref="BindingRow"/>). One rebind at a time.
///
/// - Each button action has one keyboard/mouse and one gamepad binding; a rebind replaces the
///   one of the chosen group (<see cref="GameInput.KeyboardMouseGroup"/> / <see cref="GameInput.GamepadGroup"/>)
///   with a binding override. Only controls of that device are accepted.
/// - Starts once the button that opened it is released, so that press isn't taken as the new key.
/// - Esc or 5 s without input cancels. Esc, gamepad Start, mouse movement and the mouse wheel
///   can't become a new key. Move, Look and Pause (and the hidden debug actions) can't be rebound.
/// - A key another action already uses (same device) is rejected and the old key stays.
///   SkipCutscene is left out of that check: it shares Space / A with Jump on purpose.
///   Actions of switched-off features (<see cref="GameFeatures"/>, e.g. Jump) are left out too and can't be rebound.
/// - While it runs, and until the pressed key is released, menus ignore input
///   (<see cref="BlocksMenuInput"/>), so Esc only cancels the rebind.
/// - Saving is done by <see cref="SettingsManager"/> (binding overrides as JSON).
/// </summary>
public static class BindingRebinder
{
    public enum Result
    {
        /// <summary>A new key was set.</summary>
        Changed,
        /// <summary>The same key as before was pressed.</summary>
        Unchanged,
        /// <summary>Esc or the timeout.</summary>
        Cancelled,
        /// <summary>The key is used by another action; the old key stays.</summary>
        Conflict,
    }

    /// <summary>Seconds without input before a rebind cancels itself.</summary>
    public const float TimeoutSeconds = 5f;

    // Waiting for a held key to be let go never takes longer than this (e.g. a stuck button).
    private const float MaxReleaseWait = 1f;

    private const string SkipCutsceneAction = "SkipCutscene";

    private static readonly HashSet<string> FixedActions = new HashSet<string>
    {
        "Move", "Look", "Pause", "ToggleDebug", "UnlockCursor",
    };

    // Never accepted as a new key: pointer movement, the wheel, the "any key" control, Start, the sticks.
    private static readonly string[] KeyboardMouseExcluded =
    {
        "<Keyboard>/anyKey",
        "<Mouse>/position", "<Mouse>/position/x", "<Mouse>/position/y",
        "<Mouse>/delta", "<Mouse>/delta/x", "<Mouse>/delta/y", "<Mouse>/delta/up", "<Mouse>/delta/down", "<Mouse>/delta/left", "<Mouse>/delta/right",
        "<Mouse>/scroll", "<Mouse>/scroll/x", "<Mouse>/scroll/y", "<Mouse>/scroll/up", "<Mouse>/scroll/down", "<Mouse>/scroll/left", "<Mouse>/scroll/right",
        "<Mouse>/press", "<Pointer>/press",
    };

    private static readonly string[] GamepadExcluded =
    {
        "<Gamepad>/start",
        "<Gamepad>/leftStick", "<Gamepad>/leftStick/x", "<Gamepad>/leftStick/y",
        "<Gamepad>/leftStick/up", "<Gamepad>/leftStick/down", "<Gamepad>/leftStick/left", "<Gamepad>/leftStick/right",
        "<Gamepad>/rightStick", "<Gamepad>/rightStick/x", "<Gamepad>/rightStick/y",
        "<Gamepad>/rightStick/up", "<Gamepad>/rightStick/down", "<Gamepad>/rightStick/left", "<Gamepad>/rightStick/right",
    };

    private static MonoBehaviour owner;
    private static Coroutine routine;
    private static InputActionRebindingExtensions.RebindingOperation operation;
    private static InputActionMap activeMap;      // the map of the action being rebound
    private static bool activeMapWasEnabled;
    private static EventSystem lockedEventSystem;
    private static bool savedNavigationEvents;
    private static GameObject savedSelection;
    private static GameObject pointerBlocker;
    private static int unblockAfterFrame = -1;

    /// <summary>True while a rebind runs (including waiting for keys to be released).</summary>
    public static bool IsBusy => owner != null;

    /// <summary>
    /// True while menus must ignore input: during a rebind and in the frame after it, so the key
    /// that ended it (Esc, Enter, A) doesn't also close or confirm something.
    /// </summary>
    public static bool BlocksMenuInput => owner != null || Time.frameCount <= unblockAfterFrame;

    /// <summary>True if this action's key for <paramref name="group"/> can be changed.</summary>
    public static bool CanRebind(InputAction action, string group)
    {
        return action != null
            && action.type == InputActionType.Button
            && !FixedActions.Contains(action.name)
            && !GameFeatures.IsBindingHidden(action.name, group)
            && BindingIndex(action, group) >= 0;
    }

    /// <summary>Index of the action's (first, non-composite) binding in <paramref name="group"/>, or -1.</summary>
    public static int BindingIndex(InputAction action, string group)
    {
        if (action == null)
        {
            return -1;
        }
        InputBinding mask = InputBinding.MaskByGroup(group);
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            if (!binding.isComposite && !binding.isPartOfComposite && mask.Matches(binding))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Starts rebinding the action's key for <paramref name="group"/>. <paramref name="host"/> runs it
    /// (and aborts it when disabled, see <see cref="Abort"/>). <paramref name="done"/> gets the result and,
    /// for <see cref="Result.Conflict"/>, the action that already uses the key. False if it couldn't start.
    /// </summary>
    public static bool Begin(MonoBehaviour host, InputAction action, string group, Action<Result, InputAction> done)
    {
        if (IsBusy || host == null || !host.isActiveAndEnabled || !CanRebind(action, group))
        {
            return false;
        }
        owner = host;
        LockMenus();
        routine = host.StartCoroutine(Run(action, group, done));
        return true;
    }

    /// <summary>Stops a running rebind at once (old key stays). Only the host that started it can.</summary>
    public static void Abort(MonoBehaviour host)
    {
        if (owner == null || owner != host)
        {
            return;
        }
        if (routine != null && host != null)
        {
            host.StopCoroutine(routine);
        }
        if (operation != null)
        {
            var running = operation;
            operation = null;
            running.Cancel();
            running.Dispose();
        }
        RestoreActiveAction();
        Finish();
    }

    private static IEnumerator Run(InputAction action, string group, Action<Result, InputAction> done)
    {
        yield return WaitForRelease();

        int index = BindingIndex(action, group);
        string oldOverride = action.bindings[index].overridePath;
        string before = action.bindings[index].effectivePath;

        // An action can't be rebound while it is enabled. Like Unity's own rebinding sample, turn off its
        // whole map (the Player map) rather than just this action, so no gameplay action reacts to the
        // key pressed while rebinding.
        activeMap = action.actionMap;
        activeMapWasEnabled = activeMap != null && activeMap.enabled;
        if (activeMapWasEnabled)
        {
            activeMap.Disable();
        }

        bool finished = false;
        bool cancelled = false;
        operation = action.PerformInteractiveRebinding(index)
            .WithExpectedControlType("Button")
            .WithCancelingThrough("<Keyboard>/escape")
            .WithTimeout(TimeoutSeconds)
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(_ => finished = true)
            .OnCancel(_ =>
            {
                cancelled = true;
                finished = true;
            });

        bool gamepad = group == GameInput.GamepadGroup;
        if (gamepad)
        {
            operation.WithControlsHavingToMatchPath("<Gamepad>");
        }
        else
        {
            operation.WithControlsHavingToMatchPath("<Keyboard>");
            operation.WithControlsHavingToMatchPath("<Mouse>");
        }
        foreach (string path in gamepad ? GamepadExcluded : KeyboardMouseExcluded)
        {
            operation.WithControlsExcluding(path);
        }
        operation.Start();

        while (!finished)
        {
            yield return null;
        }
        operation.Dispose();
        operation = null;

        Result result;
        InputAction conflict = null;
        if (cancelled)
        {
            result = Result.Cancelled;
        }
        else
        {
            string after = action.bindings[index].effectivePath;
            if (string.Equals(after, before, StringComparison.OrdinalIgnoreCase))
            {
                result = Result.Unchanged;
            }
            else if ((conflict = FindConflict(action, group, after)) != null)
            {
                // Put the old key back exactly as it was.
                if (string.IsNullOrEmpty(oldOverride))
                {
                    action.RemoveBindingOverride(index);
                }
                else
                {
                    action.ApplyBindingOverride(index, oldOverride);
                }
                result = Result.Conflict;
            }
            else
            {
                result = Result.Changed;
            }
        }
        RestoreActiveAction();

        // Let go of the new key (or Esc) before the menus listen again.
        yield return WaitForRelease();
        Finish();

        if (result == Result.Changed)
        {
            Debug.Log($"BindingRebinder: {action.name} ({group}) is now {action.GetBindingDisplayString(index)}. Listens to: {ListeningControls(action)}.");
            if (SettingsManager.Instance != null)
            {
                SettingsManager.Instance.MarkBindingsChanged();
            }
        }
        GameInput.NotifyBindingsChanged();
        done?.Invoke(result, conflict);
    }

    // The controls the action really reacts to right now (empty while its map is off, e.g. paused).
    private static string ListeningControls(InputAction action)
    {
        if (!action.enabled)
        {
            return "nothing yet (input is off, e.g. paused; it turns on with the game)";
        }
        var paths = new List<string>();
        foreach (InputControl control in action.controls)
        {
            paths.Add(control.path);
        }
        return paths.Count > 0 ? string.Join(", ", paths) : "NO CONTROL (binding did not resolve)";
    }

    /// <summary>The other action that already uses <paramref name="path"/> on this device, or null.</summary>
    private static InputAction FindConflict(InputAction action, string group, string path)
    {
        // SkipCutscene only runs in cutscenes, where nothing else does: never a conflict either way.
        if (action.name == SkipCutsceneAction || action.actionMap == null || string.IsNullOrEmpty(path))
        {
            return null;
        }
        InputBinding mask = InputBinding.MaskByGroup(group);
        foreach (InputAction other in action.actionMap.actions)
        {
            if (other == action || other.name == SkipCutsceneAction || GameFeatures.IsBindingHidden(other.name, group))
            {
                continue;
            }
            foreach (InputBinding binding in other.bindings)
            {
                if (!binding.isComposite && mask.Matches(binding)
                    && string.Equals(binding.effectivePath, path, StringComparison.OrdinalIgnoreCase))
                {
                    return other;
                }
            }
        }
        return null;
    }

    private static IEnumerator WaitForRelease()
    {
        float giveUp = Time.unscaledTime + MaxReleaseWait;
        while (AnyButtonHeld() && Time.unscaledTime < giveUp)
        {
            yield return null;
        }
    }

    private static bool AnyButtonHeld()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.isPressed)
        {
            return true;
        }
        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed
            || mouse.forwardButton.isPressed || mouse.backButton.isPressed))
        {
            return true;
        }
        Gamepad pad = Gamepad.current;
        return pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonNorth.isPressed
            || pad.buttonWest.isPressed || pad.startButton.isPressed || pad.selectButton.isPressed
            || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed || pad.leftTrigger.isPressed
            || pad.rightTrigger.isPressed || pad.leftStickButton.isPressed || pad.rightStickButton.isPressed
            || pad.dpad.up.isPressed || pad.dpad.down.isPressed || pad.dpad.left.isPressed || pad.dpad.right.isPressed);
    }

    // Menus ignore keys, buttons and clicks while a rebind runs.
    private static void LockMenus()
    {
        lockedEventSystem = EventSystem.current;
        if (lockedEventSystem != null)
        {
            savedNavigationEvents = lockedEventSystem.sendNavigationEvents;
            lockedEventSystem.sendNavigationEvents = false;
            savedSelection = lockedEventSystem.currentSelectedGameObject;
        }

        // An invisible full-screen panel on top catches every click (e.g. binding a mouse button).
        pointerBlocker = new GameObject("RebindPointerBlocker", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
        UnityEngine.Object.DontDestroyOnLoad(pointerBlocker);
        var canvas = pointerBlocker.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        var image = pointerBlocker.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = true;
    }

    private static void Finish()
    {
        if (lockedEventSystem != null)
        {
            lockedEventSystem.sendNavigationEvents = savedNavigationEvents;
            // A mouse button pressed as the new key hits the blocker and clears the selection: put the row back.
            if (savedSelection != null && savedSelection.activeInHierarchy && lockedEventSystem.currentSelectedGameObject != savedSelection)
            {
                UISelection.Select(savedSelection, silent: true);
            }
        }
        lockedEventSystem = null;
        savedSelection = null;
        if (pointerBlocker != null)
        {
            UnityEngine.Object.Destroy(pointerBlocker);
        }
        pointerBlocker = null;
        owner = null;
        routine = null;
        unblockAfterFrame = Time.frameCount + 1;
    }

    private static void RestoreActiveAction()
    {
        // Only if it was on before (main menu); in the pause menu the map stays off until Resume turns it on.
        if (activeMap != null && activeMapWasEnabled && !PauseController.IsPausedNow)
        {
            activeMap.Enable();
        }
        activeMap = null;
        activeMapWasEnabled = false;
    }

    // Domain reload is off: start clean every Play session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        owner = null;
        routine = null;
        operation = null;
        activeMap = null;
        activeMapWasEnabled = false;
        lockedEventSystem = null;
        savedSelection = null;
        pointerBlocker = null;
        unblockAfterFrame = -1;
    }
}
