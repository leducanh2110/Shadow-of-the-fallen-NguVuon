using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class DamageHazard : MonoBehaviour
{
    [SerializeField, Min(1)] private int damage = 20;
    [SerializeField, Min(0f)] private float knockbackSpeed = 3.5f;

    private void OnTriggerStay2D(Collider2D other)
    {
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null || !player.TryGetComponent(out Health health))
            return;

        Vector2 away = player.transform.position - transform.position;
        if (away.sqrMagnitude < 0.001f)
            away = -player.FacingDirection;
        health.TryTakeDamage(new DamageInfo(damage, away, knockbackSpeed));
    }
}
