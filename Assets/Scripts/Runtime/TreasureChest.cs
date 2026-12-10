using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class TreasureChest : DungeonInteractable
{
    [SerializeField] private ItemStack[] rewards;
    [SerializeField] private string keyId;
    [SerializeField] private DungeonRoom requiredRoom;
    [SerializeField] private WorldPickup pickupPrefab;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private AudioClip openCue;
    [SerializeField] private SpriteBurst sparkle;
    public bool IsOpen { get; private set; }
    public override bool Available => base.Available && !IsOpen;
    private Color sealedTint;

    public void RestoreOpen()
    {
        IsOpen = true;
        GetComponent<SpriteRenderer>().sprite = openSprite;
    }

    private void Awake() => sealedTint = GetComponent<SpriteRenderer>().color;

    private void OnEnable()
    {
        if (requiredRoom == null) return;
        requiredRoom.Cleared += OnRoomCleared;
        if (requiredRoom.IsClear) OnRoomCleared(requiredRoom);
        else GetComponent<SpriteRenderer>().color = Color.Lerp(sealedTint, Color.gray, 0.52f);
    }

    private void OnDisable()
    {
        if (requiredRoom != null) requiredRoom.Cleared -= OnRoomCleared;
    }

    private void OnRoomCleared(DungeonRoom room) => GetComponent<SpriteRenderer>().color = sealedTint;

    public override string Prompt(PlayerInventory inventory) =>
        requiredRoom != null && !requiredRoom.IsClear ? "Clear the room to unseal" :
        !string.IsNullOrEmpty(keyId) && !inventory.HasKey(keyId) ? "Chest needs a Gold Key" : "Open chest";

    public override void Interact(PlayerInventory inventory)
    {
        if (!Available || !inventory.IsAlive || (requiredRoom != null && !requiredRoom.IsClear) ||
            (!string.IsNullOrEmpty(keyId) && !inventory.HasKey(keyId))) return;

        var drops = new List<WorldPickup>(rewards.Length);
        foreach (var reward in rewards)
        {
            var drop = pickupPrefab.Spawn(reward.item, reward.quantity, inventory.transform.position);
            if (drop == null)
            {
                foreach (var pending in drops)
                {
                    pending.gameObject.SetActive(false);
                    Destroy(pending.gameObject);
                }
                inventory.Tell("Clear space near the chest");
                return;
            }
            drops.Add(drop);
        }
        if (!string.IsNullOrEmpty(keyId)) inventory.ConsumeKey(keyId);
        RestoreOpen();
        if (sparkle != null) Instantiate(sparkle, transform.position, Quaternion.identity);
        PresentationFx.Ring(transform.position, new Color32(250, 209, 143, 234), 0.42f, 10);
        inventory.Tell("Treasure uncovered", openCue);
    }
}
