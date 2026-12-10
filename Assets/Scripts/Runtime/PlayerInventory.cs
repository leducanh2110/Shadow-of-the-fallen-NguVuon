using System;
using UnityEngine;

// The snapshot is independent of scene objects and can be carried into a future level loader.
[Serializable]
public sealed class InventorySnapshot
{
    public ItemStack[] slots;
    public int gold;
    public int weaponSlot = -1;
    public int accessorySlot = -1;
}

[RequireComponent(typeof(Health))]
public sealed class PlayerInventory : MonoBehaviour
{
    public const int Capacity = 20;
    [SerializeField] private ItemDefinition defaultWeapon;
    [SerializeField] private WorldPickup pickupPrefab;
    [SerializeField] private AudioClip pickupCue;
    [SerializeField] private AudioClip goldCue;
    [SerializeField] private AudioClip actionCue;
    private InventorySnapshot state = new InventorySnapshot { slots = new ItemStack[Capacity] };
    private SurvivalUpgrades runUpgrades;
    public void BindSurvival(SurvivalUpgrades upgrades){runUpgrades=upgrades;}
    private Health health;
    private AudioSource audioSource;

    public event Action Changed;
    public event Action<string> Notice;
    public int Revision { get; private set; }
    public int Gold => state.gold;
    public bool IsAlive => !health.IsDead;
    public ItemDefinition Weapon => At(state.weaponSlot).item ?? defaultWeapon;
    public ItemDefinition Accessory => At(state.accessorySlot).item;
    public float DamageMultiplier => (1f + (Weapon != null ? Weapon.DamageBonus : 0f))*(runUpgrades!=null?runUpgrades.DamageScale:1);
    public float MovementMultiplier => (1f + (Accessory != null ? Accessory.SpeedBonus : 0f))*(runUpgrades!=null?runUpgrades.MovementScale:1);
    public int HealingCount
    {
        get
        {
            int count = 0;
            foreach (var stack in state.slots)
                if (stack.item != null && stack.item.Category == ItemCategory.Consumable && stack.item.Healing > 0)
                    count += stack.quantity;
            return count;
        }
    }

    private void Awake()
    {
        health = GetComponent<Health>();
        audioSource = GetComponent<AudioSource>();
    }

    public ItemStack At(int index) => index >= 0 && index < Capacity ? state.slots[index] : default;
    public bool IsEquipped(int index) => index >= 0 && (state.weaponSlot == index || state.accessorySlot == index);

    // Returns how many were accepted. The caller retains ownership of any remainder.
    public int Add(ItemDefinition item, int quantity)
    {
        if (item == null || quantity <= 0) return 0;
        if (item.Category == ItemCategory.Currency)
        {
            int accepted = Mathf.Min(quantity, int.MaxValue - Gold);
            state.gold += accepted;
            if (accepted > 0) NotifyChanged();
            return accepted;
        }

        int remaining = quantity;
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        for (int index = 0; index < Capacity && remaining > 0; index++)
        {
            var slot = At(index);
            if (pass == 0 ? slot.item != item : slot.item != null) continue;
            int amount = Mathf.Min(remaining, item.StackLimit - slot.quantity);
            state.slots[index] = new ItemStack(item, slot.quantity + amount);
            remaining -= amount;
        }
        if (remaining < quantity) NotifyChanged();
        return quantity - remaining;
    }

    public bool Collect(ItemDefinition item, ref int remaining)
    {
        if (!IsAlive || item == null) return false;
        int accepted = Add(item, remaining);
        remaining -= accepted;
        if (accepted > 0)
        {
            Tell($"+{accepted}  {item.DisplayName}", item.Category == ItemCategory.Currency ? goldCue : pickupCue);
            if (remaining > 0) Notice?.Invoke("Inventory full · remainder left here");
        }
        else Tell("Inventory full");
        return accepted > 0;
    }

    public bool HasKey(string id)
    {
        for (int i = 0; i < Capacity; i++)
            if (IsKey(At(i), id)) return true;
        return false;
    }

    public bool ConsumeKey(string id)
    {
        for (int i = 0; i < Capacity; i++)
            if (IsKey(At(i), id))
            {
                Remove(i, 1);
                return true;
            }
        return false;
    }

