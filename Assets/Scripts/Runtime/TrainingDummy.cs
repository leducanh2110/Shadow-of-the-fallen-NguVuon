using UnityEngine;

[RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(Collider2D))]
public sealed class TrainingDummy : MonoBehaviour
{
    [SerializeField] private GameObject healthBar;
    [SerializeField] private Transform fill;
    private Health health;
    private Rigidbody2D body;
    private Collider2D hurtbox;
    private Vector3 fullScale;
    private Vector3 fullPosition;

    private void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponent<Rigidbody2D>();
        hurtbox = GetComponent<Collider2D>();
        fullScale = fill.localScale;
        fullPosition = fill.localPosition;
    }

    private void OnEnable()
    {
        health.Changed += SetBar;
        health.Damaged += KnockBack;
        health.Died += Fall;
    }

    private void OnDisable()
    {
        health.Changed -= SetBar;
        health.Damaged -= KnockBack;
        health.Died -= Fall;
    }

    private void SetBar(int current, int maximum)
    {
        float fraction = (float)current / maximum;
        Vector3 scale = fullScale;
        scale.x *= fraction;
        fill.localScale = scale;
        fill.localPosition = fullPosition + Vector3.left * (9f / 16f * fullScale.x * (1f - fraction));
    }

    private void KnockBack(DamageInfo damage) =>
        body.AddForce(damage.Direction * (damage.KnockbackSpeed * body.mass), ForceMode2D.Impulse);

    private void Fall()
    {
        hurtbox.enabled = false;
        body.simulated = false;
        healthBar.SetActive(false);
        GetComponent<SpriteRenderer>().flipY = true;
    }
}
