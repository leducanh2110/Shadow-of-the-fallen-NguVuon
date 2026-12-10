using TMPro;
using UnityEngine;

public sealed class LevelExit : DungeonInteractable
{
    [SerializeField] private DungeonRoom[] requiredRooms = System.Array.Empty<DungeonRoom>();
    [SerializeField] private BossEncounter encounter;
    [SerializeField] private string destination;
    [SerializeField] private int clearFlag;
    [SerializeField] private TextMeshProUGUI objective;
    private SpriteRenderer sigil;
    private bool? lastReady;
    public bool Ready
    {
        get
        {
            if (encounter != null && !encounter.Completed) return false;
            foreach (var room in requiredRooms) if (!room.IsClear) return false;
            return true;
        }
    }

    private void Awake()
    {
        sigil = GetComponent<SpriteRenderer>();
        if (objective != null) UiTypography.Apply(objective, UiTextRole.Interface, 8, objective.color, objective.alignment);
    }

    private void Update()
    {
        bool ready = Ready;
        if (lastReady == ready) return;
        lastReady = ready;
        if (sigil != null) sigil.color = ready ? Color.white : (Color)new Color32(155, 155, 168, 165);
        if (objective != null) objective.text = ready
            ? (string.IsNullOrEmpty(destination) ? "Reach the seal" : "Exit open")
            : encounter != null ? "Defeat guardian" : "Clear Cell Block + Ruined Gate";
        if(objective!=null)
        {
            var plate=objective.transform.parent as RectTransform;
            float width=Mathf.Ceil(objective.GetPreferredValues(objective.text).x)+8;
            if(plate!=null){plate.sizeDelta=new Vector2(width,10);objective.rectTransform.sizeDelta=new Vector2(width-6,10);}
        }
    }

    public override string Prompt(PlayerInventory inventory) => Ready
        ? (string.IsNullOrEmpty(destination) ? "Seal the throne" : "Descend")
        : "Clear objective first";

    public override void Interact(PlayerInventory inventory)
    {
        var session = GameSession.Active;
        if (!RunContext.AdventureAllowed || !Ready || !inventory.IsAlive || session == null || GameSession.BlocksWorld) return;
        session.Mark(clearFlag);
        if (string.IsNullOrEmpty(destination)) session.Complete(); else session.Travel(destination);
    }
}
