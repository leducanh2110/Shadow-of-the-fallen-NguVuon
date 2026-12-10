using System;using TMPro;using UnityEngine;using UnityEngine.UI;
public sealed partial class RunMenus
{
 string selectedRushWeapon="katana";BossRushSession shownRush;
 RectTransform rushStatus,rushPreparation;TextMeshProUGUI rushStage,rushTime,rushDamage,rushCountdown;
 int rushRevision=-1,rushTenth=-1,rushShownCountdown=-1;
 static string RushClock(double seconds)
 {long ms=(long)Math.Round(seconds*1000);return (ms/60000).ToString("00")+":"+(ms/1000%60).ToString("00")+"."+(ms%1000).ToString("000");}
 void BossRushWeapons()
 {
  Page("rush-weapons","VIGIL / "+DifficultyRules.Find(selectedDifficulty).displayName,titleArt,DifficultyPage);
  string[] ids={"katana","reinforced_katana","shadow_blade","greatsword","spear","dual_blades"};
  for(int i=0;i<ids.Length;i++)
  {
   string id=ids[i];var item=items[id];var card=Box(page,"Rush weapon "+id,new Vector2(140,28),new Vector2(i%2==0?-73:73,34-i/2*31),Color.white);
   Box(card,"Weapon interior",new Vector2(138,26),Vector2.zero,new Color32(28,28,42,255));
   Box(card,"Weapon icon",new Vector2(16,16),new Vector2(-57,0),Color.white).GetComponent<Image>().sprite=item.Icon;
   TextAt(card,"Weapon name",new Vector2(111,10),new Vector2(11,6),8,Bone).text=item.DisplayName;
   TextAt(card,"Weapon family",new Vector2(111,10),new Vector2(11,-5),8,Gold).text=item.Combat!=null?item.Combat.summary:"3-hit katana family";
   WireButton(card,()=>{selectedRushWeapon=id;BossRushWeapons();},true,id==selectedRushWeapon);
  }
  TextAt(page,"Gauntlet loadout",new Vector2(282,20),new Vector2(0,-52),8,Teal).text="100 HP / 2 potions. Weapon locked for 3 guardians.\nRecover "+Mathf.RoundToInt(25*DifficultyRules.Find(selectedDifficulty).healing)+" HP between fights. No potion refills.";
  BossRushRecords.ReadForDifficulty(selectedDifficulty,out var records);var best=BossRushRecords.ForWeapon(records,selectedRushWeapon);
  TextAt(page,"Rush best",new Vector2(278,10),new Vector2(0,-67),8,Gold).text=best==null?"NO RECORD FOR THIS WEAPON":"WEAPON BEST "+RushClock(best.seconds)+" / DMG "+best.damageTaken;
  ButtonAt("Back",-107,-80,70,DifficultyPage);ButtonAt("Enter Gauntlet",66,-80,138,BeginBossRush,true,14,true);Select(7);
 }
 void BeginBossRush()
 {
  if(busy||GameSession.Active!=null||!GameLaunchRequest.TryBossRush(selectedRushWeapon,unchecked(Environment.TickCount^Time.frameCount),out var request))return;
  busy=true;GameSession.SelectBossRushDifficulty(request.StartingWeapon,request.Seed,selectedDifficulty);StartCoroutine(Launch("ForgottenPrison"));
 }
 void UpdateBossRush()
 {
  var run=session.BossRush;if(run==null)return;
  if(shownRush!=run)
  {
   shownRush=run;rushRevision=rushTenth=-1;if(page!=null)ClosePage();
   if(rushStatus==null)
   {
    rushStatus=Box(root,"Gauntlet status",new Vector2(216,10),new Vector2(0,9),new Color32(23,24,37,195),new Vector2(.5f,0));
    rushStage=TextAt(rushStatus,"Guardian count",new Vector2(70,10),new Vector2(-70,0),8,Bone);rushStage.alignment=TextAlignmentOptions.MidlineLeft;
    rushTime=TextAt(rushStatus,"Fight timer",new Vector2(70,10),new Vector2(0,0),8,Gold);
    rushDamage=TextAt(rushStatus,"Damage taken",new Vector2(68,10),new Vector2(71,0),8,Bone);
    rushPreparation=Box(root,"Gauntlet preparation",new Vector2(108,15),new Vector2(0,-11),new Color32(23,24,37,195),new Vector2(.5f,1));
    rushCountdown=TextAt(rushPreparation,"Gauntlet countdown",new Vector2(104,12),Vector2.zero,8,Teal);
   }
  }
  if(run.State==BossRushSession.RunState.Recovery&&view!="rush-recovery"&&view!="confirm")RushRecovery();
  else if((run.State==BossRushSession.RunState.Victory||run.State==BossRushSession.RunState.Defeat)&&view!="rush-result"&&view!="confirm")RushResult();
  else if(run.State!=BossRushSession.RunState.Recovery&&run.State!=BossRushSession.RunState.Victory&&run.State!=BossRushSession.RunState.Defeat&&(view=="rush-recovery"||view=="rush-result"))ClosePage();
  bool visible=page==null&&!InventoryScreen.BlocksWorld;rushStatus.gameObject.SetActive(visible);
  rushPreparation.gameObject.SetActive(visible&&run.State==BossRushSession.RunState.Preparation);
  int tenth=(int)(run.ActiveSeconds*10),countdown=Mathf.CeilToInt(run.Countdown);if(rushRevision==run.Revision&&rushTenth==tenth&&rushShownCountdown==countdown)return;
  rushRevision=run.Revision;rushTenth=tenth;rushShownCountdown=countdown;rushStage.text="Guardian "+run.Encounter+"/"+run.Total;
  rushTime.text=RushClock(run.ActiveSeconds);rushDamage.text="DMG "+run.DamageTaken;
  FitHudRow(rushStatus,rushStage,rushTime,rushDamage);
  rushCountdown.text="PREPARE "+countdown;
 }
 void RushRecovery()
 {
  var run=session.BossRush;Page("rush-recovery","A MOMENT OF RESPITE",null,null);
  TextAt(page,"Fight cleared",new Vector2(278,20),new Vector2(0,30),16,Gold,UiTextRole.Title).text="GUARDIAN "+run.Defeated+" DEFEATED";
  TextAt(page,"Limited recovery",new Vector2(278,34),new Vector2(0,0),8,Teal).text="RECOVERED "+run.RecoveryHealed+" HP / NO POTION REFILL\n"+run.Inventory.GetComponent<Health>().Current+" / "+run.Inventory.GetComponent<Health>().Maximum+" HP  /  POTIONS "+run.Inventory.HealingCount;
  TextAt(page,"Next guardian",new Vector2(278,16),new Vector2(0,-29),8,Bone).text="NEXT: "+(run.Defeated==1?"GIANT RED SAMURAI":"CINDER EYE");
  ButtonAt("Continue",-71,-60,128,()=>{if(run.ContinueEncounter())ClosePage();},true,14,true);
  ButtonAt("Main Menu",71,-60,128,()=>Confirm("LEAVE THE GAUNTLET?","This unfinished run will not submit a record.",session.ReturnToTitle,RushRecovery));Select(0);
 }
 void RushPause()
 {
  Page("pause","GAUNTLET PAUSED",null,Resume);
  ButtonAt("Resume",0,34,156,Resume);ButtonAt("Settings",0,14,156,()=>OpenSettings(RushPause));ButtonAt("How to Play",0,-6,156,()=>Guide(RushPause));
  ButtonAt("Retry Boss Rush",0,-26,156,()=>Confirm("START FRESH?","Restart all three guardians with a fresh loadout.",session.Retry,RushPause));
  ButtonAt("Main Menu",0,-46,156,()=>Confirm("LEAVE THE GAUNTLET?","No record is submitted for an unfinished run.",session.ReturnToTitle,RushPause));Select(0);
 }
 void RushResult()
 {
  var run=session.BossRush;bool won=run.State==BossRushSession.RunState.Victory;Page("rush-result",won?"THE LAST EMBER FALLS":"THE VIGIL ENDS",won?victoryArt:defeatArt,null);
  FindFirstObjectByType<DungeonAtmosphere>()?.PlayEnding(won);
  TextAt(page,"Rush completion",new Vector2(278,12),new Vector2(0,35),8,Gold).text="GUARDIANS DEFEATED "+run.Defeated+" / "+run.Total;
  TextAt(page,"Rush duration",new Vector2(135,12),new Vector2(-71,16),8,Bone).text=RushClock(run.ActiveSeconds);
  TextAt(page,"Rush damage",new Vector2(135,12),new Vector2(71,16),8,Bone).text="DAMAGE TAKEN "+run.DamageTaken;
  TextAt(page,"Rush weapon",new Vector2(278,12),new Vector2(0,-3),8,Bone).text="WEAPON: "+items[run.Context.StartingWeapon].DisplayName;
  var best=BossRushRecords.ForWeapon(run.Records,run.Context.StartingWeapon);
  TextAt(page,"Rush record",new Vector2(278,27),new Vector2(0,-27),8,Teal).text=best==null?"NO COMPLETED RECORD FOR THIS WEAPON":"WEAPON BEST "+RushClock(best.seconds)+"\nDAMAGE "+best.damageTaken+" / COMPLETED GAUNTLET";
  TextAt(page,"Rush record status",new Vector2(278,10),new Vector2(0,-49),8,Gold).text=!won?"DEFEAT / NO RECORD SUBMITTED":run.RecordSaved?"LOCAL RECORDS READY / OTHER MODES UNCHANGED":"RECORD WRITE FAILED / RUN STATS RETAINED";
  ButtonAt("Retry",-71,-69,115,session.Retry,true,14,true);ButtonAt("Main Menu",71,-69,115,session.ReturnToTitle);Select(0);
 }
}
