using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class GameSession
{
    public RunContext Context { get; private set; }
    public GameModeId Mode => Context?.Mode ?? GameModeId.Adventure;
    public bool IsAdventure => Mode==GameModeId.Adventure && RunContext.AdventureAllowed;
    public SurvivalSession Survival { get; private set; }
    public BossRushSession BossRush { get; private set; }
    public static void SelectBossRush(string weapon,int seed)
    {launchSlot=-1;launchSave=null;RunContext.Queue(RunContext.BossRush(weapon,seed));}
    public static void SelectSurvival(string weapon,int seed)
    {
        launchSlot=-1;launchSave=null;RunContext.Queue(RunContext.Survival(weapon,seed));
    }
    public static void SelectBossRushDifficulty(string weapon,int seed,string difficulty)
    { SelectBossRush(weapon,seed);RunContext.Queue(RunContext.Pending.WithDifficulty(difficulty)); }
    public static void SelectSurvivalDifficulty(string weapon,int seed,string difficulty)
    { SelectSurvival(weapon,seed);RunContext.Queue(RunContext.Pending.WithDifficulty(difficulty)); }
    bool BindMode(Scene scene)
    {
        if(scene.name=="MainMenu") { RunContext.Clear();Context=null;Survival=null;BossRush=null;return false; }
        Context=RunContext.Consume();
        if(Mode==GameModeId.Adventure)return false;
        if(Mode!=GameModeId.Survival&&Mode!=GameModeId.BossRush)throw new InvalidOperationException("Unsupported game mode");
        launchSlot=-1;launchSave=null;slot=-1;pending=null;entry=null;flags=0;guardianSave=false;
        checkpoints=Array.Empty<SaveCheckpoint>();levelBoss=null;retrying=false;
        foreach(var root in scene.GetRootGameObjects())if(root!=gameObject)root.SetActive(false);
        var prefab=Resources.Load<GameObject>(Mode==GameModeId.BossRush?"BossRushArena":"SurvivalArena");
        if(prefab==null)throw new InvalidOperationException("Survival arena is not installed");
        var arena=Instantiate(prefab);arena.SetActive(true);RunMenus.EnsureEvents();
        foreach(var map in arena.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapCollider2D>())map.ProcessTilemapChanges();
        foreach(var collider in arena.GetComponentsInChildren<CompositeCollider2D>())collider.GenerateGeometry();
        Survival=arena.GetComponent<SurvivalSession>();BossRush=arena.GetComponent<BossRushSession>();
        player=arena.GetComponentInChildren<PlayerInventory>();health=player.GetComponent<Health>();
        combat=player.GetComponent<PlayerCombat>();DungeonName=Mode==GameModeId.BossRush?"The Last Vigil":"The Forsaken Arena";
        if(Mode==GameModeId.BossRush)BossRush.Initialize(Context,player,this);
        else Survival.Initialize(Context,player,this);
        health.Died+=OnDeath;
        return true;
    }
    public void SuppressWorldFrame(){pauseFrame=Time.frameCount;}
    void CleanupMode()
    {
        if(Survival!=null)Survival.Cleanup();
        if(BossRush!=null)BossRush.Cleanup();
    }
}
