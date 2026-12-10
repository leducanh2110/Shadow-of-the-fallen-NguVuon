using UnityEngine;

[DefaultExecutionOrder(85)]
public sealed class PresentationFx : MonoBehaviour
{
    private struct Particle
    {
        public SpriteRenderer renderer;
        public Vector2 position, velocity;
        public Color tint;
        public float remaining, duration;
    }

    private struct Hold
    {
        public Animator animator;
        public float speed, until;
    }

    private const int ParticleLimit = 64;
    private static PresentationFx instance;
    private readonly Particle[] particles = new Particle[ParticleLimit];
    private readonly Hold[] holds = new Hold[5];
    private readonly AudioSource[] voices = new AudioSource[6];
    private Camera viewer;
    private int nextParticle;
    private int nextVoice;

    private static PresentationFx SceneFx => instance != null ? instance :
        new GameObject("Dungeon Feedback Pool").AddComponent<PresentationFx>();
    public static int VisibleParticleCount { get; private set; }

    private void Awake()
    {
        instance = this;
        viewer = Camera.main;
    }

    private static float Variation(float value) => Mathf.Repeat(value * 8.375f, 1);

    public static void Burst(Vector2 position, Color color, int count, Vector2 direction,
        float speed = 1.4f, float size = 0.5f)
    {
        var library = PresentationLibrary.Current;
        if (library == null || library.mote == null) return;
        var fx = SceneFx;
        if (!fx.InRange(position)) return;
        count = Mathf.Min(count, GameOptions.Current.reduceFlashes ? 5 : 16);
        for (int i = 0; i < count; i++)
        {
            float variation = Variation(i + position.x + position.y);
            float angle = i * 2.39996f + variation;
            Vector2 scatter = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 velocity = (scatter * (0.4f + 0.6f * variation) + direction * 0.6f) * speed;
            fx.Emit(library.mote, position + scatter * 0.08f, velocity, color, 0.24f + variation * 0.22f,
                Vector3.one * (size * (0.65f + 0.4f * variation)), false, Quaternion.identity, 86);
        }
    }

    public static void Ring(Vector2 center, Color color, float radius, int points = 12)
    {
        var library = PresentationLibrary.Current;
        if (library == null || library.mote == null) return;
        var fx = SceneFx;
        if (!fx.InRange(center)) return;
        points = Mathf.Min(points, GameOptions.Current.reduceFlashes ? 6 : 16);
        for (int i = 0; i < points; i++)
        {
            float angle = i * Mathf.PI * 2 / points;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            fx.Emit(library.mote, center + direction * radius, direction * 0.55f, color, 0.36f,
                Vector3.one * 0.55f, false, Quaternion.identity, 72);
        }
    }

    public static void Afterimage(SpriteRenderer silhouette, Color color)
    {
        if (silhouette == null || silhouette.sprite == null) return;
        SceneFx.Emit(silhouette.sprite, silhouette.transform.position, Vector2.zero, color, 0.2f,
            silhouette.transform.lossyScale, silhouette.flipX, silhouette.transform.rotation,
            silhouette.sortingOrder - 1);
    }

    public static void Cue(AudioClip clip, Vector2 position, float gain, float pitch = 1f, float spatial = 0f)
    {
        if (clip == null || gain <= 0 || GameOptions.Current.effects == 0) return;
        var fx = SceneFx;
        if (!fx.InRange(position)) return;
        // Drop a quiet cue when every voice is busy instead of piling up concurrent one-shots.
        for (int i = 0; i < fx.voices.Length; i++)
        {
            int index = (fx.nextVoice + i) % fx.voices.Length;
            var voice = fx.voices[index];
            if (voice != null && voice.isPlaying) continue;
            if (voice == null)
            {
                var anchor = new GameObject("Feedback Voice");
                anchor.transform.SetParent(fx.transform, false);
                voice = fx.voices[index] = anchor.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.minDistance = 11f;
                voice.maxDistance = 21f;
                voice.dopplerLevel = 0;
            }
            voice.transform.position = position;
            voice.spatialBlend = spatial;
            voice.pitch = pitch;
            voice.volume = GameOptions.Sfx(gain);
            voice.clip = clip;
            voice.Play();
            fx.nextVoice = (index + 1) % fx.voices.Length;
            return;
        }
    }

