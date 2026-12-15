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
    public const string Level2 = "Level2";
    public const string Memory1 = "Memory 1";
    public const string TestLevel = "Test_Level";

    /// <summary>
    /// The scene the dev-only Sandbox shortcut opens (Editor and development builds).
    /// Change it here to switch the shortcut to another test scene.
    /// </summary>
    public const string DevSandbox = TestLevel;

    /// <summary>Playable scenes: the only ones where the game can be paused.</summary>
    static readonly string[] Levels = { Level2, TestLevel };

    /// <summary>
    /// The story levels in play order. Only these can be saved; finishing one continues with
    /// the next, finishing the last returns to the main menu.
    /// </summary>
    static readonly string[] LevelOrder = { Level2 };

    /// <summary>Memory cutscenes: played between levels (see LevelExit), skipped by holding a button.</summary>
    static readonly string[] Memories = { Memory1 };

    /// <summary>
    /// Levels the player can no longer reach. Saves in them are deleted on startup (SaveManager), so
    /// they never show up in Load Game or Continue.
    /// </summary>
    static readonly string[] Retired = { "Level 1" };

    /// <summary>The first level of a new game.</summary>
    public static string FirstLevel => LevelOrder[0];

    /// <summary>True for a playable level (not the splash or a menu).</summary>
    public static bool IsLevel(string sceneName)
    {
        return Array.IndexOf(Levels, sceneName) >= 0;
    }

    /// <summary>True for a memory cutscene scene.</summary>
    public static bool IsMemory(string sceneName)
    {
        return Array.IndexOf(Memories, sceneName) >= 0;
    }

    /// <summary>True for a level that was removed from the game (its saves are deleted).</summary>
    public static bool IsRetired(string sceneName)
    {
        return Array.IndexOf(Retired, sceneName) >= 0;
    }

    /// <summary>True for a story level that can be saved (not the test level).</summary>
    public static bool IsSaveable(string sceneName)
    {
        return Array.IndexOf(LevelOrder, sceneName) >= 0;
    }

    /// <summary>The level after this one, or null if it is the last (or not a story level).</summary>
    public static string NextLevel(string sceneName)
    {
        int index = Array.IndexOf(LevelOrder, sceneName);
        return index >= 0 && index + 1 < LevelOrder.Length ? LevelOrder[index + 1] : null;
    }

    /// <summary>Name shown to the player, e.g. in the save slots.</summary>
    public static string DisplayName(string sceneName)
    {
        // Scene names are already readable; map special cases here when levels get real titles.
        return string.IsNullOrEmpty(sceneName) ? "-" : sceneName.Replace('_', ' ');
    }

    /// <summary>True for the Sandbox (test level): the only scene where debug visuals are allowed.</summary>
    public static bool IsSandbox(string sceneName)
    {
        return sceneName == TestLevel;
    }
}
