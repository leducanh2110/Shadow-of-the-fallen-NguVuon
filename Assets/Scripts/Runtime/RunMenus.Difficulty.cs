using UnityEngine;
public sealed partial class RunMenus
{
    string selectedDifficulty="normal";
    void DifficultyPage()
    {
        Page("difficulty","CHOOSE DIFFICULTY",titleArt,Modes);
        string[] notes={"The original challenge.\nStandard healing.","Stronger foes, faster attacks.\nHealing restores 90%.","Highest pressure, shorter tells.\nHealing restores 80%."};
        for(int i=0;i<3;i++)
        {
            string id=DifficultyRules.Ids[i];var preset=DifficultyRules.Find(id);float y=35-i*37;
            ButtonAt(preset.displayName,-91,y,96,()=>{selectedDifficulty=id;OpenSelectedLoadout();},true,14,id==selectedDifficulty);
            TextAt(page,"Difficulty details "+id,new Vector2(172,24),new Vector2(51,y),8,Bone).text=notes[i];
        }
        TextAt(page,"Difficulty rules",new Vector2(278,20),new Vector2(0,-60),8,Gold).text="Separate records per mode and difficulty.\nRetry keeps difficulty and weapon.";
        ButtonAt("Back",0,-80,70,Modes);Select(System.Array.IndexOf(DifficultyRules.Ids,selectedDifficulty));
    }
    void OpenSelectedLoadout()
    {
        if(selectedMode==GameModeId.Adventure)Slots(true);
        else if(selectedMode==GameModeId.Survival)SurvivalWeapons();
        else BossRushWeapons();
    }
}
