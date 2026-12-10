using UnityEngine;

public enum ItemCategory { Currency, Consumable, Weapon, Accessory, Key, Quest }
public enum ItemRarity { Common, Uncommon, Rare, Relic }

[CreateAssetMenu(menuName = "Finalterm/Item")]
public sealed class ItemDefinition : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [SerializeField, TextArea] private string description;
    [SerializeField] private Sprite icon;
    [SerializeField] private ItemCategory category;
    [SerializeField] private ItemRarity rarity;
    [SerializeField, Min(1)] private int stackLimit = 1;
    [SerializeField, Min(0)] private int healing;
    [SerializeField, Min(0)] private int bonusHealth;
    [SerializeField, Min(0)] private float damageBonus;
    [SerializeField, Min(0)] private float speedBonus;
    [SerializeField] private bool protectedItem;

    [SerializeField] private WeaponProfile combat;
    public WeaponProfile Combat => combat;

    public string Id => id;
    public string DisplayName => displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public ItemCategory Category => category;
    public ItemRarity Rarity => rarity;
    public int StackLimit => Mathf.Max(1, stackLimit);
    public int Healing => healing;
    public int BonusHealth => bonusHealth;
    public float DamageBonus => damageBonus;
    public float SpeedBonus => speedBonus;
    public bool Protected => protectedItem || category == ItemCategory.Quest || category == ItemCategory.Key;
    public Color Accent => rarity switch
    {
        ItemRarity.Uncommon => new Color32(126, 212, 182, 255),
        ItemRarity.Rare => new Color32(154, 178, 244, 255),
        ItemRarity.Relic => new Color32(231, 168, 245, 255),
        _ => new Color32(227, 201, 157, 255)
    };

    public string StatLine => category switch
    {
        ItemCategory.Consumable => $"+{DifficultyRules.Healing(healing)} HP",
        ItemCategory.Weapon => combat != null ? combat.summary : $"+{damageBonus:P0} katana damage",
        ItemCategory.Accessory when bonusHealth > 0 => $"+{bonusHealth} max HP",
        ItemCategory.Accessory => $"+{speedBonus:P0} movement",
        ItemCategory.Key => "Consumed by matching lock",
        ItemCategory.Quest => "Protected collectible",
        _ => "Currency"
    };
}

[System.Serializable]
public struct ItemStack
{
    public ItemDefinition item;
    public int quantity;
    public ItemStack(ItemDefinition item, int quantity)
    {
        this.item = item;
        this.quantity = quantity;
    }
}
