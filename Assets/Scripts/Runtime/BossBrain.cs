using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(AudioSource))]
public sealed class BossBrain : MonoBehaviour, IGuardianActor
{
    public enum Mode { Intro, Approach, Windup, Strike, Recovery, Shift, Defeated }
    public enum Move { Jump, Sword, Charge, Energy, Seal }
    [SerializeField] private BossProfile profile;
    [SerializeField] private SpriteRenderer art;
    [SerializeField] private SpriteRenderer tell;
    [SerializeField] private SpriteRenderer wave;
    [SerializeField] private Sprite[] idle, walk, jump, sword, charge, hit;
    [SerializeField] private EnemyProjectile bolt;
    [SerializeField] private EnemyBrain summon;
    [SerializeField] private AudioClip impactCue, phaseCue;
    [SerializeField] private SpriteBurst deathEffect;

    private static readonly Move[][] SamuraiPatterns =
    {
        new[] { Move.Sword, Move.Charge },
        new[] { Move.Energy, Move.Sword, Move.Charge },
        new[] { Move.Seal, Move.Charge, Move.Energy, Move.Sword }
    };
    private readonly List<EnemyBrain> summons = new List<EnemyBrain>(2);
    private Health own, victim;
    private Rigidbody2D body;
    private AudioSource audioSource;
    private Collider2D targetCollider;
    private ArenaNavigation nav;
    private Rect arena;
    private bool routeObstacles;
    private readonly List<Vector2> approachRoute=new List<Vector2>();
    private Vector2 approachGoal;
    private int approachWaypoint;
    private float nextApproachRoute;
    private Vector2 aim = Vector2.right, locked, launch, waveOrigin;
    private float began, waveAt, waveRadius, contactAt, flashedUntil;
    private bool waveActive, waveSpent, strikeSpent, running, summoned;
    private int sequence, remaining;
    private Vector3 artAnchor;
    private float nextTrail;
    private float nextAura;

    public event Action<int> PhaseChanged;
    public event Action Defeated;
    public event Action<EnemyBrain> Summoned;
    public Mode State { get; private set; }
    public Move Attack { get; private set; }
    public int Phase { get; private set; } = 1;
    public Health Health => own;
    public BossProfile Profile => profile;
    public int Summons => summons.Count;
    public bool IsFighting=>running&&!own.IsDead&&State!=Mode.Intro;

    private float Elapsed => Time.time - began;
    private DifficultyPreset difficulty;
    private float WindupTime => difficulty.Tell(profile.windup * (Phase == 1 ? 1f : Phase == 2 ? 0.83f : 0.72f));

    private void Awake()
    {
        difficulty=DifficultyRules.Current;
        profile=Instantiate(profile);
        profile.contactDamage=difficulty.Damage(profile.contactDamage);profile.primaryDamage=difficulty.Damage(profile.primaryDamage);
        profile.chargeDamage=difficulty.Damage(profile.chargeDamage);profile.waveDamage=difficulty.Damage(profile.waveDamage);profile.specialDamage=difficulty.Damage(profile.specialDamage);
        own = GetComponent<Health>();
        own.SetBaseMaximum(Mathf.RoundToInt(own.Maximum*difficulty.HealthScale(DifficultyRules.Mode)));
        body = GetComponent<Rigidbody2D>();
        audioSource = GetComponent<AudioSource>();
        artAnchor = art.transform.localPosition;
        own.Damaged += OnHurt;
        own.Died += OnDeath;
        SetState(Mode.Intro);
    }

    private void OnDestroy()
    {
        Destroy(profile);
        own.Damaged -= OnHurt;
        own.Died -= OnDeath;
    }

    public void Prepare(Health player, ArenaNavigation navigation, Rect bounds, float arrivalInvulnerability=2.05f, bool useRoutes=false)
    {
        victim = player;
        targetCollider = player.GetComponent<Collider2D>();
        nav = navigation;
        arena = bounds;routeObstacles=useRoutes;approachRoute.Clear();approachWaypoint=0;nextApproachRoute=0;
        own.GrantInvulnerability(arrivalInvulnerability);
    }

