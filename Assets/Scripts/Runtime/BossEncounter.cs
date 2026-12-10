using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossEncounter : MonoBehaviour
{
    [SerializeField] private BossBrain boss;
    [SerializeField] private BossHud hud;
    [SerializeField] private BoxCollider2D[] gates;
    [SerializeField] private Rect arena;
    [SerializeField] private AudioSource music;
    [SerializeField] private AudioClip bossMusic;
    [SerializeField] private Light2D arenaLight;
    [SerializeField] private ItemDefinition gold;
    [SerializeField] private ItemDefinition potion;
    [SerializeField] private WorldPickup pickup;
    [SerializeField] private Transform reward;
    [SerializeField] private int goldReward = 40;
    private bool active;
    private Health playerHealth;
    private PlayerInventory playerInventory;
    private ArenaNavigation navigation;
    private DungeonCameraFollow follow;
    private AudioClip explorationMusic;

    public event Action CompletedEncounter;
    public bool Active => active;
    public bool Completed { get; private set; }
    public BossBrain Boss => boss;

    public void RestoreDefeated()
    {
        active = Completed = true;
        boss.gameObject.SetActive(false);
    }

    private void OnTriggerStay2D(Collider2D collider)
    {
        if (!RunContext.AdventureAllowed || active || GameSession.BlocksWorld || collider.attachedRigidbody == null ||
            !collider.attachedRigidbody.TryGetComponent(out PlayerInventory player) || !player.IsAlive) return;
        StartCoroutine(Introduce(player));
    }

    private IEnumerator Introduce(PlayerInventory player)
    {
        active = true;
        playerInventory = player;
        playerHealth = player.GetComponent<Health>();
        navigation = FindFirstObjectByType<ArenaNavigation>();
        follow = Camera.main.GetComponent<DungeonCameraFollow>();
        GameSession.Active.LockIntro(true);
        playerHealth.GrantInvulnerability(1.85f);
        playerHealth.Died += OnPlayerDeath;
        SetGates(true);
        boss.gameObject.SetActive(true);
        boss.Prepare(playerHealth, navigation, arena);
        boss.PhaseChanged += PhaseChanged;
        boss.Defeated += Win;
        hud.Track(boss);
        hud.Announce(boss.Profile.bossName, boss.Profile.title, 1.55f);
        follow.Focus(boss.transform);
        PresentationFx.Ring(boss.transform.position, boss.Profile.warningTint, 1.35f, 15);
        if (arenaLight != null) arenaLight.color = boss.Profile.warningTint;
        if (music != null && bossMusic != null)
        {
            explorationMusic = music.clip;
            music.GetComponent<MusicGain>()?.SwitchTo(bossMusic);
        }
        yield return new WaitForSeconds(1.65f);
        follow.Focus(null);
        GameSession.Active.LockIntro(false);
        if (!playerHealth.IsDead) boss.Begin();
    }

    private void PhaseChanged(int phase)
    {
        hud.Announce(boss.Profile.phaseNames[phase - 1], "THE ARENA SHIFTS", 0.88f);
        if (arenaLight != null)
        {
            arenaLight.color = boss.Profile.rageTint;
            arenaLight.intensity = 0.65f + phase * 0.19f;
            arenaLight.GetComponent<DungeonLantern>()?.SetIntensity(arenaLight.intensity);
        }
        follow.Shake();
        PresentationFx.Ring(boss.transform.position, boss.Profile.rageTint, 1.42f, 15);
    }

    private void Win()
    {
        if (!RunContext.AdventureAllowed || Completed) return;
        Completed = true;
        SetGates(false);
        hud.Announce("GUARDIAN DEFEATED", "Gate open   /   Claim the reward", 1.7f);
        if (arenaLight != null)
        {
            arenaLight.color = new Color32(162, 227, 194, 255);
            arenaLight.intensity = 0.64f;
            arenaLight.GetComponent<DungeonLantern>()?.SetIntensity(arenaLight.intensity);
        }
        if (explorationMusic != null)
        {
            music.GetComponent<MusicGain>()?.SwitchTo(explorationMusic);
        }
        int remaining = goldReward;
        playerInventory.Collect(gold, ref remaining);
        if (pickup.Spawn(potion, 1, reward.position) == null)
            pickup.Spawn(potion, 1, playerInventory.transform.position);
        PresentationFx.Ring(reward.position, new Color32(242, 201, 133, 217), 0.95f, 10);
        CompletedEncounter?.Invoke();
        GameSession.Active?.QueueGuardianSave();
    }

    private void SetGates(bool locked)
    {
        foreach (var gate in gates)
        {
            gate.enabled = locked;
            gate.GetComponent<SpriteRenderer>().enabled = locked;
        }
        navigation.Rebuild();
    }

    private void OnPlayerDeath()
    {
        boss.Abort();
        follow.Focus(null);
        hud.Hide();
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDeath;
        if (boss == null) return;
        boss.PhaseChanged -= PhaseChanged;
        boss.Defeated -= Win;
    }
}
