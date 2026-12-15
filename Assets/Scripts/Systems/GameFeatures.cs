/// <summary>
/// Switches for gameplay features that are turned off for now but should be easy to bring back.
///
/// Jumping (off for this milestone):
/// - Off: the player never jumps, and Jump is hidden from the controls list in Settings, the controls
///   overlay (H) and the Controls layout. The Jump action and its bindings stay in
///   InputSystem_Actions, so saved rebinds survive. Space / gamepad A still skip cutscenes (SkipCutscene).
/// - To bring it back: set <see cref="JumpEnabled"/> to true, and set Jump Power on Level2's Player
///   (PlayerMovement) from 0 back to 7. The other scenes already use 7.
/// </summary>
public static class GameFeatures
{
    // static readonly instead of const, so turning it off doesn't cause "unreachable code" warnings.
    public static readonly bool JumpEnabled = false;

    private const string JumpAction = "Jump";

    /// <summary>
    /// True if this Player action belongs to a switched-off feature: the controls lists don't show it,
    /// it can't be rebound, and the rebind conflict check ignores it.
    /// </summary>
    public static bool IsActionHidden(string actionName)
    {
        return !JumpEnabled && actionName == JumpAction;
    }
}
