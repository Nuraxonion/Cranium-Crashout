using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Sets the selected UI object. A "silent" selection (opening a panel, restoring focus after
/// Back) tells the selected element not to play its navigate sound, so only real player
/// navigation clicks.
/// </summary>
public static class UISelection
{
    /// <summary>True only while a silent selection is being applied (read in OnSelect).</summary>
    public static bool IsSilent { get; private set; }

    /// <summary>Selects the object. Null or inactive objects are ignored.</summary>
    public static void Select(GameObject target, bool silent = true)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null || target == null || !target.activeInHierarchy)
        {
            return;
        }

        // Re-selecting the same object sends no OnSelect, so there is nothing to do.
        if (eventSystem.currentSelectedGameObject == target)
        {
            return;
        }

        IsSilent = silent;
        try
        {
            // OnDeselect/OnSelect run synchronously inside this call.
            eventSystem.SetSelectedGameObject(target);
        }
        finally
        {
            IsSilent = false;
        }
    }

    /// <summary>The selected object, or null.</summary>
    public static GameObject Current => EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsSilent = false;
    }
}
