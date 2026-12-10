using TMPro;
using UnityEngine;

public sealed class FloatingDamageNumber : MonoBehaviour
{
    private static readonly System.Collections.Generic.HashSet<FloatingDamageNumber> live=new System.Collections.Generic.HashSet<FloatingDamageNumber>();
    public static void ClearScene()
    {
        foreach(var item in live)if(item!=null){item.gameObject.SetActive(false);Destroy(item.gameObject);}
        live.Clear();
    }
    private void OnDestroy(){live.Remove(this);}

    [SerializeField] private TextMeshProUGUI label;
    [SerializeField, Min(0.05f)] private float lifetime = 0.55f;
    private static int nextLane;
    private Vector3 origin;
    private Vector2 drift;
    private float spawnTime;

    private void Awake()
    {
        live.Add(this);
        UiTypography.Apply(label, UiTextRole.Number, 8, label.color, label.alignment);
    }

    public void Show(int damage, Vector2 direction, bool playerHurt)
    {
        label.text = damage.ToString();
        label.color = playerHurt ? new Color32(255, 139, 125, 255) :
            damage >= 35 ? new Color32(255, 220, 142, 255) : new Color32(244, 236, 220, 255);
        drift = new Vector2(direction.x * 0.38f, 0);
        int lane=(nextLane++ % 3)-1;
        origin = PresentationFx.Snap(transform.position + Vector3.right*(lane*0.25f) + Vector3.up*(lane==0?0.125f:0));
        spawnTime = Time.time;
    }

    private void Update()
    {
        float fraction = (Time.time - spawnTime) / lifetime;
        if (fraction >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = origin + PresentationFx.Snap(drift * fraction + Vector2.up * (fraction * 0.88f));
        Color color = label.color;
        color.a = Mathf.Clamp01((1f - fraction) * 3f);
        label.color = color;
    }
}
