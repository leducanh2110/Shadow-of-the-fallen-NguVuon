using UnityEngine;

[RequireComponent(typeof(Health))]
public sealed class EnemyLoot : MonoBehaviour
{
    [SerializeField] private EnemyLootTable table;
    [SerializeField] private WorldPickup pickupPrefab;
    private Health health;
    private bool dropped;

    private void Awake() => health = GetComponent<Health>();
    private void OnEnable() => health.Died += Drop;
    private void OnDisable() => health.Died -= Drop;

    private void Drop()
    {
        if (dropped || table == null || pickupPrefab == null) return;
        dropped = true;
        Vector2 position = transform.position;
        int gold = Random.Range(table.minimumGold, Mathf.Max(table.minimumGold, table.maximumGold) + 1);
        SpawnSafe(table.currency, gold, position);
        if (Random.value < table.bonusChance)
            SpawnSafe(table.bonusItem, 1, position);
    }

    private void SpawnSafe(ItemDefinition item, int count, Vector2 position)
    {
        if (count <= 0 || item == null || pickupPrefab.Spawn(item, count, position) != null) return;
        var player = GameObject.FindWithTag("Player");
        if (player != null)
            pickupPrefab.Spawn(item, count, player.transform.position);
    }
}
