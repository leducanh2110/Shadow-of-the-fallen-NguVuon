public enum GameModeId { Adventure = 0, Survival = 1, BossRush = 2 }

/// <summary>Menu launch boundary. Future modes must be explicitly enabled and routed.</summary>
public readonly struct GameLaunchRequest
{
    public GameModeId Mode { get; }
    public int AdventureSlot { get; }
    public DungeonSave AdventureSave { get; }
    public string StartingWeapon { get; }
    public int Seed { get; }

    private GameLaunchRequest(GameModeId mode, int slot, DungeonSave save,string weapon=null,int seed=0)
    { Mode = mode; AdventureSlot = slot; AdventureSave = save; StartingWeapon=weapon; Seed=seed; }

    public static bool IsAvailable(GameModeId mode) => mode == GameModeId.Adventure || mode == GameModeId.Survival || mode == GameModeId.BossRush;

    public static bool TryCreate(GameModeId mode, int slot, DungeonSave save, out GameLaunchRequest request)
    {
        request = default;
        if (mode != GameModeId.Adventure || slot < 0 || slot >= SaveSlots.Count) return false;
        request = new GameLaunchRequest(mode, slot, save);
        return true;
    }
    public static bool TryBossRush(string weapon,int seed,out GameLaunchRequest request)
    {
        request=default;if(!RunContext.ValidWeapon(weapon))return false;
        request=new GameLaunchRequest(GameModeId.BossRush,-1,null,weapon,seed);return true;
    }
    public static bool TrySurvival(string weapon,int seed,out GameLaunchRequest request)
    {
        request=default;if(!IsAvailable(GameModeId.Survival)||!RunContext.ValidWeapon(weapon))return false;
        request=new GameLaunchRequest(GameModeId.Survival,-1,null,weapon,seed);return true;
    }

}
