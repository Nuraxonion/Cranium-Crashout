using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Reads and writes the save slots: Application.persistentDataPath/Saves/slot_01.json + slot_01.jpg
/// (on Windows: %USERPROFILE%\AppData\LocalLow\&lt;Company&gt;\&lt;Product&gt;\Saves).
///
/// Crash-safe: every file is written to "name.tmp" first and then swapped in. The previous JSON is
/// kept as "slot_01.json.bak" and used if the main file can't be read. The picture is written
/// before the JSON, so a JSON file never points at a missing picture.
/// </summary>
public static class SaveFileStore
{
    public const int SlotCount = 20;

    const string FolderName = "Saves";
    const string TempSuffix = ".tmp";
    const string BackupSuffix = ".bak";

    public static string Folder => Path.Combine(Application.persistentDataPath, FolderName);

    public static bool IsValidSlot(int slot) => slot >= 1 && slot <= SlotCount;

    public static string JsonPath(int slot) => Path.Combine(Folder, $"slot_{slot:00}.json");

    public static string ScreenshotFileName(int slot) => $"slot_{slot:00}.jpg";

    public static string ScreenshotPath(int slot) => Path.Combine(Folder, ScreenshotFileName(slot));

    /// <summary>True if the slot has a save file (readable or not).</summary>
    public static bool Exists(int slot) => IsValidSlot(slot) && (File.Exists(JsonPath(slot)) || File.Exists(JsonPath(slot) + BackupSuffix));

    /// <summary>
    /// Reads a slot. Returns false for an empty slot; <paramref name="damaged"/> is true if a file
    /// exists but neither it nor its backup could be read.
    /// </summary>
    public static bool TryRead(int slot, out SaveData data, out bool damaged)
    {
        data = null;
        damaged = false;
        if (!IsValidSlot(slot))
        {
            return false;
        }
        string path = JsonPath(slot);
        bool mainExists = File.Exists(path);
        bool backupExists = File.Exists(path + BackupSuffix);
        if (!mainExists && !backupExists)
        {
            return false;
        }

        if (mainExists && TryParse(path, slot, out data))
        {
            return true;
        }
        if (backupExists && TryParse(path + BackupSuffix, slot, out data))
        {
            Debug.LogWarning($"SaveFileStore: slot {slot} couldn't be read; using its backup.");
            return true;
        }
        damaged = true;
        Debug.LogWarning($"SaveFileStore: slot {slot} is damaged and has no readable backup.");
        return false;
    }

    /// <summary>
    /// Writes the slot (data.slot). <paramref name="screenshotJpg"/> may be null (no picture).
    /// Returns false if writing failed; the previous save then stays as it was.
    /// </summary>
    public static bool Write(SaveData data, byte[] screenshotJpg)
    {
        if (data == null || !IsValidSlot(data.slot))
        {
            Debug.LogError("SaveFileStore: invalid save data or slot.");
            return false;
        }
        try
        {
            Directory.CreateDirectory(Folder);
            if (screenshotJpg != null && screenshotJpg.Length > 0)
            {
                WriteAtomic(ScreenshotPath(data.slot), screenshotJpg, keepBackup: false);
                data.screenshot = ScreenshotFileName(data.slot);
            }
            else
            {
                DeleteIfExists(ScreenshotPath(data.slot));
                data.screenshot = "";
            }
            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, prettyPrint: true));
            WriteAtomic(JsonPath(data.slot), json, keepBackup: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveFileStore: writing slot {data.slot} failed: {exception.Message}");
            return false;
        }
    }

    /// <summary>Removes every file of the slot.</summary>
    public static bool Delete(int slot)
    {
        if (!IsValidSlot(slot))
        {
            return false;
        }
        try
        {
            string json = JsonPath(slot);
            string picture = ScreenshotPath(slot);
            foreach (string path in new[] { json, json + BackupSuffix, json + TempSuffix, picture, picture + TempSuffix })
            {
                DeleteIfExists(path);
            }
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogError($"SaveFileStore: deleting slot {slot} failed: {exception.Message}");
            return false;
        }
    }

    /// <summary>The slot's screenshot as a new texture (destroy it when done), or null.</summary>
    public static Texture2D LoadScreenshot(int slot)
    {
        string path = IsValidSlot(slot) ? ScreenshotPath(slot) : null;
        if (path == null || !File.Exists(path))
        {
            return null;
        }
        try
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (texture.LoadImage(File.ReadAllBytes(path)))
            {
                texture.name = Path.GetFileName(path);
                return texture;
            }
            UnityEngine.Object.Destroy(texture);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Debug.LogWarning($"SaveFileStore: reading the picture of slot {slot} failed: {exception.Message}");
        }
        return null;
    }

    private static bool TryParse(string path, int slot, out SaveData data)
    {
        data = null;
        try
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            data = JsonUtility.FromJson<SaveData>(text);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
        {
            Debug.LogWarning($"SaveFileStore: '{Path.GetFileName(path)}' couldn't be read: {exception.Message}");
            return false;
        }
        if (data == null || string.IsNullOrEmpty(data.scene))
        {
            data = null;
            return false;
        }
        // The file name decides the slot, even if the content says otherwise.
        data.slot = slot;
        return true;
    }

    // tmp file (flushed to disk) → swap in. File.Replace keeps the old file as .bak.
    private static void WriteAtomic(string path, byte[] bytes, bool keepBackup)
    {
        string temp = path + TempSuffix;
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(flushToDisk: true);
        }

        if (!File.Exists(path))
        {
            File.Move(temp, path);
            return;
        }
        try
        {
            File.Replace(temp, path, keepBackup ? path + BackupSuffix : null, ignoreMetadataErrors: true);
        }
        catch (PlatformNotSupportedException)
        {
            // Fallback for platforms without File.Replace: still never leaves a half-written file.
            if (keepBackup)
            {
                File.Copy(path, path + BackupSuffix, overwrite: true);
            }
            File.Delete(path);
            File.Move(temp, path);
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }
}
