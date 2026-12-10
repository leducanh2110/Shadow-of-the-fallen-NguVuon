using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
public sealed class BossRushSession : MonoBehaviour
{
    public enum RunState { Preparation, Intro, Fighting, EncounterCleared, Recovery, Victory, Defeat }
    [SerializeField] BossRushDefinition definition;
    [SerializeField] ArenaNavigation navigation,guardianNavigation;
    [SerializeField] Transform[] spawnPoints;
    [SerializeField] Rect arenaBounds=new Rect(2,2,24,16);
    [SerializeField] BossHud bossHud;
    public RunState State {get;private set;}
    public bool BlocksControl=>State!=RunState.Fighting && State!=RunState.Preparation;
    public RunContext Context {get;private set;}
    public PlayerInventory Inventory {get;private set;}
    public GameSession Session {get;private set;}
    public bool Initialized {get;private set;}
    public int Defeated {get;private set;}
    public int DamageTaken {get;private set;}
    public float ActiveSeconds {get;private set;}
    public float Countdown=>Mathf.Max(0,remaining);
    public int Encounter=>Mathf.Min(Defeated+1,definition.guardians.Length);
    public int Total=>definition.guardians.Length;
    public IGuardianActor Guardian {get;private set;}
    public BossRushDefinition Definition=>definition;
    public int Revision {get;private set;}
    public int RecoveryHealed {get;private set;}
    public bool RecordSaved {get;private set;}
    public BossRushRecordFile Records {get;private set;}
    Transform framing;DungeonCameraFollow follow;
    readonly List<EnemyBrain> adds=new List<EnemyBrain>(2);
    Health health; GameObject guardianHost; SpriteRenderer warning;
    Vector2 arrival;float remaining;bool cleared,cleaned;
    void Notify(){Revision++;}
    public void Initialize(RunContext context,PlayerInventory inventory,GameSession session)
    {
        Context=context;Inventory=inventory;Session=session;Initialized=true;cleaned=false;
        var slots=new ItemStack[PlayerInventory.Capacity];
        slots[0]=new ItemStack(session.ItemCatalog[context.StartingWeapon],1);slots[1]=new ItemStack(session.ItemCatalog["health_potion"],2);
        inventory.Restore(new InventorySnapshot{slots=slots,weaponSlot=0,accessorySlot=-1});
        health=inventory.GetComponent<Health>();health.RestoreCurrent(100);health.Damaged+=OnDamage;
        State=RunState.Preparation;remaining=definition.preparation;session.SuppressWorldFrame();
        follow=GetComponentInChildren<DungeonCameraFollow>();framing=new GameObject("Rush combat framing").transform;framing.SetParent(transform);framing.position=inventory.transform.position;if(follow!=null)follow.Focus(framing);Notify();
    }
    void LateUpdate()
    {
        if(!Initialized||framing==null||health==null)return;Vector2 point=health.transform.position;
        if(guardianHost!=null){var bossPoint=(Vector2)guardianHost.transform.position;point=(point+bossPoint+Vector2.up*1.25f)*.5f;point.x=Mathf.Max(point.x,bossPoint.x+1.25f);}
        else if(State==RunState.Intro)point=(point+arrival+Vector2.up*1.25f)*.5f;
        framing.position=point;
    }
    void OnDamage(DamageInfo damage){if(Initialized&&State!=RunState.Victory&&State!=RunState.Defeat)DamageTaken=(int)Math.Min(int.MaxValue,(long)DamageTaken+damage.Amount);Notify();}
    bool Safe(Vector2 point)=>Vector2.Distance(point,health.transform.position)>=5.5f && Physics2D.OverlapCircle(point,1.25f,guardianNavigation.SolidWalls)==null;
    bool FindArrival()
    {
        foreach(var p in spawnPoints)if(Safe(p.position)){arrival=p.position;return true;}
        return false;
    }
    void Update()
    {
        if(!Initialized||Session.IsLoading||Session.Paused||Time.timeScale==0)return;
        if(health.IsDead){HandleDeath();return;}
        if(State==RunState.Fighting)
        {ActiveSeconds+=Time.deltaTime;if(cleared){State=RunState.EncounterCleared;remaining=definition.clearDelay;ClearGuardian();EnemyProjectile.ClearScene();Notify();}return;}
        if(State==RunState.Preparation)
        {
            remaining-=Time.deltaTime;if(remaining>0||!FindArrival())return;
            warning=new GameObject("Guardian arrival warning").AddComponent<SpriteRenderer>();warning.transform.SetParent(transform);
            warning.sprite=definition.warning;
            warning.transform.position=PresentationFx.Snap(arrival);warning.transform.localScale=Vector3.one*(3.1f/warning.sprite.bounds.size.x);
            warning.sortingOrder=65;warning.color=new Color32(235,152,107,210);State=RunState.Intro;remaining=definition.intro;
            var upcoming=definition.guardians[Defeated].GetComponents<MonoBehaviour>().OfType<IGuardianActor>().Single();
            bossHud.Announce(upcoming.Profile.bossName,"GUARDIAN "+Encounter+" / "+Total,definition.intro);Notify();return;
        }
        if(State==RunState.Intro)
        {
            remaining-=Time.deltaTime;if(remaining>0)return;
            if(!Safe(arrival)){if(FindArrival())warning.transform.position=PresentationFx.Snap(arrival);remaining=definition.intro;return;}
            Destroy(warning.gameObject);warning=null;SpawnGuardian();return;
        }
        if(State==RunState.EncounterCleared)
        {
            remaining-=Time.deltaTime;if(remaining>0)return;
            ClearTransient();Defeated++;
            if(Defeated==Total){FinishVictory();return;}
            int before=health.Current;health.Heal(definition.recovery);RecoveryHealed=health.Current-before;
            State=RunState.Recovery;Time.timeScale=0;Notify();
        }
    }
    void SpawnGuardian()
    {
        cleared=false;guardianHost=Instantiate(definition.guardians[Defeated],arrival,Quaternion.identity,transform);
        Guardian=guardianHost.GetComponents<MonoBehaviour>().OfType<IGuardianActor>().Single();Guardian.Prepare(health,guardianNavigation,arenaBounds,.35f,true);
        Guardian.Defeated+=OnGuardianDefeated;if(Guardian is BossBrain legacy)legacy.Summoned+=OnSummoned;
        State=RunState.Fighting;Guardian.Begin();bossHud.Hide();bossHud.Track(Guardian);Notify();
    }
    void OnSummoned(EnemyBrain add)
    {
        adds.RemoveAll(a=>a==null);
        if(adds.Count>=2){Destroy(add.gameObject);return;}
        adds.Add(add);add.transform.SetParent(transform);add.Prepare(health,navigation,true);
    }
    void OnGuardianDefeated(){if(Initialized&&State==RunState.Fighting&&!cleared){cleared=true;Notify();}}
    public bool ContinueEncounter()
    {
        if(!Initialized||State!=RunState.Recovery||Session.IsLoading||health.IsDead)return false;
        State=RunState.Preparation;remaining=definition.preparation;Time.timeScale=1;Session.SuppressWorldFrame();Notify();return true;
    }
    void FinishVictory()
    {
        if(health.IsDead){HandleDeath();return;}if(State==RunState.Victory||State==RunState.Defeat)return;
        State=RunState.Victory;
        RecordSaved=BossRushRecords.SubmitForDifficulty(Context.DifficultyId,new BossRushRecord{runId=Context.RunId,weapon=Context.StartingWeapon,timestamp=DateTimeOffset.UtcNow.ToString("O"),seconds=ActiveSeconds,damageTaken=DamageTaken,guardiansDefeated=Defeated,completed=Defeated==3},out var records);
        Records=records;Time.timeScale=0;Notify();
    }
    public void HandleDeath()
    {
        if(!Initialized||State==RunState.Defeat||State==RunState.Victory)return;
        State=RunState.Defeat;ClearGuardian();ClearTransient();BossRushRecords.ReadForDifficulty(Context.DifficultyId,out var records);Records=records;Time.timeScale=0;Notify();
    }
    void ClearGuardian()
    {
        if(warning!=null){Destroy(warning.gameObject);warning=null;}
        if(Guardian!=null){Guardian.Defeated-=OnGuardianDefeated;if(Guardian is BossBrain legacy)legacy.Summoned-=OnSummoned;Guardian.Abort();}
        foreach(var a in adds)if(a!=null){a.gameObject.SetActive(false);Destroy(a.gameObject);}adds.Clear();
        bossHud.Hide();Guardian=null;
        if(guardianHost!=null){guardianHost.SetActive(false);Destroy(guardianHost);guardianHost=null;}
    }
    void ClearTransient(){EnemyProjectile.ClearScene();PresentationFx.ClearScene();SpriteBurst.ClearScene();FloatingDamageNumber.ClearScene();}
    public void Cleanup(){if(cleaned)return;cleaned=true;Initialized=false;if(health!=null)health.Damaged-=OnDamage;if(follow!=null)follow.Focus(null);ClearGuardian();ClearTransient();}
    void OnDestroy(){Cleanup();}
}
