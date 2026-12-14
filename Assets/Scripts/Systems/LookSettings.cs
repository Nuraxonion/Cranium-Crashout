/// <summary>
/// The player's look settings for the camera, read every frame. Safe without a SettingsManager
/// (returns "unchanged": multipliers 1, no extra inversion), so the camera also works in a
/// scene without the Systems prefab.
/// </summary>
public static class LookSettings
{
    /// <summary>Multiplier on the camera's mouse sensitivity.</summary>
    public static float MouseMultiplier => SettingsManager.Instance != null ? SettingsManager.Instance.MouseSensitivity : 1f;

    /// <summary>Multiplier on the camera's stick sensitivity.</summary>
    public static float StickMultiplier => SettingsManager.Instance != null ? SettingsManager.Instance.StickSensitivity : 1f;

    /// <summary>Flips vertical look on top of the camera's own invert settings.</summary>
    public static bool InvertY => SettingsManager.Instance != null && SettingsManager.Instance.InvertY;

    /// <summary>Option: once a detached head has landed, its camera looks at the body (no free look).</summary>
    public static bool HeadCameraLooksAtBody => SettingsManager.Instance != null && SettingsManager.Instance.HeadCameraLooksAtBody;
}
