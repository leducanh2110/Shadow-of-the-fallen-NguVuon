using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BossHud : MonoBehaviour
{
    [SerializeField] private Sprite plate;
    private IGuardianActor boss;
    private UnityEngine.Object bossHost;
    private GameObject bar, announcement, root;
    private TextMeshProUGUI title, vitality, phase, banner, subtitle;
    private Image fill;
    private float bannerUntil;
    private int shownHealth, shownPhase;
    public bool IsAnnouncing => Time.time < bannerUntil;
    private static readonly Color Bone = new Color32(248, 225, 185, 255);

    private void Start()
    {
        root = new GameObject("Boss Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 108;
        canvas.pixelPerfect = true;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(320, 180);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var frame = Rect(root.transform, "Boss Vitality", Vector2.one, new Vector2(136, 20), new Vector2(-72, -26));
        frame.gameObject.AddComponent<Image>().color = new Color32(23,24,37,195);
        bar = frame.gameObject;
        title = Label(frame, "Boss Name", new Vector2(130, 10), new Vector2(0, 4), 8, UiTextRole.Body);
        vitality = Label(frame, "Boss Vitality Value", new Vector2(52, 10), new Vector2(40, -4), 7, UiTextRole.Number);
        phase = Label(frame, "Boss Phase", new Vector2(74, 10), new Vector2(-27, -4), 7.5f);
        var gutter = Rect(frame, "Health Track", Vector2.one / 2, new Vector2(130, 1), new Vector2(0, -9));
        gutter.gameObject.AddComponent<Image>().color = new Color32(58, 43, 57, 255);
        var line = Rect(gutter, "Boss Health Fill", new Vector2(0, 0.5f), new Vector2(130, 1), Vector2.zero);
        line.pivot = new Vector2(0, 0.5f);
        fill = line.gameObject.AddComponent<Image>();
        fill.color = new Color32(219, 107, 110, 255);
        var card = Rect(root.transform, "Boss Announcement", Vector2.one / 2, new Vector2(214, 32), new Vector2(0, -27));
        card.gameObject.AddComponent<Image>().color = new Color32(23,24,37,210);
        announcement = card.gameObject;
        banner = Label(card, "Announcement Title", new Vector2(208, 18), new Vector2(0, 6), 13.5f, UiTextRole.Title);
        subtitle = Label(card, "Announcement Subtitle", new Vector2(208, 12), new Vector2(0, -8), 8.5f);
        Hide();
    }

    public void Track(IGuardianActor target)
    {
        boss = target;bossHost=target as UnityEngine.Object;
        shownHealth = -1;
        shownPhase = 0;
        title.text = target.Profile.bossName;
    }
    public void Announce(string heading, string body, float seconds)
    {
        banner.text = heading;
        subtitle.text = body;
        bannerUntil = Time.time + seconds;
        announcement.SetActive(true);
    }

    private void Update()
    {
        bool fighting = bossHost != null && boss != null && boss.IsFighting;
        if (bar.activeSelf != fighting) bar.SetActive(fighting);
        if (fighting)
        {
            if (shownHealth != boss.Health.Current)
            {
                shownHealth = boss.Health.Current;
                vitality.SetText("{0:0}/{1:0}", shownHealth, boss.Health.Maximum);
                fill.rectTransform.sizeDelta = new Vector2(Mathf.Round(130f * shownHealth / boss.Health.Maximum), 1);
            }
            if (shownPhase != boss.Phase)
            {
                shownPhase = boss.Phase;
                phase.text = shownPhase + " · " + boss.Profile.phaseNames[shownPhase - 1];
                float phaseWidth = Mathf.Ceil(phase.GetPreferredValues(phase.text).x);
                if (phaseWidth > 74) phase.text = "PHASE " + shownPhase;
            }
        }
        if (announcement.activeSelf != IsAnnouncing) announcement.SetActive(IsAnnouncing);
    }

    public void Hide()
    {
        boss = null;bossHost=null;
        bannerUntil = 0;
        if(bar!=null)bar.SetActive(false);
        if(announcement!=null)announcement.SetActive(false);
    }

    private void OnDestroy() { if (root != null) Destroy(root); }

    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 size, Vector2 offset)
    {
        var child = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        child.SetParent(parent, false);
        child.anchorMin = child.anchorMax = anchor;
        child.sizeDelta = size;
        child.anchoredPosition = offset;
        return child;
    }

    public static TextMeshProUGUI Label(RectTransform parent, string name, Vector2 size, Vector2 offset,
        float fontSize, UiTextRole role = UiTextRole.Body) =>
        UiTypography.Label(Rect(parent, name, Vector2.one / 2, size, offset), role, fontSize, Bone);
}
