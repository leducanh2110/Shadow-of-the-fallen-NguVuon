using System;
using UnityEngine;

[Serializable]
public sealed class WeaponStrike
{
    [Min(1)] public int damage = 20;
    [Min(0.08f)] public float duration = 0.32f;
    [Range(0, 0.95f)] public float activeStart = 0.25f;
    [Range(0, 1)] public float activeEnd = 0.65f;
}

// Optional on legacy items: absent profiles deliberately use the original scene tuning.
[CreateAssetMenu(menuName = "Finalterm/Weapon Combat")]
public sealed class WeaponProfile : ScriptableObject
{
    public enum Motion { Slash, Sweep, Thrust, Paired }
    public Motion motion;
    public WeaponStrike[] combo = { new WeaponStrike() };
    [Min(0)] public float recovery = 0.28f;
    [Min(0.05f)] public float reach = 1.55f, width = 1.1f;
    [Min(0)] public float knockback = 2.3f;
    public Color tint = new Color32(222, 238, 245, 233);
    public Sprite inHand;
    public AudioClip swing, impact;
    [Range(0.5f, 2)] public float pitch = 1;
    public string summary;
    public bool IsValid => combo != null && combo.Length > 0 && Array.TrueForAll(combo,
        s => s != null && s.damage > 0 && s.duration >= 0.08f && s.activeStart >= 0 &&
        s.activeEnd >= s.activeStart && s.activeEnd <= 1) && reach > 0 && width > 0 && recovery >= 0;
}
