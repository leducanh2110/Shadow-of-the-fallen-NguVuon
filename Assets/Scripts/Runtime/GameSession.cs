using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public sealed class RunSnapshot
{
    [Serializable] public struct Slot { public string id; public int quantity; }
    public Slot[] slots;
    public int gold, hp, maximum, flags;
    public int weaponSlot, accessorySlot;
}

// Only this root and its overlay survive a scene load. The player and scene UI are rebuilt.
public sealed partial class GameSession : MonoBehaviour
{
    [SerializeField] private ItemDefinition[] catalog;
    [SerializeField] private Sprite panelArt;
    private static GameSession instance;
    public static GameSession Active => instance;
    public static bool BlocksWorld => instance != null &&
        (instance.loading || instance.outcome != 0 || instance.introLocked || instance.Paused || instance.pauseFrame == Time.frameCount || (instance.Survival != null && instance.Survival.BlocksControl) || (instance.BossRush!=null&&instance.BossRush.BlocksControl));
    private readonly Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>();
    private PlayerInventory player;
    private Health health;
    private RunSnapshot entry, pending;
    private bool loading, introLocked;
    private int outcome, flags;
    private CanvasGroup veil;
    private TextMeshProUGUI heading, detail;
    public System.Collections.Generic.IReadOnlyDictionary<string,ItemDefinition> ItemCatalog => items;
    public int Flags => flags;
    public bool IsVictory => outcome == 2 || (BossRush!=null&&BossRush.State==BossRushSession.RunState.Victory);
    public bool IsDefeated => outcome == 1 || (Survival != null && Survival.State==SurvivalSession.RunState.GameOver) || (BossRush!=null&&BossRush.State==BossRushSession.RunState.Defeat);
    public bool IsLoading => loading;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
        foreach (var item in catalog) if (item != null) items.Add(item.Id, item);
        BuildOverlay();
        SceneManager.sceneLoaded += Bind;
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= Bind;
        if (health != null) health.Died -= OnDeath;
        CleanupMode();RunContext.Clear();
        instance = null;
        Time.timeScale = 1;
        AudioListener.volume = GameOptions.Master;
    }

    private void Bind(Scene scene, LoadSceneMode mode)
    {
        bool revealMenuScene = RunMenus.ConsumePendingMenuSceneReveal();
        if (revealMenuScene)
        {
            veil.alpha = 1f;
            AudioListener.volume = 0f;
        }
        if (health != null) health.Died -= OnDeath;
        if(BindMode(scene))
        {
            if (revealMenuScene) StartCoroutine(Fade(0f, 0.42f, 0f, GameOptions.Master));
            return;
        }
        var actor = GameObject.FindWithTag("Player");
        if (actor == null || !actor.TryGetComponent(out player)) { health = null; player = null; return; }
        DungeonName = RunMenus.DungeonTitle(scene.name);
        health = actor.GetComponent<Health>();
        combat = actor.GetComponent<PlayerCombat>();
        levelBoss = FindFirstObjectByType<BossEncounter>();
        checkpoints = FindObjectsByType<SaveCheckpoint>(FindObjectsSortMode.None);
        bool retry = retrying;
        retrying = false;
        var disk = retry ? null : launchSave;
        bool newRun = launchSlot >= 0 && disk == null;
        if (launchSlot >= 0)
        {
            slot = launchSlot;
            launchSlot = -1;
            launchSave = null;
            elapsed = disk?.seconds ?? 0;
            pending = disk?.run;
        }
        if (pending != null)
        {
            var incoming = pending;
            pending = null;
            var slots = new ItemStack[PlayerInventory.Capacity];
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = incoming.slots[i];
                if (!string.IsNullOrEmpty(slot.id) && items.TryGetValue(slot.id, out var item))
                    slots[i] = new ItemStack(item, slot.quantity);
            }
            player.Restore(new InventorySnapshot { slots = slots, gold = incoming.gold,
                weaponSlot = incoming.weaponSlot, accessorySlot = incoming.accessorySlot });
            health.RestoreCurrent(incoming.hp);
            flags = incoming.flags;
        }
        else flags = 0;
        if (disk != null) RestoreWorld(disk);
        entry = disk?.entry ?? Capture();
        health.Died += OnDeath;
        lastCheckpoint = disk?.checkpoint ?? "arrival";
        guardianSave = false;
        if (disk == null && !retry && slot >= 0) WriteCheckpoint("arrival", false, newRun);
        if (disk != null && disk.completed)
        {
            outcome = 2;
            Time.timeScale = 0;
        }
        if (revealMenuScene) StartCoroutine(Fade(0f, 0.42f, 0f, GameOptions.Master));
    }

    public RunSnapshot Capture()
    {
        var pack = player.Capture();
        var slots = new RunSnapshot.Slot[pack.slots.Length];
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new RunSnapshot.Slot { id = pack.slots[i].item?.Id, quantity = pack.slots[i].quantity };
        return new RunSnapshot { slots = slots, gold = pack.gold, weaponSlot = pack.weaponSlot,
            accessorySlot = pack.accessorySlot, hp = health.Current, maximum = health.Maximum, flags = flags };
    }

    public void Mark(int bit) { if(IsAdventure)flags |= bit; }
    public void LockIntro(bool locked) => introLocked = locked;

    public bool Travel(string sceneName)
    {
        if (!IsAdventure || BlocksWorld || health == null || health.IsDead ||
            string.IsNullOrEmpty(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName)) return false;
        StartCoroutine(Load(sceneName, Capture()));
        return true;
    }

    public void Complete()
    {
        if (!IsAdventure || BlocksWorld || health == null || health.IsDead) return;
        outcome = 2;
        WriteCheckpoint("guardian", true);
        Time.timeScale = 0;
    }

    private void OnDeath()
    {
        if (!IsAdventure) { if(Mode==GameModeId.BossRush)BossRush?.HandleDeath();else Survival?.HandleDeath();return; }
        if (loading || outcome != 0) return;
        introLocked = false;
        Paused = false;
        outcome = 1;
        Time.timeScale = 0;
    }

    private void Update()
    {
        TickPersistence();
    }

    private IEnumerator Load(string destination, RunSnapshot snapshot)
    {
        CleanupMode();
        loading = true;
        Paused = false;
        introLocked = false;
        outcome = 0;
        pending = snapshot;
        Time.timeScale = 0f;
        heading.text = destination == "MainMenu" ? "Shadow of the Fallen" :
            Mode==GameModeId.BossRush?"The Last Vigil":Mode==GameModeId.Survival?"The Forsaken Arena":RunMenus.DungeonTitle(destination);
        detail.text = destination == "MainMenu" ? "Returning to the shrine" :
            "Opening passage\nRead the ground tells before you roll.";
        float volume = AudioListener.volume;
        yield return Fade(1f, 0.38f, volume, 0f);
        yield return SceneManager.LoadSceneAsync(destination);
        yield return Fade(0f, 0.42f, 0f, volume);
        heading.text = "";
        detail.text = "";
        Time.timeScale = outcome == 0 ? 1 : 0;
        loading = false;
        if (destination == "MainMenu") Destroy(gameObject);
    }

    private IEnumerator Fade(float alpha, float duration, float startVolume, float endVolume)
    {
        float start = veil.alpha;
        float elapsed = 0;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            veil.alpha = Mathf.Lerp(start, alpha, t);
            AudioListener.volume = Mathf.Lerp(startVolume, endVolume, t);
            yield return null;
        }
        veil.alpha = alpha;
        AudioListener.volume = endVolume;
    }

    private void BuildOverlay()
    {
        var root = new GameObject("Journey Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 170;
        canvas.pixelPerfect = true;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var overlay = BossHud.Rect(root.transform, "Fade", Vector2.zero, Vector2.zero, Vector2.zero);
        overlay.anchorMax = Vector2.one;
        overlay.gameObject.AddComponent<Image>().color = new Color32(13, 12, 22, 243);
        veil = overlay.gameObject.AddComponent<CanvasGroup>();
        veil.alpha = 0;
        veil.blocksRaycasts = false;
        var panel = BossHud.Rect(overlay, "Result Plate", Vector2.one * 0.5f, new Vector2(250, 71), Vector2.zero);
        var image = panel.gameObject.AddComponent<Image>();
        image.sprite = panelArt;
        heading = BossHud.Label(panel, "Passage Title", new Vector2(242, 22), new Vector2(0, 16), 13, UiTextRole.Title);
        detail = BossHud.Label(panel, "Passage Detail", new Vector2(242, 32), new Vector2(0, -7), 8.5f);
    }
}
