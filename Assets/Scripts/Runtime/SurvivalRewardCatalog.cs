using System;
using UnityEngine;

public enum SurvivalRewardKind { MaximumHealth, Healing, Damage, AttackSpeed, Movement, Dodge, Potion, Ward }
[Serializable]
public sealed class SurvivalReward
{
    public string id,title;
    [TextArea]public string description;
    public SurvivalRewardKind kind;
    public float value;
    [Min(0)]public int stackLimit;
    public Sprite icon;
}
[CreateAssetMenu(menuName="Finalterm/Survival Rewards")]
public sealed class SurvivalRewardCatalog : ScriptableObject
{
    public SurvivalReward[] entries;
}
