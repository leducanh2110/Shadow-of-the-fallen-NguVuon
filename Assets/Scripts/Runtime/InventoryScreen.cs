using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DefaultExecutionOrder(-40)]
[RequireComponent(typeof(PlayerInventory))]
public sealed class InventoryScreen : MonoBehaviour
{
    [SerializeField] private Sprite panelArt;
    [SerializeField] private Sprite slotArt;
    [SerializeField] private Sprite coinArt, satchelArt;
    [SerializeField] private AudioClip clickSfx;
    private static readonly Color Ink = new Color32(25, 25, 39, 245);
    private static readonly Color Paper = new Color32(243, 222, 176, 255);
    private static readonly Color Teal = new Color32(120, 223, 194, 255);
    private static int suppressedFrame = -1;
    private static InventoryScreen modalOwner;
    public static bool BlocksWorld => GameSession.BlocksWorld || modalOwner != null || suppressedFrame == Time.frameCount;
    public bool IsOpen => modalOwner == this;

    private PlayerInventory inventory;
    private AudioSource menuAudio;
    private PlayerCombat combat;
    private BossHud bossHud;
    private PlayerInteraction interaction;
    private CanvasGroup modal;
    private RectTransform canvasRoot;
    private TextMeshProUGUI gold;
    private TextMeshProUGUI occupied;
    private RectTransform walletRoot;
    private Camera worldCamera;
    private TextMeshProUGUI menuGold;
    private TextMeshProUGUI prompt;
    private TextMeshProUGUI notice;
    private TextMeshProUGUI menuNotice;
    private TextMeshProUGUI title;
    private TextMeshProUGUI rarity;
    private TextMeshProUGUI description;
    private TextMeshProUGUI stats;
    private TextMeshProUGUI weapon;
    private TextMeshProUGUI accessory;
    private TextMeshProUGUI actionLabel;
    private Button actionButton;
    private Button dropButton;
    private Image weaponIcon;
    private Image accessoryIcon;
    private readonly Image[] borders = new Image[PlayerInventory.Capacity];
    private readonly Image[] icons = new Image[PlayerInventory.Capacity];
    private readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[PlayerInventory.Capacity];
    private int selected;
    private float lastScale;
    private float noticeUntil;
    private string lastPrompt;

    private void Start()
    {
        inventory = GetComponent<PlayerInventory>();
        menuAudio = gameObject.AddComponent<AudioSource>();
        menuAudio.playOnAwake = false;
        combat = GetComponent<PlayerCombat>();
        bossHud = FindFirstObjectByType<BossHud>();
        interaction = GetComponent<PlayerInteraction>();
        worldCamera = Camera.main;
        Build();
        inventory.Changed += Refresh;
        inventory.Notice += ShowNotice;
        Refresh();
    }

