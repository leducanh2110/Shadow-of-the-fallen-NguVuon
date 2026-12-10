using UnityEngine;

[RequireComponent(typeof(PlayerCombat), typeof(Health), typeof(SpriteRenderer))]
public sealed class PlayerPresentation : MonoBehaviour
{
    private PlayerCombat combat;
    private Health health;
    private SpriteRenderer artwork;
    private Vector2 previous;
    private Vector2 lastEcho;
    private float stepDistance;
    private float nextEcho;
    private int lastHp;
    private bool useAlternativeStep, wasDodging;
    private static readonly Color Dust = new Color32(188, 171, 147, 165);
    private static readonly Color Echo = new Color32(133, 196, 182, 106);
    private static readonly Color Heal = new Color32(138, 229, 196, 217);

    private void Awake()
    {
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        artwork = GetComponent<SpriteRenderer>();
        previous = transform.position;
    }

    private void OnEnable() { lastHp = 0; health.Changed += OnHealth; }
    private void Start() => lastHp = health.Current;
    private void OnDisable() => health.Changed -= OnHealth;

    private void OnHealth(int current, int maximum)
    {
        if (lastHp > 0 && current > lastHp && !GameSession.BlocksWorld)
        {
            PresentationFx.Ring(transform.position, Heal, 0.36f, 10);
            PresentationFx.Burst(transform.position + Vector3.up * 0.48f, Heal, 8, Vector2.up);
            PresentationFx.Cue(PresentationLibrary.Current?.heal, transform.position, 0.28f);
        }
        lastHp = current;
    }

    private void LateUpdate()
    {
        Vector2 point = transform.position;
        Vector2 displacement = point - previous;
        previous = point;
        if (InventoryScreen.BlocksWorld || health.IsDead || displacement.sqrMagnitude > 0.65f) return;
        if (combat.IsDodging && !wasDodging) lastEcho = point;
        wasDodging = combat.IsDodging;
        if (wasDodging && (point - lastEcho).sqrMagnitude > 0.0225f && Time.time >= nextEcho)
        {
            nextEcho = Time.time + 0.055f;
            lastEcho = point;
            if (!GameOptions.Current.reduceFlashes) PresentationFx.Afterimage(artwork, Echo);
        }
        if (!combat.IsFree) { stepDistance = 0; return; }
        stepDistance += displacement.magnitude;
        if (stepDistance < 0.76f) return;
        stepDistance = 0;
        var library = PresentationLibrary.Current;
        useAlternativeStep = !useAlternativeStep;
        PresentationFx.Burst(point, Dust, 3, -displacement.normalized, 0.62f, 0.32f);
        PresentationFx.Cue(useAlternativeStep ? library?.stepA : library?.stepB, point, 0.17f);
    }
}
