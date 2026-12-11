using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-65)]
public sealed partial class RunMenus : MonoBehaviour
{
    [SerializeField] private bool titleScene;
    [SerializeField] private Sprite titleArt, defeatArt, victoryArt, crest;
    [SerializeField] private AudioClip click;
    [SerializeField] private AudioClip hover;
    [SerializeField] private ItemDefinition[] catalog;
    private readonly Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>();
    private readonly List<Button> choices = new List<Button>();
    private static readonly Color Bone = new Color32(245, 222, 181, 255);
    private static readonly Color Gold = new Color32(193, 151, 101, 255);
    private static readonly Color Teal = new Color32(127, 225, 195, 255);
    private static readonly Color Ink = new Color32(23, 21, 34, 246);
    private RectTransform root, page;
    private Button pauseButton;
    private CanvasGroup reveal;
    private TextMeshProUGUI fieldHud, dungeonHud;
    private PlayerInventory hudInventory;
    private int hudInventoryRevision = -1;
    private string hudNotice;
    private GameSession session;
    private AudioSource menuAudio;
    private CanvasGroup pageTransitionVeil;
    private GameOptions draft;
    private Action back;
    private string view;
    private bool busy;
    private int selection;
    private static bool openNewSlots;
    private float nextFocusCue;
    private Action guideReturn;
    private int guideTab;
    private GameModeId selectedMode = GameModeId.Adventure;
    private bool modeCardArmed;
    private static bool pendingMenuSceneReveal;

    internal static bool ConsumePendingMenuSceneReveal()
    {
        bool pending = pendingMenuSceneReveal;
        pendingMenuSceneReveal = false;
        return pending;
    }

