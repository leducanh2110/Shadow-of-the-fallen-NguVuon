using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class SurvivalSession : MonoBehaviour
{
    public enum RunState { Preparation, Spawning, Combat, WaveCleared, RewardSelection, GameOver }
    [SerializeField] private SurvivalDefinition definition;
    [SerializeField] private ArenaNavigation navigation;
    [SerializeField] private ArenaNavigation guardianNavigation;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Rect arenaBounds=new Rect(2,2,24,16);
    [SerializeField] private BossHud bossHud;
    [SerializeField] private SurvivalRewardCatalog rewardCatalog;
    public SurvivalUpgrades Upgrades { get; private set; }
    readonly SurvivalReward[] offers=new SurvivalReward[3];
    readonly List<SurvivalReward> candidates=new List<SurvivalReward>(8);
    public System.Collections.Generic.IReadOnlyList<SurvivalReward> Offers=>offers;
    public RunState State { get; private set; }=RunState.Preparation;
    public RunContext Context { get; private set; }
    public PlayerInventory Inventory { get; private set; }
    public GameSession Session { get; private set; }
    public SurvivalDefinition Definition=>definition;
    public bool BlocksControl=>State==RunState.RewardSelection || State==RunState.GameOver || State==RunState.WaveCleared;
    public int Revision { get; private set; }
    public bool Initialized { get; private set; }
    public int Wave { get; private set; }
    public int CompletedWave { get; private set; }
    public int Score { get; private set; }
    public int Defeated { get; private set; }
    public float ActiveSeconds { get; private set; }
    public float Countdown=>Mathf.Max(0,remaining);
    public int PendingSpawns=>schedule.Count-cursor+pending.Count;
    public int RemainingEnemies=>actors.Count+PendingSpawns;
    public int LiveActors=>actors.Count;
    public int PeakActors { get; private set; }
    public BossBrain Guardian { get; private set; }
    public bool RecordSaved { get; private set; }
    public SurvivalRecordFile Records { get; private set; }
    public event Action Changed;
    readonly List<Spawn> schedule=new List<Spawn>(24);
    readonly List<Warning> pending=new List<Warning>(2);
    readonly Dictionary<Health,Actor> actors=new Dictionary<Health,Actor>(12);
    System.Random random;
    Health playerHealth;
    int cursor,requiredAlive;
    float remaining,untilSpawn;
    bool cleaned;
    struct Spawn { public int index; public bool elite,boss; }
    sealed class Warning { public Spawn spawn; public Vector2 point; public float left,total; public SpriteRenderer marker; }
    sealed class Actor { public Health health;public bool required;public int score;public Action death;public BossBrain boss; }
    static int Add(int a,int b)=>(int)Math.Min(int.MaxValue,(long)a+b);
    void Notify(){Revision++;Changed?.Invoke();}
    public void Initialize(RunContext context,PlayerInventory inventory,GameSession session)
    {
        Context=context;Inventory=inventory;Session=session;random=new System.Random(context.Seed);Initialized=true;cleaned=false;
        playerHealth=inventory.GetComponent<Health>();
        var slots=new ItemStack[PlayerInventory.Capacity];var items=session.ItemCatalog;
        slots[0]=new ItemStack(items[context.StartingWeapon],1);slots[1]=new ItemStack(items["health_potion"],2);
        inventory.Restore(new InventorySnapshot{slots=slots,weaponSlot=0,accessorySlot=-1});playerHealth.RestoreCurrent(100);
        Upgrades=inventory.gameObject.AddComponent<SurvivalUpgrades>();Upgrades.Initialize(inventory);Session.SuppressWorldFrame();
        BeginNextWave();
    }
    void BeginNextWave()
    {
        Wave=Add(Wave,1);BuildSchedule();State=RunState.Preparation;remaining=definition.preparation;untilSpawn=0;
        // Positioning is free; only active spawning/combat counts toward the record duration.
        Notify();
    }
    void BuildSchedule()
    {
        schedule.Clear();cursor=0;
        if(definition.GuardianWave(Wave)){schedule.Add(new Spawn{boss=true,index=(Wave/10-1)%definition.guardians.Length});return;}
        int budget=definition.Budget(Wave),count=0;
        for(int i=0;i<definition.enemies.Length;i++)
            if((long)Wave+DifficultyRules.Current.survivalUnlockAdvance>=definition.enemies[i].unlockWave && budget>=definition.enemies[i].cost)
            {schedule.Add(new Spawn{index=i});budget-=definition.enemies[i].cost;count++;}
        while(budget>0 && count<definition.maximumBudget)
        {
            int index=random.Next(definition.enemies.Length);var role=definition.enemies[index];
            if(role.unlockWave>(long)Wave+DifficultyRules.Current.survivalUnlockAdvance || role.cost>budget)
            {
                index=0;role=definition.enemies[0];if(role.cost>budget)break;
            }
            schedule.Add(new Spawn{index=index});budget-=role.cost;count++;
        }
        int elites=definition.EliteWave(Wave)?Math.Min(3,1+Wave/15):Wave>=25?Math.Min(2,Wave/25):0;
        if(Wave>=5)elites=Math.Min(3,elites+DifficultyRules.Current.additionalElites);
        for(int i=0;i<elites && i<schedule.Count;i++){int j=schedule.Count-1-i;var s=schedule[j];s.elite=true;schedule[j]=s;}
    }
    void Update()
    {
        if(!Initialized || Session.IsLoading || Session.Paused || Time.timeScale==0)return;
        float dt=Time.deltaTime;
        if(State==RunState.Spawning || State==RunState.Combat)ActiveSeconds+=dt;
        if(State==RunState.Preparation)
        {
            remaining-=dt;if(remaining<=0){State=RunState.Spawning;OnWaveStarted();Notify();}return;
        }
        if(State==RunState.WaveCleared)
        {
            remaining-=dt;if(remaining<=0)EnterRewards();return;
        }
        if(InventoryScreen.BlocksWorld)return;
        if(State!=RunState.Spawning && State!=RunState.Combat)return;
        for(int i=pending.Count-1;i>=0;i--)
        {
            var warning=pending[i];warning.left-=dt;
            Color color=new Color32(244,133,107,255);color.a=Mathf.Lerp(.3f,.85f,1-warning.left/warning.total);warning.marker.color=color;
            if(warning.left>0)continue;
            if(Safe(warning.point,warning.spawn.boss?1.25f:.45f,warning.spawn.boss?5.5f:4f,warning))
            {SpawnActor(warning.spawn,warning.point);Destroy(warning.marker.gameObject);pending.RemoveAt(i);}
            else if(ChoosePoint(warning.spawn.boss,warning,out var replacement))
            {warning.point=replacement;warning.left=warning.total;warning.marker.transform.position=PresentationFx.Snap(replacement);}
            else warning.left=.35f;
        }
        untilSpawn-=dt;
        int limit=definition.GuardianWave(Wave)?1:definition.Concurrent(Wave);
        if(cursor<schedule.Count && untilSpawn<=0)
        {
            int added=0;
            while(added<definition.maximumBatch && pending.Count<definition.maximumBatch && requiredAlive+pending.Count<limit && cursor<schedule.Count)
            {
                var spawn=schedule[cursor];if(!ChoosePoint(spawn.boss,null,out var point))break;
                float duration=spawn.boss?1.6f:definition.warningSeconds;
                var marker=new GameObject(spawn.boss?"Guardian arrival warning":"Enemy arrival warning").AddComponent<SpriteRenderer>();
                marker.transform.SetParent(transform);marker.transform.position=PresentationFx.Snap(point);marker.sprite=definition.warning;marker.sortingOrder=65;
                marker.transform.localScale=Vector3.one*((spawn.boss?3.1f:1.1f)/marker.sprite.bounds.size.x);
                pending.Add(new Warning{spawn=spawn,point=point,left=duration,total=duration,marker=marker});cursor++;added++;
            }
            untilSpawn=definition.Interval(Wave);Notify();
        }
        if(cursor==schedule.Count && pending.Count==0 && State==RunState.Spawning){State=RunState.Combat;Notify();}
        if(cursor==schedule.Count && pending.Count==0 && requiredAlive==0)ClearWave();
    }
    bool Safe(Vector2 point,float radius,float distance,Warning self)
    {
        if(Vector2.Distance(point,playerHealth.transform.position)<distance || Physics2D.OverlapCircle(point,radius,navigation.SolidWalls)!=null)return false;
        foreach(var pair in actors)if(pair.Key!=null&&!pair.Key.IsDead&&Vector2.Distance(point,pair.Key.transform.position)<radius+.8f)return false;
        foreach(var other in pending)if(other!=self&&Vector2.Distance(point,other.point)<radius+1f)return false;
        return true;
    }
    bool ChoosePoint(bool boss,Warning self,out Vector2 point)
    {
        int start=random.Next(spawnPoints.Length);
        for(int i=0;i<spawnPoints.Length;i++)
        {point=spawnPoints[(start+i)%spawnPoints.Length].position;if(Safe(point,boss?1.25f:.45f,boss?5.5f:4f,self))return true;}
        point=default;return false;
    }
    void SpawnActor(Spawn spawn,Vector2 point)
    {
        if(spawn.boss)
        {
            var boss=Instantiate(definition.guardians[spawn.index],point,Quaternion.identity,transform);Guardian=boss;
            boss.Prepare(playerHealth,guardianNavigation,arenaBounds,.35f,true);boss.Summoned+=TrackSummon;
            Track(boss.GetComponent<Health>(),true,spawn.index==0?250:400,boss);
            boss.Begin();bossHud.Track(boss);bossHud.Announce(boss.Profile.bossName,"GUARDIAN WAVE",1.2f);
        }
        else
        {
            var role=definition.enemies[spawn.index];var brain=Instantiate(role.prefab,point,Quaternion.identity,transform);
            var loot=brain.GetComponent<EnemyLoot>();if(loot!=null)loot.enabled=false;
            brain.Prepare(playerHealth,navigation,true);if(spawn.elite)brain.MakeElite(definition.eliteMark);
            Track(brain.GetComponent<Health>(),true,role.score*(spawn.elite?2:1),null);
        }
        Notify();
    }
    void TrackSummon(EnemyBrain add)
    {if(actors.Count>=definition.maximumConcurrent){Destroy(add.gameObject);return;}add.transform.SetParent(transform);add.Prepare(playerHealth,navigation,true);Track(add.GetComponent<Health>(),false,0,null);}
    void Track(Health hp,bool required,int score,BossBrain boss)
    {
        var actor=new Actor{health=hp,required=required,score=score,boss=boss};actor.death=()=>Defeat(actor);
        actors.Add(hp,actor);hp.Died+=actor.death;if(required)requiredAlive++;PeakActors=Mathf.Max(PeakActors,actors.Count);
    }
    void Defeat(Actor actor)
    {
        if(!Initialized || !actors.Remove(actor.health))return;
        actor.health.Died-=actor.death;
        if(actor.boss!=null)actor.boss.Summoned-=TrackSummon;
        if(actor.required){requiredAlive--;Score=Add(Score,actor.score);}Defeated=Add(Defeated,1);
        Destroy(actor.health.gameObject);Notify();
    }
    void ClearWave()
    {
        CompletedWave=Wave;Score=Add(Score,definition.WaveBonus(Wave));State=RunState.WaveCleared;remaining=.7f;
        ClearActors();EnemyProjectile.ClearScene();Notify();
    }
    void ClearActors()
    {
        foreach(var pair in actors)
        {var a=pair.Value;if(a.health==null)continue;a.health.Died-=a.death;if(a.boss!=null){a.boss.Summoned-=TrackSummon;a.boss.Abort();}a.health.gameObject.SetActive(false);Destroy(a.health.gameObject);}
        actors.Clear();requiredAlive=0;Guardian=null;
    }
    void ClearTransientCombat()
    {
        EnemyProjectile.ClearScene();PresentationFx.ClearScene();SpriteBurst.ClearScene();FloatingDamageNumber.ClearScene();
    }
    void OnWaveStarted(){Upgrades.BeginWave();}
    void EnterRewards()
    {
        ClearTransientCombat();
        candidates.Clear();foreach(var reward in rewardCatalog.entries)if(Upgrades.CanApply(reward))candidates.Add(reward);
        for(int i=0;i<offers.Length;i++)
        {int selected=random.Next(candidates.Count);offers[i]=candidates[selected];candidates.RemoveAt(selected);}
        State=RunState.RewardSelection;Time.timeScale=0;Notify();
    }
    public bool SelectReward(int index)
    {
        if(!Initialized || State!=RunState.RewardSelection || Session.IsLoading || index<0 || index>=offers.Length || !Upgrades.Apply(offers[index]))return false;
        Array.Clear(offers,0,offers.Length);Session.SuppressWorldFrame();AdvanceAfterReward();return true;
    }
    void AdvanceAfterReward(){if(State!=RunState.RewardSelection)return;Time.timeScale=1;BeginNextWave();}
    public void HandleDeath()
    {
        if(!Initialized || State==RunState.GameOver)return;State=RunState.GameOver;
        foreach(var p in pending)if(p.marker!=null)Destroy(p.marker.gameObject);pending.Clear();
        ClearActors();ClearTransientCombat();
        RecordSaved=SurvivalRecords.SubmitForDifficulty(Context.DifficultyId,new SurvivalRecord{runId=Context.RunId,weapon=Context.StartingWeapon,score=Score,completedWave=CompletedWave,defeated=Defeated,seconds=ActiveSeconds,timestamp=DateTimeOffset.UtcNow.ToString("O")},out var records);
        Records=records;Time.timeScale=0;Notify();
    }
    public void Cleanup()
    {
        if(cleaned)return;cleaned=true;Initialized=false;
        foreach(var p in pending)if(p.marker!=null)Destroy(p.marker.gameObject);pending.Clear();ClearActors();ClearTransientCombat();Changed=null;
    }
    void OnDestroy(){Cleanup();}
}
