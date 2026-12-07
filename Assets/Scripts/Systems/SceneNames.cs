using System;

/// <summary>
/// Every scene the game loads, by name. Scenes are always loaded by name through
/// <see cref="SceneLoader"/>, never by build index, so reordering Build Settings breaks nothing.
/// A scene must still be listed and enabled in Build Settings to be loadable.
/// </summary>
public static class SceneNames
{
    public const string Splash = "Splash";
    public const string MainMenu = "MainMenu";
    public const string Level1 = "Level 1";
    public const string TestLevel = "Test_Level";

    /// <summary>Playable scenes: the only ones where the game can be paused.</summary>
    static readonly string[] Levels = { Level1, TestLevel };

    /// <summary>True for a playable level (not the splash or a menu).</summary>
    public static bool IsLevel(string sceneName)
    {
        return Array.IndexOf(Levels, sceneName) >= 0;
    }

    /// <summary>True for the Sandbox (test level): the only scene where debug visuals are allowed.</summary>
    public static bool IsSandbox(string sceneName)
    {
        return sceneName == TestLevel;
    }
}
