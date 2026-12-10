using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RunMenus
{
    string selectedSurvivalWeapon="katana";
    SurvivalSession shownSurvival;
    RectTransform survivalStatus,preparationStatus;
    TextMeshProUGUI survivalWave,survivalScore,survivalTime,preparationTitle,preparationTimer;
    int survivalRevision=-1,shownSecond=-1,shownCountdown=-1;
    void SurvivalWeapons()
    {
        Page("survival-weapons","ARENA / "+DifficultyRules.Find(selectedDifficulty).displayName,titleArt,DifficultyPage);
        string[] ids={"katana","reinforced_katana","shadow_blade","greatsword","spear","dual_blades"};
        for(int i=0;i<ids.Length;i++)
        {
            string id=ids[i];var item=items[id];float x=i%2==0?-73:73,y=34-(i/2)*31;
            var card=Box(page,"Weapon "+id,new Vector2(140,28),new Vector2(x,y),Color.white);
            Box(card,"Weapon interior",new Vector2(138,26),Vector2.zero,new Color32(28,28,42,255));
            var icon=Box(card,"Weapon icon",new Vector2(16,16),new Vector2(-57,0),Color.white);icon.GetComponent<Image>().sprite=item.Icon;
            var name=TextAt(card,"Weapon name",new Vector2(111,10),new Vector2(11,6),8,Bone);name.text=item.DisplayName;
            var note=TextAt(card,"Weapon family",new Vector2(111,10),new Vector2(11,-5),8,Gold);note.text=item.Combat!=null?item.Combat.summary:"3-hit katana family";
            WireButton(card,()=>{selectedSurvivalWeapon=id;SurvivalWeapons();},true,id==selectedSurvivalWeapon);
        }
        TextAt(page,"Independent loadout",new Vector2(282,20),new Vector2(0,-52),8,Teal).text="100 HP / 2 potions. Katanas share base damage.\nRun-only boons. Separate Adventure saves.";
        SurvivalRecords.ReadForDifficulty(selectedDifficulty,out var records);
        TextAt(page,"Survival best",new Vector2(278,10),new Vector2(0,-67),8,Gold).text=records.bestScore==null?"NO LOCAL RECORD YET":"BEST "+records.bestScore.score+" / WAVE "+records.bestWave.completedWave;
        ButtonAt("Back",-107,-80,70,DifficultyPage);ButtonAt("Enter Arena",66,-80,138,BeginSurvival,true,14,true);
        Select(7);
    }
    void BeginSurvival()
    {
        if(busy||GameSession.Active!=null||!GameLaunchRequest.TrySurvival(selectedSurvivalWeapon,unchecked(Environment.TickCount^Time.frameCount),out var request))return;
        busy=true;GameSession.SelectSurvivalDifficulty(request.StartingWeapon,request.Seed,selectedDifficulty);StartCoroutine(Launch("ForgottenPrison"));
    }
    void UpdateSurvival()
    {
        var run=session.Survival;if(run==null)return;
        if(shownSurvival!=run)
        {
            shownSurvival=run;survivalRevision=shownSecond=shownCountdown=-1;
            if(page!=null)ClosePage();
            if(survivalStatus==null)
            {
                survivalStatus=Box(root,"Survival status",new Vector2(220,10),new Vector2(0,9),new Color32(23,24,37,195),new Vector2(.5f,0));
                survivalWave=TextAt(survivalStatus,"Wave and remaining",new Vector2(80,10),new Vector2(-67,0),8,Bone);survivalWave.alignment=TextAlignmentOptions.MidlineLeft;
                survivalScore=TextAt(survivalStatus,"Survival score",new Vector2(80,10),new Vector2(15,0),8,Gold);
                survivalTime=TextAt(survivalStatus,"Active time",new Vector2(50,10),new Vector2(82,0),8,Bone);
                preparationStatus=Box(root,"Wave preparation",new Vector2(106,32),new Vector2(0,-18),new Color32(23,24,37,185),new Vector2(.5f,1));
                preparationTitle=TextAt(preparationStatus,"Wave announcement",new Vector2(102,20),new Vector2(0,6),16,Gold,UiTextRole.Title);
                preparationTimer=TextAt(preparationStatus,"Preparation countdown",new Vector2(102,10),new Vector2(0,-10),8,Teal);
            }
        }
        if(run.State==SurvivalSession.RunState.RewardSelection&&view!="survival-rewards")SurvivalRewardPage();
        else if(run.State==SurvivalSession.RunState.GameOver&&view!="survival-results"&&view!="confirm")SurvivalResult();
        else if(run.State!=SurvivalSession.RunState.RewardSelection&&run.State!=SurvivalSession.RunState.GameOver&&(view=="survival-rewards"||view=="survival-results"))ClosePage();
        bool visible=page==null&&!InventoryScreen.BlocksWorld;
        survivalStatus.gameObject.SetActive(visible);preparationStatus.gameObject.SetActive(visible&&run.State==SurvivalSession.RunState.Preparation);
        int seconds=(int)run.ActiveSeconds,countdown=Mathf.CeilToInt(run.Countdown);
        if(survivalRevision==run.Revision&&shownSecond==seconds&&shownCountdown==countdown)return;
        survivalRevision=run.Revision;shownSecond=seconds;shownCountdown=countdown;
        survivalWave.text="W"+run.Wave+" · Enemies "+run.RemainingEnemies;
        survivalScore.text="Score "+run.Score;survivalTime.text=Clock(run.ActiveSeconds);
        FitHudRow(survivalStatus,survivalWave,survivalScore,survivalTime);
        preparationTitle.text=(run.Definition.GuardianWave(run.Wave)?"GUARDIAN ":run.Definition.EliteWave(run.Wave)?"ELITE ":"WAVE ")+run.Wave;
        preparationTimer.text="PREPARE "+countdown;
        float preparationWidth=Mathf.Max(90,Mathf.Ceil(preparationTitle.GetPreferredValues(preparationTitle.text).x)+8);
        preparationStatus.sizeDelta=new Vector2(preparationWidth,32);preparationTitle.rectTransform.sizeDelta=new Vector2(preparationWidth-6,20);preparationTimer.rectTransform.sizeDelta=new Vector2(preparationWidth-6,10);
    }
    void SurvivalRewardPage()
    {
        var run=session.Survival;Page("survival-rewards","CHOOSE A BOON",null,null);
        TextAt(page,"Cleared wave",new Vector2(280,12),new Vector2(0,45),8,Teal).text="WAVE "+run.CompletedWave+" CLEARED / ONE CHOICE";
        for(int i=0;i<3;i++)
        {
            int index=i;var offer=run.Offers[i];
            var card=Box(page,"Reward "+i,new Vector2(92,87),new Vector2(-98+i*98,-9),Color.white);
            Box(card,"Boon interior",new Vector2(90,85),Vector2.zero,new Color32(29,29,43,255));
            var icon=Box(card,"Boon icon",new Vector2(16,16),new Vector2(0,29),Color.white);icon.GetComponent<Image>().sprite=offer.icon;
            TextAt(card,"Boon title",new Vector2(88,14),new Vector2(0,10),8,Gold).text=offer.title;
            TextAt(card,"Boon description",new Vector2(84,34),new Vector2(0,-14),8,Bone).text=BoonDescription(offer);
            TextAt(card,"Boon stacks",new Vector2(86,10),new Vector2(0,-35),8,Teal).text=offer.stackLimit>0?"OWNED "+run.Upgrades.Stacks(offer.kind)+"/"+offer.stackLimit:"RUN ONLY";
            WireButton(card,()=>{if(run.SelectReward(index))ClosePage();},true);
        }
        TextAt(page,"Boon input hint",new Vector2(280,10),new Vector2(0,-67),8,Gold).text="WASD / arrows select / Enter or click confirms";Select(0);
    }
    void SurvivalPause()
    {
        Page("pause","SURVIVAL PAUSED",null,Resume);
        ButtonAt("Resume",0,34,156,Resume);
        ButtonAt("Settings",0,14,156,()=>OpenSettings(SurvivalPause));
        ButtonAt("How to Play",0,-6,156,()=>Guide(SurvivalPause));
        ButtonAt("Retry Survival",0,-26,156,()=>Confirm("START FRESH?","Reset this Survival run and its temporary boons.",session.Retry,SurvivalPause));
        ButtonAt("Main Menu",0,-46,156,()=>Confirm("LEAVE THE ARENA?","This run will end. Adventure slots stay unchanged.",session.ReturnToTitle,SurvivalPause));Select(0);
    }
    void SurvivalResult()
    {
        var run=session.Survival;Page("survival-results","THE LAST STAND",defeatArt,null);
        FindFirstObjectByType<DungeonAtmosphere>()?.PlayEnding(false);
        TextAt(page,"Run score",new Vector2(135,12),new Vector2(-71,33),8,Gold).text="Score "+run.Score;
        TextAt(page,"Completed waves",new Vector2(135,12),new Vector2(71,33),8,Gold).text="WAVES CLEARED "+run.CompletedWave;
        TextAt(page,"Defeats",new Vector2(135,12),new Vector2(-71,15),8,Bone).text="ENEMIES "+run.Defeated;
        TextAt(page,"Run duration",new Vector2(135,12),new Vector2(71,15),8,Bone).text="ACTIVE TIME "+Clock(run.ActiveSeconds);
        TextAt(page,"Starting weapon",new Vector2(278,12),new Vector2(0,-3),8,Bone).text="STARTED WITH "+items[run.Context.StartingWeapon].DisplayName;
        var best=run.Records?.bestScore;var wave=run.Records?.bestWave;
        TextAt(page,"Personal records",new Vector2(278,27),new Vector2(0,-29),8,Teal).text=best==null?"No readable record yet.":"RECORD SCORE "+best.score+" / HIGHEST WAVE "+wave.completedWave+"\nBest run: "+items[best.weapon].DisplayName+" / "+Clock(best.seconds)+" / "+best.defeated+" defeats";
        TextAt(page,"Record save status",new Vector2(278,10),new Vector2(0,-49),8,Gold).text=run.RecordSaved?"LOCAL RECORDS / ADVENTURE UNCHANGED":"RECORD WRITE FAILED / RUN STATS RETAINED";
        ButtonAt("Retry",-71,-69,115,session.Retry,true,14,true);ButtonAt("Main Menu",71,-69,115,session.ReturnToTitle);Select(0);
    }
    static string BoonDescription(SurvivalReward reward)
    {
        int healing=DifficultyRules.Healing(Mathf.RoundToInt(reward.value));
        if(reward.kind==SurvivalRewardKind.Healing)return "Restore "+healing+" HP.\n\nRepeatable.";
        if(reward.kind==SurvivalRewardKind.MaximumHealth)return "Max HP +"+Mathf.RoundToInt(reward.value)+".\nRestore "+healing+" HP.\nLimit "+reward.stackLimit+".";
        if(reward.kind==SurvivalRewardKind.Potion)return "Potion +1.\n\nIf full: heal "+DifficultyRules.Healing(35)+".";
        return reward.description;
    }

}
