using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Health))]
public sealed class EnemyBrain : MonoBehaviour, IDamageGuard
{
    public enum Species { Slime, BlueBat, Skull, ReptileGuard, EmberArcher, SpiderAssassin, CyclopeBrute }
    public enum State { Idle, Patrol, Chase, Windup, Attack, Recovery, Hurt, Retreat, Dead }

    [SerializeField] private EnemyProfile profile;

    [Header("Balance")]
    [SerializeField] private Species species;
    [SerializeField, Min(1)] private int damage = 10;
    [SerializeField, Min(0.1f)] private float moveSpeed = 1.3f;
    [SerializeField, Min(0.1f)] private float detectionRange = 5f;
    [SerializeField, Min(0.1f)] private float attackRange = 0.8f;
    [SerializeField, Min(0.1f)] private float cooldown = 1.5f;
    [SerializeField, Min(0.1f)] private float leash = 7f;
    [SerializeField, Min(0.2f)] private float patrolRadius = 1.35f;
    [Header("Attack")]
    [SerializeField, Min(0.05f)] private float windup = 0.42f;
    [SerializeField, Min(0.05f)] private float attackDuration = 0.24f;
    [SerializeField, Min(0f)] private float dashSpeed = 3.6f;
    [SerializeField, Min(0.05f)] private float recovery = 0.42f;
    [SerializeField, Min(0f)] private float retreatDuration = 0.44f;
    [SerializeField, Min(0f)] private float knockback = 2.7f;
    [SerializeField, Min(0.05f)] private float hurtDuration = 0.16f;
    [Header("Skull")]
    [SerializeField, Min(0.1f)] private float preferredDistance = 2.6f;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 5.2f;
    [SerializeField, Min(0.1f)] private float projectileLifetime = 1.7f;
    [SerializeField] private EnemyProjectile projectile;
    [Header("Presentation")]
    [SerializeField] private EnemyPresentation presentation;

    private readonly List<Vector2> route = new List<Vector2>();
    private Rigidbody2D body;
    private Health health;
    private ArenaNavigation navigation;
    private Health target;
    private Collider2D targetCollider;
    private Vector2 home;
    private Vector2 velocity;
    private Vector2 attackDirection = Vector2.down;
    private Vector2 patrolPoint;
    private Vector2 routeGoal;
    private float stateSince;
    private float nextAttack;
    private float nextRoute;
    private int waypoint;
    private int navigationRevision;
    private int patrolStep;
    private bool relentless;
    private bool alerted;
    private bool attackSpent;
    private bool retaliating;
    private ContactFilter2D neighbors;
    private readonly Collider2D[] crowd = new Collider2D[12];
    private static readonly Vector2[] PatrolDirections = { Vector2.left, Vector2.up, Vector2.right, Vector2.down };

    public State CurrentState { get; private set; }
    public Species Kind => species;
    public EnemyProfile Profile => profile;
    public Vector2 Heading { get; private set; } = Vector2.down;
    public Vector2 Velocity => velocity;
    public float WindupProgress => Mathf.Clamp01((Time.time - stateSince) / windup);
    public float AttackProgress => Mathf.Clamp01((Time.time - stateSince) / attackDuration);
    public bool IsRanged => species == Species.Skull || species == Species.EmberArcher;
    public bool IsGuarding => species == Species.ReptileGuard && !health.IsDead &&
        (CurrentState == State.Chase || CurrentState == State.Patrol || CurrentState == State.Idle);
    public Vector2 AttackDirection => attackDirection;
    public float TelegraphRadius => species == Species.CyclopeBrute ? attackRange : 0.65f;
    private float nextBlockCue;
    public bool Blocks(DamageInfo hit)
    {
        if (!IsGuarding || Vector2.Dot(-hit.Direction, Heading.normalized) < 0.45f) return false;
        if (Time.time >= nextBlockCue)
        {
            nextBlockCue = Time.time + .12f;
            PresentationFx.Burst(body.position + Heading.normalized * .4f, new Color32(234,211,166,210),4,-hit.Direction,.7f);
            PresentationFx.Cue(PresentationLibrary.Current?.roll,body.position,.18f,1.4f);
        }
        return true;
    }
    public Vector2 TelegraphPosition => species == Species.EmberArcher ? body.position + attackDirection * 2.5f :
        species == Species.CyclopeBrute || species == Species.ReptileGuard ? body.position : species == Species.Skull ? body.position :
        body.position + attackDirection * (dashSpeed * attackDuration);

