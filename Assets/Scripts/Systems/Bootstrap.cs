using UnityEngine;

/// <summary>
/// Creates the persistent systems (scene loader, settings, audio, pause, EventSystem) once,
/// before the first scene loads, from the prefab at Assets/Resources/Systems.prefab, and keeps
/// them alive across scene changes (DontDestroyOnLoad).
///
/// Runs no matter which scene Play Mode starts in, so a level can still be tested directly in
/// the Editor without going through the splash. Saved settings are therefore applied before
/// any scene, menu or level, appears.
/// </summary>
public static class Bootstrap
{
    /// <summary>Path of the Systems prefab inside a Resources folder, without extension.</summary>
    public const string SystemsResourcePath = "Systems";

    /// <summary>The live Systems object, or null if the prefab is missing.</summary>
    public static GameObject Systems { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateSystems()
    {
        if (Systems != null)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>(SystemsResourcePath);
        if (prefab == null)
        {
            Debug.LogError($"Bootstrap: no prefab at Resources/{SystemsResourcePath}. Create Assets/Resources/{SystemsResourcePath}.prefab. Menus, settings and pause will not work.");
            return;
        }

        Systems = Object.Instantiate(prefab);
        Systems.name = prefab.name;
        Object.DontDestroyOnLoad(Systems);
    }

    // Domain reload is off (Enter Play Mode Options), so statics survive between Play sessions.
    // The Systems object itself is destroyed when Play Mode ends; forget it.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Systems = null;
    }
}
