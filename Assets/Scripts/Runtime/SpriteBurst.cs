using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class SpriteBurst : MonoBehaviour
{
    private static readonly System.Collections.Generic.HashSet<SpriteBurst> live=new System.Collections.Generic.HashSet<SpriteBurst>();
    public static void ClearScene()
    {
        foreach(var item in live)if(item!=null){item.gameObject.SetActive(false);Destroy(item.gameObject);}
        live.Clear();
    }
    private void OnDestroy(){live.Remove(this);}

    [SerializeField] private Sprite[] frames;
    [SerializeField, Min(1f)] private float framesPerSecond = 22f;
    private SpriteRenderer artwork;
    private float spawnTime;

    public void SetTint(Color tint) => artwork.color = tint;

    private void Awake()
    {
        live.Add(this);
        artwork = GetComponent<SpriteRenderer>();
        spawnTime = Time.time;
        if (frames.Length > 0)
            artwork.sprite = frames[0];
    }

    private void Update()
    {
        int frame = Mathf.FloorToInt((Time.time - spawnTime) * framesPerSecond);
        if (frame >= frames.Length)
            Destroy(gameObject);
        else
            artwork.sprite = frames[frame];
    }
}
