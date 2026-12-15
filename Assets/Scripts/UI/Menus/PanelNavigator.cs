using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

/// <summary>
/// Opens and closes <see cref="MenuPanel"/>s as a stack on top of a root panel.
/// Back (the UI Cancel action: Esc / B) closes only the top panel and puts the selection back
/// on the button that opened it. Back with no panel open raises <see cref="RootBackRequested"/>
/// (the pause menu resumes on it; the main menu ignores it).
///
/// Also restores a lost selection as soon as the player presses a direction, so keyboard and
/// gamepad never end up with nothing selected. Used by the main menu and the pause menu.
/// </summary>
public class PanelNavigator : MonoBehaviour
{
    [Tooltip("The always-present bottom panel (e.g. the main button list).")]
    [SerializeField] private MenuPanel rootPanel;
    [Tooltip("Select the root panel's first button whenever this navigator is enabled.")]
    [SerializeField] private bool selectRootOnEnable = true;

    private struct Entry
    {
        public MenuPanel Panel;
        public GameObject Opener;
        public bool HidPrevious;
    }

    private readonly List<Entry> stack = new List<Entry>();
    private int enabledFrame = -1;

    /// <summary>Raised after a panel was opened.</summary>
    public event Action<MenuPanel> PanelOpened;

    /// <summary>Raised after a panel was closed.</summary>
    public event Action<MenuPanel> PanelClosed;

    /// <summary>Raised when Back is pressed with only the root panel open.</summary>
    public event Action RootBackRequested;

    /// <summary>Number of panels open above the root.</summary>
    public int Depth => stack.Count;

    /// <summary>The panel currently on top (the root if nothing else is open).</summary>
    public MenuPanel Top => stack.Count > 0 ? stack[stack.Count - 1].Panel : rootPanel;

    public MenuPanel RootPanel => rootPanel;

    private void OnEnable()
    {
        // The key that opened this menu (Esc opens the pause menu) must not also count as Back.
        enabledFrame = Time.frameCount;
        if (selectRootOnEnable)
        {
            SelectFirstOf(Top);
        }
    }

    private void Update()
    {
        InputSystemUIInputModule module = CurrentModule();
        if (module == null)
        {
            return;
        }

        InputAction cancel = module.cancel != null ? module.cancel.action : null;
        if (cancel != null && cancel.WasPressedThisFrame() && Time.frameCount != enabledFrame && !BindingRebinder.BlocksMenuInput)
        {
            Back();
        }

        RestoreLostSelection(module);
    }

    /// <summary>Opens a panel in place of the current one. For Button OnClick.</summary>
    public void Open(MenuPanel panel) => Push(panel, UISelection.Current, hidePrevious: true);

    /// <summary>Opens a panel on top, keeping the current one visible but inactive (dialogs). For Button OnClick.</summary>
    public void OpenOverlay(MenuPanel panel) => Push(panel, UISelection.Current, hidePrevious: false);

    /// <summary>
    /// Opens a panel. <paramref name="opener"/> gets the selection back when it closes.
    /// <paramref name="hidePrevious"/>: hide the panel below, or keep it visible but non-interactive.
    /// </summary>
    public void Push(MenuPanel panel, GameObject opener, bool hidePrevious)
    {
        if (panel == null || panel == rootPanel || Contains(panel))
        {
            return;
        }

        MenuPanel previous = Top;
        if (previous != null)
        {
            if (hidePrevious)
            {
                previous.Close();
            }
            else
            {
                previous.SetInteractable(false);
            }
        }

        stack.Add(new Entry { Panel = panel, Opener = opener, HidPrevious = hidePrevious });
        panel.Open();
        SelectFirstOf(panel);
        PanelOpened?.Invoke(panel);
    }

    /// <summary>Closes the top panel, or raises <see cref="RootBackRequested"/> if none is open. For Back buttons.</summary>
    public void Back()
    {
        if (stack.Count > 0)
        {
            UISounds.PlayBack();
            Pop(instant: false);
        }
        else
        {
            RootBackRequested?.Invoke();
        }
    }

    /// <summary>
    /// Closes every panel above the root without sound (e.g. Start closes the whole pause menu).
    /// Each panel still raises its Closed event, so the settings panel still saves.
    /// </summary>
    public void CloseAll(bool instant = true)
    {
        while (stack.Count > 0)
        {
            Pop(instant);
        }
    }

    /// <summary>Selects the first button of the top panel.</summary>
    public void SelectTop() => SelectFirstOf(Top);

    private void Pop(bool instant)
    {
        Entry entry = stack[stack.Count - 1];
        stack.RemoveAt(stack.Count - 1);
        entry.Panel.Close(instant);

        MenuPanel below = Top;
        if (below != null)
        {
            if (entry.HidPrevious)
            {
                below.Open(instant);
            }
            else
            {
                below.SetInteractable(true);
            }
        }

        if (entry.Opener != null && entry.Opener.activeInHierarchy)
        {
            UISelection.Select(entry.Opener);
        }
        else
        {
            SelectFirstOf(below);
        }

        PanelClosed?.Invoke(entry.Panel);
    }

    private bool Contains(MenuPanel panel)
    {
        foreach (Entry entry in stack)
        {
            if (entry.Panel == panel)
            {
                return true;
            }
        }
        return false;
    }

    private static void SelectFirstOf(MenuPanel panel)
    {
        if (panel != null && panel.FirstSelected != null)
        {
            UISelection.Select(panel.FirstSelected.gameObject);
        }
    }

    /// <summary>A direction pressed with nothing (usable) selected selects the top panel's first button.</summary>
    private void RestoreLostSelection(InputSystemUIInputModule module)
    {
        GameObject current = UISelection.Current;
        if (current != null && current.activeInHierarchy)
        {
            return;
        }

        InputAction move = module.move != null ? module.move.action : null;
        if (move != null && move.ReadValue<Vector2>().sqrMagnitude > 0.25f)
        {
            SelectFirstOf(Top);
        }
    }

    private static InputSystemUIInputModule CurrentModule()
    {
        EventSystem eventSystem = EventSystem.current;
        return eventSystem != null ? eventSystem.currentInputModule as InputSystemUIInputModule : null;
    }
}
