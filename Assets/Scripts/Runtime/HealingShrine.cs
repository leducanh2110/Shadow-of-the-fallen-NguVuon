using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Collider2D))]
public sealed class HealingShrine : DungeonInteractable
{
    [SerializeField, Min(1)] private int healing = 35;
    [SerializeField] private PlayerController player;
    private Health health;
    private InputAction interactAction;
    private bool playerNearby;
    public override bool Hold => true;
    public override string Prompt(PlayerInventory inventory) => "Heal";
    public override void Interact(PlayerInventory inventory)
    {
        int before = health.Current;
        health.Heal(healing);
        inventory.Tell(health.Current > before ? $"+{health.Current - before} HP" : "Already at full health");
    }

    private void Awake()
    {
        health = player.GetComponent<Health>();
        if (!player.TryGetComponent<PlayerInteraction>(out _))
            interactAction = player.InputActions.FindAction("Player/Interact", true).Clone();
    }

    private void OnEnable() => interactAction?.Enable();
    private void OnDisable() => interactAction?.Disable();
    private void OnDestroy() => interactAction?.Dispose();

    private void Update()
    {
        if (!InventoryScreen.BlocksWorld && playerNearby && interactAction != null && interactAction.WasPerformedThisFrame())
            health.Heal(healing);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.attachedRigidbody != null && other.attachedRigidbody.gameObject == player.gameObject)
            playerNearby = true;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.attachedRigidbody != null && other.attachedRigidbody.gameObject == player.gameObject)
            playerNearby = false;
    }
}
