using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController), typeof(Health), typeof(AudioSource))]
public sealed class PlayerCombat : MonoBehaviour
{
    private enum Mode { Free, Attack, Roll, Hit, Dead }

    [Serializable]
    private sealed class Strike
    {
        [Min(1)] public int damage;
        [Min(0.08f)] public float duration;
        [Range(0f, 0.95f)] public float activeStart = 0.25f;
        [Range(0f, 1f)] public float activeEnd = 0.65f;

        public Strike(int damage, float duration)
        {
            this.damage = damage;
            this.duration = duration;
        }
    }

    [Header("Katana")]
    [SerializeField] private Strike[] combo = { new Strike(20, 0.32f), new Strike(25, 0.34f), new Strike(35, 0.43f) };
    [SerializeField, Min(0f)] private float inputBuffer = 0.20f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.28f;
    [SerializeField, Min(0.05f)] private float reach = 1.55f;
    [SerializeField, Min(0.05f)] private float width = 1.1f;
    [SerializeField, Min(0f)] private float strikeKnockback = 2.3f;
    [SerializeField] private LayerMask targetLayers;
    [SerializeField] private LayerMask solidWalls;
    [SerializeField] private Transform katana;
    [SerializeField] private SpriteBurst slash;
    [SerializeField] private SpriteBurst impact;
    [SerializeField] private AudioClip swingSound;
    [SerializeField] private AudioClip impactSound;

    [Header("Dodge")]
    [SerializeField, Min(0f)] private float dodgeSpeed = 9f;
    [SerializeField, Min(0.02f)] private float dodgeDuration = 0.25f;
    [SerializeField, Min(0f)] private float dodgeCooldown = 0.8f;
    [SerializeField, Min(0f)] private float dodgeInvulnerability = 0.25f;
    [SerializeField] private SpriteBurst smoke;

    [Header("Damage")]
    [SerializeField, Min(0.02f)] private float hitStun = 0.18f;
    private static readonly int ActionParameter = Animator.StringToHash("Action");
    private static readonly int ActionSpeedParameter = Animator.StringToHash("ActionSpeed");
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
    private readonly List<Collider2D> candidates = new List<Collider2D>(8);
    private PlayerController movement;
    private Rigidbody2D body;
    private Animator animator;
    private AudioSource audioSource;
    private Health health;
    private PlayerInventory inventory;
    private DungeonCameraFollow cameraFollow;
    private SurvivalUpgrades runUpgrades;
    public void BindSurvival(SurvivalUpgrades upgrades){runUpgrades=upgrades;}
    private float AttackSpeed => runUpgrades!=null?runUpgrades.AttackSpeed:1;
    public float EffectiveDodgeCooldown => runUpgrades!=null?Mathf.Max(.4f,dodgeCooldown*runUpgrades.DodgeScale):dodgeCooldown;
    private WeaponProfile activeWeapon;
    private SpriteRenderer weaponArt;
    private Sprite originalWeaponSprite;
    private SpriteRenderer offhand;
    private float AttackRecovery => runUpgrades!=null?Mathf.Max(.12f,(activeWeapon!=null?activeWeapon.recovery:attackCooldown)/AttackSpeed):activeWeapon!=null?activeWeapon.recovery:attackCooldown;
    private int ComboCount => activeWeapon != null ? activeWeapon.combo.Length : combo.Length;
    private float StrikeReach => activeWeapon != null ? activeWeapon.reach : reach;
    private float StrikeWidth => activeWeapon != null ? activeWeapon.width : width;
    private float StrikeKnockback => activeWeapon != null ? activeWeapon.knockback : strikeKnockback;
    private InputAction attackAction;
    private InputAction dodgeAction;
    private Mode mode;
    private Vector2 actionDirection;
    private Vector2 actionVelocity;
    private Vector2 dodgeOrigin;
    private bool dodgeWakePending;
    private int strikeIndex;
    private bool strikeStarted;
    private float stateStart;
    private float nextAttack;
    private float nextDodge;
    private float bufferedUntil = float.NegativeInfinity;

    public bool IsFree => mode == Mode.Free;
    public bool IsDodging => mode == Mode.Roll;
    public Vector2 ActionVelocity => actionVelocity;
    public float DodgeReady => health.IsDead ? 0f : EffectiveDodgeCooldown <= 0f ? 1f :
        1f - Mathf.Clamp01((nextDodge - Time.time) / EffectiveDodgeCooldown);

