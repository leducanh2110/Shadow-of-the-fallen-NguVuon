using UnityEngine;

[CreateAssetMenu(menuName = "Finalterm/Boss Profile")]
public sealed class BossProfile : ScriptableObject
{
    public string bossName;
    public string title;
    public bool slime;
    public float[] thresholds;
    public string[] phaseNames;
    [Min(0.1f)] public float movement = 1.55f;
    [Min(0.1f)] public float windup = 0.78f;
    [Min(0.1f)] public float recovery = 1.0f;
    public int contactDamage = 10;
    public int primaryDamage = 20;
    public int chargeDamage = 25;
    public int waveDamage = 15;
    public int specialDamage = 30;
    public Color warningTint;
    public Color rageTint;
}
