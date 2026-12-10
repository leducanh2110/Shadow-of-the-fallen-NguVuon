using System;
using UnityEngine;

// Immutable at runtime: actor tuning is copied, never written back to these assets.
[CreateAssetMenu(menuName="Finalterm/Difficulty Preset")]
public sealed class DifficultyPreset : ScriptableObject
{
    public string id="normal", displayName="Normal";
    public float enemyHealth=1, enemyDamage=1, attackFrequency=1, telegraphDuration=1, healing=1;
    public float minimumTell=.30f, minimumRecovery=.25f, minimumCooldown=.45f;
    public float adventureHealth=1, survivalHealth=1, bossRushHealth=1;
    public float adventureDamage=1, survivalDamage=1, bossRushDamage=1;
    public float survivalBudget=1;
    public int survivalUnlockAdvance, additionalElites;
    public float HealthScale(GameModeId mode) => enemyHealth*(mode==GameModeId.Survival?survivalHealth:mode==GameModeId.BossRush?bossRushHealth:adventureHealth);
    public float DamageScale(GameModeId mode) => enemyDamage*(mode==GameModeId.Survival?survivalDamage:mode==GameModeId.BossRush?bossRushDamage:adventureDamage);
    public int Damage(int value) => Mathf.Max(1,Mathf.RoundToInt(value*DamageScale(DifficultyRules.Mode)));
    public float Tell(float value) => id=="normal"?value:Mathf.Max(minimumTell,value*telegraphDuration);
    public float Recovery(float value) => id=="normal"?value:Mathf.Max(minimumRecovery,value/attackFrequency);
    public float Cooldown(float value) => id=="normal"?value:Mathf.Max(minimumCooldown,value/attackFrequency);
}

public static class DifficultyRules
{
    static DifficultyPreset[] presets;
    public static readonly string[] Ids={"normal","hard","nightmare"};
    public static bool Valid(string id) => id=="normal"||id=="hard"||id=="nightmare";
    public static string Normalize(string id) => Valid(id)?id:"normal";
    public static GameModeId Mode => (RunContext.Pending??RunContext.Current)?.Mode??GameModeId.Adventure;
    public static DifficultyPreset Current => Find((RunContext.Pending??RunContext.Current)?.DifficultyId);
    public static DifficultyPreset Find(string id)
    {
        if(presets==null)presets=Resources.LoadAll<DifficultyPreset>("Difficulty");
        string key=Normalize(id);
        foreach(var preset in presets)if(preset.id==key)return preset;
        throw new InvalidOperationException("Missing difficulty preset: "+key);
    }
    public static int Healing(int amount) => Mathf.Max(1,Mathf.RoundToInt(amount*Current.healing));
}
