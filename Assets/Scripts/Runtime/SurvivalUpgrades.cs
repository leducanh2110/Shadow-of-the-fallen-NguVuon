using UnityEngine;

// Lives on a fresh Survival player only. No PlayerPrefs, save slots or shared item mutation.
public sealed class SurvivalUpgrades : MonoBehaviour
{
    readonly int[] stacks=new int[8];
    PlayerInventory inventory;
    Health health;
    float damageBonus,attackSpeedBonus,movementBonus,dodgeReduction,wardSeconds;
    int maximumBonus;
    public int Stacks(SurvivalRewardKind kind)=>stacks[(int)kind];
    public float DamageScale=>(1+damageBonus)/(1+(inventory?.Weapon?.DamageBonus??0));
    public float AttackSpeed=>1+attackSpeedBonus;
    public float MovementScale=>1+movementBonus;
    public float DodgeScale=>Mathf.Max(.5f,1-dodgeReduction);
    public void Initialize(PlayerInventory owner)
    {inventory=owner;health=owner.GetComponent<Health>();owner.BindSurvival(this);owner.GetComponent<PlayerCombat>().BindSurvival(this);}
    public bool CanApply(SurvivalReward reward)=>reward!=null&&(reward.stackLimit<=0||Stacks(reward.kind)<reward.stackLimit);
    public bool Apply(SurvivalReward reward)
    {
        if(!CanApply(reward)||health.IsDead)return false;
        if(reward.stackLimit>0)stacks[(int)reward.kind]++;
        switch(reward.kind)
        {
            case SurvivalRewardKind.MaximumHealth:
                int before=health.Current;maximumBonus+=Mathf.RoundToInt(reward.value);health.SetBaseMaximum(100+maximumBonus);health.RestoreCurrent(before+DifficultyRules.Healing(Mathf.RoundToInt(reward.value)));break;
            case SurvivalRewardKind.Damage:damageBonus+=reward.value;break;
            case SurvivalRewardKind.AttackSpeed:attackSpeedBonus+=reward.value;break;
            case SurvivalRewardKind.Movement:movementBonus+=reward.value;break;
            case SurvivalRewardKind.Dodge:dodgeReduction+=reward.value;break;
            case SurvivalRewardKind.Healing:health.Heal(Mathf.RoundToInt(reward.value));break;
            case SurvivalRewardKind.Potion:
                if(inventory.Add(GameSession.Active.ItemCatalog["health_potion"],Mathf.RoundToInt(reward.value))==0)health.Heal(35);break;
            case SurvivalRewardKind.Ward:wardSeconds=Mathf.Max(wardSeconds,Mathf.Clamp(reward.value,0,5));break;
        }
        return true;
    }
    public void BeginWave()
    {if(wardSeconds<=0)return;health.GrantInvulnerability(wardSeconds);wardSeconds=0;}
}