    private void Awake()
    {
        if (profile != null)
        {
            species = profile.species; damage = profile.damage; moveSpeed = profile.moveSpeed;
            detectionRange = profile.detectionRange; attackRange = profile.attackRange;
            cooldown = profile.cooldown; leash = profile.leash; patrolRadius = profile.patrolRadius;
            windup = profile.windup; attackDuration = profile.attackDuration; dashSpeed = profile.dashSpeed;
            recovery = profile.recovery; retreatDuration = profile.retreatDuration; knockback = profile.knockback;
            hurtDuration = profile.hurtDuration; preferredDistance = profile.preferredDistance;
            projectileSpeed = profile.projectileSpeed; projectileLifetime = profile.projectileLifetime;
        }
        body = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        home = body.position;
        neighbors = new ContactFilter2D { useLayerMask = true, layerMask = 1 << gameObject.layer, useTriggers = false };
    }

    private bool elite;
    private Sprite eliteMark;
    public bool IsElite=>elite;
    public void MakeElite(Sprite mark){elite=true;eliteMark=mark;}
    private void Start()
    {
        if (navigation == null) navigation = FindFirstObjectByType<ArenaNavigation>();
        var player = target == null ? GameObject.FindWithTag("Player") : null;
        if (player != null)
        {
            target = player.GetComponent<Health>();
            targetCollider = player.GetComponent<Collider2D>();
        }
        if(profile != null) health.SetBaseMaximum(profile.maximumHealth);
        if(elite)
        {
            health.SetBaseMaximum(Mathf.RoundToInt(health.Maximum*1.4f));damage=Mathf.RoundToInt(damage*1.15f);
            moveSpeed*=1.08f;recovery*=.9f;
            var mark=new GameObject("Elite seal").AddComponent<SpriteRenderer>();mark.transform.SetParent(transform,false);
            mark.transform.localPosition=Vector3.up*1.5f;mark.transform.localScale=Vector3.one*.5f;mark.sprite=eliteMark;
            mark.color=new Color32(240,195,119,230);mark.sortingOrder=120;
        }
        var difficulty=DifficultyRules.Current;
        health.SetBaseMaximum(Mathf.RoundToInt(health.Maximum*difficulty.HealthScale(DifficultyRules.Mode)));
        damage=difficulty.Damage(damage);windup=difficulty.Tell(windup);
        recovery=difficulty.Recovery(recovery);cooldown=difficulty.Cooldown(cooldown);
        Enter(State.Idle);
    }

    // Future arena controllers can bind explicit session-owned actors without scene searches.
    public void Prepare(Health victim, ArenaNavigation arena, bool pursue=false)
    {
        relentless=pursue;
        target=victim; targetCollider=victim != null ? victim.GetComponent<Collider2D>() : null;
        navigation=arena;home=body.position;alerted=false;retaliating=false;Enter(State.Idle);
    }

    private void OnEnable()
    {
        health.Damaged += OnHurt;
        health.Died += OnDeath;
    }

    private void OnDisable()
    {
        health.Damaged -= OnHurt;
        health.Died -= OnDeath;
        body.linearVelocity = Vector2.zero;
    }

