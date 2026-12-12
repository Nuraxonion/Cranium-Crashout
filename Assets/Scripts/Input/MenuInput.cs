using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Menu-only actions from the "UI" map of the project-wide Input Actions asset that the UI
/// input module doesn't handle itself (it already does Navigate, Submit, Cancel, Point, Click).
/// Counterpart of <see cref="GameInput"/>, which wraps the "Player" map.
/// </summary>
public static class MenuInput
{
    const string MapName = "UI";

    static bool initialized;
    static InputAction tabPrevious, tabNext, closePause;

    /// <summary>Start: closes the whole pause menu from any depth and resumes.</summary>
    public static InputAction ClosePause => Get(ref closePause);

    /// <summary>Previous settings tab: LB / Q.</summary>
    public static InputAction TabPrevious => Get(ref tabPrevious);

    /// <summary>Next settings tab: RB / E / Tab.</summary>
    public static InputAction TabNext => Get(ref tabNext);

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

        InputActionMap map = InputSystem.actions != null ? InputSystem.actions.FindActionMap(MapName) : null;
        if (map == null)
        {
            Debug.LogError($"MenuInput: no '{MapName}' action map in the project-wide Input Actions asset.");
        }

        tabPrevious = Find(map, "TabPrevious");
        tabNext = Find(map, "TabNext");
        closePause = Find(map, "ClosePause");

        // The UI input module enables only the actions it uses; enable the whole map.
        map?.Enable();
    }

    private static InputAction Find(InputActionMap map, string actionName)
    {
        InputAction action = map?.FindAction(actionName);
        if (action == null)
        {
            if (map != null)
            {
                Debug.LogError($"MenuInput: action '{MapName}/{actionName}' is missing from the Input Actions asset.");
            }
            // A standalone, never-enabled action: reads as "not pressed" instead of throwing.
            action = new InputAction(actionName);
        }
        return action;
    }

    // Domain reload is off: start clean every Play session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        initialized = false;
        tabPrevious = tabNext = closePause = null;
    }
}
