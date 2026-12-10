using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class DungeonSave
{
    public int version;
    public string scene, checkpoint, timestamp;
    // Optional in schema v1; absent legacy fields mean Normal.
    public string difficulty;
    public RunSnapshot run, entry;
    public DungeonRecord world;
    public float seconds;
    public bool completed;
}

[Serializable]
public sealed class DungeonRecord
{
    public string[] cleared, defeated, chests, doors;
    public bool bossDefeated;
    public GroundItem[] ground;
    [Serializable] public struct GroundItem { public string id; public int count; public Vector2 point; }
}

public static class SaveSlots
{
    public const int Count = 3;
    public const int Version = 1;
    public enum Status { Empty, Ready, Recovered, Invalid }
    public static string Folder => Path.Combine(GameStorage.Root, "Saves");
    // QA can isolate filesystem checks from the player's three slots.
    public static string TestFolder { get; set; }
    private static string Root => TestFolder ?? Folder;
    private static string PathFor(int slot) => Path.Combine(Root, $"slot-{slot + 1}.json");

    public static Status Read(int slot, IReadOnlyDictionary<string, ItemDefinition> catalog, out DungeonSave save)
    {
        save = null;
        if (!RunContext.AdventureAllowed || slot < 0 || slot >= Count) return Status.Invalid;
        string path = PathFor(slot);
        if (TryRead(path, catalog, out save)) return Status.Ready;
        if (TryRead(path + ".bak", catalog, out save)) return Status.Recovered;
        return File.Exists(path) || File.Exists(path + ".bak") ? Status.Invalid : Status.Empty;
    }

    private static bool TryRead(string path, IReadOnlyDictionary<string, ItemDefinition> catalog, out DungeonSave save)
    {
        save = null;
        try
        {
            if (!File.Exists(path) || new FileInfo(path).Length > 1024 * 1024) return false;
            var record = JsonUtility.FromJson<DungeonSave>(File.ReadAllText(path));
            if (!Valid(record, catalog)) return false;
            save = record;
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        { return false; }
    }

    public static bool Write(int slot, DungeonSave save, IReadOnlyDictionary<string, ItemDefinition> catalog) =>
        Write(slot, save, catalog, false);

    public static bool WriteNewRun(int slot, DungeonSave save, IReadOnlyDictionary<string, ItemDefinition> catalog) =>
        Write(slot, save, catalog, true);

    private static bool Write(int slot, DungeonSave save, IReadOnlyDictionary<string, ItemDefinition> catalog, bool newRun)
    {
        if (!RunContext.AdventureAllowed || slot < 0 || slot >= Count || !Valid(save, catalog)) return false;
        string path = PathFor(slot), pending = path + ".tmp";
        string backupPath = path + ".bak", retired = path + ".retired";
        bool detached = false;
        try
        {
            Directory.CreateDirectory(Root);
            using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(save, true));
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            // A confirmed New Game must never recover the previous run's backup.
            if (newRun && File.Exists(backupPath))
            {
                File.Delete(retired);
                File.Move(backupPath, retired);
                detached = true;
            }
            if (File.Exists(path))
            {
                // Keep a known-good backup if the primary was already damaged.
                string backup = !newRun && TryRead(path, catalog, out _) ? backupPath : null;
                File.Replace(pending, path, backup);
            }
            else File.Move(pending, path);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
        {
            if (detached)
            {
                try { File.Move(retired, backupPath); }
                catch (Exception rollback) when (rollback is IOException || rollback is UnauthorizedAccessException)
                { Debug.LogWarning("A save backup could not be restored automatically. Its retired copy is still on disk."); }
            }
            return false;
        }
        if (detached)
        {
            try { File.Delete(retired); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Debug.LogWarning("The new run was saved. The previous run's retired backup is still on disk."); }
        }
        return true;
    }

    public static bool Delete(int slot)
    {
        if (!RunContext.AdventureAllowed || slot < 0 || slot >= Count) return false;
        string path = PathFor(slot);
        try
        {
            File.Delete(path + ".tmp");
            File.Delete(path + ".retired");
            File.Delete(path + ".bak");
            File.Delete(path);
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
    }

    private static bool Valid(DungeonSave save, IReadOnlyDictionary<string, ItemDefinition> catalog)
    {
        if (save == null || !string.IsNullOrEmpty(save.difficulty) && !DifficultyRules.Valid(save.difficulty) || save.version != Version || save.run == null || save.world == null ||
            !DateTimeOffset.TryParse(save.timestamp, out _) ||
            float.IsNaN(save.seconds) || float.IsInfinity(save.seconds) || save.seconds < 0 || save.seconds > 31536000)
            return false;
        int level = save.scene == "ForgottenPrison" ? 0 : save.scene == "CursedCrypt" ? 1 : save.scene == "ShadowFortress" ? 2 : -1;
        if (level < 0 || (save.checkpoint != "arrival" && save.checkpoint != "shrine" && save.checkpoint != "guardian") ||
            save.checkpoint == "guardian" && (level == 0 || !save.world.bossDefeated) ||
            save.world.bossDefeated && level == 0 ||
            save.completed && (level != 2 || !save.world.bossDefeated)) return false;
        int entryFlags = (1 << level) - 1;
        if (!ValidRun(save.run, catalog, entryFlags + (save.completed ? 4 : 0)) ||
            !ValidRun(save.entry, catalog, entryFlags)) return false;
        var world = save.world;
        if (world.ground == null || world.ground.Length > 256 ||
            !ValidIds(world.cleared) || !ValidIds(world.defeated) || !ValidIds(world.chests) || !ValidIds(world.doors)) return false;
        foreach (var drop in world.ground)
            if (string.IsNullOrEmpty(drop.id) || !catalog.ContainsKey(drop.id) || drop.count < 1 || drop.count > 1000000 ||
                !(drop.point.x >= 0 && drop.point.x < 64 && drop.point.y >= 0 && drop.point.y < 51)) return false;
        return true;
    }

    private static bool ValidRun(RunSnapshot run, IReadOnlyDictionary<string, ItemDefinition> catalog, int flags)
    {
        if (run == null || run.slots == null || run.slots.Length != PlayerInventory.Capacity || run.gold < 0 ||
            run.flags != flags) return false;
        foreach (var slot in run.slots)
        {
            if (string.IsNullOrEmpty(slot.id)) { if (slot.quantity != 0) return false; continue; }
            if (!catalog.TryGetValue(slot.id, out var item) || item.Category == ItemCategory.Currency ||
                slot.quantity < 1 || slot.quantity > item.StackLimit) return false;
        }
        bool Equipped(int index, ItemCategory category) => index == -1 || index >= 0 && index < run.slots.Length &&
            !string.IsNullOrEmpty(run.slots[index].id) && catalog.TryGetValue(run.slots[index].id, out var equipped) && equipped.Category == category;
        if (!Equipped(run.weaponSlot, ItemCategory.Weapon) || !Equipped(run.accessorySlot, ItemCategory.Accessory)) return false;
        int maximum = 100 + (run.accessorySlot < 0 ? 0 : catalog[run.slots[run.accessorySlot].id].BonusHealth);
        return run.maximum == maximum && run.hp >= 1 && run.hp <= maximum;
    }

    private static bool ValidIds(string[] ids)
    {
        if (ids == null || ids.Length > 128) return false;
        var seen = new HashSet<string>();
        foreach (string id in ids) if (string.IsNullOrEmpty(id) || id.Length > 100 || !seen.Add(id)) return false;
        return true;
    }
}
