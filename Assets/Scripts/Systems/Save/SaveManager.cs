using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The save game system. Lives on the persistent Systems object.
///
/// - 20 fixed slots (<see cref="SaveFileStore"/>). The game plays in one "current" slot: set by
///   New Game / Load, used by every save until another slot is loaded. Returning to the main
///   menu clears it.
/// - A save stores where to continue (level + checkpoint), the playtime, the time, a name and a
///   small UI-free picture (<see cref="ScreenshotCapture"/>), and the items (<see cref="ItemProgress"/>:
///   collected crystals, opened chests, held crystal, weapon). Loading starts the level fresh (enemies
///   and puzzles reset), puts the player at the saved checkpoint and restores the items.
/// - Autosaves when the player reaches a new checkpoint (<see cref="RespawnManager.CheckpointReached"/>)
///   and right after a new game starts.
/// - Playtime is counted here (<see cref="PlaytimeTracker"/>).
/// - A level can end in a memory cutscene (<see cref="PlayMemory"/>, <see cref="FinishMemory"/>): the cutscene
///   plays, then the game goes on to the next level (or the main menu) as if the level had just finished.
/// - On startup, saves in retired levels (<see cref="SceneNames.IsRetired"/>) are deleted.
/// </summary>
public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    /// <summary>Raised after a successful save.</summary>
    public static event Action<SaveData> Saved;

    /// <summary>Raised when any slot's content changed (saved, renamed, deleted).</summary>
    public static event Action SlotsChanged;

    [Header("Testing")]
    [Tooltip("Editor and development builds only: also allow saving in the test level.")]
    [SerializeField] private bool allowTestLevelSaves;

    private readonly PlaytimeTracker playtime = new PlaytimeTracker();
    private string currentName = "";
    private RespawnManager respawnManager;
    private SceneLoader subscribedLoader;
    private bool autosaveRequested;

    // What to do once the scene being loaded is ready (set by NewGame / Load).
    private string pendingScene;
    private string pendingCheckpointId;
    private List<string> pendingActivatedCheckpoints; // null = none (new game, next level)
    private string pendingSaveReason; // null = don't save on arrival

    // A memory cutscene is playing: the level it ended, and the items carried on to the next level.
    private string memoryFromLevel;
    private ItemProgress.State memoryItems;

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
            if (!HasCurrentSlot || !IsSaveableScene(SceneLoader.ActiveSceneName))
            {
                return false;
            }
            SceneLoader loader = SceneLoader.Instance;
            return loader == null || !loader.IsLoading;
        }
    }

    /// <summary>True if loading is possible right now (no other load running).</summary>
    public bool CanLoad => SceneLoader.Instance != null && !SceneLoader.Instance.IsLoading;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("SaveManager: a second instance was found and removed.");
            Destroy(this);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
        DeleteRetiredSaves();
    }

    private void Start()
    {
        subscribedLoader = SceneLoader.Instance;
        if (subscribedLoader != null)
        {
            subscribedLoader.SceneReady += OnSceneReady;
        }
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (subscribedLoader != null)
        {
            subscribedLoader.SceneReady -= OnSceneReady;
        }
        SetRespawnManager(null);
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        playtime.Tick();
    }

    // Checkpoints are touched in physics callbacks; save once the frame is complete.
    private void LateUpdate()
    {
        if (autosaveRequested)
        {
            autosaveRequested = false;
            SaveNow("checkpoint");
        }
    }

    private bool IsSaveableScene(string sceneName)
    {
        if (SceneNames.IsSaveable(sceneName))
        {
            return true;
        }
        return allowTestLevelSaves && (Application.isEditor || Debug.isDebugBuild) && sceneName == SceneNames.TestLevel;
    }

    // ------------------------------------------------------------------ Loading

    /// <summary>
    /// Starts a new game in <paramref name="slot"/> (0 = the first free slot; an existing save
    /// there is overwritten). Loads the first level and saves right after arriving.
    /// Returns false if no slot is free or a load is already running.
    /// </summary>
    public bool NewGame(string name, int slot = 0)
    {
        if (!CanLoad)
        {
            return false;
        }
        if (slot == 0)
        {
            slot = FindFreeSlot();
        }
        if (!SaveFileStore.IsValidSlot(slot))
        {
            Debug.LogWarning("SaveManager: no free save slot for a new game.");
            return false;
        }
        CurrentSlot = slot;
        currentName = CleanName(name);
        playtime.Reset(0d);
        BeginLoad(SceneNames.FirstLevel, "", "new game", new ItemProgress.State());
        return true;
    }

    /// <summary>Loads a slot: its level from the start, player at the saved checkpoint, its playtime.</summary>
    public bool Load(int slot) => LoadSlot(slot, keepPlaytime: false);

    /// <summary>
    /// Reload checkpoint: loads the current slot's last save again, but playtime keeps running.
    /// Without a save (e.g. Play pressed directly in a level) it restarts the level.
    /// </summary>
    public bool ReloadCurrent()
    {
        if (HasCurrentSlot && SaveFileStore.Exists(CurrentSlot))
        {
            return LoadSlot(CurrentSlot, keepPlaytime: true);
        }
        if (!CanLoad)
        {
            return false;
        }
        SceneLoader.Instance.ReloadActive();
        return true;
    }

    /// <summary>Continue: loads the most recently saved slot. False if there is none.</summary>
    public bool ContinueNewest()
    {
        SaveData newest = FindNewest();
        return newest != null && Load(newest.slot);
    }

    /// <summary>
    /// The current level is finished (<see cref="LevelExit"/>). Goes straight to the next level and saves
    /// at its start once it has loaded. After the last level: saves where the player finished and
    /// returns to the main menu. Without a slot (Play pressed in a level) it only changes scene.
    /// </summary>
    public bool FinishLevel()
    {
        if (!CanLoad)
        {
            return false;
        }
        string current = SceneLoader.ActiveSceneName;
        bool saving = HasCurrentSlot && IsSaveableScene(current);
        string next = SceneNames.NextLevel(current);
        if (next != null)
        {
            Debug.Log($"SaveManager: '{current}' finished, continuing with '{next}'.");
            // the held crystal, weapon, pickups and chests carry over into the next level
            BeginLoad(next, "", saving ? "level start" : null, ItemProgress.Instance != null ? ItemProgress.Instance.Capture() : null);
            return true;
        }

        Debug.Log($"SaveManager: '{current}' finished; it was the last level, back to the main menu.");
        if (saving)
        {
            Save("level finished");
        }
        autosaveRequested = false;
        SceneLoader.Instance.Load(SceneNames.MainMenu);
        return true;
    }

    /// <summary>
    /// The current level ends in a memory cutscene (<see cref="LevelExit"/> with a Memory Scene). Loads the
    /// cutscene; <see cref="FinishMemory"/> then continues like <see cref="FinishLevel"/>: the next level
    /// (saved at its start, items carried over) or, after the last level, the main menu. After the last level
    /// the game is saved here, before the cutscene, since the cutscene itself can't be saved.
    /// </summary>
    public bool PlayMemory(string memoryScene)
    {
        if (!CanLoad)
        {
            return false;
        }
        if (!Application.CanStreamedLevelBeLoaded(memoryScene))
        {
            Debug.LogError($"SaveManager: memory scene '{memoryScene}' isn't in Build Settings; the level ends without it.");
            return FinishLevel();
        }

        string current = SceneLoader.ActiveSceneName;
        bool saving = HasCurrentSlot && IsSaveableScene(current);
        if (saving && SceneNames.NextLevel(current) == null)
        {
            Save("level finished");
        }
        autosaveRequested = false;

        Debug.Log($"SaveManager: '{current}' finished, playing the memory '{memoryScene}'.");
        memoryFromLevel = current;
        memoryItems = ItemProgress.Instance != null ? ItemProgress.Instance.Capture() : null;
        SceneLoader.Instance.Load(memoryScene);
        return true;
    }

    /// <summary>The memory cutscene is over (or skipped): on to the level after the one that ended, or the main menu.</summary>
    public bool FinishMemory()
    {
        if (!CanLoad)
        {
            return false;
        }
        string from = memoryFromLevel;
        ItemProgress.State items = memoryItems;
        memoryFromLevel = null;
        memoryItems = null;

        string next = from != null ? SceneNames.NextLevel(from) : null;
        if (next != null)
        {
            Debug.Log($"SaveManager: memory over, continuing with '{next}'.");
            BeginLoad(next, "", HasCurrentSlot ? "level start" : null, items);
            return true;
        }

        Debug.Log("SaveManager: memory over; it followed the last level, back to the main menu.");
        SceneLoader.Instance.Load(SceneNames.MainMenu);
        return true;
    }

    // Saves in levels the player can no longer reach would load a scene that isn't in the build: remove them.
    private static void DeleteRetiredSaves()
    {
        var deleted = new List<string>();
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            if (!SaveFileStore.TryRead(slot, out SaveData data, out _) || data == null || !SceneNames.IsRetired(data.scene))
            {
                continue;
            }
            if (SaveFileStore.Delete(slot))
            {
                deleted.Add($"slot {slot} ('{data.DisplayTitle}', {data.scene})");
            }
        }
        if (deleted.Count > 0)
        {
            Debug.Log($"SaveManager: deleted {deleted.Count} save(s) from removed levels: {string.Join(", ", deleted)}.");
            SlotsChanged?.Invoke();
        }
    }

    private bool LoadSlot(int slot, bool keepPlaytime)
    {
        if (!CanLoad)
        {
            return false;
        }
        SaveData data = Read(slot);
        if (data == null)
        {
            Debug.LogWarning($"SaveManager: slot {slot} is empty or damaged; nothing loaded.");
            return false;
        }
        if (!Application.CanStreamedLevelBeLoaded(data.scene))
        {
            Debug.LogError($"SaveManager: slot {slot} points to scene '{data.scene}', which isn't in Build Settings.");
            return false;
        }
        CurrentSlot = slot;
        currentName = data.name;
        if (!keepPlaytime)
        {
            playtime.Reset(data.playtimeSeconds);
        }
        BeginLoad(data.scene, data.checkpointId, null, ItemProgress.FromSave(data), data.activatedCheckpoints);
        return true;
    }

    private void BeginLoad(string sceneName, string checkpointId, string saveOnArrival, ItemProgress.State items,
        List<string> activatedCheckpoints = null)
    {
        if (ItemProgress.Instance != null)
        {
            ItemProgress.Instance.BeginLoad(items);
        }
        pendingScene = sceneName;
        pendingCheckpointId = checkpointId ?? "";
        pendingActivatedCheckpoints = activatedCheckpoints != null ? new List<string>(activatedCheckpoints) : null;
        pendingSaveReason = saveOnArrival;
        autosaveRequested = false;
        SceneLoader.Instance.Load(sceneName);
    }

    // A new scene: find its player (RespawnManager) for checkpoint autosaves.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetRespawnManager(FindAnyObjectByType<RespawnManager>());
        autosaveRequested = false;

        if (scene.name == SceneNames.MainMenu)
        {
            // Back in the menu: no game is running any more.
            CurrentSlot = 0;
            memoryFromLevel = null;
            memoryItems = null;
            currentName = "";
            playtime.Reset(0d);
        }
    }

    // Still covered by the loading screen: put the player at the saved checkpoint.
    private void OnSceneReady(string sceneName)
    {
        if (pendingScene == null)
        {
            return;
        }
        string checkpointId = pendingCheckpointId;
        List<string> activatedCheckpoints = pendingActivatedCheckpoints;
        string saveReason = pendingSaveReason;
        bool matches = sceneName == pendingScene;
        pendingScene = null;
        pendingCheckpointId = null;
        pendingActivatedCheckpoints = null;
        pendingSaveReason = null;
        if (!matches)
        {
            return;
        }

        // Checkpoints reached before the save: lanterns lit at once, no sound (the current one is
        // lit by PlaceAtCheckpoint below, which also covers old saves without the list).
        if (activatedCheckpoints != null && respawnManager != null)
        {
            foreach (string id in activatedCheckpoints)
            {
                Checkpoint reached = string.IsNullOrEmpty(id) ? null : FindCheckpoint(id);
                if (reached != null)
                {
                    respawnManager.RestoreActivated(reached);
                }
            }
        }

        if (!string.IsNullOrEmpty(checkpointId))
        {
            Checkpoint checkpoint = FindCheckpoint(checkpointId);
            if (checkpoint == null)
            {
                Debug.LogWarning($"SaveManager: checkpoint '{checkpointId}' not found in '{sceneName}'; starting at the level start.");
            }
            else if (respawnManager == null)
            {
                Debug.LogWarning($"SaveManager: '{sceneName}' has no RespawnManager; can't place the player at '{checkpointId}'.");
            }
            else
            {
                respawnManager.PlaceAtCheckpoint(checkpoint);
                Debug.Log($"SaveManager: player placed at checkpoint '{checkpointId}'.");
            }
        }

        // after PlayerItemsSetup (sceneLoaded): a saved weapon replaces the start weapon
        if (ItemProgress.Instance != null)
        {
            ItemProgress.Instance.ApplyToScene();
        }

        if (saveReason != null)
        {
            StartCoroutine(SaveNextFrame(saveReason));
        }
    }

    // One frame later the camera has cut to the player, so the picture shows the right spot.
    // The loading screen still covers the scene, but it never appears in the picture.
    private IEnumerator SaveNextFrame(string reason)
    {
        yield return null;
        if (HasCurrentSlot && IsSaveableScene(SceneLoader.ActiveSceneName))
        {
            Save(reason);
        }
    }

    private static Checkpoint FindCheckpoint(string id)
    {
        foreach (Checkpoint checkpoint in FindObjectsByType<Checkpoint>())
        {
            if (checkpoint.Id == id)
            {
                return checkpoint;
            }
        }
        return null;
    }

    private void SetRespawnManager(RespawnManager manager)
    {
        if (respawnManager != null)
        {
            respawnManager.CheckpointReached -= OnCheckpointReached;
        }
        respawnManager = manager;
        if (respawnManager != null)
        {
            respawnManager.CheckpointReached += OnCheckpointReached;
        }
    }

    private void OnCheckpointReached(Checkpoint checkpoint)
    {
        autosaveRequested = true;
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
        return Save(reason);
    }

    // Writes the current state into the current slot (callers check that saving is allowed).
    private bool Save(string reason)
    {
        Checkpoint checkpoint = respawnManager != null ? respawnManager.CurrentCheckpoint : null;
        var data = new SaveData
        {
            slot = CurrentSlot,
            name = currentName,
            scene = SceneLoader.ActiveSceneName,
            checkpointId = checkpoint != null ? checkpoint.Id : "",
            activatedCheckpoints = respawnManager != null ? respawnManager.ActivatedCheckpointIds() : new List<string>(),
            playtimeSeconds = playtime.Seconds,
            savedAtUtc = DateTime.UtcNow.ToString("o"),
            gameVersion = Application.version,
        };
        if (ItemProgress.Instance != null)
        {
            ItemProgress.Instance.WriteTo(data);
        }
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

    /// <summary>Longest save name.</summary>
    public const int MaxNameLength = 32;

    /// <summary>Trimmed, at most <see cref="MaxNameLength"/> characters, no line breaks.</summary>
    public static string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "";
        }
        string clean = name.Replace('\n', ' ').Replace('\r', ' ').Trim();
        return clean.Length > MaxNameLength ? clean.Substring(0, MaxNameLength).TrimEnd() : clean;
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

    [ContextMenu("Test: Load slot 1")]
    private void TestLoadSlot1() => Debug.Log("Load slot 1: " + Load(1));

    [ContextMenu("Test: New game in the next free slot")]
    private void TestNewGame() => Debug.Log("New game: " + NewGame(""));

    [ContextMenu("Test: Reload checkpoint (current slot)")]
    private void TestReloadCurrent() => Debug.Log("Reload checkpoint: " + ReloadCurrent());

    [ContextMenu("Test: Continue (newest save)")]
    private void TestContinue() => Debug.Log("Continue: " + ContinueNewest());

    [ContextMenu("Test: Finish level (as if a LevelExit was reached)")]
    private void TestFinishLevel() => Debug.Log("Finish level: " + FinishLevel());

    [ContextMenu("Test: Log current checkpoint")]
    private void TestLogCheckpoint()
    {
        Checkpoint checkpoint = respawnManager != null ? respawnManager.CurrentCheckpoint : null;
        Debug.Log($"RespawnManager: {(respawnManager != null ? respawnManager.name : "none")}, checkpoint: " +
            $"{(checkpoint != null ? "'" + checkpoint.Id + "'" : "none (level start)")}, current slot {CurrentSlot}");
    }

    [ContextMenu("Test: Fill all empty slots (copies of the newest save)")]
    private void TestFillEmptySlots()
    {
        SaveData newest = FindNewest();
        if (newest == null)
        {
            Debug.Log("Fill empty slots: make one save first.");
            return;
        }
        byte[] picture = ReadPictureBytes(newest.slot);
        int filled = 0;
        for (int slot = 1; slot <= SaveFileStore.SlotCount; slot++)
        {
            if (SaveFileStore.Exists(slot))
            {
                continue;
            }
            SaveData copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(newest));
            copy.slot = slot;
            copy.name = "Filler " + slot.ToString("00");
            // Older than the real save, so Continue still picks the real one.
            copy.savedAtUtc = DateTime.UtcNow.AddDays(-1).AddMinutes(slot).ToString("o");
            if (SaveFileStore.Write(copy, picture))
            {
                filled++;
            }
        }
        SlotsChanged?.Invoke();
        Debug.Log($"Fill empty slots: {filled} filler saves written.");
    }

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
