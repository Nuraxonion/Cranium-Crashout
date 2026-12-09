using UnityEngine;

/// <summary>
/// Counts the time actually played: real time while a level is active, the game isn't paused
/// and nothing is loading. Paused time (also alt-tab, which pauses), menus and loading screens
/// don't count; death/respawn does. Ticked by <see cref="SaveManager"/>.
/// </summary>
public class PlaytimeTracker
{
    // A frame longer than this (debugger break, hitch) counts as this much at most.
    const float MaxFrameSeconds = 0.5f;

    /// <summary>Total playtime in seconds, including the value a save was loaded with.</summary>
    public double Seconds { get; private set; }

    /// <summary>Starts counting from <paramref name="seconds"/> (0 for a new game, the saved value when loading).</summary>
    public void Reset(double seconds)
    {
        Seconds = seconds > 0d ? seconds : 0d;
    }

    /// <summary>Call once per frame.</summary>
    public void Tick()
    {
        if (!IsCounting)
        {
            return;
        }
        Seconds += Mathf.Min(Time.unscaledDeltaTime, MaxFrameSeconds);
    }

    public static bool IsCounting
    {
        get
        {
            if (!SceneNames.IsLevel(SceneLoader.ActiveSceneName) || PauseController.IsPausedNow)
            {
                return false;
            }
            SceneLoader loader = SceneLoader.Instance;
            return loader == null || !loader.IsLoading;
        }
    }
}
