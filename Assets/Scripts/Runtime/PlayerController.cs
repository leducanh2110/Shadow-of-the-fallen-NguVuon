using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public sealed class PlayerController : MonoBehaviour
{
    private enum Facing { Down, Up, Left, Right }

    private static readonly int FacingParameter = Animator.StringToHash("Facing");
    private static readonly int MovingParameter = Animator.StringToHash("IsMoving");

    [SerializeField] private InputActionAsset inputActions;
    [SerializeField, Min(0f)] private float movementSpeed = 4f;

    private Rigidbody2D body;
    private Animator animator;
    private InputAction moveAction;
    private PlayerCombat combat;
    private PlayerInventory inventory;
    private Vector2 movement;
    private Facing facing = Facing.Down;

    public InputActionAsset InputActions => inputActions;
    public Vector2 Movement => movement;
    public Vector2 FacingDirection => facing switch
    {
        Facing.Up => Vector2.up,
        Facing.Left => Vector2.left,
        Facing.Right => Vector2.right,
        _ => Vector2.down
    };

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        combat = GetComponent<PlayerCombat>();
        inventory = GetComponent<PlayerInventory>();
        // Give each controller ownership of its action without disabling the shared asset.
        moveAction = inputActions.FindAction("Player/Move", throwIfNotFound: true).Clone();
    }

    private void OnEnable() => moveAction.Enable();

    private void OnDisable()
    {
        moveAction?.Disable();
        movement = Vector2.zero;
        if (body != null)
            body.linearVelocity = Vector2.zero;
    }

    private void OnDestroy() => moveAction?.Dispose();

    private void Update()
    {
        if (InventoryScreen.BlocksWorld)
        {
            movement = Vector2.zero;
            animator.SetBool(MovingParameter, false);
            return;
        }
        movement = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        bool isMoving = movement.sqrMagnitude > 0.0001f;
        bool canMove = combat == null || combat.IsFree;
        if (isMoving && canMove)
            UpdateFacing();
        if (!isMoving)
            movement = Vector2.zero;

        animator.SetInteger(FacingParameter, (int)facing);
        animator.SetBool(MovingParameter, isMoving && canMove);
    }

    private void FixedUpdate()
    {
        Vector2 velocity = movement * movementSpeed * (inventory != null ? inventory.MovementMultiplier : 1f);
        if (combat != null && !combat.IsFree)
            velocity = combat.ActionVelocity;
        body.linearVelocity = velocity;
    }

    private void UpdateFacing()
    {
        float horizontal = Mathf.Abs(movement.x);
        float vertical = Mathf.Abs(movement.y);
        // At a diagonal tie, keep the previous facing axis to avoid rapid direction changes.
        bool wasHorizontal = facing == Facing.Left || facing == Facing.Right;
        bool faceHorizontally = Mathf.Approximately(horizontal, vertical)
            ? wasHorizontal
            : horizontal > vertical;

        facing = faceHorizontally
            ? (movement.x < 0f ? Facing.Left : Facing.Right)
            : (movement.y < 0f ? Facing.Down : Facing.Up);
    }
}