    private void Awake()
    {
        movement = GetComponent<PlayerController>();
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();
        health = GetComponent<Health>();
        weaponArt = katana != null ? katana.GetComponent<SpriteRenderer>() : null;
        originalWeaponSprite = weaponArt != null ? weaponArt.sprite : null;
        inventory = GetComponent<PlayerInventory>();
        cameraFollow = Camera.main != null ? Camera.main.GetComponent<DungeonCameraFollow>() : null;
        attackAction = movement.InputActions.FindAction("Player/Attack", true).Clone();
        dodgeAction = movement.InputActions.FindAction("Player/Jump", true).Clone();
    }

    private void OnEnable()
    {
        health.Damaged += OnDamage;
        health.Died += OnDeath;
        attackAction.Enable();
        dodgeAction.Enable();
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamage;
        health.Died -= OnDeath;
        attackAction.Disable();
        dodgeAction.Disable();
        if (!health.IsDead)
            Enter(Mode.Free);
    }

    private void OnDestroy()
    {
        attackAction?.Dispose();
        dodgeAction?.Dispose();
    }

    private void Update()
    {
        if (InventoryScreen.BlocksWorld) return;
        float elapsed = Time.time - stateStart;
        switch (mode)
        {
            case Mode.Free:
                // Dodge wins a simultaneous press. Committed moves cannot cancel one another.
                if (dodgeAction.WasPressedThisFrame() && Time.time >= nextDodge)
                    BeginDodge();
                else if (attackAction.WasPressedThisFrame() && Time.time >= nextAttack && combo.Length > 0)
                    BeginStrike(0);
                break;
            case Mode.Attack:
                UpdateStrike(elapsed);
                break;
            case Mode.Roll:
                if (elapsed >= dodgeDuration)
                    Enter(Mode.Free);
                else if (dodgeWakePending && elapsed >= dodgeDuration * 0.45f)
                    SpawnDodgeWake();
                break;
            case Mode.Hit:
                if (elapsed >= hitStun) Enter(Mode.Free);
                break;
        }
    }

    private void Enter(Mode next, float animationDuration = 1f)
    {
        mode = next;
        stateStart = Time.time;
        actionVelocity = Vector2.zero;
        animator.SetInteger(ActionParameter, (int)next);
        // Action clips are authored at one second. Their playback follows Inspector timings.
        animator.SetFloat(ActionSpeedParameter, 1f / animationDuration);
        if (katana != null)
            katana.gameObject.SetActive(next == Mode.Attack);
        if (offhand != null) offhand.gameObject.SetActive(next == Mode.Attack && activeWeapon != null && activeWeapon.motion == WeaponProfile.Motion.Paired);
    }

    private void BeginStrike(int index)
    {
        if (index == 0)
        {
            var selected = inventory?.Weapon?.Combat;
            activeWeapon = selected != null && selected.IsValid ? selected : null;
        }
        if (weaponArt != null) weaponArt.sprite = activeWeapon != null && activeWeapon.inHand != null
            ? activeWeapon.inHand : originalWeaponSprite;
        if (activeWeapon != null && activeWeapon.motion == WeaponProfile.Motion.Paired && offhand == null && weaponArt != null)
        {
            offhand = new GameObject("Paired blade").AddComponent<SpriteRenderer>();
            offhand.transform.SetParent(transform, false);
            offhand.sharedMaterial = weaponArt.sharedMaterial;
            offhand.sortingOrder = weaponArt.sortingOrder;
            offhand.sprite = activeWeapon.inHand;
        }
        strikeIndex = index;
        strikeStarted = false;
        bufferedUntil = float.NegativeInfinity;
        hitTargets.Clear();
        if (index == 0)
        {
            Vector2 moveDirection = movement.Movement;
            actionDirection = moveDirection.sqrMagnitude > 0.0001f
                ? moveDirection.normalized
                : movement.FacingDirection;
        }
        Enter(Mode.Attack, (activeWeapon != null ? activeWeapon.combo[index].duration : combo[index].duration)/AttackSpeed);
        // Reused directional clip restarts at the start of every combo hit.
        animator.Play("Base Layer.Attack_" + DirectionName(actionDirection), 0, 0f);
        if (katana != null)
        {
            katana.localPosition = (Vector3)(actionDirection * 0.65f) + Vector3.up * 0.3f;
            // The in-hand weapon sprites are authored blade-down, so rotate
            // from down to the attack direction (not from up).
            float weaponAngle = Vector2.SignedAngle(Vector2.down, actionDirection);
            katana.localRotation = Quaternion.Euler(0f, 0f, weaponAngle);
            if (offhand != null)
            {
                offhand.transform.localPosition = PresentationFx.Snap(actionDirection * 0.45f +
                    Vector2.Perpendicular(actionDirection) * 0.28f + Vector2.up * 0.3f);
                offhand.transform.localRotation = Quaternion.Euler(0f, 0f, weaponAngle);
            }
        }
        PresentationFx.Cue(activeWeapon != null && activeWeapon.swing != null ? activeWeapon.swing : swingSound, body.position, index == ComboCount - 1 ? 0.83f : 0.63f,
            activeWeapon != null ? activeWeapon.pitch : inventory?.Weapon?.Id == "shadow_blade" ? 0.86f : 1.06f - index * 0.075f);
    }

