using System;
using UnityEngine;

/// <summary>
/// The save game system. Lives on the persistent Systems object.
///
/// - 20 fixed slots (<see cref="SaveFileStore"/>). The game plays in one "current" slot: set by
///   New Game / Load, used by every save until another slot is loaded.
/// - A save stores where to continue (level + checkpoint), the playtime, the time, a name and a
///   small UI-free picture (<see cref="ScreenshotCapture"/>). No world state.
/// - Playtime is counted here (<see cref="PlaytimeTracker"/>).
///
/// Step 1 of the save system: slots, saving, playtime. Loading and checkpoints follow in step 2.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    /// <summary>Raised after a successful save.</summary>
    public static event Action<SaveData> Saved;

    /// <summary>Raised when any slot's content changed (saved, renamed, deleted).</summary>
    public static event Action SlotsChanged;

    private readonly PlaytimeTracker playtime = new PlaytimeTracker();
    private string currentName = "";

    /// <summary>1..20, or 0 if no slot is in use (e.g. Play pressed directly in a level).</summary>
    public int CurrentSlot { get; private set; }

    public bool HasCurrentSlot => SaveFileStore.IsValidSlot(CurrentSlot);

    /// <summary>Total playtime of the current game in seconds.</summary>
    public double PlaytimeSeconds => playtime.Seconds;

    /// <summary>True if saving into the current slot is possible right now.</summary>
    public bool CanSave
    {
        get
        {
            if (!HasCurrentSlot || !SceneNames.IsSaveable(SceneLoader.ActiveSceneName))
            {
                return false;
            }
            SceneLoader loader = SceneLoader.Instance;
            return loader == null || !loader.IsLoading;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("SaveManager: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        playtime.Tick();
    }

    // ------------------------------------------------------------------ Slots

    /// <summary>Reads one slot; null if empty or damaged.</summary>
    public SaveData Read(int slot)
    {
        return SaveFileStore.TryRead(slot, out SaveData data, out _) ? data : null;
    }

    /// <summary>All slots, index 0 = slot 1. Empty or damaged slots are null.</summary>
    public SaveData[] ReadAll()
    {
        var all = new SaveData[SaveFileStore.SlotCount];
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            all[slot - 1] = Read(slot);
        }
        return all;
    }

    /// <summary>The lowest slot with no save file, or 0 if all are taken.</summary>
    public int FindFreeSlot()
    {
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            if (!SaveFileStore.Exists(slot))
            {
                return slot;
            }
        }
        return 0;
    }

    /// <summary>The most recently saved readable slot, or null if there is none.</summary>
    public SaveData FindNewest()
    {
        SaveData newest = null;
        foreach (SaveData data in ReadAll())
        {
            if (data != null && (newest == null || data.SavedAtLocal > newest.SavedAtLocal))
            {
                newest = data;
            }
        }
        return newest;
    }

    /// <summary>Gives a slot a new name (empty = show date and time). Doesn't change anything else.</summary>
    public bool Rename(int slot, string newName)
    {
        SaveData data = Read(slot);
        if (data == null)
        {
            return false;
        }
        data.name = CleanName(newName);
        byte[] picture = ReadPictureBytes(slot);
        if (!SaveFileStore.Write(data, picture))
        {
            return false;
        }
        if (slot == CurrentSlot)
        {
            currentName = data.name;
        }
        SlotsChanged?.Invoke();
        return true;
    }

    /// <summary>Deletes a slot. If it was the current slot, the game keeps running without one.</summary>
    public bool Delete(int slot)
    {
        if (!SaveFileStore.Delete(slot))
        {
            return false;
        }
        if (slot == CurrentSlot)
        {
            CurrentSlot = 0;
            currentName = "";
        }
        SlotsChanged?.Invoke();
        return true;
    }

    // ------------------------------------------------------------------ Saving

    /// <summary>
    /// Saves the current level into the current slot. <paramref name="reason"/> is only logged
    /// ("checkpoint", "manual", ...). Returns false if saving isn't possible or failed.
    /// </summary>
    public bool SaveNow(string reason)
    {
        if (!CanSave)
        {
            Debug.Log($"SaveManager: not saved ({reason}): " +
                (!HasCurrentSlot ? "no save slot in use." : "not in a saveable level or loading."));
            return false;
        }
        var data = new SaveData
        {
            slot = CurrentSlot,
            name = currentName,
            scene = SceneLoader.ActiveSceneName,
            checkpointId = "", // step 2: the RespawnManager's current checkpoint
            playtimeSeconds = playtime.Seconds,
            savedAtUtc = DateTime.UtcNow.ToString("o"),
            gameVersion = Application.version,
        };
        return Write(data, ScreenshotCapture.CaptureJpg(), reason);
    }

    private bool Write(SaveData data, byte[] picture, string reason)
    {
        if (!SaveFileStore.Write(data, picture))
        {
            return false;
        }
        Debug.Log($"SaveManager: saved slot {data.slot} ({reason}): {data.scene}, checkpoint '{data.checkpointId}', " +
            $"playtime {SaveData.FormatPlaytime(data.playtimeSeconds)}, picture {(picture != null ? picture.Length / 1024f : 0f):0.0} KB.");
        Saved?.Invoke(data);
        SlotsChanged?.Invoke();
        return true;
    }

    private static byte[] ReadPictureBytes(int slot)
    {
        try
        {
            string path = SaveFileStore.ScreenshotPath(slot);
            return System.IO.File.Exists(path) ? System.IO.File.ReadAllBytes(path) : null;
        }
        catch (System.IO.IOException)
        {
            return null;
        }
    }

    /// <summary>Trimmed, at most 32 characters, no line breaks.</summary>
    public static string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "";
        }
        string clean = name.Replace('\n', ' ').Replace('\r', ' ').Trim();
        return clean.Length > 32 ? clean.Substring(0, 32).TrimEnd() : clean;
    }

    // ------------------------------------------------------------------ Tests (Inspector menu)

    [ContextMenu("Test: Use slot 1 and save now")]
    private void TestSaveSlot1()
    {
        if (!HasCurrentSlot)
        {
            CurrentSlot = 1;
            SaveData existing = Read(1);
            currentName = existing != null ? existing.name : "";
        }
        SaveNow("test");
    }

    [ContextMenu("Test: Log all slots")]
    private void TestLogSlots()
    {
        int used = 0;
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            bool found = SaveFileStore.TryRead(slot, out SaveData data, out bool damaged);
            if (found)
            {
                used++;
                Debug.Log($"Slot {slot}: '{data.DisplayTitle}', {SceneNames.DisplayName(data.scene)}, saved {SaveData.FormatDate(data.SavedAtLocal)}, " +
                    $"playtime {SaveData.FormatPlaytime(data.playtimeSeconds)}, picture '{data.screenshot}', format v{data.formatVersion}");
            }
            else if (damaged)
            {
                Debug.Log($"Slot {slot}: DAMAGED");
            }
        }
        SaveData newest = FindNewest();
        Debug.Log($"SaveManager: {used} slot(s) used, first free slot {FindFreeSlot()}, newest {(newest != null ? newest.slot.ToString() : "-")}, " +
            $"current slot {CurrentSlot}. Folder: {SaveFileStore.Folder}");
    }

    [ContextMenu("Test: Rename slot 1 to 'Test run'")]
    private void TestRenameSlot1() => Debug.Log("Rename slot 1: " + Rename(1, "Test run"));

    [ContextMenu("Test: Delete slot 1")]
    private void TestDeleteSlot1() => Debug.Log("Delete slot 1: " + Delete(1));

    [ContextMenu("Test: Log playtime")]
    private void TestLogPlaytime() =>
        Debug.Log($"Playtime {SaveData.FormatPlaytime(playtime.Seconds)} ({playtime.Seconds:0.0} s), counting now: {PlaytimeTracker.IsCounting}");

#if UNITY_EDITOR
    [ContextMenu("Test: Open save folder")]
    private void TestOpenFolder()
    {
        System.IO.Directory.CreateDirectory(SaveFileStore.Folder);
        UnityEditor.EditorUtility.RevealInFinder(SaveFileStore.Folder);
    }
#endif

    // Domain reload is off: no stale instance or listeners from the last Play session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        Saved = null;
        SlotsChanged = null;
    }
}
