using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Decides whether debug visuals (combat lines, enemy state labels) are drawn.
///
/// - Only allowed in the Sandbox (<see cref="SceneNames.IsSandbox"/>). In every other level
///   they are off and the ToggleDebug action (F3 / R3) does nothing.
/// - In the Sandbox they start on, and ToggleDebug switches them. Handled here, once per
///   frame, so several debug components can't toggle twice.
/// - Never drawn while the loading screen or the pause menu is up (<see cref="Suppressed"/>).
///
/// Debug components ask <see cref="Visible"/> every frame; nothing needs to be set up.
/// </summary>
public static class DebugVisuals
{
    private static bool enabled = true;
    private static int lastPolledFrame = -1;

    /// <summary>True if the active scene allows debug visuals at all.</summary>
    public static bool Allowed => SceneNames.IsSandbox(SceneManager.GetActiveScene().name);

    /// <summary>The player's toggle (ToggleDebug). Only matters where <see cref="Allowed"/>.</summary>
    public static bool Enabled
    {
        get
        {
            Poll();
            return enabled;
        }
    }

    /// <summary>
    /// True while on-screen world overlays must be hidden: during scene loading and while paused.
    /// Applies to gameplay overlays drawn with OnGUI too (e.g. the enemy "!" alert),
    /// since OnGUI would otherwise draw over the loading screen and the pause menu.
    /// </summary>
    public static bool Suppressed
    {
        get
        {
            SceneLoader loader = SceneLoader.Instance;
            return (loader != null && loader.IsLoading) || PauseController.IsPausedNow;
        }
    }

    /// <summary>Draw debug visuals now?</summary>
    public static bool Visible => Allowed && Enabled && !Suppressed;

    /// <summary>Reads ToggleDebug at most once per frame.</summary>
    private static void Poll()
    {
        if (lastPolledFrame == Time.frameCount)
        {
            return;
        }
        lastPolledFrame = Time.frameCount;

        if (Allowed && !Suppressed && GameInput.ToggleDebug.WasPressedThisFrame())
        {
            enabled = !enabled;
            Debug.Log("Debug visuals " + (enabled ? "ON" : "OFF"));
        }
    }

    // Domain reload is off: start every Play session with debug visuals on.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        enabled = true;
        lastPolledFrame = -1;
    }
}