    private void UpdateStrike(float elapsed)
    {
        var legacy = combo[Mathf.Min(strikeIndex, combo.Length - 1)];
        var strike = activeWeapon != null ? activeWeapon.combo[strikeIndex] : null;
        float duration = (strike != null ? strike.duration : legacy.duration)/AttackSpeed;
        float start = strike != null ? strike.activeStart : legacy.activeStart;
        float end = strike != null ? strike.activeEnd : legacy.activeEnd;
        int baseDamage = strike != null ? strike.damage : legacy.damage;
        float phase = elapsed / duration;
        if (activeWeapon != null && katana != null)
        {
            float extension = activeWeapon.motion == WeaponProfile.Motion.Thrust ? Mathf.Sin(Mathf.Clamp01(phase) * Mathf.PI) * (StrikeReach - 0.8f) : 0;
            float arc = activeWeapon.motion == WeaponProfile.Motion.Sweep ? Mathf.Lerp(-65,65,Mathf.InverseLerp(start, end, phase)) :
                activeWeapon.motion == WeaponProfile.Motion.Paired ? Mathf.Lerp(-35,35,Mathf.Clamp01(phase / end)) * (strikeIndex%2==0?1:-1) : 0;
            katana.localPosition = PresentationFx.Snap(actionDirection * (0.65f+extension) + Vector2.up*0.3f);
            float weaponAngle = Vector2.SignedAngle(Vector2.down, actionDirection);
            katana.localRotation = Quaternion.Euler(0,0,weaponAngle+arc);
            if(offhand != null && offhand.gameObject.activeSelf)
            {
                offhand.transform.localPosition=PresentationFx.Snap(actionDirection*.45f+Vector2.Perpendicular(actionDirection)*.28f+Vector2.up*.3f);
                offhand.transform.localRotation=Quaternion.Euler(0,0,weaponAngle-arc);
            }
        }
        if (attackAction.WasPressedThisFrame() && strikeIndex + 1 < ComboCount)
            bufferedUntil = Time.time + inputBuffer;

        // Process the start even across a long frame, then sample only inside the active window.
        bool starting = !strikeStarted && phase >= start;
        if (starting)
        {
            strikeStarted = true;
            bool final = strikeIndex == ComboCount - 1;
            var tint = WeaponTint();
            Vector2 center = body.position + actionDirection * (StrikeReach * 0.58f);
            if (slash != null)
            {
                var trail = Instantiate(slash, (Vector3)center + Vector3.up * 0.2f,
                    Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, actionDirection)));
                if (activeWeapon != null)
                    trail.transform.localScale = activeWeapon.motion == WeaponProfile.Motion.Thrust ? new Vector3(1.65f,0.28f,1) :
                        activeWeapon.motion == WeaponProfile.Motion.Sweep ? new Vector3(1.35f,1.3f,1) : new Vector3(.65f,.65f,1);
                trail.SetTint(GameOptions.Current.reduceFlashes ? Color.Lerp(tint, Color.gray, 0.22f) : tint);
            }
            if (final || inventory?.Weapon?.Id == "shadow_blade")
                PresentationFx.Burst(center, tint, final ? 10 : 5, actionDirection, 0.96f, 0.48f);
        }
        if (starting || (strikeStarted && phase <= end))
            DamageTargets(Mathf.FloorToInt(baseDamage * (inventory != null ? inventory.DamageMultiplier : 1f) + 0.5f));

        if (phase < 1f)
            return;
        if (Time.time <= bufferedUntil && strikeIndex + 1 < ComboCount)
            BeginStrike(strikeIndex + 1);
        else
        {
            nextAttack = Time.time + AttackRecovery;
            Enter(Mode.Free);
        }
    }

    private void DamageTargets(int damage)
    {
        Vector2 origin = body.position;
        float angle = Vector2.SignedAngle(Vector2.right, actionDirection);
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = targetLayers, useTriggers = true };
        Physics2D.OverlapBox(origin + actionDirection * (StrikeReach * 0.5f), new Vector2(StrikeReach, StrikeWidth), angle, filter, candidates);
        foreach (var collider in candidates)
        {
            var target = collider.GetComponentInParent<IDamageable>();
            if (target == null || ReferenceEquals(target, health) || hitTargets.Contains(target))
                continue;
            var point = collider.ClosestPoint(origin);
            if (Vector2.Dot((Vector2)collider.bounds.center - origin, actionDirection) <= 0f ||
                Physics2D.Linecast(origin, point, solidWalls).collider != null)
                continue;
            if (!target.TryTakeDamage(new DamageInfo(damage, actionDirection, StrikeKnockback)))
                continue;
            hitTargets.Add(target);
            bool final = strikeIndex == ComboCount - 1;
            Color tint = WeaponTint();
            Vector2 contact = point + Vector2.up * 0.35f;
            if (impact != null) Instantiate(impact, contact, Quaternion.identity).SetTint(tint);
            PresentationFx.Burst(contact, tint, final ? 13 : 7, actionDirection, final ? 2.3f : 1.35f);
            PresentationFx.Cue(activeWeapon != null && activeWeapon.impact != null ? activeWeapon.impact : impactSound, point, final ? 0.77f : 0.54f, activeWeapon != null ? activeWeapon.pitch : final ? 0.84f : 1.02f);
            PresentationFx.HoldPose(animator, final ? 0.042f : 0.024f);
            var hurtAnimator = collider.GetComponentInParent<Health>()?.GetComponentInChildren<Animator>();
            PresentationFx.HoldPose(hurtAnimator, final ? 0.042f : 0.024f);
            cameraFollow?.Shake(final ? 1f : 0.65f);
        }
    }

    private void BeginDodge()
    {
        Vector2 direction = movement.Movement.sqrMagnitude > 0f ? movement.Movement.normalized : movement.FacingDirection;
        nextDodge = Time.time + EffectiveDodgeCooldown;
        health.GrantInvulnerability(dodgeInvulnerability);
        Enter(Mode.Roll, dodgeDuration);
        dodgeOrigin = body.position;
        dodgeWakePending = smoke != null;
        actionVelocity = direction * dodgeSpeed;
        if (smoke != null)
            Instantiate(smoke, body.position, Quaternion.identity);
        PresentationFx.Cue(PresentationLibrary.Current?.roll, body.position, 0.22f);
    }

    private void SpawnDodgeWake()
    {
        dodgeWakePending = false;
        // Only leave a second puff if the roll actually covered ground.
        if ((body.position - dodgeOrigin).sqrMagnitude >= 0.25f)
            Instantiate(smoke, body.position - actionVelocity.normalized * 0.32f, Quaternion.identity);
    }

    private void OnDamage(DamageInfo damage)
    {
        if (health.IsDead)
            return;
        if (mode == Mode.Attack)
            nextAttack = Time.time + AttackRecovery;
        bufferedUntil = float.NegativeInfinity;
        Enter(Mode.Hit, hitStun);
        actionVelocity = damage.Direction * damage.KnockbackSpeed;
        if (impactSound != null)
            audioSource.PlayOneShot(impactSound, GameOptions.Sfx());
    }

    private void OnDeath()
    {
        Enter(Mode.Dead);
        body.linearVelocity = Vector2.zero;
    }

    private static string DirectionName(Vector2 direction)
    {
        // The current character sheet has cardinal attack clips only. Use the
        // dominant axis for the body pose; the weapon, slash and hitbox retain
        // the full eight-way direction.
        if (Mathf.Abs(direction.x) > Mathf.Abs(direction.y))
            return direction.x < 0f ? "Left" : "Right";
        return direction.y > 0f ? "Up" : "Down";
    }

    private Color WeaponTint() => activeWeapon != null ? activeWeapon.tint : inventory?.Weapon?.Id switch
    {
        "reinforced_katana" => new Color32(255, 201, 125, 249),
        "shadow_blade" => new Color32(207, 141, 253, 247),
        _ => new Color32(222, 238, 245, 233)
    };
}
