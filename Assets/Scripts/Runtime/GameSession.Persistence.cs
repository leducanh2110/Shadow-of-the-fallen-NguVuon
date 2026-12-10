using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class GameSession
{
    [SerializeField] private WorldPickup worldPickup;
    private static int launchSlot = -1;
    private static DungeonSave launchSave;
    private int slot = -1;
    private bool retrying, guardianSave;
    private float elapsed;
    private int pauseFrame = -1;
    private string lastCheckpoint;
    private SaveCheckpoint[] checkpoints = Array.Empty<SaveCheckpoint>();
    private BossEncounter levelBoss;
    private PlayerCombat combat;
    public bool Paused { get; private set; }
    public int Slot => slot;
    public float Playtime => elapsed;
    public int GuardiansDefeated => ((flags & 2) != 0 ? 1 : 0) + ((flags & 4) != 0 ? 1 : 0);
    public int CurrentGold => player != null ? player.Gold : 0;
    internal PlayerInventory CurrentInventory => player;
    internal string DungeonName { get; private set; }
    public bool IntroLocked => introLocked;
    public string SaveNotice { get; private set; }
    public float SaveNoticeUntil { get; private set; }

    public static void SelectLaunch(int selected, DungeonSave record) { launchSlot = selected; launchSave = record; RunContext.Queue(RunContext.Adventure(selected,record)); }

    public static void SelectAdventureDifficulty(int selected,DungeonSave record,string difficulty)
    { SelectLaunch(selected,record);RunContext.Queue(RunContext.Pending.WithDifficulty(record!=null?DifficultyRules.Normalize(record.difficulty):difficulty)); }

    public void SetPaused(bool value)
    {
        if (loading || outcome != 0 || introLocked) return;
        Paused = value;
        pauseFrame = Time.frameCount;
        Time.timeScale = value ? 0 : 1;
    }

    public void Retry()
    {
        if(!IsAdventure)
        {
            if(loading || Context==null)return;
            int seed=unchecked(Environment.TickCount ^ Time.frameCount);
            if(Mode==GameModeId.BossRush)SelectBossRushDifficulty(Context.StartingWeapon,seed,Context.DifficultyId);
            else if(Mode==GameModeId.Survival)SelectSurvivalDifficulty(Context.StartingWeapon,seed,Context.DifficultyId);
            else return;
            StartCoroutine(Load("ForgottenPrison",null));return;
        }
        if (loading || entry == null || IsVictory) return;
        retrying = true;
        StartCoroutine(Load(SceneManager.GetActiveScene().name, entry));
    }

    public void ReturnToTitle()
    {
        if (!loading) StartCoroutine(Load("MainMenu", null));
    }

    public bool LoadCheckpoint()
    {
        if (!IsAdventure || loading || slot < 0 || SaveSlots.Read(slot, items, out var file) == SaveSlots.Status.Invalid || file == null)
            return false;
        SelectLaunch(slot, file);
        StartCoroutine(Load(file.scene, file.run));
        return true;
    }

    public void QueueGuardianSave() { if(IsAdventure)guardianSave = true; }

    private bool Safe()
    {
        if (!IsAdventure || health == null || health.IsDead || loading || outcome != 0 || introLocked ||
            combat == null || !combat.IsFree) return false;
        if (levelBoss != null && levelBoss.Active && !levelBoss.Completed) return false;
        foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            if (enemy.CurrentState != EnemyBrain.State.Dead && Vector2.Distance(enemy.transform.position, player.transform.position) < 4.5f) return false;
        return true;
    }

    private SaveCheckpoint Nearby()
    {
        if (player == null) return null;
        foreach (var checkpoint in checkpoints)
            if (((Vector2)checkpoint.transform.position - (Vector2)player.transform.position).sqrMagnitude <= 2.25f &&
                (checkpoint.Id != "guardian" || levelBoss != null && levelBoss.Completed))
                return checkpoint;
        return null;
    }

    public bool SaveManually()
    {
        if (!IsAdventure || slot < 0 || !Safe() || Nearby() is not SaveCheckpoint checkpoint) return false;
        return WriteCheckpoint(checkpoint.Id, false);
    }

    private float nextCheck;
    private void TickPersistence()
    {
        if (!IsAdventure || player == null || BlocksWorld || Time.timeScale == 0) return;
        elapsed += Time.deltaTime;
        if (slot < 0 || Time.time < nextCheck) return;
        nextCheck = Time.time + 0.35f;
        if (guardianSave && Safe())
        {
            guardianSave = !WriteCheckpoint("guardian", false);
            return;
        }
        var checkpoint = Nearby();
        if (checkpoint != null && checkpoint.Id == "shrine" && checkpoint.Id != lastCheckpoint && Safe())
            WriteCheckpoint(checkpoint.Id, false);
    }

    private bool WriteCheckpoint(string id, bool completed, bool newRun = false)
    {
        if (!IsAdventure || slot < 0 || player == null || health.IsDead) return false;
        var record = new DungeonSave { version = SaveSlots.Version, difficulty = Context?.DifficultyId ?? "normal", scene = SceneManager.GetActiveScene().name, checkpoint = id,
            timestamp = DateTimeOffset.UtcNow.ToString("O"), run = Capture(), entry = entry, world = CaptureWorld(),
            seconds = elapsed, completed = completed };
        bool written = newRun ? SaveSlots.WriteNewRun(slot, record, items) : SaveSlots.Write(slot, record, items);
        if (written)
        {
            lastCheckpoint = id;
            PresentationFx.Cue(PresentationLibrary.Current?.saved, player.transform.position, 0.25f);
        }
        SaveNotice = written ? "CHECKPOINT SAVED" : "SAVE UNAVAILABLE";
        SaveNoticeUntil = Time.unscaledTime + 2.6f;
        return written;
    }

    private static DungeonRecord CaptureWorld()
    {
        var cleared = new List<string>();
        foreach (var room in FindObjectsByType<DungeonRoom>(FindObjectsSortMode.None))
            if (room.IsClear) cleared.Add(room.RoomId);
        var defeated = new List<string>();
        var chests = new List<string>();
        var doors = new List<string>();
        foreach (var mark in FindObjectsByType<WorldSaveId>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mark.TryGetComponent<Health>(out var hp) && (mark.Removed || mark.gameObject.activeSelf && hp.IsDead)) defeated.Add(mark.Id);
            if (mark.TryGetComponent<TreasureChest>(out var chest) && chest.IsOpen) chests.Add(mark.Id);
            if (mark.TryGetComponent<LockedDungeonDoor>(out var door) && door.IsOpen) doors.Add(mark.Id);
        }
        var drops = new List<DungeonRecord.GroundItem>();
        foreach (var pickup in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
            if (pickup.Item != null && pickup.Quantity > 0)
                drops.Add(new DungeonRecord.GroundItem { id = pickup.Item.Id, count = pickup.Quantity, point = pickup.transform.position });
        var boss = FindFirstObjectByType<BossEncounter>();
        return new DungeonRecord { cleared = cleared.ToArray(), defeated = defeated.ToArray(), chests = chests.ToArray(),
            doors = doors.ToArray(), ground = drops.ToArray(), bossDefeated = boss != null && boss.Completed };
    }

    private void RestoreWorld(DungeonSave save)
    {
        if(!IsAdventure)return;
        var world = save.world;
        var cleared = new HashSet<string>(world.cleared);
        var defeated = new HashSet<string>(world.defeated);
        var chests = new HashSet<string>(world.chests);
        var doors = new HashSet<string>(world.doors);
        foreach (var mark in FindObjectsByType<WorldSaveId>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (defeated.Contains(mark.Id) && mark.GetComponent<Health>() != null) mark.Suppress();
            if (chests.Contains(mark.Id) && mark.TryGetComponent<TreasureChest>(out var chest)) chest.RestoreOpen();
            if (doors.Contains(mark.Id) && mark.TryGetComponent<LockedDungeonDoor>(out var door)) door.RestoreOpen();
        }
        foreach (var room in FindObjectsByType<DungeonRoom>(FindObjectsSortMode.None))
            if (cleared.Contains(room.RoomId)) room.RestoreClear();
        if (world.bossDefeated) levelBoss?.RestoreDefeated();
        foreach (var pickup in FindObjectsByType<WorldPickup>(FindObjectsSortMode.None))
        {
            pickup.gameObject.SetActive(false);
            Destroy(pickup.gameObject);
        }
        foreach (var drop in world.ground)
            Instantiate(worldPickup, drop.point, Quaternion.identity).Restore(items[drop.id], drop.count);
        foreach (var checkpoint in checkpoints)
        {
            if (checkpoint.Id != save.checkpoint) continue;
            var body = player.GetComponent<Rigidbody2D>();
            body.position = checkpoint.transform.position;
            player.transform.position = checkpoint.transform.position;
            break;
        }
        // Navigation builds in Start, after the restored gate colliders are removed.
        Physics2D.SyncTransforms();
    }
}