    public void Begin()
    {
        running = true;
        SetState(Mode.Approach);
    }

    private void FixedUpdate()
    {
        if (!running || own.IsDead) return;
        if (victim == null || victim.IsDead)
        {
            running = false;
            ClearWave();
            tell.enabled = false;
            body.linearVelocity = Vector2.zero;
            return;
        }
        Vector2 delta = (Vector2)targetCollider.bounds.center - body.position;
        TickWave();
        if(!running || !gameObject.activeInHierarchy)return;
        switch (State)
        {
            case Mode.Approach:
                float reach = profile.slime ? 5.2f : 3.2f;
                if (delta.magnitude <= reach && nav.HasSight(body.position, victim.transform.position))
                {
                    Attack = profile.slime ? Move.Jump : SamuraiPatterns[Phase - 1][sequence++ % SamuraiPatterns[Phase - 1].Length];
                    remaining = (Attack == Move.Jump && Phase > 1) || Attack == Move.Sword ? 2 : 1;
                    Windup();
                }
                else
                {
                    if (delta.sqrMagnitude > 0.001f) aim = delta.normalized;
                    ApproachPlayer();
                }
                break;
            case Mode.Windup:
                if (Elapsed >= WindupTime) Strike();
                break;
            case Mode.Strike:
                ExecuteStrike();
                break;
            case Mode.Recovery:
                if (Elapsed >= difficulty.Recovery(profile.recovery * (Phase == 1 ? 1f : 0.82f))) SetState(Mode.Approach);
                break;
            case Mode.Shift:
                if (Elapsed >= 0.9f)
                {
                    if (profile.slime && Phase >= 2 && !summoned) SpawnAdds();
                    SetState(Mode.Recovery);
                }
                break;
        }
        if (profile.slime && (State == Mode.Approach || State == Mode.Recovery) &&
            Time.time >= contactAt && delta.magnitude < 1.16f)
        {
            contactAt = Time.time + 0.9f;
            Hit(profile.contactDamage, body.position);
        }
    }

    private void ApproachPlayer()
    {
        Vector2 point=victim.transform.position;
        if(routeObstacles && !nav.CanMove(body.position,point))
        {
            if(Time.time>=nextApproachRoute && (approachWaypoint>=approachRoute.Count || (point-approachGoal).sqrMagnitude>.75f))
            {nav.BuildRoute(body.position,point,approachRoute);approachGoal=point;approachWaypoint=0;nextApproachRoute=Time.time+.45f;}
            while(approachWaypoint<approachRoute.Count && (approachRoute[approachWaypoint]-body.position).sqrMagnitude<.08f)approachWaypoint++;
            if(approachWaypoint>=approachRoute.Count)return;
            aim=(approachRoute[approachWaypoint]-body.position).normalized;
        }
        Step(body.position+aim*(profile.movement*(1+(Phase-1)*.15f)*Time.fixedDeltaTime));
    }

    private void Windup()
    {
        Vector2 delta = (Vector2)targetCollider.bounds.center - body.position;
        if (delta.sqrMagnitude > 0.01f) aim = delta.normalized;
        launch = body.position;
        locked = Attack == Move.Jump ? Clamp(targetCollider.bounds.center) :
            Attack == Move.Sword ? Clamp(launch + aim * 1.1f) : launch;
        SetState(Mode.Windup);
    }

