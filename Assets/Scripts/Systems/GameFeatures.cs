/// <summary>
/// Switches for gameplay features that are turned off for now but should be easy to bring back.
///
/// Jumping (off for this milestone):
/// - Off: the player never jumps, and Jump is hidden from the controls list in Settings, the controls
///   overlay (H) and the Controls layout. The Jump action and its bindings stay in
///   InputSystem_Actions, so saved rebinds survive. Space / gamepad A still skip cutscenes (SkipCutscene).
/// - To bring it back: set <see cref="JumpEnabled"/> to true, and set Jump Power on Level2's Player
///   (PlayerMovement) from 0 back to 7. The other scenes already use 7.
///
/// Head recall on the gamepad (off for this milestone):
/// - Off: gamepad Y no longer recalls the head (RespawnHead); keyboard R still does. The gamepad cell
///   of RespawnHead shows "-" in Settings, is left out of the Controls layout, can't be rebound, and
///   the rebind conflict check ignores it, so Y is free for other actions. The Y binding stays in
///   InputSystem_Actions, so saved rebinds survive.
/// - To bring it back: set <see cref="HeadRecallOnGamepad"/> to true.
///
/// Player footsteps in gameplay (off for now, until there is a better clip):
/// - Off: PlayerMovement doesn't add PlayerFootsteps, and a PlayerFootsteps already on the player stays
///   silent. The Footstep clip (Assets/Audio/SFX/walkingingame.mp3) and its SfxLibrary entry stay, so a
///   new clip can be dropped in. The Memory cutscene footsteps (their own AudioSource) are not affected.
/// - To bring it back: set <see cref="FootstepsEnabled"/> to true.
/// </summary>
public static class GameFeatures
{
    // static readonly instead of const, so turning it off doesn't cause "unreachable code" warnings.
    public static readonly bool JumpEnabled = false;

    /// <summary>Gamepad (Y) can recall the head. Keyboard R always can.</summary>
    public static readonly bool HeadRecallOnGamepad = false;

    /// <summary>The player's walking sound in gameplay (PlayerFootsteps).</summary>
    public static readonly bool FootstepsEnabled = false;

    private const string JumpAction = "Jump";
    private const string RespawnHeadAction = "RespawnHead";

    /// <summary>
    /// True if this Player action belongs to a switched-off feature: the controls lists don't show it,
    /// it can't be rebound, and the rebind conflict check ignores it.
    /// </summary>
    public static bool IsActionHidden(string actionName)
    {
        return !JumpEnabled && actionName == JumpAction;
    }

    /// <summary>
    /// True if the action is switched off for this one binding group (e.g. RespawnHead on "Gamepad") or
    /// as a whole: that cell shows as unbound, can't be rebound, and doesn't count for conflicts.
    /// </summary>
    public static bool IsBindingHidden(string actionName, string group)
    {
        if (IsActionHidden(actionName))
        {
            return true;
        }
        return !HeadRecallOnGamepad && actionName == RespawnHeadAction && group == GameInput.GamepadGroup;
    }
}