    public bool Act(int index)
    {
        ItemStack slot = At(index);
        if (!IsAlive || slot.item == null) return false;
        switch (slot.item.Category)
        {
            case ItemCategory.Consumable:
                if (health.Current >= health.Maximum)
                {
                    Tell("Already at full health");
                    return false;
                }
                if (slot.item.Healing <= 0) return false;
                int before = health.Current;
                health.Heal(slot.item.Healing);
                int healed = health.Current-before;
                Remove(index, 1);
                Tell($"+{healed} HP", actionCue);
                return true;
            case ItemCategory.Weapon:
                if(GameSession.Active!=null&&GameSession.Active.Mode==GameModeId.BossRush){Tell("Weapon locked for this gauntlet");return false;}
                state.weaponSlot = state.weaponSlot == index ? -1 : index;
                break;
            case ItemCategory.Accessory:
                state.accessorySlot = state.accessorySlot == index ? -1 : index;
                break;
            default:
                return false;
        }
        ApplyEquipment();
        Tell(IsEquipped(index) ? $"Equipped {slot.item.DisplayName}" : $"Unequipped {slot.item.DisplayName}", actionCue);
        return true;
    }

    public bool QuickHeal()
    {
        if (!IsAlive || health.Current == health.Maximum) return false;
        int best = -1;
        for (int i = 0; i < Capacity; i++)
        {
            var item = At(i).item;
            if (item != null && item.Category == ItemCategory.Consumable && item.Healing > 0 &&
                (best < 0 || item.Healing < At(best).item.Healing))
                best = i;
        }
        if (best >= 0) return Act(best);
        Tell("No healing potions");
        return false;
    }

    public bool Drop(int index)
    {
        var slot = At(index);
        if (!IsAlive || slot.item == null || slot.item.Protected || IsEquipped(index) || pickupPrefab == null)
        {
            Tell("Item cannot be dropped");
            return false;
        }
        if (pickupPrefab.Spawn(slot.item, 1, transform.position) == null)
        {
            Tell("No safe space to drop");
            return false;
        }
        Remove(index, 1);
        Tell($"Dropped {slot.item.DisplayName}");
        return true;
    }

    public InventorySnapshot Capture() => new InventorySnapshot
    {
        slots = (ItemStack[])state.slots.Clone(), gold = Gold,
        weaponSlot = state.weaponSlot, accessorySlot = state.accessorySlot
    };

    public bool Restore(InventorySnapshot snapshot)
    {
        if (snapshot?.slots == null || snapshot.slots.Length != Capacity || snapshot.gold < 0 ||
            !ValidIndex(snapshot, snapshot.weaponSlot, ItemCategory.Weapon) ||
            !ValidIndex(snapshot, snapshot.accessorySlot, ItemCategory.Accessory))
            return false;
        foreach (var slot in snapshot.slots)
            if (slot.item == null ? slot.quantity != 0 : slot.quantity < 1 ||
                slot.quantity > slot.item.StackLimit || slot.item.Category == ItemCategory.Currency)
                return false;
        state = new InventorySnapshot { slots = (ItemStack[])snapshot.slots.Clone(), gold = snapshot.gold,
            weaponSlot = snapshot.weaponSlot, accessorySlot = snapshot.accessorySlot };
        ApplyEquipment();
        return true;
    }

    public void Tell(string message, AudioClip cue = null)
    {
        Notice?.Invoke(message);
        if (cue != null && audioSource != null) audioSource.PlayOneShot(cue, GameOptions.Sfx(0.6f));
    }

    private void ApplyEquipment()
    {
        health.SetMaximumBonus(Accessory != null ? Accessory.BonusHealth : 0);
        NotifyChanged();
    }

    private void Remove(int index, int quantity)
    {
        var slot = At(index);
        int remaining = slot.quantity - quantity;
        state.slots[index] = remaining > 0 ? new ItemStack(slot.item, remaining) : default;
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        Revision++;
        Changed?.Invoke();
    }

    private static bool IsKey(ItemStack slot, string id) => slot.item != null &&
        slot.item.Category == ItemCategory.Key && slot.item.Id == id;

    private static bool ValidIndex(InventorySnapshot snapshot, int index, ItemCategory category) =>
        index == -1 || (index >= 0 && index < Capacity && snapshot.slots[index].item != null &&
        snapshot.slots[index].item.Category == category);
}