    private void Strike()
    {
        strikeSpent = false;
        SetState(Mode.Strike);
        if (Attack == Move.Energy)
            bolt.Fire(own, victim, targetCollider,
                nav.SolidWalls, aim, 7f, 1.8f, profile.specialDamage);
        if (Attack == Move.Sword)
        {
            var blade = PresentationLibrary.Current?.guardianTrail;
            if (blade != null)
                Instantiate(blade, (Vector3)locked + Vector3.up * 0.28f,
                    Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, aim)))
                    .SetTint(GameOptions.Current.reduceFlashes ? new Color32(210, 116, 126, 186) :
                        new Color32(248, 113, 124, 235));
            PresentationFx.Burst(locked, profile.warningTint, 9, aim, 1.8f, 0.56f);
        }
        if (Attack != Move.Jump && impactCue != null) audioSource.PlayOneShot(impactCue, GameOptions.Sfx(0.52f));
    }

    private void ExecuteStrike()
    {
        switch (Attack)
        {
            case Move.Jump:
                float t = Mathf.Clamp01(Elapsed / 0.44f);
                Step(Vector2.Lerp(launch, locked, t));
                if (t < 1f) return;
                if (CloseTo(body.position, 1.72f)) Hit(profile.primaryDamage, body.position);
                if(!running || !gameObject.activeInHierarchy)return;
                PresentationFx.Ring(body.position, profile.warningTint, 1.64f, 13);
                if (remaining == 1) StartWave();
                if (impactCue != null) audioSource.PlayOneShot(impactCue, GameOptions.Sfx(0.65f));
                break;
            case Move.Charge:
                if (Elapsed < 0.37f)
                {
                    Step(body.position + aim * (9f * Time.fixedDeltaTime));
                    if (Time.time >= nextTrail)
                    {
                        nextTrail = Time.time + 0.052f;
                        if (!GameOptions.Current.reduceFlashes) PresentationFx.Afterimage(art, new Color32(214, 100, 111, 108));
                        PresentationFx.Burst(body.position - aim * 0.33f, profile.rageTint, 3, -aim, 1.1f);
                    }
                    if (!strikeSpent && CloseTo(body.position, 1.2f))
                    { strikeSpent = true; Hit(profile.chargeDamage, body.position); }
                    return;
                }
                break;
            case Move.Sword:
                if (!strikeSpent)
                {
                    strikeSpent = true;
                    Vector2 target = targetCollider.bounds.center;
                    if (CloseTo(locked, 1.65f) && Vector2.Dot((target - launch).normalized, aim) > 0.12f)
                        Hit(profile.primaryDamage, launch);
                }
                if (Elapsed < 0.24f) return;
                break;
            case Move.Seal:
                if (!strikeSpent)
                {
                    strikeSpent = true;
                    if (CloseTo(launch, 3.1f)) Hit(profile.specialDamage, launch);
                    if(!running || !gameObject.activeInHierarchy)return;
                    PresentationFx.Ring(launch, profile.rageTint, 3.03f, 16);
                    StartWave();
                }
                if (Elapsed < 0.32f) return;
                break;
            default:
                if (Elapsed < 0.25f) return;
                break;
        }
        if(!running || !gameObject.activeInHierarchy)return;
        if (--remaining > 0) Windup();
        else SetState(Mode.Recovery);
    }

    private bool CloseTo(Vector2 center, float radius) =>
        ((Vector2)targetCollider.ClosestPoint(center) - center).sqrMagnitude <= radius * radius;

    private void Hit(int damage, Vector2 origin)
    {
        if (!nav.HasSight(origin, targetCollider.bounds.center)) return;
        victim.TryTakeDamage(new DamageInfo(damage, (Vector2)targetCollider.bounds.center - origin, 3.6f));
    }

    private void StartWave()
    {
        waveOrigin = body.position;
        waveAt = Time.time;
        waveRadius = profile.slime ? (Phase == 1 ? 4.0f : 5.05f) : 4.75f;
        waveActive = true;
        waveSpent = false;
    }

    private void TickWave()
    {
        if (!waveActive) return;
        float t = Mathf.Clamp01((Time.time - waveAt) / 0.8f);
        float radius = Mathf.Lerp(profile.slime ? 0.62f : 2.8f, waveRadius, t);
        float distance = Vector2.Distance(waveOrigin, targetCollider.bounds.center);
        if (!waveSpent && Mathf.Abs(radius - distance) < 0.48f && nav.HasSight(waveOrigin, targetCollider.bounds.center))
        {
            waveSpent = true;
            Hit(profile.slime ? profile.waveDamage : profile.specialDamage, waveOrigin);
        }
        if(!running || !gameObject.activeInHierarchy)return;
        PaintCircle(wave, waveOrigin, radius, profile.rageTint, (1f - t) * 0.9f);
        if (t >= 1f) ClearWave();
    }

    private void ClearWave() { waveActive = false; wave.enabled = false; }

    private Vector2 Clamp(Vector2 p) => new Vector2(Mathf.Clamp(p.x, arena.xMin, arena.xMax),
        Mathf.Clamp(p.y, arena.yMin, arena.yMax));

    private void Step(Vector2 point)
    {
        var to = Clamp(point);
        Vector2 delta = to - body.position;
        if (delta.sqrMagnitude < 0.000001f) { body.linearVelocity = Vector2.zero; return; }
        if (Physics2D.CircleCast(body.position, 0.79f, delta.normalized, delta.magnitude, nav.SolidWalls).collider == null)
            body.MovePosition(to);
        else body.linearVelocity = Vector2.zero;
    }

    private void SpawnAdds()
    {
        summoned = true;
        if (summon == null) return;
        foreach (var offset in new[] { new Vector2(-2.75f, 1.3f), new Vector2(2.75f, 1.3f) })
        {
            var point = Clamp(body.position + offset);
            if (Vector2.Distance(point, victim.transform.position) < 1.5f)
                point = Clamp(point + Vector2.down * 2f);
            if (Physics2D.OverlapCircle(point, 0.35f, nav.SolidWalls) != null) continue;
            var add = Instantiate(summon, point, Quaternion.identity);
            var loot = add.GetComponent<EnemyLoot>();
            if (loot != null) loot.enabled = false;
            summons.Add(add);
            Summoned?.Invoke(add);
        }
    }

    private void OnHurt(DamageInfo damage)
    {
        if (own.IsDead) return;
        flashedUntil = Time.time + 0.1f;
        bool changed = false;
        while (Phase <= profile.thresholds.Length && (float)own.Current / own.Maximum <= profile.thresholds[Phase - 1])
        {
            Phase++;
            changed = true;
            PhaseChanged?.Invoke(Phase);
        }
        if (changed)
        {
            ClearWave();
            own.GrantInvulnerability(0.8f);
            SetState(Mode.Shift);
            if (phaseCue != null) audioSource.PlayOneShot(phaseCue, GameOptions.Sfx(0.65f));
        }
    }

    private void OnDeath()
    {
        running = false;
        ClearWave();
        SetState(Mode.Defeated);
        body.simulated = false;
        foreach (var add in summons) if (add != null) Destroy(add.gameObject);
        summons.Clear();
        if (deathEffect != null)
            for (int i = -1; i <= 1; i++)
                Instantiate(deathEffect, body.position + new Vector2(i * 0.75f, 0.5f), Quaternion.identity)
                    .SetTint(profile.rageTint);
        PresentationFx.Ring(body.position, profile.rageTint, 1.45f, 16);
        Defeated?.Invoke();
    }

    public void Abort()
    {
        running = false;
        ClearWave();
        if (!own.IsDead) SetState(Mode.Recovery);
        foreach (var add in summons) if (add != null) Destroy(add.gameObject);
        summons.Clear();
    }

    private void SetState(Mode next)
    {
        State = next;
        began = Time.time;
        body.linearVelocity = Vector2.zero;
        tell.enabled = false;
    }

    private void LateUpdate()
    {
        if (running && State == Mode.Windup)
        {
            Color tint = Phase == 1 ? profile.warningTint : profile.rageTint;
            float progress=Mathf.Clamp01(Elapsed / WindupTime);
            float alpha = Mathf.Lerp(0.5f, 0.95f, progress);
            // A restrained edge cadence distinguishes the committed end of a guardian tell.
            if(progress>.75f && !GameOptions.Current.reduceFlashes) alpha=Mathf.Max(alpha,.92f);
            if (Attack == Move.Charge || Attack == Move.Energy)
            {
                float length = Attack == Move.Charge ? 3.65f : 5.4f;
                PaintCircle(tell, launch + aim * (length * 0.5f), 1, tint, alpha);
                tell.transform.localScale = new Vector3(length, 1.3f, 1) / tell.sprite.bounds.size.x;
                tell.transform.rotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.right, aim));
            }
            else PaintCircle(tell, locked, Attack == Move.Seal ? 3.1f : Attack == Move.Jump ? 1.72f : 1.65f, tint, alpha);
        }
        Sprite[] frames = State == Mode.Defeated || State == Mode.Shift || Time.time < flashedUntil ? hit :
            profile.slime && State == Mode.Strike && Attack == Move.Jump ? jump :
            !profile.slime && State == Mode.Strike ? sword :
            !profile.slime && State == Mode.Windup ? charge :
            State == Mode.Approach && walk.Length > 0 ? walk : idle;
        float pace = State == Mode.Strike && profile.slime ? 28f : 9f;
        int frame = Mathf.FloorToInt(Elapsed * pace);
        if (frames.Length > 0)
            art.sprite = frames[State == Mode.Approach || State == Mode.Intro || State == Mode.Recovery ?
                frame % frames.Length : Mathf.Min(frame, frames.Length - 1)];
        art.flipX = !profile.slime && aim.x < -0.05f;
        float rise = profile.slime && State == Mode.Strike && Attack == Move.Jump ?
            Mathf.Round(Mathf.Sin(Mathf.Clamp01(Elapsed / 0.44f) * Mathf.PI) * 13f) / 16f : 0;
        art.transform.localPosition = artAnchor + Vector3.up * rise;
        if (Time.deltaTime > 0 && State == Mode.Windup && Attack == Move.Seal && Time.time >= nextTrail)
        {
            nextTrail = Time.time + 0.15f;
            PresentationFx.Burst(body.position + Vector2.up * 0.6f, profile.rageTint, 5, Vector2.up, 0.82f);
        }
        if (Time.deltaTime > 0 && running && !profile.slime && Phase == 3 && Time.time >= nextAura)
        {
            nextAura = Time.time + 0.44f;
            PresentationFx.Burst(body.position + Vector2.up * 0.35f, new Color32(204, 101, 129, 138),
                4, Vector2.up, 0.72f, 0.39f);
        }
        Color color = Phase == 1 ? Color.white : Color.Lerp(Color.white, profile.rageTint, Phase == 2 ? 0.35f : 0.64f);
        if (!GameOptions.Current.reduceFlashes && Time.time < flashedUntil && State != Mode.Shift) color = new Color32(255, 182, 156, 255);
        if (!GameOptions.Current.reduceFlashes && State == Mode.Shift && Mathf.FloorToInt(Elapsed * 12f) % 2 == 0) color = Color.white;
        if (State == Mode.Defeated)
        {
            color.a = Mathf.Clamp01(1 - Elapsed * 1.2f);
            art.transform.localScale = Vector3.Lerp(Vector3.one, new Vector3(1.14f, 0.35f, 1), 1 - color.a);
        }
        art.color = color;
    }

    private static void PaintCircle(SpriteRenderer sprite, Vector2 point, float radius, Color color, float alpha)
    {
        sprite.enabled = true;
        sprite.transform.position = new Vector3(Mathf.Round(point.x * 16) / 16, Mathf.Round(point.y * 16) / 16);
        sprite.transform.rotation = Quaternion.identity;
        sprite.transform.localScale = Vector3.one * (radius * 2 / sprite.sprite.bounds.size.x);
        color.a = alpha;
        sprite.color = color;
    }
}
