using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
public sealed class LockedDungeonDoor : DungeonInteractable
{
    [SerializeField] private string keyId = "gold_key";
    [SerializeField] private AudioClip openCue;
    public bool IsOpen { get; private set; }
    public override bool Available => base.Available && !IsOpen;
    public override string Prompt(PlayerInventory inventory) =>
        inventory.HasKey(keyId) ? "Unlock gate" : "Gate needs a Gold Key";

    public void RestoreOpen()
    {
        IsOpen = true;
        GetComponent<BoxCollider2D>().enabled = false;
        GetComponent<SpriteRenderer>().enabled = false;
    }

    public override void Interact(PlayerInventory inventory)
    {
        if (!Available || !inventory.IsAlive || !inventory.ConsumeKey(keyId)) return;
        RestoreOpen();
        FindFirstObjectByType<ArenaNavigation>()?.Rebuild();
        PresentationFx.Burst(transform.position, new Color32(211, 180, 123, 192), 6, Vector2.up, 0.74f);
        inventory.Tell("Gate unlocked", openCue);
    }
}
