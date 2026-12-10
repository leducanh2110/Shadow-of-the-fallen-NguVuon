using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CombatHud : MonoBehaviour
{
    [SerializeField] private Health health;
    [SerializeField] private PlayerCombat combat;
    [SerializeField] private Image[] hearts;
    [SerializeField] private Sprite[] heartStates;
    [SerializeField] private TextMeshProUGUI healthLabel;
    [SerializeField] private Image dodgeFill;
    [SerializeField] private TextMeshProUGUI dodgeLabel;
    [SerializeField] private Color damageTint = new Color32(255, 122, 108, 255);
    [SerializeField] private Color rechargeTint = new Color32(91, 151, 148, 255);
    private Color healthRestColor;
    private Color rollReadyColor;
    private int previousHealth = -1;
    private float damagePulse;
    private Canvas hudCanvas;

    private void Awake()
    {
        UiTypography.Apply(healthLabel, UiTextRole.Number, 8, healthLabel.color, healthLabel.alignment);
        UiTypography.Apply(dodgeLabel, UiTextRole.Interface, 8, dodgeLabel.color, dodgeLabel.alignment);
        var plate=(RectTransform)healthLabel.transform.parent;
        plate.sizeDelta=new Vector2(92,18);plate.anchoredPosition=new Vector2(50,-13);
        var background=plate.GetComponent<Image>();if(background!=null){background.sprite=null;background.color=new Color32(23,24,37,215);}
        healthLabel.rectTransform.sizeDelta=new Vector2(42,10);healthLabel.rectTransform.anchoredPosition=new Vector2(25,3);
        for(int i=0;i<hearts.Length;i++){hearts[i].rectTransform.sizeDelta=Vector2.one*8;hearts[i].rectTransform.anchoredPosition=new Vector2(-37+i*9,3);}
        foreach(var r in plate.GetComponentsInChildren<RectTransform>(true))
        {
            if(r.name=="Roll Icon"){r.sizeDelta=Vector2.one*8;r.anchoredPosition=new Vector2(-37,-5);}
            if(r.name=="Roll Bar Background"){r.sizeDelta=new Vector2(24,1);r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(-26,-6);}
        }
        dodgeFill.rectTransform.pivot=Vector2.zero;dodgeFill.rectTransform.sizeDelta=new Vector2(24,1);dodgeFill.rectTransform.anchoredPosition=new Vector2(-26,-6);
        dodgeLabel.rectTransform.sizeDelta=new Vector2(30,10);dodgeLabel.rectTransform.anchoredPosition=new Vector2(25,-5);
        healthRestColor = healthLabel.color;
        rollReadyColor = dodgeFill.color;
        hudCanvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable() => health.Changed += UpdateHealth;
    private void Start() => UpdateHealth(health.Current, health.Maximum);
    private void OnDisable() => health.Changed -= UpdateHealth;

    private void Update()
    {
        float ready = combat.DodgeReady;
        if (hudCanvas != null) hudCanvas.enabled = !InventoryScreen.BlocksWorld;
        dodgeFill.fillAmount = ready;
        dodgeFill.type = Image.Type.Simple;
        dodgeFill.rectTransform.sizeDelta = new Vector2(Mathf.Round(24 * ready), 1);
        dodgeFill.color = Color.Lerp(rechargeTint, rollReadyColor, ready);
        dodgeLabel.text = health.IsDead ? "Down" : "";
        damagePulse = Mathf.MoveTowards(damagePulse, 0f, Time.unscaledDeltaTime * 4f);
        healthLabel.color = Color.Lerp(healthRestColor, damageTint, damagePulse);
    }

    private void UpdateHealth(int current, int maximum)
    {
        healthLabel.text = current + "/" + maximum;
        if (previousHealth >= 0 && current < previousHealth)
            damagePulse = 1f;
        previousHealth = current;
        float filled = (float)current / maximum * hearts.Length;
        for (int i = 0; i < hearts.Length; i++)
            hearts[i].sprite = heartStates[Mathf.CeilToInt(Mathf.Clamp01(filled - i) * (heartStates.Length - 1))];
    }
}
