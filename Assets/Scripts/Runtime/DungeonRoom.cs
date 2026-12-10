using System;
using UnityEngine;

// Markers stay available to future door and reward systems even before the encounter starts.
[RequireComponent(typeof(BoxCollider2D))]
public sealed class DungeonRoom : MonoBehaviour
{
    [SerializeField] private string roomId;
    [SerializeField] private Health[] residents = Array.Empty<Health>();
    [SerializeField] private Transform entryPoint;
    [SerializeField] private Transform rewardPoint;
    [SerializeField] private Transform bossPoint;
    [SerializeField] private Transform futureGate;
    [SerializeField] private Transform futureExit;
    private int living;

    public string RoomId => roomId;
    public Transform EntryPoint => entryPoint;
    public Transform RewardPoint => rewardPoint;
    public Transform BossPoint => bossPoint;
    public Transform FutureGate => futureGate;
    public Transform FutureExit => futureExit;
    public bool IsActive { get; private set; }
    public bool IsClear { get; private set; }
    public event Action<DungeonRoom> Entered;
    public event Action<DungeonRoom> Cleared;

    public void RestoreClear()
    {
        IsActive = true;
        IsClear = true;
        foreach (var resident in residents)
            if (resident != null) resident.gameObject.SetActive(false);
        Cleared?.Invoke(this);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!RunContext.AdventureAllowed || IsActive || other.attachedRigidbody == null ||
            !other.attachedRigidbody.TryGetComponent(out PlayerController player) ||
            player.GetComponent<Health>().IsDead)
            return;

        IsActive = true;
        foreach (var enemy in residents)
        {
            if (enemy == null || enemy.TryGetComponent<WorldSaveId>(out var saved) && saved.Removed) continue;
            enemy.gameObject.SetActive(true);
            if (enemy.IsDead) continue;
            living++;
            enemy.Died += OnResidentDied;
        }
        Entered?.Invoke(this);
        if (living == 0) Finish();
    }

    private void OnResidentDied()
    {
        if (--living == 0) Finish();
    }

    private void Finish()
    {
        IsClear = true;
        Cleared?.Invoke(this);
    }

    private void OnDestroy()
    {
        foreach (var enemy in residents)
            if (enemy != null) enemy.Died -= OnResidentDied;
    }
}
