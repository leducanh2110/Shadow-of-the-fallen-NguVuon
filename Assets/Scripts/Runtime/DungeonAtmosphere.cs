using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class DungeonAtmosphere : MonoBehaviour
{
    public enum Climate { Dust, Wards, Cinders }
    [SerializeField] private Climate climate;
    [SerializeField] private AudioClip ambientLoop;
    [SerializeField] private MusicGain score;
    [SerializeField] private Tilemap floor;

    private const int Capacity = 24;
    private readonly SpriteRenderer[] motes = new SpriteRenderer[Capacity];
    private Camera viewer;
    private AudioSource ambience;
    private int lastEffects = -1;

    private void Start()
    {
        viewer = Camera.main;
        var sprite = PresentationLibrary.Current?.mote;
        if (viewer != null && sprite != null)
            for (int i = 0; i < motes.Length; i++)
            {
                var particle = new GameObject("Ambient Pixel");
                particle.transform.SetParent(transform, false);
                var renderer = motes[i] = particle.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 19;
                float scale = i % 3 == 0 ? 0.48f : 0.28f;
                particle.transform.localScale = climate == Climate.Wards && i % 5 == 0 ?
                    new Vector3(1.7f, 0.31f, 1) : Vector3.one * scale;
            }
        if (ambientLoop == null) return;
        ambience = gameObject.AddComponent<AudioSource>();
        ambience.clip = ambientLoop;
        ambience.playOnAwake = false;
        ambience.loop = true;
        ApplyAmbience();
        ambience.Play();
    }

    private void LateUpdate()
    {
        if (ambience != null && GameOptions.Current.effects != lastEffects) ApplyAmbience();
        if (viewer == null || motes[0] == null) return;
        bool reduced = GameOptions.Current.reduceFlashes;
        Vector2 middle = viewer.transform.position;
        float time = Time.time;
        float verticalDrift = climate == Climate.Dust ? -0.22f : climate == Climate.Wards ? 0.10f : 0.5f;
        float sideDrift = climate == Climate.Wards ? 0.49f : 0.21f;
        Color tint = climate == Climate.Dust ? new Color32(198, 169, 123, 175) :
            climate == Climate.Wards ? new Color32(126, 224, 206, 163) : new Color32(255, 153, 102, 185);
        for (int i = 0; i < motes.Length; i++)
        {
            var mote = motes[i];
            float depth = i % 3 == 0 ? .5f : 1f;
            float x = Mathf.Repeat(i * 4.31f + time * sideDrift * depth - middle.x, 19) - 9.5f;
            float y = Mathf.Repeat(i * 3.73f + time * verticalDrift * depth - middle.y, 10.5f) - 5.25f;
            Vector2 point = middle + new Vector2(x, y);
            bool visible = (!reduced || i < 8) && (floor == null || floor.HasTile(floor.WorldToCell(point)));
            mote.enabled = visible;
            if (!visible) continue;
            mote.transform.position = PresentationFx.Snap(point);
            var color = tint;
            color.a *= Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(x / 9.5f), Mathf.Abs(y / 5.25f))) * (reduced ? 0.56f : 1f);
            mote.color = color;
        }
    }

    private void ApplyAmbience()
    {
        lastEffects = GameOptions.Current.effects;
        ambience.volume = GameOptions.Sfx(0.11f);
    }

    public void PlayEnding(bool victory)
    {
        var library = PresentationLibrary.Current;
        if (library != null) score?.SwitchTo(victory ? library.victory : library.defeat);
    }
}
