using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(30)]
[RequireComponent(typeof(PlayerInventory), typeof(PlayerController))]
public sealed class PlayerInteraction : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float reach = 1.35f;
    private readonly List<Collider2D> nearby = new List<Collider2D>(12);
    private PlayerInventory inventory;
    private InputAction interact;
    private DungeonInteractable held;
    private string promptBody, fullPrompt;
    private bool promptHolds;
    private int walls;
    public string CurrentPrompt { get; private set; }
    public Transform PromptTarget { get; private set; }

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        interact = GetComponent<PlayerController>().InputActions.FindAction("Player/Interact", true).Clone();
        walls = LayerMask.GetMask("DungeonWalls");
    }

    private void OnEnable() => interact.Enable();
    private void OnDisable() => interact.Disable();
    private void OnDestroy() => interact.Dispose();

    private void Update()
    {
        CurrentPrompt = null;
        PromptTarget = null;
        if (InventoryScreen.BlocksWorld || !inventory.IsAlive)
        {
            held = null;
            return;
        }

        DungeonInteractable current = GetNearest();
        if (current == null)
        {
            held = null;
            return;
        }
        string body = current.Prompt(inventory);
        if (fullPrompt == null || promptBody != body || promptHolds != current.Hold)
        {
            promptBody = body;
            promptHolds = current.Hold;
            fullPrompt = (promptHolds ? "HOLD E  " : "E  ") + body;
        }
        CurrentPrompt = fullPrompt;
        PromptTarget = current.transform;
        if (held != current) held = null;
        if (interact.WasPressedThisFrame())
        {
            if (current.Hold) held = current;
            else current.Interact(inventory);
        }
        if (held == current && interact.WasPerformedThisFrame())
        {
            current.Interact(inventory);
            held = null;
        }
    }

    private DungeonInteractable GetNearest()
    {
        Vector2 origin = transform.position;
        var filter = new ContactFilter2D { useTriggers = true };
        DungeonInteractable best = null;
        float distance = reach * reach;
        Physics2D.OverlapCircle(origin, reach, filter, nearby);
        foreach (var collider in nearby)
        {
            if (!collider.TryGetComponent(out DungeonInteractable candidate) || !candidate.Available)
                continue;
            Vector2 point = collider.ClosestPoint(origin);
            float score = (point - origin).sqrMagnitude;
            if (score > distance || (Mathf.Approximately(score, distance) && best != null &&
                candidate.GetInstanceID() > best.GetInstanceID())) continue;
            var hit = Physics2D.Linecast(origin, point, walls).collider;
            if (hit != null && hit != collider) continue;
            best = candidate;
            distance = score;
        }
        return best;
    }
}
