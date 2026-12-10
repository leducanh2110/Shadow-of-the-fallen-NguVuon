using UnityEngine;

[RequireComponent(typeof(Health), typeof(AudioSource))]
public sealed class EnemyPresentation : MonoBehaviour
{
    [SerializeField] private EnemyBrain brain;
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer telegraph;
    [SerializeField] private SpriteRenderer shadow;
    [SerializeField] private Transform healthBar;
    [SerializeField] private Transform fill;
    [SerializeField] private Color warningTint = new Color32(249, 119, 91, 255);
    [SerializeField] private AudioClip windupCue;
    [SerializeField] private AudioClip attackCue;
    [SerializeField] private SpriteBurst deathBurst;
    private static readonly int Facing = Animator.StringToHash("Facing");
    private static readonly int Moving = Animator.StringToHash("IsMoving");
    private Health health;
    private AudioSource audioSource;
    private float barUntil;
    private float nextAccent;
    private bool wasAttacking;

    private void Awake()
    {
        health = GetComponent<Health>();
        audioSource = GetComponent<AudioSource>();
    }

    private void Start()
    {
        if(brain.Profile == null)return;
        warningTint=brain.Profile.warningTint;
        if(brain.Profile.windupCue != null) windupCue=brain.Profile.windupCue;
        if(brain.Profile.attackCue != null) attackCue=brain.Profile.attackCue;
        audioSource.pitch=brain.Profile.cuePitch;
    }

    private void OnEnable()
    {
        health.Changed += UpdateHealthBar;
        health.Died += OnDeath;
    }

    private void OnDisable()
    {
        health.Changed -= UpdateHealthBar;
        health.Died -= OnDeath;
    }

    private void LateUpdate()
    {
        bool windup = brain.CurrentState == EnemyBrain.State.Windup;
        bool active = brain.CurrentState == EnemyBrain.State.Attack;
        telegraph.enabled = windup || brain.IsGuarding;
        if (brain.IsGuarding)
        {
            telegraph.transform.position=PresentationFx.Snap((Vector2)transform.position+brain.Heading.normalized*.48f+Vector2.up*.25f);
            telegraph.transform.localScale=new Vector3(.42f,.6f,1);
            telegraph.transform.rotation=Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.right,brain.Heading));
            telegraph.color=new Color32(225,208,168,165);
        }
        healthBar.gameObject.SetActive(!health.IsDead && Time.time < barUntil);
        if (health.IsDead)
            return;

        Vector2 heading = brain.Heading;
        int facing = Mathf.Abs(heading.x) > Mathf.Abs(heading.y) ? heading.x < 0 ? 2 : 3 : heading.y < 0 ? 0 : 1;
        animator.SetInteger(Facing, facing);
        animator.SetBool(Moving, brain.Velocity.sqrMagnitude > 0.01f);
        if (windup)
        {
            Vector2 center = brain.TelegraphPosition;
            telegraph.transform.position = new Vector3(Mathf.Round(center.x * 16f) / 16f,
                Mathf.Round(center.y * 16f) / 16f);
            telegraph.transform.localScale=brain.Kind==EnemyBrain.Species.EmberArcher ? new Vector3(4.8f,.14f,1)/telegraph.sprite.bounds.size.x :
                brain.Kind==EnemyBrain.Species.CyclopeBrute ? new Vector3(brain.TelegraphRadius*2,brain.TelegraphRadius*2,1)/telegraph.sprite.bounds.size.x : Vector3.one;
            telegraph.transform.rotation=brain.Kind==EnemyBrain.Species.EmberArcher ? Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.right,brain.AttackDirection)) : Quaternion.identity;
            Color color = warningTint;
            color.a = Mathf.Lerp(0.38f, 0.92f, brain.WindupProgress);
            telegraph.color = color;
        }

        // Keep airborne motion on the art child. The shadow and collider stay on the ground.
        float lift = 0f;
        if (brain.Kind == EnemyBrain.Species.BlueBat)
            lift = active ? 0.0625f : (windup ? 0.4375f : 0.25f + Mathf.Round(Mathf.Sin(Time.time * 11f)) / 16f);
        else if (brain.Kind == EnemyBrain.Species.Slime && active)
            lift = Mathf.Round(Mathf.Sin(brain.AttackProgress * Mathf.PI) * 3f) / 16f;
        animator.transform.localPosition = Vector3.up * lift;
        animator.transform.localScale = windup && brain.Kind == EnemyBrain.Species.Slime
            ? new Vector3(1 + 0.18f * brain.WindupProgress, 1 - 0.25f * brain.WindupProgress, 1)
            : active && brain.Kind == EnemyBrain.Species.Slime
                ? new Vector3(1 - lift * 0.34f, 1 + lift * 0.78f, 1) : Vector3.one;
        shadow.transform.localScale = Vector3.one * (lift > 0.3f ? 0.85f : 1f);

        if (Time.deltaTime > 0 && wasAttacking && !active && brain.Kind != EnemyBrain.Species.Skull)
            PresentationFx.Burst(transform.position, Accent(), 6, -brain.Heading, 0.75f);
        wasAttacking = active;
        if (Time.deltaTime <= 0 || !windup || Time.time < nextAccent || !brain.IsRanged) return;
        nextAccent = Time.time + 0.14f;
        PresentationFx.Burst(animator.transform.position + Vector3.up * 0.65f, Accent(), 3, Vector2.up, 0.68f, 0.42f);
    }

    public void PlayWindup() => PlayCue(windupCue, 0.28f);
    public void PlayAttack() => PlayCue(attackCue, 0.46f);

    private void PlayCue(AudioClip cue, float volume)
    {
        if (cue != null)
            audioSource.PlayOneShot(cue, GameOptions.Sfx(volume));
    }

    private void UpdateHealthBar(int current, int maximum)
    {
        float ratio = (float)current / maximum;
        fill.localScale = new Vector3(ratio, 1f, 1f);
        fill.localPosition = Vector3.left * (9f / 16f * (1f - ratio));
        barUntil = Time.time + 2.4f;
    }

    private void OnDeath()
    {
        animator.enabled = false;
        animator.GetComponent<SpriteRenderer>().enabled = false;
        shadow.enabled = false;
        telegraph.enabled = false;
        healthBar.gameObject.SetActive(false);
        audioSource.Stop();
        if (deathBurst != null)
            Instantiate(deathBurst, transform.position + Vector3.up * 0.3f, Quaternion.identity).SetTint(Accent());
        PresentationFx.Burst(transform.position + Vector3.up * 0.3f, Accent(), 10, Vector2.up, 1.25f);
        var cues = PresentationLibrary.Current;
        var fall = brain.Kind == EnemyBrain.Species.Slime ? cues?.slimeFall :
            brain.Kind == EnemyBrain.Species.BlueBat ? cues?.batFall : cues?.skullFall;
        PresentationFx.Cue(fall, transform.position, 0.27f, spatial: 0.22f);
    }

    private Color Accent() => brain.Kind switch
    {
        EnemyBrain.Species.Slime => new Color32(159, 224, 188, 205),
        EnemyBrain.Species.BlueBat => new Color32(132, 183, 237, 205),
        EnemyBrain.Species.ReptileGuard => new Color32(148,207,214,210),
        EnemyBrain.Species.EmberArcher => new Color32(250,166,91,210),
        EnemyBrain.Species.SpiderAssassin => new Color32(236,132,146,210),
        EnemyBrain.Species.CyclopeBrute => new Color32(224,166,121,210),
        _ => new Color32(200, 147, 250, 213)
    };
}