    private void FixedUpdate()
    {
        if (CurrentState == State.Dead)
            return;
        if (target == null || target.IsDead || navigation == null)
        {
            if (CurrentState != State.Idle) Enter(State.Idle);
            body.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 position = body.position;
        Vector2 toward = (Vector2)targetCollider.bounds.center - position;
        float distance = toward.magnitude;
        float elapsed = Time.time - stateSince;
        bool sight = navigation.HasSight(position, targetCollider.bounds.center);
        bool playerNearHome = relentless || Vector2.Distance(targetCollider.bounds.center, home) <= leash;
        if (playerNearHome && ((distance <= detectionRange && sight) || retaliating || relentless))
            alerted = true;
        if (!playerNearHome)
            alerted = false;
        retaliating = false;

        switch (CurrentState)
        {
            case State.Idle:
                if (alerted) Enter(State.Chase);
                else if (elapsed >= 0.68f) StartPatrol();
                break;
            case State.Patrol:
                if (alerted) Enter(State.Chase);
                else if ((patrolPoint - position).sqrMagnitude < 0.05f || elapsed >= 3f) Enter(State.Idle);
                else Steer(patrolPoint, moveSpeed * 0.55f);
                break;
            case State.Chase:
                if (!alerted)
                {
                    if ((home - position).sqrMagnitude > 0.16f) Steer(home, moveSpeed);
                    else Enter(State.Idle);
                }
                else Chase(toward, distance, sight);
                break;
            case State.Windup:
                if (elapsed >= windup) StartAttack();
                break;
            case State.Attack:
                if (!IsRanged && !attackSpent)
                    TryMelee(toward, sight);
                if (elapsed >= attackDuration)
                    Enter(species == Species.BlueBat ? State.Retreat : State.Recovery);
                break;
            case State.Recovery:
            case State.Hurt:
                if (elapsed >= (CurrentState == State.Hurt ? hurtDuration : recovery))
                    Enter(State.Chase);
                break;
            case State.Retreat:
                if (elapsed >= retreatDuration) Enter(State.Recovery);
                else SteerAway(toward);
                break;
        }
        body.linearVelocity = velocity;
    }

    private void Chase(Vector2 toward, float distance, bool sight)
    {
        Vector2 position = body.position;
        float triggerRange = species == Species.BlueBat || species == Species.SpiderAssassin ? attackRange + 1.15f :
            species == Species.Slime ? attackRange + 0.45f : attackRange;
        if (IsRanged && sight && distance < preferredDistance)
        {
            SteerAway(toward);
            return;
        }
        if (sight && distance <= triggerRange && Time.time >= nextAttack &&
            (IsRanged || navigation.CanMove(position, position + toward.normalized * Mathf.Min(distance, dashSpeed * attackDuration))))
        {
            attackDirection = toward.normalized;
            Heading = attackDirection;
            Enter(State.Windup);
            presentation.PlayWindup();
            return;
        }
        if (species == Species.EmberArcher && sight && distance <= attackRange && Time.time < nextAttack)
        {
            var side=Vector2.Perpendicular(toward.normalized)*(GetInstanceID()%2==0?1:-1);
            Steer(position+side*.8f,moveSpeed);Heading=toward;return;
        }
        if (species == Species.BlueBat && sight && distance < 3f)
        {
            Vector2 around = Vector2.Perpendicular(toward.normalized) * (GetInstanceID() % 2 == 0 ? 1f : -1f);
            Steer(position + around + toward.normalized * (distance > 1.7f ? 0.45f : -0.35f), moveSpeed);
            return;
        }
        if (sight && distance <= (IsRanged ? attackRange : attackRange * 0.7f))
        {
            velocity = Vector2.zero;
            Heading = toward;
            return;
        }
        Steer(targetCollider.bounds.center, moveSpeed);
    }

    private void StartPatrol()
    {
        patrolPoint = home + PatrolDirections[patrolStep++ % PatrolDirections.Length] * patrolRadius;
        Enter(State.Patrol);
    }

    private void StartAttack()
    {
        Enter(State.Attack);
        nextAttack = Time.time + cooldown;
        attackSpent = false;
        if (IsRanged && projectile != null)
            projectile.Fire(health, target, targetCollider,
                navigation.SolidWalls, attackDirection, projectileSpeed, projectileLifetime, damage);
        else
            velocity = attackDirection * dashSpeed;
        if (species == Species.CyclopeBrute)
            PresentationFx.Ring(body.position, new Color32(239,166,99,210),attackRange,14);
        presentation.PlayAttack();
    }

    private void TryMelee(Vector2 toward, bool sight)
    {
        Vector2 closest = targetCollider.ClosestPoint(body.position) - body.position;
        if (!sight || closest.sqrMagnitude > attackRange * attackRange ||
            (species != Species.CyclopeBrute && Vector2.Dot(toward.normalized, attackDirection) < 0.48f))
            return;
        // A dodge or invulnerability consumes the contact, just as a successful hit does.
        attackSpent = true;
        target.TryTakeDamage(new DamageInfo(damage, attackDirection, knockback));
    }

    private void SteerAway(Vector2 toward)
    {
        Vector2 position = body.position;
        Vector2 away = -toward.normalized;
        Vector2 sideways = Vector2.Perpendicular(away);
        Vector2 goal = position + away;
        if (!navigation.CanMove(position, goal))
            goal = navigation.CanMove(position, position + sideways) ? position + sideways : position - sideways;
        Steer(goal, moveSpeed);
        Heading = toward;
    }

    private void Steer(Vector2 goal, float speed)
    {
        if (navigationRevision != navigation.Revision)
        {
            navigationRevision = navigation.Revision;
            nextRoute = 0f;
            waypoint = 0;
            route.Clear();
        }
        Vector2 position = body.position;
        Vector2 step = goal - position;
        if (!navigation.CanMove(position, goal))
        {
            // Keep a usable route while following it. Rebuilding from the nearest cell
            // every tick can turn an enemy back toward the waypoint it just left.
            if (Time.time >= nextRoute && (waypoint >= route.Count || (goal - routeGoal).sqrMagnitude > 0.75f))
            {
                navigation.BuildRoute(position, goal, route);
                routeGoal = goal;
                waypoint = 0;
                nextRoute = Time.time + 0.42f;
            }
            while (waypoint < route.Count && (route[waypoint] - position).sqrMagnitude < 0.045f)
                waypoint++;
            step = waypoint < route.Count ? route[waypoint] - position : Vector2.zero;
        }

        Vector2 steering = step.normalized;
        int count = Physics2D.OverlapCircle(position, 0.85f, neighbors, crowd);
        for (int i = 0; i < count; i++)
        {
            if (crowd[i].attachedRigidbody == body)
                continue;
            Vector2 apart = position - (Vector2)crowd[i].bounds.center;
            steering += apart.normalized * (0.45f * Mathf.Clamp01(1f - apart.magnitude / 0.85f));
        }
        Vector2 direction = steering.normalized;
        if (!navigation.CanMove(position, position + direction * 0.14f))
            direction = step.normalized;
        velocity = direction * Mathf.Min(speed, step.magnitude / Time.fixedDeltaTime);
        if (velocity.sqrMagnitude > 0.001f)
            Heading = velocity;
    }

    private void OnHurt(DamageInfo hit)
    {
        if (health.IsDead)
            return;
        retaliating = true;
        nextAttack = Mathf.Max(nextAttack, Time.time + hurtDuration + 0.1f);
        Enter(State.Hurt);
        velocity = hit.Direction * hit.KnockbackSpeed;
    }

    private void OnDeath()
    {
        Enter(State.Dead);
        body.linearVelocity = Vector2.zero;
        body.simulated = false;
    }

    private void Enter(State state)
    {
        CurrentState = state;
        stateSince = Time.time;
        velocity = Vector2.zero;
        nextRoute = 0f;
        waypoint = 0;
        route.Clear();
    }
}
