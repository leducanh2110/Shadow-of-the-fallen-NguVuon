using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class DungeonAccent : MonoBehaviour
{
    [SerializeField] private Sprite alternate;
    [SerializeField] private bool pulse;
    private SpriteRenderer artwork;
    private Sprite rest;
    private Color tint;
    private Transform viewer;
    private float offset;

    private void Start()
    {
        artwork = GetComponent<SpriteRenderer>();
        rest = artwork.sprite;
        tint = artwork.color;
        viewer = Camera.main != null ? Camera.main.transform : null;
        offset = transform.position.x * 0.17f + transform.position.y * 0.36f;
    }

    private void LateUpdate()
    {
        if (viewer == null || ((Vector2)(viewer.position - transform.position)).sqrMagnitude > 196) return;
        bool reduced = GameOptions.Current.reduceFlashes;
        float t = Time.time + offset;
        if (alternate != null)
            artwork.sprite = reduced || Mathf.FloorToInt(t * 3f) % 5 < 3 ? rest : alternate;
        if (pulse)
        {
            Color color = tint;
            color.a *= reduced ? 0.82f : Mathf.Lerp(0.64f, 1f, 0.5f + 0.5f * Mathf.Sin(t * 1.65f));
            artwork.color = color;
        }
    }
}
