using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// Content of one save slot, stored as JSON (see <see cref="SaveFileStore"/>).
/// Saves where the player continues and their items (see <see cref="ItemProgress"/>): loading starts
/// the level again at the saved checkpoint, with enemies and puzzles reset, but collected crystals
/// stay gone, opened chests stay open, and the held crystal and weapon come back.
///
/// Add new fields with a default value and raise <see cref="CurrentFormatVersion"/> when old
/// files need converting; <see cref="formatVersion"/> tells which version a file was written with.
/// </summary>
[Serializable]
public class SaveData
{
    public const int CurrentFormatVersion = 1;

    public int formatVersion = CurrentFormatVersion;
    /// <summary>1..<see cref="SaveFileStore.SlotCount"/>.</summary>
    public int slot;
    /// <summary>Player-given name; empty = show the save date and time instead.</summary>
    public string name = "";
    /// <summary>Scene name of the level, e.g. "Level2".</summary>
    public string scene = "";
    /// <summary>Checkpoint to continue at; empty = the level start.</summary>
    public string checkpointId = "";
    /// <summary>
    /// Checkpoints reached in this level (Checkpoint.Id), lit again on load. Old saves without it light
    /// only <see cref="checkpointId"/>.
    /// </summary>
    public List<string> activatedCheckpoints = new List<string>();
    /// <summary>Time actually played (not paused, not loading), in seconds.</summary>
    public double playtimeSeconds;
    /// <summary>When it was saved, ISO 8601 in UTC (e.g. 2026-12-09T14:32:10.0000000Z).</summary>
    public string savedAtUtc = "";
    /// <summary>File name of the screenshot next to the JSON file; empty = none.</summary>
    public string screenshot = "";
    /// <summary>Application.version of the build that wrote it.</summary>
    public string gameVersion = "";

    // ---- Items (ItemProgress). Old saves without them load as "nothing collected, no weapon saved".

    /// <summary>Crystals picked up, in all levels (ItemProgress.PickupId).</summary>
    public List<string> collectedPickups = new List<string>();
    /// <summary>Chests opened, in all levels (scene + chestId).</summary>
    public List<string> openedChests = new List<string>();
    /// <summary>Opened chests whose item was taken (the others get their item back on load).</summary>
    public List<string> emptiedChests = new List<string>();
    /// <summary>Asset name of the held crystal; empty = none.</summary>
    public string heldItem = "";
    /// <summary>Asset name of the current weapon; empty = none saved (the start weapon is used).</summary>
    public string weapon = "";

    /// <summary>Save time in the player's local time zone (DateTime.MinValue if unreadable).</summary>
    public DateTime SavedAtLocal
    {
        get
        {
            return DateTime.TryParse(savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime time)
                ? time.ToLocalTime()
                : DateTime.MinValue;
        }
    }

    /// <summary>The name, or the date and time when no name was given.</summary>
    public string DisplayTitle => string.IsNullOrWhiteSpace(name) ? FormatDate(SavedAtLocal) : name.Trim();

    /// <summary>"09.12.2026 15:32".</summary>
    public static string FormatDate(DateTime time)
    {
        return time == DateTime.MinValue ? "-" : time.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
    }

    /// <summary>"0:30:34" (hours:minutes:seconds).</summary>
    public static string FormatPlaytime(double seconds)
    {
        TimeSpan span = TimeSpan.FromSeconds(Math.Max(0d, seconds));
        return ((int)span.TotalHours).ToString(CultureInfo.InvariantCulture) + span.ToString(@"\:mm\:ss", CultureInfo.InvariantCulture);
    }
}
