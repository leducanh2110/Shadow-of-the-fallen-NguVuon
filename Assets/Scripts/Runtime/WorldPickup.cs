using UnityEngine;
using UnityEngine.Tilemaps;

[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
public sealed class WorldPickup : DungeonInteractable
{
    [SerializeField] private ItemDefinition item;
    [SerializeField, Min(1)] private int quantity = 1;
    [SerializeField] private SpriteRenderer halo;
    private static readonly Vector2[] Directions =
    {
        Vector2.down, Vector2.right, Vector2.left, Vector2.up,
        new Vector2(0.707f, -0.707f), new Vector2(-0.707f, -0.707f),
        new Vector2(0.707f, 0.707f), new Vector2(-0.707f, 0.707f)
    };
    private float autoRetry;
    private string takePrompt;
    public ItemDefinition Item => item;
    public int Quantity => quantity;

    public void Restore(ItemDefinition definition, int count)
    {
        item = definition;
        quantity = count;
        UpdateArt();
    }

    public override bool Available => base.Available && item != null && quantity > 0 && item.Category != ItemCategory.Currency;
    public override string Prompt(PlayerInventory inventory) => takePrompt;

    private void Awake() => UpdateArt();

    public override void Interact(PlayerInventory inventory)
    {
        if (InventoryScreen.BlocksWorld || quantity <= 0 || item == null) return;
        int before = quantity;
        inventory.Collect(item, ref quantity);
        if (quantity < before)
        {
            RefreshPrompt();
            PresentationFx.Burst(transform.position, item.Accent, item.Rarity >= ItemRarity.Rare ? 10 : 4,
                Vector2.up, 0.98f, 0.37f);
        }
        if (quantity == 0)
        {
            GetComponent<Collider2D>().enabled = false;
            Destroy(gameObject);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (item == null || item.Category != ItemCategory.Currency || Time.time < autoRetry ||
            other.attachedRigidbody == null || !other.attachedRigidbody.TryGetComponent(out PlayerInventory inventory))
            return;
        if (Physics2D.Linecast(transform.position, inventory.transform.position, LayerMask.GetMask("DungeonWalls")).collider != null)
            return;
        autoRetry = Time.time + 0.3f;
        Interact(inventory);
    }

    public WorldPickup Spawn(ItemDefinition definition, int count, Vector2 origin)
    {
        if (definition == null || count <= 0) return null;
        Physics2D.SyncTransforms();
        var floor = GameObject.Find("Ground")?.GetComponent<Tilemap>();
        int walls = LayerMask.GetMask("DungeonWalls");
        for (int ring = 1; ring <= 6; ring++)
        foreach (var direction in Directions)
        {
            Vector2 point = origin + direction * (0.36f * ring);
            if (!Safe(point, origin, floor, walls)) continue;
            var drop = Instantiate(this, point, Quaternion.identity);
            drop.item = definition;
            drop.quantity = count;
            drop.UpdateArt();
            return drop;
        }
        if (!Safe(origin, origin, floor, walls)) return null;
        var fallback = Instantiate(this, origin, Quaternion.identity);
        fallback.item = definition;
        fallback.quantity = count;
        fallback.UpdateArt();
        return fallback;
    }

    private static bool Safe(Vector2 point, Vector2 origin, Tilemap floor, int walls)
    {
        if (floor != null && !floor.HasTile(floor.WorldToCell(point))) return false;
        if (Physics2D.Linecast(origin, point, walls).collider != null) return false;
        foreach (var collider in Physics2D.OverlapCircleAll(point, 0.25f))
            if ((walls & (1 << collider.gameObject.layer)) != 0 ||
                collider.GetComponent<DungeonHazard>() != null || collider.GetComponent<DamageHazard>() != null ||
                collider.GetComponent<WorldPickup>() != null)
                return false;
        return true;
    }

    private void UpdateArt()
    {
        RefreshPrompt();
        GetComponent<SpriteRenderer>().sprite = item != null ? item.Icon : null;
        if (halo == null) return;
        halo.enabled = item != null;
        if (item != null)
        {
            var color = item.Accent;
            color.a = item.Rarity == ItemRarity.Common ? 0.35f : 0.65f;
            halo.color = color;
        }
    }

    private void RefreshPrompt() => takePrompt = item == null ? null : quantity > 1 ?
        $"Take {item.DisplayName} ×{quantity}" : "Take " + item.DisplayName;
}
