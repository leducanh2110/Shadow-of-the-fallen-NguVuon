using UnityEngine;

[RequireComponent(typeof(BoxCollider2D), typeof(SpriteRenderer))]
public sealed class DungeonHazard : MonoBehaviour
{
    public enum Phase { Safe, Warning, Active }

    [SerializeField] private bool continuous;
    [SerializeField, Min(1)] private int damage = 12;
    [SerializeField, Min(0.1f)] private float warningDuration = 0.65f;
    [SerializeField, Min(0.1f)] private float activeDuration = 0.65f;
    [SerializeField, Min(0.1f)] private float cooldown = 1.55f;
    [SerializeField, Min(0f)] private float phaseOffset;
    [SerializeField] private Sprite safe;
    [SerializeField] private Sprite warning;
    [SerializeField] private Sprite armed;
    private SpriteRenderer artwork;
    private int lastHitCycle = -1;
    private float repeatAt;

    public Phase CurrentPhase { get; private set; }

    private void Awake() => artwork = GetComponent<SpriteRenderer>();

    private void Update()
    {
        CurrentPhase = PhaseAt(Time.time);
        artwork.sprite = CurrentPhase == Phase.Active ? armed : CurrentPhase == Phase.Warning ? warning : safe;
    }

    private Phase PhaseAt(float time)
    {
        if (continuous) return Phase.Active;
        float elapsed = Mathf.Repeat(time + phaseOffset, cooldown + warningDuration + activeDuration);
        if (elapsed < cooldown) return Phase.Safe;
        return elapsed < cooldown + warningDuration ? Phase.Warning : Phase.Active;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (PhaseAt(Time.time) != Phase.Active || other.attachedRigidbody == null ||
            !other.attachedRigidbody.TryGetComponent(out PlayerController player))
            return;

        int cycle = Mathf.FloorToInt((Time.time + phaseOffset) / (cooldown + warningDuration + activeDuration));
        if (continuous ? Time.time < repeatAt : cycle == lastHitCycle)
            return;

        Vector2 away = (Vector2)(player.transform.position - transform.position);
        if (away.sqrMagnitude < 0.01f) away = -player.FacingDirection;
        if (!player.GetComponent<Health>().TryTakeDamage(new DamageInfo(damage, away, 3.8f)))
            return;

        lastHitCycle = cycle;
        repeatAt = Time.time + cooldown;
    }
}
