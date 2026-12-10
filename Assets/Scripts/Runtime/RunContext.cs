using System;

// A fresh identity for each launch. Neither arcade inventory nor launch state is persisted in slots.
public sealed class RunContext
{
    public GameModeId Mode { get; }
    public string RunId { get; }
    public string DifficultyId { get; private set; } = "normal";
    public RunContext WithDifficulty(string id)
    { if(!DifficultyRules.Valid(id))throw new ArgumentException("Unknown difficulty",nameof(id)); return new RunContext(Mode,AdventureSlot,AdventureSave,StartingWeapon,Seed){DifficultyId=id}; }
    public int Seed { get; }
    public string StartingWeapon { get; }
    public int AdventureSlot { get; }
    public DungeonSave AdventureSave { get; }
    public static RunContext Current { get; private set; }
    public static RunContext Pending { get; private set; }
    public static bool AdventureAllowed => (Pending ?? Current)==null || (Pending ?? Current).Mode==GameModeId.Adventure;
    private RunContext(GameModeId mode, int slot, DungeonSave save, string weapon, int seed)
    { Mode=mode; AdventureSlot=slot; AdventureSave=save; StartingWeapon=weapon; Seed=seed; RunId=Guid.NewGuid().ToString("N"); }
    public static bool ValidWeapon(string id) => id=="katana" || id=="reinforced_katana" || id=="shadow_blade" || id=="greatsword" || id=="spear" || id=="dual_blades";
    public static RunContext Adventure(int slot, DungeonSave save) => new RunContext(GameModeId.Adventure,slot,save,null,0){DifficultyId=DifficultyRules.Normalize(save?.difficulty)};
    public static RunContext Survival(string weapon,int seed)
    {
        if(!ValidWeapon(weapon))throw new ArgumentException("Unknown starting weapon",nameof(weapon));
        return new RunContext(GameModeId.Survival,-1,null,weapon,seed);
    }
    public static RunContext BossRush(string weapon,int seed)
    {
        if(!ValidWeapon(weapon))throw new ArgumentException("Unknown starting weapon",nameof(weapon));
        return new RunContext(GameModeId.BossRush,-1,null,weapon,seed);
    }
    public static void Queue(RunContext context) { if(context==null)throw new ArgumentNullException(nameof(context)); Pending=context; }
    public static RunContext Consume()
    { Current=Pending ?? Current ?? Adventure(-1,null); Pending=null;return Current; }
    public static void Clear() { Pending=null;Current=null; }
}
