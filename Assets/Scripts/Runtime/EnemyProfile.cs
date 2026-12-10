using UnityEngine;

[CreateAssetMenu(menuName = "Finalterm/Enemy Combat")]
public sealed class EnemyProfile : ScriptableObject
{
    public EnemyBrain.Species species;
    [Min(1)] public int maximumHealth=50;
    public Color warningTint = new Color32(246,131,111,255);
    public AudioClip windupCue, attackCue;
    [Range(.5f,2f)] public float cuePitch=1;
    [Min(1)] public int damage = 10;
    [Min(0.1f)] public float moveSpeed = 1.3f, detectionRange = 5, attackRange = 0.8f,
        cooldown = 1.5f, leash = 7, patrolRadius = 1.35f;
    [Min(0.05f)] public float windup = 0.42f, attackDuration = 0.24f, recovery = 0.42f;
    [Min(0)] public float dashSpeed = 3.6f, retreatDuration = 0.44f, knockback = 2.7f;
    [Min(0.05f)] public float hurtDuration = 0.16f;
    [Min(0.1f)] public float preferredDistance = 2.6f, projectileSpeed = 5.2f, projectileLifetime = 1.7f;
}
