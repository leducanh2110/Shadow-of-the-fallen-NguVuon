using System;
using UnityEngine;

public interface IDamageable
{
    bool TryTakeDamage(DamageInfo damage);
}

public interface IDamageGuard { bool Blocks(DamageInfo hit); }

public readonly struct DamageInfo
{
    public readonly int Amount;
    public readonly Vector2 Direction;
    public readonly float KnockbackSpeed;

    public DamageInfo(int amount, Vector2 direction, float knockbackSpeed = 0f)
    {
        Amount = amount;
        Direction = direction.normalized;
        KnockbackSpeed = Mathf.Max(0f, knockbackSpeed);
    }
}

[DisallowMultipleComponent]
public sealed class Health : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1)] private int maximum = 100;
    [SerializeField, Min(0f)] private float damageInvulnerability = 0.45f;
    private IDamageGuard guard;
    private float invulnerableUntil;
    private int maximumBonus;

    public int Current { get; private set; }
    public int Maximum => maximum + maximumBonus;
    public bool IsDead => Current == 0;
    public bool IsInvulnerable => Time.time < invulnerableUntil;

    public event Action<int, int> Changed;
    public event Action<DamageInfo> Damaged;
    public event Action Died;

    private void Awake() { guard=GetComponent<IDamageGuard>(); Current = Maximum; }

    public void SetBaseMaximum(int value)
    {
        maximum=Mathf.Max(1,value);Current=Maximum;Changed?.Invoke(Current,Maximum);
    }

    // Used on a fresh scene player after equipment has recomputed the maximum.
    public void RestoreCurrent(int amount)
    {
        Current = Mathf.Clamp(amount, 1, Maximum);
        Changed?.Invoke(Current, Maximum);
    }

    public void SetMaximumBonus(int bonus)
    {
        bonus = Mathf.Clamp(bonus, 0, int.MaxValue - maximum);
        if (maximumBonus == bonus) return;
        maximumBonus = bonus;
        Current = Mathf.Min(Current, Maximum);
        Changed?.Invoke(Current, Maximum);
    }

    public bool TryTakeDamage(DamageInfo damage)
    {
        if (IsDead || IsInvulnerable || damage.Amount <= 0)
            return false;

        // A block consumes this contact without damage events, so a single strike cannot retry it.
        if (guard != null && guard.Blocks(damage)) return true;
        int applied = Mathf.Min(Current, damage.Amount);
        Current -= applied;
        // A listener can apply more damage. Only the call that crosses zero owns death.
        bool diedNow = Current == 0;
        GrantInvulnerability(damageInvulnerability);
        Changed?.Invoke(Current, Maximum);
        Damaged?.Invoke(new DamageInfo(applied, damage.Direction, damage.KnockbackSpeed));
        if (diedNow)
            Died?.Invoke();
        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0 || Current == Maximum)
            return;
        if(GetComponent<PlayerInventory>()!=null)amount=DifficultyRules.Healing(amount);
        Current += Mathf.Min(amount, Maximum - Current);
        Changed?.Invoke(Current, Maximum);
    }

    public void GrantInvulnerability(float duration) =>
        invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + duration);
}
