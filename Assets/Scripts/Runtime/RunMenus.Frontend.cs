using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RunMenus
{
    public void Home()
    {
        selectedMode = GameModeId.Adventure;
        Page("title", "", titleArt, ExitPrompt);
        var plate = Box(page, "Title Panel", new Vector2(148, 164), new Vector2(-77, 0), new Color32(17, 16, 27, 232));
        Box(plate, "Shrine Rule", new Vector2(1, 145), new Vector2(72, 0), Gold);
        var emblem = Box(plate, "Warden Seal", new Vector2(19, 19), new Vector2(-54, 56), Color.white);
        emblem.GetComponent<Image>().sprite = crest;
        TextAt(plate, "Wordmark", new Vector2(119, 40), new Vector2(12, 55), 16, Bone, UiTextRole.Title).text = "Shadow of\nthe Fallen";
        ButtonAt("Play", -77, 9, 118, Modes, true, 17, true);
        bool valid = false;
        for (int i = 0; i < SaveSlots.Count; i++) { SaveSlots.Read(i, items, out var file); valid |= file != null; }
        ButtonAt("Continue", -77, -13, 118, () => Slots(false), valid);
        ButtonAt("Settings", -77, -31, 118, () => OpenSettings(() => HomeFocus("Settings")));
        ButtonAt("How to Play", -77, -49, 118, () => Guide(() => HomeFocus("How to Play")));
        ButtonAt("Exit Game", -77, -67, 118, ExitPrompt);
        Select(0);
    }

    private void HomeFocus(string label)
    {
        Home();
        int index = choices.FindIndex(b => b.name == label);
        if (index >= 0) Select(index);
    }

    private void ExitPrompt() => Confirm("EXIT GAME?", "Return to your desktop?", Application.Quit, () => HomeFocus("Exit Game"));

    private void Modes()
    {
        if (view != "modes") modeCardArmed = GameLaunchRequest.IsAvailable(selectedMode);
        Page("modes", "CHOOSE YOUR PATH", titleArt, () => HomeFocus("Play"));
        var art = FrontendArtwork.Current;
        ModeCard(GameModeId.Adventure, -98, "Adventure", art != null ? art.adventure : null,
            "3 dungeons.\nFind gear.\nFight guardians.", "24 rooms / Save");
        ModeCard(GameModeId.Survival, 0, "Survival", art != null ? art.survival : null,
            "Endless waves.\nRising danger.\nHigh scores.", "Waves / Boons");
        ModeCard(GameModeId.BossRush, 98, "Boss Rush", art != null ? art.bossRush : null,
            "3 guardians.\nLimited healing.\nBeat your time.", "Time records");
        ButtonAt("Back", -100, -73, 78, () => HomeFocus("Play"));
        ButtonAt("Start Game", 64, -73, 120, StartSelectedMode, GameLaunchRequest.IsAvailable(selectedMode), 14, true);
        Select(0);
    }

    private void StartSelectedMode()
    {
        if(GameLaunchRequest.IsAvailable(selectedMode))DifficultyPage();
    }

    private void ModeCard(GameModeId mode, float x, string title, Sprite art, string description, string details)
    {
        bool available = GameLaunchRequest.IsAvailable(mode);
        var card = Box(page, title + " Card", new Vector2(94, 116), new Vector2(x, -3), Color.white);
        Box(card, "Card Interior", new Vector2(92, 114), Vector2.zero, new Color32(28, 28, 42, 255));
        var picture = Box(card, "Pixel Vignette", new Vector2(84, 32), new Vector2(0, 34), Color.white);
        picture.GetComponent<Image>().sprite = art;
        TextAt(card, "Mode Title", new Vector2(88, 17), new Vector2(0, 8), 8, available ? Bone : Gold, UiTextRole.Title).text = title;
        Copy(card, "Description", description, new Vector2(84, 31), new Vector2(0, -16));
        TextAt(card, "Characteristics", new Vector2(88, 12), new Vector2(0, -36), 8, Gold).text = details;
        var status = Box(card, "Availability", new Vector2(84, 11), new Vector2(0, -49), new Color32(20, 22, 34, 255));
        TextAt(status, "Status", new Vector2(82, 11), Vector2.zero, 8, available ? Teal : new Color32(182, 176, 185, 255)).text = available ? (selectedMode == mode ? "SELECTED" : "AVAILABLE") : "COMING SOON";
        WireButton(card, () =>
        {
            if (modeCardArmed && selectedMode == mode)
            {
                StartSelectedMode();
                return;
            }
            selectedMode = mode;
            modeCardArmed = true;
            Modes();
        }, available, selectedMode == mode);
    }

    private void Guide(Action finish) => GuidePage(finish, 0);

    private void GuidePage(Action finish, int tab, bool otherInputs = false)
    {
        Page("guide", "HOW TO PLAY", titleScene ? titleArt : null,
            otherInputs ? (Action)(() => GuidePage(finish, 0)) : finish);
        guideReturn = finish;
        guideTab = tab;
        string[] labels = { "Controls", "Combat", "Game Modes" };
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            ButtonAt(labels[i], -98 + i * 98, 47, 94, () => GuidePage(finish, index), true, 13, i == tab);
            if (i == tab) Box(page, "Active Tab", new Vector2(84, 1), new Vector2(-98 + i * 98, 39), Teal);
        }
        if (tab == 0) { if (otherInputs) OtherControls(); else CoreControls(); }
        else if (tab == 1) CombatGuide();
        else ModeGuide();
        ButtonAt("Back", -109, -73, 66, back);
        if (tab == 0 && !otherInputs) ButtonAt("Other inputs", 0, -73, 94, () => GuidePage(finish, 0, true));
        TextAt(page, "Tab Shortcut", new Vector2(88, 10), new Vector2(104, -73), 8, Gold).text = "1 / 2 / 3 tabs";
        Select(tab);
    }

    private void CoreControls()
    {
        var movement = Group("MOVEMENT", -74, 13, 41);
        Control(movement, "WASD", "Move / arrows", 1);
        Control(movement, "II/Esc", "Pause", -12);
        var combat = Group("COMBAT", -74, -35, 49);
        Control(combat, "LMB/Ent", "Strike / combo", 6);
        Control(combat, "Space", "Dodge roll", -6);
        Control(combat, "Q", "Quick potion", -18);
        var interaction = Group("INTERACTION", 74, 13, 41);
        Control(interaction, "E", "Use / take", 1);
        Control(interaction, "Hold E", "Heal at shrine", -12);
        var inventory = Group("INVENTORY", 74, -35, 49);
        Control(inventory, "I / Esc", "Satchel / close", 6);
        Control(inventory, "Arrows", "Select slot", -6);
        Control(inventory, "Enter / X", "Use / drop", -18);
    }

    private RectTransform Group(string title, float x, float y, float height)
    {
        var group = Box(page, title, new Vector2(144, height), new Vector2(x, y), new Color32(27, 27, 41, 255));
        TextAt(group, "Heading", new Vector2(136, 10), new Vector2(0, height / 2 - 6), 8, Gold).text = title;
        return group;
    }

    private void Control(RectTransform group, string key, string action, float y)
    {
        var cap = Box(group, "Keycap " + key, new Vector2(53, 10), new Vector2(-41, y), new Color32(119, 103, 96, 255));
        Box(cap, "Key Interior", new Vector2(51, 8), new Vector2(0, 1), new Color32(42, 41, 56, 255));
        TextAt(cap, "Key", new Vector2(49, 10), Vector2.zero, 8, Bone).text = key;
        var text = TextAt(group, "Action", new Vector2(81, 10), new Vector2(29, y), 8, Bone);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.text = action;
    }

    private void OtherControls()
    {
        string[] headings = { "MENU & SATCHEL", "GAMEPAD GAMEPLAY", "OTHER ACTION BINDINGS" };
        string[] copy = {
            "Menus/satchel: WASD, arrows, Tab. Enter confirms.\nEsc: back/close. I: satchel. X: drop item.\nMouse selects/clicks. Pause: II / Esc. LMB: strike.",
            "Stick/D-pad: move. X: strike. A: roll. Y: use.\nHold Y: heal. Menus/satchel: keyboard/mouse.",
            "Joystick: stick moves; trigger / touch: strike.\nXR: axis moves; primary strikes; secondary rolls."
        };
        float[] y = { 27, -11, -42 };
        for (int i = 0; i < headings.Length; i++)
        {
            var title = TextAt(page, "Input Heading", new Vector2(286, 10), new Vector2(0, y[i]), 8, Gold);
            title.alignment = TextAlignmentOptions.MidlineLeft; title.text = headings[i];
            var text = Copy(page, "Input Details", copy[i], new Vector2(286, i == 0 ? 29 : 21), new Vector2(0, y[i] - (i == 0 ? 18 : 14)));
            text.alignment = TextAlignmentOptions.TopLeft;
        }
    }

    private void CombatGuide()
    {
        string[] headings = { "TIME YOUR COMBOS", "ROLL THROUGH DANGER", "HEAL WITH CARE", "CHOOSE YOUR EQUIPMENT", "READ EACH ENCOUNTER" };
        string[] copy = {
            "Combos: katana 3; heavy / spear 2; dual 4.",
            "Roll through attacks. Let the meter refill.",
            "Q: small potion. Hold E: heal at a shrine.",
            "I opens gear. Sweep, thrust, or strike close.",
            "Bait shields; flank. Punish recovery."
        };
        var art = FrontendArtwork.Current;
        Sprite[] icons = art != null ? new[] { art.combo, art.roll, art.heal, art.satchel, art.guardian } : new Sprite[5];
        for (int i = 0; i < headings.Length; i++)
        {
            float y = 25 - i * 19;
            var icon = Box(page, "Combat Illustration", new Vector2(16, 16), new Vector2(-131, y - 2), Color.white);
            icon.GetComponent<Image>().sprite = icons[i];
            var title = TextAt(page, "Combat Heading", new Vector2(249, 10), new Vector2(11, y + 4), 8, Gold);
            title.alignment = TextAlignmentOptions.MidlineLeft; title.text = headings[i];
            var body = Copy(page, "Combat Instruction", copy[i], new Vector2(249, 10), new Vector2(11, y - 5));
            body.alignment = TextAlignmentOptions.MidlineLeft;
        }
    }

    private void ModeGuide()
    {
        var art = FrontendArtwork.Current;
        string[] titles = { "Adventure", "Survival", "Boss Rush" };
        string[] body = { "3 dungeons, equipment, guardians.\nSave slots + Continue.",
            "Endless waves, boons, local records.\nRetry starts fresh; no mid-run save.", "3 guardians; fixed weapon; limited healing.\nBest time per difficulty + weapon. No save." };
        Sprite[] icons = art != null ? new[] { art.adventure, art.survival, art.bossRush } : new Sprite[3];
        for (int i = 0; i < titles.Length; i++)
        {
            float y = 21 - i * 32;
            var image = Box(page, "Mode Illustration", new Vector2(42, 16), new Vector2(-122, y), Color.white);
            image.GetComponent<Image>().sprite = icons[i];
            var title = TextAt(page, "Mode Heading", new Vector2(235, 18), new Vector2(25, y + 5), 8, i < 2 ? Teal : Gold, UiTextRole.Title);
            title.alignment = TextAlignmentOptions.MidlineLeft; title.text = titles[i];
            var text = Copy(page, "Mode Instruction", body[i], new Vector2(235, 20), new Vector2(25, y - 9));
            text.alignment = TextAlignmentOptions.MidlineLeft;
        }
        TextAt(page,"Difficulty guide",new Vector2(282,10),new Vector2(0,-61),8,Gold).text="Hard / Nightmare: tougher foes, less healing.";
    }

    private static TextMeshProUGUI Copy(RectTransform parent, string name, string value, Vector2 size, Vector2 position)
    {
        var text = TextAt(parent, name, size, position, 8, Bone);
        text.text = value;
        return text;
    }
}