    private void Start()
    {
        session = GetComponent<GameSession>();
        if (!titleScene && session != GameSession.Active) return;
        foreach (var item in catalog) if (item != null) items[item.Id] = item;
        menuAudio = gameObject.AddComponent<AudioSource>();
        menuAudio.playOnAwake = false;
        var container = new GameObject("Presentation Canvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        container.transform.SetParent(transform, false);
        root = (RectTransform)container.transform;
        var canvas = container.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 145;
        var scaler = container.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var veilObject = new GameObject("Dark Page Transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(Image));
        veilObject.transform.SetParent(root, false);
        var veilRect = (RectTransform)veilObject.transform;
        veilRect.anchorMin = Vector2.zero;
        veilRect.anchorMax = Vector2.one;
        veilRect.offsetMin = veilRect.offsetMax = Vector2.zero;
        var veilCanvas = veilObject.GetComponent<Canvas>();
        veilCanvas.overrideSorting = true;
        veilCanvas.sortingOrder = canvas.sortingOrder + 1;
        var veilImage = veilObject.GetComponent<Image>();
        veilImage.color = new Color32(13, 12, 22, 250);
        veilImage.raycastTarget = false;
        pageTransitionVeil = veilObject.GetComponent<CanvasGroup>();
        pageTransitionVeil.alpha = 0f;
        pageTransitionVeil.blocksRaycasts = false;
        pageTransitionVeil.interactable = false;
        EnsureEvents();
        GameOptions.ApplyRuntime(titleScene);
        if (titleScene)
        {
            if (openNewSlots) { openNewSlots = false; selectedMode=GameModeId.Adventure;DifficultyPage(); }
            else Home();
            BeginStartupIntro();
        }
        else
        {
            BuildPauseButton();
            var plate = Box(root, "Field Equipment", new Vector2(100, 10), new Vector2(54, -29), new Color32(23,24,37,195), new Vector2(0, 1));
            dungeonHud = TextAt(plate, "Dungeon Name", new Vector2(40, 10), new Vector2(-27, 0), 8, Gold);
            fieldHud = TextAt(plate, "Weapon & Potion", new Vector2(60, 10), new Vector2(21, 0), 8, Bone);
        }
    }

    private bool CanPauseFromHud => !titleScene && session != null && page == null &&
        !session.IsLoading && !session.IntroLocked && !session.IsDefeated && !session.IsVictory &&
        !session.Paused && !InventoryScreen.BlocksWorld;

    private void BuildPauseButton()
    {
        var plate = Box(root, "Pause Game", new Vector2(18, 16), new Vector2(0, -12),
            new Color32(23, 24, 37, 215), new Vector2(.5f, 1));
        var image = plate.GetComponent<Image>();
        image.raycastTarget = true;
        pauseButton = plate.gameObject.AddComponent<Button>();
        pauseButton.targetGraphic = image;
        pauseButton.navigation = new Navigation { mode = Navigation.Mode.None };
        var colors = pauseButton.colors;
        colors.highlightedColor = new Color32(165, 185, 180, 255);
        colors.pressedColor = new Color32(127, 225, 195, 255);
        pauseButton.colors = colors;
        Box(plate, "Pause Bar Left", new Vector2(2, 8), new Vector2(-2, 0), Bone);
        Box(plate, "Pause Bar Right", new Vector2(2, 8), new Vector2(2, 0), Bone);
        pauseButton.onClick.AddListener(PauseFromHud);
        // Pause on press so the same mouse-down cannot also start a world strike.
        var trigger = plate.gameObject.AddComponent<EventTrigger>();
        var press = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        press.callback.AddListener(data =>
        {
            var pointer = data as PointerEventData;
            if (pointer != null && pointer.button == PointerEventData.InputButton.Left) PauseFromHud();
        });
        trigger.triggers.Add(press);
        plate.gameObject.SetActive(false);
    }

    private void PauseFromHud()
    {
        if (!CanPauseFromHud) return;
        Feedback(0.24f);
        session.SetPaused(true);
        Pause();
        pauseButton.gameObject.SetActive(false);
    }

    internal static void EnsureEvents()
    {
        if (EventSystem.current != null) return;
        var events = new GameObject("Menu Event System", typeof(EventSystem)).GetComponent<EventSystem>();
        events.sendNavigationEvents = false;
        var input = events.gameObject.AddComponent<InputSystemUIInputModule>();
        if (input.actionsAsset == null) input.AssignDefaultActions();
    }

    private void Update()
    {
        if (root == null) return;
        if (!titleScene)
        {
            if (pauseButton != null) pauseButton.gameObject.SetActive(CanPauseFromHud);
            if (session.IsLoading)
            {
                if (page != null) ClosePage();
                fieldHud.transform.parent.gameObject.SetActive(false);
                if(rushStatus!=null)rushStatus.gameObject.SetActive(false);
                if(rushPreparation!=null)rushPreparation.gameObject.SetActive(false);
                if(survivalStatus!=null)survivalStatus.gameObject.SetActive(false);
                if(preparationStatus!=null)preparationStatus.gameObject.SetActive(false);
                return;
            }
            if(session.Mode==GameModeId.BossRush)UpdateBossRush();
            else if(session.Mode==GameModeId.Survival)UpdateSurvival();
            else if (session.IsDefeated && view != "defeat" && view != "confirm" && view != "info") Result(false);
            else if (session.IsVictory && view != "victory" && view != "confirm") Result(true);
            var inventory = session.CurrentInventory;
            if (inventory != null)
            {
                string saving = Time.unscaledTime < session.SaveNoticeUntil ? session.SaveNotice : null;
                if (inventory != hudInventory || inventory.Revision != hudInventoryRevision || saving != hudNotice)
                {
                    hudInventory = inventory;
                    hudInventoryRevision = inventory.Revision;
                    hudNotice = saving;
                    dungeonHud.text = session.Mode==GameModeId.Survival?"Arena":session.Mode==GameModeId.BossRush?"Vigil":UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="ForgottenPrison"?"Prison":UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="CursedCrypt"?"Crypt":"Fortress";
                    fieldHud.text = saving ?? ((inventory.Weapon?.DisplayName ?? "Katana") + " | Q " + inventory.HealingCount);
                    float dungeonWidth=Mathf.Ceil(dungeonHud.GetPreferredValues(dungeonHud.text).x);
                    float fieldWidth=Mathf.Ceil(fieldHud.GetPreferredValues(fieldHud.text).x);
                    var readout=(RectTransform)fieldHud.transform.parent;float width=dungeonWidth+fieldWidth+10;
                    readout.sizeDelta=new Vector2(width,10);readout.anchoredPosition=new Vector2(4+width*.5f,-29);
                    dungeonHud.rectTransform.sizeDelta=new Vector2(dungeonWidth,10);fieldHud.rectTransform.sizeDelta=new Vector2(fieldWidth,10);
                    dungeonHud.rectTransform.anchoredPosition=new Vector2(-width*.5f+3+dungeonWidth*.5f,0);
                    fieldHud.rectTransform.anchoredPosition=new Vector2(width*.5f-3-fieldWidth*.5f,0);
                    fieldHud.color = saving == null ? Bone : saving == "CHECKPOINT SAVED" ? Teal : new Color32(244, 153, 144, 255);
                }
                var field = fieldHud.transform.parent.gameObject;
                bool visible = page == null && !InventoryScreen.BlocksWorld;
                if (field.activeSelf != visible) field.SetActive(visible);
            }
        }

        if (pageTransitionVeil != null && pageTransitionVeil.alpha > 0f)
            pageTransitionVeil.alpha = Mathf.MoveTowards(pageTransitionVeil.alpha, 0f, Time.unscaledDeltaTime * 6f);
        if (busy || titleScene && GameSession.Active != null && GameSession.Active.IsLoading) return;
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.escapeKey.wasPressedThisFrame)
        {
            if (page != null) { Feedback(0.16f); back?.Invoke(); }
            else PauseFromHud();
            return;
        }
        if (page == null || choices.Count == 0) return;
        if (view == "guide")
        {
            int tab = kb.digit1Key.wasPressedThisFrame ? 0 : kb.digit2Key.wasPressedThisFrame ? 1 : kb.digit3Key.wasPressedThisFrame ? 2 : -1;
            if (tab >= 0) { GuidePage(guideReturn, tab); return; }
        }
        if (EventSystem.current != null)
        {
            int focused = choices.FindIndex(b => b != null && b.gameObject == EventSystem.current.currentSelectedGameObject);
            if (focused >= 0) selection = focused;
        }
        bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame;
        bool down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame;
        if (up || down)
        {
            Select(selection + (up ? -1 : 1), up ? -1 : 1);
        }
        if (kb.enterKey.wasPressedThisFrame && selection >= 0 && choices[selection].interactable)
            choices[selection].onClick.Invoke();
    }

    private void Select(int index, int step = 1)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            int next = ((index + step * i) % choices.Count + choices.Count) % choices.Count;
            if (!choices[next].interactable) continue;
            selection = next;
            EventSystem.current?.SetSelectedGameObject(choices[next].gameObject);
            return;
        }
        selection = -1;
    }

    private void ClosePage()
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        if (page != null)
        {
            page.gameObject.SetActive(false);
            Destroy(page.gameObject);
        }
        page = null;
        reveal = null;
        choices.Clear();
        view = "";
        back = null;
    }

    private void Page(string id, string title, Sprite art, Action returnAction)
    {
        bool transition = page != null;
        ClosePage();
        EnsureEvents();
        view = id;
        back = returnAction;
        page = BossHud.Rect(root, id, Vector2.zero, Vector2.zero, Vector2.zero);
        page.anchorMax = Vector2.one;
        reveal = page.gameObject.AddComponent<CanvasGroup>();
        reveal.alpha = 1f;
        var backdrop = Box(page, "Backdrop", Vector2.zero, Vector2.zero, art != null ? Color.white : new Color32(13, 12, 22, 225), Vector2.zero);
        backdrop.anchorMax = Vector2.one;
        if (art != null)
        {
            backdrop.GetComponent<Image>().sprite = art;
            var cover = backdrop.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = 16f / 9f;
        }
        if (!string.IsNullOrEmpty(title))
        {
            var plate = Box(page, "Menu Plate", new Vector2(298, 164), Vector2.zero, Ink);
            Box(plate, "Top Brass Rule", new Vector2(278, 1), new Vector2(0, 57), Gold);
            TextAt(plate, "Page Title", new Vector2(286, 19), new Vector2(0, 68), 13, Bone, UiTextRole.Title).text = title;
        }
        if (pageTransitionVeil != null) pageTransitionVeil.alpha = transition ? 1f : 0f;
    }

    private void Slots(bool create)
    {
        selectedMode = GameModeId.Adventure;
        Page("slots", create ? "ADVENTURE / "+DifficultyRules.Find(selectedDifficulty).displayName : "CONTINUE ADVENTURE", titleArt, create ? (Action)DifficultyPage : () => HomeFocus("Continue"));
        for (int i = 0; i < SaveSlots.Count; i++)
        {
            int slot = i;
            int y = 39 - i * 39;
            var status = SaveSlots.Read(i, items, out var file);
            string name = file != null ? DungeonTitle(file.scene) : status == SaveSlots.Status.Empty ? "Empty" : "Invalid save";
            string summary = file == null ? "Slot " + (i + 1) : $"SLOT {i + 1}   {file.checkpoint.ToUpperInvariant()}   {Clock(file.seconds)}   {file.run.gold} GOLD";
            string date = file == null ? (status == SaveSlots.Status.Invalid ? "Use Play > Adventure or delete" : "Ready for a fresh run") :
                DateTimeOffset.Parse(file.timestamp).ToLocalTime().ToString("yyyy-MM-dd HH:mm") +
                (file.completed ? "   COMPLETE" : status == SaveSlots.Status.Recovered ? "   BACKUP" : "   IN PROGRESS");
            var card = Box(page, "Slot Card " + (i + 1), new Vector2(281, 35), new Vector2(0, y), new Color32(38, 33, 48, 255));
            var label = TextAt(card, "Slot Summary", new Vector2(185, 20), new Vector2(-44, -5), 7, Bone);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.text = summary + "\n" + date;
            var slotTitle = TextAt(card, "Slot Dungeon", new Vector2(185, 11), new Vector2(-44, 10), 8.5f, Gold, UiTextRole.Interface);
            slotTitle.alignment = TextAlignmentOptions.MidlineLeft;
            slotTitle.text = name + (file==null?"":" / "+DifficultyRules.Find(file.difficulty).displayName);
            ButtonAt(create ? "Start" : "Load", 67, y, 45, () =>
            {
                if (!create && file != null) Begin(slot, file);
                else if (create && status == SaveSlots.Status.Empty) Begin(slot, null);
                else if (create) Confirm("REPLACE SLOT " + (slot + 1) + "?", "Start a fresh run in this slot.", () => Begin(slot, null), () => Slots(true));
            }, create || file != null);
            ButtonAt("Delete", 115, y, 45, () => Confirm("DELETE SLOT " + (slot + 1) + "?", "Delete the save and its backup.", () =>
            {
                if (SaveSlots.Delete(slot)) Slots(create);
                else Info("SAVE UNAVAILABLE", "The slot could not be deleted.", () => Slots(create));
            }, () => Slots(create)), status != SaveSlots.Status.Empty);
        }
        ButtonAt("Back", 0, -73, 66, create ? (Action)DifficultyPage : () => HomeFocus("Continue"));
        Select(0);
    }

    private void Begin(int slot, DungeonSave file)
    {
        if (busy || !GameLaunchRequest.TryCreate(selectedMode, slot, file, out var request)) return;
        busy = true;
        GameSession.SelectAdventureDifficulty(request.AdventureSlot, request.AdventureSave,selectedDifficulty);
        StartCoroutine(Launch(file?.scene ?? "ForgottenPrison"));
    }

    private IEnumerator Launch(string scene)
    {
        Page("launch", RunContext.Pending?.Mode==GameModeId.BossRush?"THE LAST VIGIL":RunContext.Pending?.Mode==GameModeId.Survival?"THE FORSAKEN ARENA":DungeonTitle(scene), titleArt, null);
        TextAt(page, "Loading Tip", new Vector2(250, 20), Vector2.zero, 9, Bone).text = "Opening passage";
        var fade = Box(page, "Passage Fade", Vector2.zero, Vector2.zero, Color.black, Vector2.zero);
        fade.anchorMax = Vector2.one;
        var image = fade.GetComponent<Image>();
        float time = 0;
        while (time < 0.24f)
        {
            time += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(time / 0.24f);
            image.color = new Color(0, 0, 0, t);
            AudioListener.volume = GameOptions.Master * (1 - t);
            yield return null;
        }
        Time.timeScale = 1;
        pendingMenuSceneReveal = true;
        yield return SceneManager.LoadSceneAsync(scene);
    }

    private void Pause()
    {
        if(session.Mode==GameModeId.BossRush){RushPause();return;}
        if(session.Mode==GameModeId.Survival){SurvivalPause();return;}
        Page("pause", "RUN PAUSED", null, Resume);
        ButtonAt("Resume", 0, 41, 156, Resume);
        ButtonAt("Save checkpoint", 0, 23, 156, () =>
        {
            bool saved = session.SaveManually();
            Info(saved ? "CHECKPOINT SAVED" : "SAVE UNAVAILABLE",
                saved ? "This slot now reflects the current checkpoint." : "Use a save slot at a safe arrival, shrine, or cleared arena.", Pause);
        });
        ButtonAt("Settings", 0, 5, 156, () => OpenSettings(Pause));
        ButtonAt("How to Play", 0, -13, 156, () => Guide(Pause));
        ButtonAt("Restart Level", 0, -31, 156, () => Confirm("RESTART LEVEL?", "Restore your level-entry state.", session.Retry, Pause));
        ButtonAt("Main Menu", 0, -49, 156, () => Confirm("RETURN TO TITLE?", "Progress since your last save is lost.", session.ReturnToTitle, Pause));
        Select(0);
    }

    private void Resume() { ClosePage(); session.SetPaused(false); }

    private void Result(bool won)
    {
        FindFirstObjectByType<DungeonAtmosphere>()?.PlayEnding(won);
        Page(won ? "victory" : "defeat", "", won ? victoryArt : defeatArt, null);
        var plate = Box(page, "Result Plate", new Vector2(148, 160), new Vector2(-77, 0), Ink);
        Box(plate, "Result Border", new Vector2(130, 1), new Vector2(0, 38), Gold);
        TextAt(plate, "Result Title", new Vector2(132, 38), new Vector2(0, 58), 13, Bone, UiTextRole.Title).text =
            won ? "THE SHRINE\nENDURES" : "THE WARDEN\nFALLS";
        var words = TextAt(plate, "Result Story", new Vector2(131, 51), new Vector2(0, 10), 8, Bone);
        words.text = won ? "The last seal holds. Dawn reaches the mountain.\n\nTime " + Clock(session.Playtime) +
            "  |  Guardians " + session.GuardiansDefeated + "\nGold carried  " + session.CurrentGold :
            "The mountain still waits. Choose where to return.";
        if (won)
        {
            ButtonAt("New Adventure", -77, -30, 130, () => Confirm("START A NEW RUN?", "Choose a slot from the title screen.",
                () => { openNewSlots = true; session.ReturnToTitle(); }, () => Result(true)));
            ButtonAt("Main Menu", -77, -50, 130, session.ReturnToTitle);
        }
        else
        {
            ButtonAt("Retry Level", -77, -21, 130, () => Confirm("RETRY LEVEL?", "Restore your level-entry state.", session.Retry, () => Result(false)));
            ButtonAt("Load Checkpoint", -77, -40, 130, () => Confirm("LOAD LAST SAVE?", "Abandon changes since the checkpoint.", () =>
            { if (!session.LoadCheckpoint()) Info("SAVE UNAVAILABLE", "No valid checkpoint is available.", () => Result(false)); }, () => Result(false)), session.Slot >= 0);
            ButtonAt("Main Menu", -77, -59, 130, () => Confirm("RETURN TO TITLE?", "Leave this attempt.", session.ReturnToTitle, () => Result(false)));
        }
        Select(0);
    }

    private void OpenSettings(Action finish) { draft = GameOptions.Current.Copy(); Settings(finish); }

    private void Settings(Action finish, int focus = 0)
    {
        Page("settings", "SETTINGS", titleScene ? titleArt : null, finish);
        void Row(string text, int line, Action change) => ButtonAt(text, -65, 43 - 14 * line, 148,
            () => { change(); Settings(finish, line); });
        Row("Master  " + draft.master + "%", 0, () => draft.master = (draft.master + 10) % 110);
        Row("Music  " + draft.music + "%", 1, () => draft.music = (draft.music + 10) % 110);
        Row("Effects  " + draft.effects + "%", 2, () => draft.effects = (draft.effects + 10) % 110);
        Row("Resolution  " + draft.width + " x " + draft.height, 3, () =>
        {
            var sizes = GameOptions.Resolutions();
            var next = sizes[(sizes.IndexOf(new Vector2Int(draft.width, draft.height)) + 1) % sizes.Count];
            draft.width = next.x; draft.height = next.y;
        });
        Row(draft.fullscreen ? "Display  Fullscreen" : "Display  Windowed", 4, () => draft.fullscreen = !draft.fullscreen);
        Row(draft.vsync ? "Frame sync  VSync" : "Frame sync  60 FPS limit", 5, () => draft.vsync = !draft.vsync);
        Row("Shake  " + draft.shake + "%", 6, () => draft.shake = (draft.shake + 25) % 125);
        Row(draft.reduceFlashes ? "Flashes  Reduced" : "Flashes  Standard", 7, () => draft.reduceFlashes = !draft.reduceFlashes);
        TextAt(page, "Settings Notes", new Vector2(119, 54), new Vector2(71, 23), 8, Bone).text =
            "Click or press Enter to cycle a setting. Apply keeps your changes.";
        ButtonAt("Apply", 72, -16, 110, () => { draft.Apply(); finish(); });
        ButtonAt("Restore Defaults", 72, -35, 110, () => { draft = new GameOptions(); Settings(finish, 9); });
        ButtonAt("Back", 72, -54, 110, finish);
        Select(focus);
    }

    private void Confirm(string header, string body, Action yes, Action no)
    {
        Page("confirm", header, titleScene ? titleArt : null, no);
        TextAt(page, "Confirmation", new Vector2(259, 40), new Vector2(0, 16), 9, Bone).text = body;
        ButtonAt("Cancel", -49, -21, 82, no);
        ButtonAt("Confirm", 49, -21, 82, yes);
        Select(0);
    }

    private void Info(string title, string body, Action finish)
    {
        Page("info", title, titleScene ? titleArt : null, finish);
        TextAt(page, "Message", new Vector2(260, 44), new Vector2(0, 10), 9, Bone).text = body;
        ButtonAt("Back", 0, -29, 90, finish); Select(0);
    }

    private Button ButtonAt(string label, float x, float y, float width, Action action, bool enabled = true,
        float height = 14, bool primary = false)
    {
        var rect = Box(page, label, new Vector2(width, height), new Vector2(x, y), Color.white);
        Box(rect, "Button Interior", new Vector2(width - 2, height - 2), Vector2.zero,
            primary ? new Color32(35, 57, 54, 255) : new Color32(34, 32, 46, 255));
        var text = TextAt(rect, "Label", new Vector2(width - 6, height), Vector2.zero, 8,
            enabled ? Bone : new Color32(148, 143, 157, 255));
        text.text = label.Replace("  ", " ");
        return WireButton(rect, action, enabled, primary);
    }

    private Button WireButton(RectTransform rect, Action action, bool enabled, bool primary = false)
    {
        var image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.colors = new ColorBlock {
            normalColor = primary ? Gold : new Color32(94, 80, 79, 255),
            highlightedColor = Bone, selectedColor = Teal, pressedColor = Gold,
            disabledColor = new Color32(60, 57, 71, 255), colorMultiplier = 1, fadeDuration = 0.07f
        };
        button.interactable = enabled;
        button.gameObject.AddComponent<PixelMenuFocus>().Initialize(button, focused =>
        {
            int index = choices.IndexOf(focused);
            if (index < 0) return;
            selection = index;
            if (Time.unscaledTime >= nextFocusCue)
            { Feedback(hover, 0.12f); nextFocusCue = Time.unscaledTime + 0.07f; }
        });
        button.onClick.AddListener(() =>
        {
            if (busy || GameSession.Active != null && GameSession.Active.IsLoading) return;
            Feedback(0.24f);
            action();
        });
        choices.Add(button);
        return button;
    }

    private void Feedback(float gain)
    { Feedback(click, gain); }

    private void Feedback(AudioClip cue, float gain)
    { if (cue != null && menuAudio != null) menuAudio.PlayOneShot(cue, GameOptions.Sfx(gain)); }

    private void OnDestroy()
    {
        choices.Clear();
        back = guideReturn = null;
    }

    private static RectTransform Box(Transform parent, string name, Vector2 size, Vector2 offset, Color color, Vector2? anchor = null)
    {
        var rect = BossHud.Rect(parent, name, anchor ?? Vector2.one / 2, size, offset);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static TextMeshProUGUI TextAt(RectTransform root, string name, Vector2 size, Vector2 offset,
        float fontSize, Color tint, UiTextRole role = UiTextRole.Body) =>
        UiTypography.Label(BossHud.Rect(root, name, Vector2.one / 2, size, offset), role, fontSize, tint);

    public static string DungeonTitle(string scene) => scene == "ForgottenPrison" ? "Forgotten Prison" :
        scene == "CursedCrypt" ? "Cursed Crypt" : scene == "ShadowFortress" ? "Shadow Fortress" : scene;

    private static string Clock(float seconds) => $"{(int)(seconds / 60):00}:{(int)seconds % 60:00}";

    private static void FitHudRow(RectTransform plate, params TextMeshProUGUI[] labels)
    {
        float width=6;foreach(var label in labels)width+=Mathf.Ceil(label.GetPreferredValues(label.text).x)+4;
        width-=4;plate.sizeDelta=new Vector2(width,10);float x=-width*.5f+3;
        foreach(var label in labels){float w=Mathf.Ceil(label.GetPreferredValues(label.text).x);label.rectTransform.sizeDelta=new Vector2(w,10);label.rectTransform.anchoredPosition=new Vector2(x+w*.5f,0);label.alignment=TextAlignmentOptions.MidlineLeft;x+=w+4;}
    }

}
