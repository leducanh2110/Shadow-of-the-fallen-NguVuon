using UnityEngine;

[CreateAssetMenu(menuName = "Finalterm/Enemy Loot")]
public sealed class EnemyLootTable : ScriptableObject
{
    public ItemDefinition currency;
    [Min(0)] public int minimumGold;
    [Min(0)] public int maximumGold;
    public ItemDefinition bonusItem;
    [Range(0f, 1f)] public float bonusChance;
}
