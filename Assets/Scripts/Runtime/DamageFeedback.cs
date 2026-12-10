using UnityEngine;

[RequireComponent(typeof(Health))]
public sealed class DamageFeedback : MonoBehaviour
{
    [SerializeField] private FloatingDamageNumber numberPrefab;
    [SerializeField] private Color flashColor = new Color(1f, 0.38f, 0.38f);
    [SerializeField, Min(0f)] private float flashDuration = 0.12f;
    private Health health;
    [SerializeField] private SpriteRenderer artwork;
    private Color normalColor;
    private float flashUntil;

    private void Awake()
    {
        health = GetComponent<Health>();
        if (artwork == null)
            artwork = GetComponent<SpriteRenderer>();
        if (artwork != null)
            normalColor = artwork.color;
    }

    private void OnEnable() => health.Damaged += OnDamage;

    private void OnDisable()
    {
        health.Damaged -= OnDamage;
        if (artwork != null)
            artwork.color = normalColor;
    }

    private void Update()
    {
        if (flashUntil > 0f && Time.time >= flashUntil)
        {
            artwork.color = normalColor;
            flashUntil = 0f;
        }
    }

    private void OnDamage(DamageInfo damage)
    {
        if (artwork != null && flashDuration > 0f)
        {
            artwork.color = GameOptions.Current.reduceFlashes ? Color.Lerp(normalColor, flashColor, 0.17f) :
                Color.Lerp(normalColor, flashColor, 0.8f);
            flashUntil = Time.time + flashDuration;
        }
        if (numberPrefab != null)
            Instantiate(numberPrefab, transform.position + Vector3.up * 1.1f, Quaternion.identity)
                .Show(damage.Amount, damage.Direction, CompareTag("Player"));
    }
}