    public static void HoldPose(Animator animator, float seconds)
    {
        if (animator == null || !animator.enabled || InventoryScreen.BlocksWorld) return;
        var fx = SceneFx;
        for (int i = 0; i < fx.holds.Length; i++)
        {
            ref var hold = ref fx.holds[i];
            if (hold.animator == animator) return;
            if (hold.animator != null) continue;
            hold = new Hold { animator = animator, speed = animator.speed, until = Time.unscaledTime + seconds };
            // Freeze the pose only. Physics, invulnerability and combo timers stay on their existing clocks.
            animator.speed = 0;
            return;
        }
    }

    private bool InRange(Vector2 position) => viewer == null ||
        ((Vector2)viewer.transform.position - position).sqrMagnitude < 14f * 14f;

    private void Emit(Sprite sprite, Vector2 position, Vector2 velocity, Color tint, float duration,
        Vector3 scale, bool flip, Quaternion rotation, int order)
    {
        ref var particle = ref particles[nextParticle];
        nextParticle = (nextParticle + 1) % particles.Length;
        if (particle.renderer == null)
        {
            var go = new GameObject("Pooled Pixel");
            go.transform.SetParent(transform, false);
            particle.renderer = go.AddComponent<SpriteRenderer>();
        }
        particle.position = position;
        particle.velocity = velocity;
        particle.tint = tint;
        particle.remaining = particle.duration = duration;
        var renderer = particle.renderer;
        renderer.sprite = sprite;
        renderer.enabled = true;
        renderer.flipX = flip;
        renderer.sortingOrder = order;
        renderer.color = tint;
        renderer.transform.SetPositionAndRotation(Snap(position), rotation);
        renderer.transform.localScale = scale;
    }

    private void LateUpdate()
    {
        int visible = 0;
        for (int i = 0; i < particles.Length; i++)
        {
            ref var particle = ref particles[i];
            if (particle.remaining <= 0) continue;
            particle.remaining -= Time.deltaTime;
            particle.renderer.enabled = particle.remaining > 0;
            if (!particle.renderer.enabled) continue;
            visible++;
            particle.position += particle.velocity * Time.deltaTime;
            particle.renderer.transform.position = Snap(particle.position);
            var tint = particle.tint;
            tint.a *= Mathf.Clamp01(particle.remaining / particle.duration * 1.4f);
            particle.renderer.color = tint;
        }
        VisibleParticleCount = visible;
        for (int i = 0; i < holds.Length; i++)
            if (holds[i].animator != null && (Time.unscaledTime >= holds[i].until || InventoryScreen.BlocksWorld))
                Release(ref holds[i]);
    }

    private static void Release(ref Hold hold)
    {
        if (hold.animator != null && hold.animator.speed == 0)
            hold.animator.speed = hold.speed;
        hold = default;
    }

    public static void ClearScene()
    {
        if(instance==null)return;
        for(int i=0;i<instance.holds.Length;i++)Release(ref instance.holds[i]);
        for(int i=0;i<instance.particles.Length;i++)
        {
            instance.particles[i].remaining=0;
            if(instance.particles[i].renderer!=null)instance.particles[i].renderer.enabled=false;
        }
        foreach(var voice in instance.voices)if(voice!=null)voice.Stop();
        VisibleParticleCount=0;
    }
    private void OnDestroy()
    {
        for (int i = 0; i < holds.Length; i++) Release(ref holds[i]);
        if (instance == this) { instance = null; VisibleParticleCount = 0; }
    }

    public static Vector3 Snap(Vector2 position) =>
        new Vector3(Mathf.Round(position.x * 16) / 16, Mathf.Round(position.y * 16) / 16);
}