    private void OnDestroy()
    {
        if (IsOpen)
        {
            // Overlay roots can be destroyed before the player during scene teardown.
            modalOwner = null;
            Time.timeScale = lastScale;
        }
        if (inventory != null)
        {
            inventory.Changed -= Refresh;
            inventory.Notice -= ShowNotice;
        }
        if (canvasRoot != null) Destroy(canvasRoot.gameObject);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.iKey.wasPressedThisFrame || (IsOpen && kb.escapeKey.wasPressedThisFrame))
            {
                if (IsOpen) SetOpen(false);
                else if (!GameSession.BlocksWorld && inventory.IsAlive && (combat == null || combat.IsFree)) SetOpen(true);
            }
            else if (IsOpen)
            {
                int delta = kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ? -1 :
                    kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame ? 1 :
                    kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame ? -5 :
                    kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame ? 5 : 0;
                if (delta != 0) Select((selected + delta + PlayerInventory.Capacity) % PlayerInventory.Capacity);
                if (kb.enterKey.wasPressedThisFrame && actionButton.interactable) actionButton.onClick.Invoke();
                if (kb.xKey.wasPressedThisFrame && dropButton.interactable) dropButton.onClick.Invoke();
            }
            else if (!BlocksWorld && kb.qKey.wasPressedThisFrame) inventory.QuickHeal();
        }
        modal.alpha = Mathf.MoveTowards(modal.alpha, IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 12f);
        if (modal.alpha == 0f && !IsOpen) modal.gameObject.SetActive(false);
        bool hasNotice = Time.unscaledTime <= noticeUntil;
        notice.transform.parent.gameObject.SetActive(hasNotice && !BlocksWorld &&
            (bossHud == null || !bossHud.IsAnnouncing));
        if (!hasNotice) menuNotice.text = "";
    }

    private void LateUpdate()
    {
        string current = IsOpen || interaction == null ? null : interaction.CurrentPrompt;
        if (current != lastPrompt)
        {
            lastPrompt = current;
            prompt.text = current ?? "";
            prompt.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(current));
            float width = Mathf.Clamp(Mathf.Ceil(prompt.GetPreferredValues(prompt.text).x) + 8, 40, 164);
            ((RectTransform)prompt.transform.parent).sizeDelta = new Vector2(width, 12);
            prompt.rectTransform.sizeDelta = new Vector2(width - 6, 12);
        }
        if (!string.IsNullOrEmpty(current) && interaction.PromptTarget != null && worldCamera != null)
        {
            Vector3 point = worldCamera.WorldToScreenPoint(interaction.PromptTarget.position + Vector3.up * 0.7f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRoot, point, null, out Vector2 local);
            var plate = (RectTransform)prompt.transform.parent;
            float half = plate.sizeDelta.x / 2;
            local.x = Mathf.Clamp(local.x, canvasRoot.rect.xMin + half + 4, canvasRoot.rect.xMax - half - 4);
            local.y = Mathf.Clamp(local.y, canvasRoot.rect.yMin + 22, canvasRoot.rect.yMax - 64);
            plate.anchoredPosition = new Vector2(Mathf.Round(local.x), Mathf.Round(local.y));
        }
        walletRoot.gameObject.SetActive(!BlocksWorld);
    }

    private void SetOpen(bool open)
    {
        suppressedFrame = Time.frameCount;
        if (open)
        {
            lastScale = Time.timeScale;
            modalOwner = this;
            Time.timeScale = 0f;
            modal.gameObject.SetActive(true);
            Refresh();
        }
        else
        {
            modalOwner = null;
            Time.timeScale = lastScale;
        }
        modal.interactable = modal.blocksRaycasts = open;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Select(int index)
    {
        selected = index;
        Refresh();
    }

    private void ShowNotice(string message)
    {
        notice.text = message;
        float height = Mathf.Max(12, Mathf.Ceil(notice.GetPreferredValues(message, 158, Mathf.Infinity).y) + 4);
        var plate = (RectTransform)notice.transform.parent;
        plate.sizeDelta = new Vector2(164, height);
        plate.anchoredPosition = new Vector2(0, 20 + height / 2);
        notice.rectTransform.sizeDelta = new Vector2(158, height);
        menuNotice.text = message;
        noticeUntil = Time.unscaledTime + 2.4f;
        notice.transform.parent.gameObject.SetActive(true);
    }

    private void Refresh()
    {
        gold.text = inventory.Gold.ToString();
        int used = 0;
        for (int i = 0; i < PlayerInventory.Capacity; i++) if (inventory.At(i).item != null) used++;
        occupied.text = used + "/" + PlayerInventory.Capacity;
        LayoutWallet();
        menuGold.text = GameSession.Active!=null&&(GameSession.Active.Mode==GameModeId.Survival||GameSession.Active.Mode==GameModeId.BossRush)?"RUN ONLY":inventory.Gold + " GOLD";
        for (int i = 0; i < PlayerInventory.Capacity; i++)
        {
            var stack = inventory.At(i);
            bool filled = stack.item != null;
            icons[i].enabled = filled;
            icons[i].sprite = filled ? stack.item.Icon : null;
            counts[i].text = filled && stack.quantity > 1 ? stack.quantity.ToString() :
                inventory.IsEquipped(i) ? "E" : "";
            borders[i].color = i == selected ? Teal : filled ? stack.item.Accent : new Color32(113, 105, 122, 255);
        }
        var item = inventory.At(selected).item;
        title.text = item == null ? "Empty slot" : item.DisplayName;
        rarity.text = item == null ? "" : item.Rarity.ToString().ToUpperInvariant() + "  /  " + item.Category.ToString().ToUpperInvariant();
        rarity.color = item == null ? Paper : item.Accent;
        description.text = item == null ? "Items found in the dungeon appear here." : item.Description;
        stats.text = item == null ? "" : item.StatLine;
        UpdateEquipment(inventory.Weapon, weapon, weaponIcon, "WEAPON");
        UpdateEquipment(inventory.Accessory, accessory, accessoryIcon, "ACCESSORY");
        actionButton.interactable = item != null && (item.Category == ItemCategory.Consumable ||
            item.Category == ItemCategory.Weapon || item.Category == ItemCategory.Accessory);
        actionLabel.text = inventory.IsEquipped(selected) ? "UNEQUIP" :
            item != null && item.Category != ItemCategory.Consumable ? "EQUIP" : "USE";
        dropButton.interactable = item != null && !item.Protected && !inventory.IsEquipped(selected);
        if(GameSession.Active!=null&&GameSession.Active.Mode==GameModeId.BossRush&&item!=null&&item.Category==ItemCategory.Weapon)
        {actionButton.interactable=false;dropButton.interactable=false;actionLabel.text="LOCKED";}
    }

    private static void UpdateEquipment(ItemDefinition item, TextMeshProUGUI text, Image icon, string slot)
    {
        text.text = slot + "\n" + (item == null ? "Empty" : item.DisplayName);
        icon.enabled = item != null;
        icon.sprite = item != null ? item.Icon : null;
    }

    private void LayoutWallet()
    {
        bool arcade=GameSession.Active!=null&&GameSession.Active.Mode!=GameModeId.Adventure;
        float goldWidth=Mathf.Ceil(gold.GetPreferredValues(gold.text).x),bagWidth=Mathf.Ceil(occupied.GetPreferredValues(occupied.text).x);
        float width=(arcade?0:8+3+goldWidth+6)+8+3+bagWidth+8;
        walletRoot.pivot=Vector2.one;walletRoot.sizeDelta=new Vector2(width,10);walletRoot.anchoredPosition=new Vector2(-4,-4);
        float x=4;
        foreach(var label in new[]{gold,occupied}){label.rectTransform.anchorMin=label.rectTransform.anchorMax=new Vector2(0,.5f);label.rectTransform.pivot=new Vector2(0,.5f);label.alignment=TextAlignmentOptions.MidlineLeft;}
        var coin=(RectTransform)walletRoot.Find("Coin Icon");var bag=(RectTransform)walletRoot.Find("Satchel Icon");
        coin.anchorMin=coin.anchorMax=bag.anchorMin=bag.anchorMax=new Vector2(0,.5f);
        coin.anchoredPosition=new Vector2(x+4,0);gold.rectTransform.anchoredPosition=new Vector2(x+11,0);gold.rectTransform.sizeDelta=new Vector2(goldWidth,10);
        if(!arcade)x+=8+3+goldWidth+6;
        bag.anchoredPosition=new Vector2(x+4,0);occupied.rectTransform.anchoredPosition=new Vector2(x+11,0);occupied.rectTransform.sizeDelta=new Vector2(bagWidth,10);
    }

    private void Build()
    {
        if (EventSystem.current == null)
        {
            var events = new GameObject("Inventory Event System", typeof(EventSystem)).GetComponent<EventSystem>();
            events.sendNavigationEvents = false;
            var input = events.gameObject.AddComponent<InputSystemUIInputModule>();
            if (input.actionsAsset == null) input.AssignDefaultActions();
        }
        var canvas = new GameObject("Inventory Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot = (RectTransform)canvas.transform;
        var overlay = canvas.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 120;
        overlay.pixelPerfect = true;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var wallet = ImageAt(canvasRoot, "Gold HUD", new Vector2(1, 1), new Vector2(104, 12), new Vector2(-58, -12), null, new Color32(23, 24, 37, 195));
        walletRoot = wallet.rectTransform;
        ImageAt(walletRoot, "Coin Icon", Center, new Vector2(8, 8), new Vector2(-44, 0), coinArt, Color.white);
        gold = Label(walletRoot, "Gold", new Vector2(42, 12), new Vector2(-17, 0), 8, Paper, UiTextRole.Number);
        gold.alignment = TextAlignmentOptions.MidlineLeft;
        ImageAt(walletRoot, "Satchel Icon", Center, new Vector2(8, 8), new Vector2(15, 0), satchelArt, Color.white);
        occupied = Label(walletRoot, "Satchel Count", new Vector2(28, 12), new Vector2(35, 0), 8, Paper, UiTextRole.Number);
        if(GameSession.Active!=null&&(GameSession.Active.Mode==GameModeId.Survival||GameSession.Active.Mode==GameModeId.BossRush))
        {
            walletRoot.Find("Coin Icon").gameObject.SetActive(false);gold.gameObject.SetActive(false);
            walletRoot.sizeDelta=new Vector2(46,12);walletRoot.anchoredPosition=new Vector2(-29,-12);
            ((RectTransform)walletRoot.Find("Satchel Icon")).anchoredPosition=new Vector2(-13,0);occupied.rectTransform.anchoredPosition=new Vector2(7,0);
        }
        prompt = Banner("Interaction", 0, Paper);
        var promptRect = (RectTransform)prompt.transform.parent;
        promptRect.anchorMin = promptRect.anchorMax = Center;
        notice = Banner("Pickup Notice", 27, Teal);
        prompt.transform.parent.gameObject.SetActive(false);
        notice.transform.parent.gameObject.SetActive(false);

        var veil = ImageAt(canvasRoot, "Inventory Modal", Center, Vector2.zero, Vector2.zero, null, new Color32(12, 10, 19, 174));
        veil.rectTransform.anchorMin = Vector2.zero;
        veil.rectTransform.anchorMax = Vector2.one;
        veil.raycastTarget = true;
        modal = veil.gameObject.AddComponent<CanvasGroup>();
        modal.alpha = 0f;
        modal.interactable = modal.blocksRaycasts = false;
        var panel = ImageAt(veil.rectTransform, "Satchel", Center, new Vector2(294, 158), Vector2.zero, panelArt, Color.white);
        var root = panel.rectTransform;
        Label(root, "Heading", new Vector2(156, 18), new Vector2(-53, 65), 12, Paper, UiTextRole.Title).text = "SATCHEL";
        menuGold = Label(root, "Satchel Gold", new Vector2(68, 15), new Vector2(73, 65), 8, Paper, UiTextRole.Number);
        MakeButton(root, "Close", new Vector2(24, 13), new Vector2(126, 65), "I", () => SetOpen(false), out _);
        for (int i = 0; i < PlayerInventory.Capacity; i++)
        {
            int index = i;
            Vector2 location = new Vector2(-129 + i % 5 * 23, 43 - i / 5 * 22);
            var cell = ImageAt(root, "Slot " + (i + 1), Center, new Vector2(21, 20), location, slotArt, Paper);
            borders[i] = cell;
            var button = cell.gameObject.AddComponent<Button>();
            cell.raycastTarget = true;
            button.targetGraphic = cell;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { PlayClick(); Select(index); });
            icons[i] = ImageAt(cell.rectTransform, "Icon", Center, new Vector2(14, 14), Vector2.up, null, Color.white);
            counts[i] = Label(cell.rectTransform, "Count", new Vector2(16, 10), new Vector2(2, -5), 7, Paper, UiTextRole.Number);
            counts[i].alignment = TextAlignmentOptions.MidlineRight;
        }

        title = Detail(root, "Item Name", 45, 11, Paper);
        rarity = Detail(root, "Rarity", 31, 7, Teal);
        description = Detail(root, "Description", 9, 8, Paper, 30);
        stats = Detail(root, "Stats", -14, 8, Teal);
        actionButton = MakeButton(root, "Use or equip", new Vector2(62, 15), new Vector2(12, -29), "USE", () => inventory.Act(selected), out actionLabel);
        dropButton = MakeButton(root, "Drop", new Vector2(55, 15), new Vector2(78, -29), "DROP", () => inventory.Drop(selected), out _);
        weaponIcon = ImageAt(root, "Weapon Icon", Center, new Vector2(17, 17), new Vector2(-128, -46), null, Color.white);
        accessoryIcon = ImageAt(root, "Accessory Icon", Center, new Vector2(17, 17), new Vector2(-9, -46), null, Color.white);
        weapon = Label(root, "Weapon", new Vector2(94, 24), new Vector2(-70, -46), 7, Paper);
        accessory = Label(root, "Accessory", new Vector2(124, 24), new Vector2(63, -46), 7, Paper);
        weapon.alignment = accessory.alignment = TextAlignmentOptions.MidlineLeft;
        menuNotice = Label(root, "Inventory Notice", new Vector2(263, 10), new Vector2(0, -60), 7, Teal);
        Label(root, "Keyboard hints", new Vector2(276, 10), new Vector2(0, -71), 7, Paper).text = "Arrows select   ·   Enter use or equip   ·   X drop";
        modal.gameObject.SetActive(false);
    }

    private TextMeshProUGUI Banner(string name, float y, Color color)
    {
        var bg = ImageAt(canvasRoot, name, new Vector2(0.5f, 0), new Vector2(164, 12), new Vector2(0, y), null, new Color32(23, 24, 37, 195));
        return Label(bg.rectTransform, "Text", new Vector2(158, 12), Vector2.zero, 8, color);
    }

    private TextMeshProUGUI Detail(RectTransform root, string name, float y, int size, Color color, float height = 14)
    {
        var text = Label(root, name, new Vector2(159, height), new Vector2(54, y), size, color);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        return text;
    }

    private Button MakeButton(RectTransform root, string name, Vector2 size, Vector2 pos, string value, UnityEngine.Events.UnityAction onClick, out TextMeshProUGUI label)
    {
        var field = ImageAt(root, name, Center, size, pos, slotArt, Paper);
        field.raycastTarget = true;
        var button = field.gameObject.AddComponent<Button>();
        button.targetGraphic = field;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => { PlayClick(); onClick?.Invoke(); });
        label = Label(field.rectTransform, "Label", size, Vector2.zero, 8, Paper, UiTextRole.Interface);
        label.text = value;
        return button;
    }

    private void PlayClick()
    {
        if (clickSfx != null && menuAudio != null)
            menuAudio.PlayOneShot(clickSfx, GameOptions.Sfx(0.24f));
    }

    private static Vector2 Center => Vector2.one * 0.5f;

    private static RectTransform RectAt(RectTransform parent, string name, Vector2 anchor, Vector2 size, Vector2 position)
    {
        var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        child.SetParent(parent, false);
        child.anchorMin = child.anchorMax = anchor;
        child.sizeDelta = size;
        child.anchoredPosition = position;
        return child;
    }

    private static Image ImageAt(RectTransform parent, string name, Vector2 anchor, Vector2 size, Vector2 position, Sprite sprite, Color color)
    {
        var image = RectAt(parent, name, anchor, size, position).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        image.preserveAspect = name == "Icon" || name.EndsWith(" Icon");
        return image;
    }

    private TextMeshProUGUI Label(RectTransform parent, string name, Vector2 size, Vector2 position,
        float pointSize, Color color, UiTextRole role = UiTextRole.Body) =>
        UiTypography.Label(RectAt(parent, name, Center, size, position), role, pointSize, color);
}
