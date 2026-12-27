using System.Collections;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(TroopMovement), typeof(TroopCombat))]
public class TroopBrain : MonoBehaviour, IArmored {
    private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int AnimIsDead = Animator.StringToHash("IsDead");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");

    [Header("Data")]
    [SerializeField] private TroopData data;
    [SerializeField] private UnitHealth healthComponent;
    [SerializeField] private Animator animator;
    [SerializeField] private SortingGroup sortingGroup;
    [SerializeField] private SpriteHitFlash hitFlash;

    private TroopState state;
    private TroopPool myPool;

    private TroopMovement movement;
    private TroopCombat combat;
    private StatusEffectManager statusManager;
    private Collider2D bodyCollider;
    private Faction myFaction;
    private Coroutine deathRoutine;
    private Coroutine attackMotionRoutine;
    private Transform motionPivot;
    private Vector3 motionBasePos;
    private Vector3 motionBaseScale = Vector3.one;
    private bool motionBaseCaptured;
    private bool registeredEvents;
    private bool combatHalted;

    public TroopData Data => data;
    public Faction TroopFaction => myFaction;
    public UnitHealth HealthComponent => healthComponent;
    public ArmorType Armor => data != null ? data.ArmorType : ArmorType.Unarmored;
    public FloatStat MovementSpeed { get; private set; }
    public IntStat AttackDamage { get; private set; }
    public FloatStat AttackRange { get; private set; }
    public FloatStat AttackCooldown { get; private set; }

    private void Awake() {
        movement = GetComponent<TroopMovement>();
        combat = GetComponent<TroopCombat>();
        statusManager = GetComponent<StatusEffectManager>();
        bodyCollider = GetComponent<Collider2D>();
        if (healthComponent == null) healthComponent = GetComponent<UnitHealth>();
        if (animator == null) animator = GetComponent<Animator>();
        if (sortingGroup == null) sortingGroup = GetComponent<SortingGroup>();
        if (hitFlash == null) hitFlash = GetComponent<SpriteHitFlash>();
    }

    private void OnEnable() {
        state = TroopState.Idle;
        SubscribeEvents();
    }

    private void SubscribeEvents() {
        if (registeredEvents) return;
        if (healthComponent != null) {
            healthComponent.OnDeath.AddListener(HandleDeath);
            healthComponent.OnDamaged.AddListener(HandleDamaged);
        }
        if (combat != null) {
            combat.OnAttackExecuted += HandleAttackExecuted;
        }
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        registeredEvents = true;
    }

    private void UnsubscribeEvents() {
        if (!registeredEvents) return;
        if (healthComponent != null) {
            healthComponent.OnDeath.RemoveListener(HandleDeath);
            healthComponent.OnDamaged.RemoveListener(HandleDamaged);
        }
        if (combat != null) {
            combat.OnAttackExecuted -= HandleAttackExecuted;
        }
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        registeredEvents = false;
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        if (evt.state == GameState.WaveWin || evt.state == GameState.WaveLost || evt.state == GameState.MainMenu) {
            combatHalted = true;
            if (animator != null && state != TroopState.Dead) {
                animator.SetBool(AnimIsMoving, false);
            }
        } else if (evt.state == GameState.WavePlaying) {
            combatHalted = false;
        }
    }

    public void Initialize(TroopPool pool, LayerMask targetLayerMask, float dir, Faction faction, int upgradeLevel = 1) {
        Initialize(pool, targetLayerMask, dir, faction, upgradeLevel, 1f, 1f);
    }

    /// <summary>
    /// Full initializer. Player troops scale by upgrade level (+12%/level); enemy troops scale by the
    /// wave difficulty multipliers supplied by <see cref="WaveManager"/> (see <see cref="CampaignBalance"/>).
    /// </summary>
    public void Initialize(TroopPool pool, LayerMask targetLayerMask, float dir, Faction faction, int upgradeLevel,
        float enemyHealthMultiplier, float enemyDamageMultiplier) {
        SpawnGeneration++;
        myPool = pool;
        myFaction = faction;
        combatHalted = false;

        if (deathRoutine != null) {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        ResetAttackMotion();

        if (bodyCollider != null) bodyCollider.enabled = true;
        statusManager?.ClearAllEffects();
        hitFlash?.RestoreColors();

        float healthMultiplier;
        float damageMultiplier;
        if (faction == Faction.Player) {
            healthMultiplier = damageMultiplier = GetUpgradeMultiplier(upgradeLevel);
        } else {
            healthMultiplier = Mathf.Max(0.1f, enemyHealthMultiplier);
            damageMultiplier = Mathf.Max(0.1f, enemyDamageMultiplier);
        }
        int scaledMaxHealth = Mathf.Max(1, Mathf.RoundToInt(data.MaxHealth * healthMultiplier));
        int scaledAttackDamage = Mathf.Max(1, Mathf.RoundToInt(data.AttackDamage * damageMultiplier));

        MovementSpeed = new FloatStat(data.MoveSpeed);
        AttackDamage = new IntStat(scaledAttackDamage);
        AttackRange = new FloatStat(data.AttackRange);
        AttackCooldown = new FloatStat(data.AttackCooldown);

        healthComponent.Initialize(scaledMaxHealth);
        movement.Initialize(dir, MovementSpeed);
        combat.Initialize(targetLayerMask, AttackDamage, AttackRange, AttackCooldown, data.DamageType, faction, data != null ? data.TroopName : gameObject.name);

        RefreshSortingOrder();

        if (animator != null) {
            animator.Rebind();
            animator.SetBool(AnimIsDead, false);
            animator.SetBool(AnimIsMoving, true);
        }

        state = TroopState.Moving;

        EventBus.Publish(new UnitSpawnedEvent {
            faction = myFaction,
            worldPosition = transform.position,
            isBoss = false,
            troop = this
        });
    }

    public const float UpgradeBonusPerLevel = 0.09f;

    public static float GetUpgradeMultiplier(int upgradeLevel) {
        return 1f + (Mathf.Max(1, upgradeLevel) - 1) * UpgradeBonusPerLevel;
    }

    public bool IsAlive => state != TroopState.Dead && gameObject.activeInHierarchy &&
                           healthComponent != null && !healthComponent.IsDead;

    /// <summary>Incremented on every pool activation so summon caps ignore recycled units.</summary>
    public int SpawnGeneration { get; private set; }

    /// <summary>Kills the unit through the normal death path (animation, VFX, events, pool return).</summary>
    public void Kill() {
        if (!IsAlive) return;
        healthComponent.DamageTaken(healthComponent.CurrentHealth);
    }

    public void RefreshSortingOrder() {
        if (sortingGroup != null) {
            sortingGroup.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f);
        }
    }

    private void Update() {
        if (combatHalted || Time.timeScale <= 0f) return;

        switch (state) {
            case TroopState.Idle:
                state = TroopState.Moving;
                if (animator != null) animator.SetBool(AnimIsMoving, true);
                break;

            case TroopState.Moving:
                combat.TickCooldown(Time.deltaTime);
                if (combat.HasValidTarget()) {
                    state = TroopState.Attacking;
                    if (combat.TryGetCurrentTargetPoint(out Vector3 targetPoint)) {
                        movement.FacePosition(targetPoint.x);
                    }
                    if (animator != null) animator.SetBool(AnimIsMoving, false);
                } else {
                    bool moved;
                    if (combat.TryFindNearestThreatPoint(out Vector3 threatPos, out _)) {
                        movement.MoveToward(threatPos, out moved);
                    } else {
                        movement.AdvanceToRallyOrHold(out moved);
                    }
                    if (moved) RefreshSortingOrder();
                    if (animator != null) animator.SetBool(AnimIsMoving, moved);
                }
                break;

            case TroopState.Attacking:
                if (!combat.HasValidTarget()) {
                    state = TroopState.Moving;
                    if (animator != null) animator.SetBool(AnimIsMoving, true);
                } else {
                    if (combat.TryGetCurrentTargetPoint(out Vector3 targetPoint)) {
                        movement.FacePosition(targetPoint.x);
                    }
                    combat.ProcessAttack(Time.deltaTime);
                }
                break;

            case TroopState.Dead:
                break;
        }
    }

    private void HandleDamaged() {
        hitFlash?.PlayFlash();
    }

    private void HandleAttackExecuted() {
        if (animator != null) {
            animator.SetTrigger(AnimAttack);
        }
        if (gameObject.activeInHierarchy && state != TroopState.Dead) {
            if (motionPivot == null) {
                Transform vr = transform.Find("VisualRoot");
                motionPivot = vr != null ? vr : null;
            }
            if (motionPivot != null) {
                if (!motionBaseCaptured) {
                    motionBasePos = motionPivot.localPosition;
                    motionBaseScale = new Vector3(
                        Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.x)),
                        Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.y)),
                        Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.z))
                    );
                    motionBaseCaptured = true;
                }
                if (attackMotionRoutine != null) StopCoroutine(attackMotionRoutine);
                bool isRanged = data != null && data.AttackRange >= TroopCombat.RangedAttackThreshold;
                attackMotionRoutine = StartCoroutine(isRanged ? RangedRecoilRoutine() : MeleeLungeRoutine());
            }
        }
    }

    private void ResetAttackMotion() {
        if (attackMotionRoutine != null) {
            StopCoroutine(attackMotionRoutine);
            attackMotionRoutine = null;
        }
        if (motionPivot != null && motionBaseCaptured) {
            motionPivot.localPosition = motionBasePos;
            float sign = motionPivot.localScale.x < 0f ? -1f : 1f;
            motionPivot.localScale = new Vector3(motionBaseScale.x * sign, motionBaseScale.y, motionBaseScale.z);
        }
    }

    private IEnumerator MeleeLungeRoutine() {
        float dir = motionPivot.localScale.x < 0f ? -1f : 1f;
        Vector3 start = motionBasePos;
        Vector3 peak = motionBasePos + new Vector3(dir * 0.15f, 0f, 0f);
        float t = 0f;
        while (t < 0.06f) {
            t += Time.deltaTime;
            motionPivot.localPosition = Vector3.Lerp(start, peak, Mathf.Clamp01(t / 0.06f));
            yield return null;
        }
        t = 0f;
        while (t < 0.12f) {
            t += Time.deltaTime;
            motionPivot.localPosition = Vector3.Lerp(peak, start, Mathf.Clamp01(t / 0.12f));
            yield return null;
        }
        motionPivot.localPosition = start;
        attackMotionRoutine = null;
    }

    private IEnumerator RangedRecoilRoutine() {
        float sign = motionPivot.localScale.x < 0f ? -1f : 1f;
        Vector3 normal = new Vector3(motionBaseScale.x * sign, motionBaseScale.y, motionBaseScale.z);
        Vector3 squash = new Vector3(motionBaseScale.x * 1.14f * sign, motionBaseScale.y * 0.90f, motionBaseScale.z);
        float t = 0f;
        while (t < 0.05f) {
            t += Time.deltaTime;
            sign = motionPivot.localScale.x < 0f ? -1f : 1f;
            normal.x = motionBaseScale.x * sign;
            squash.x = motionBaseScale.x * 1.14f * sign;
            motionPivot.localScale = Vector3.Lerp(normal, squash, Mathf.Clamp01(t / 0.05f));
            yield return null;
        }
        t = 0f;
        while (t < 0.10f) {
            t += Time.deltaTime;
            sign = motionPivot.localScale.x < 0f ? -1f : 1f;
            normal.x = motionBaseScale.x * sign;
            squash.x = motionBaseScale.x * 1.14f * sign;
            motionPivot.localScale = Vector3.Lerp(squash, normal, Mathf.Clamp01(t / 0.10f));
            yield return null;
        }
        sign = motionPivot.localScale.x < 0f ? -1f : 1f;
        normal.x = motionBaseScale.x * sign;
        motionPivot.localScale = normal;
        attackMotionRoutine = null;
    }

    private void HandleDeath() {
        if (state == TroopState.Dead) return;
        state = TroopState.Dead;

        if (bodyCollider != null) bodyCollider.enabled = false;
        statusManager?.ClearAllEffects();

        if (animator != null) {
            animator.SetBool(AnimIsMoving, false);
            animator.SetBool(AnimIsDead, true);
        }

        EventBus.Publish(new UnitDiedEvent {
            faction = myFaction,
            worldPosition = transform.position,
            isBoss = false,
            unitName = data != null ? data.TroopName : gameObject.name
        });

        deathRoutine = StartCoroutine(AfterDeathRoutine());
    }

    public void ForceDespawn() {
        if (deathRoutine != null) {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        ResetAttackMotion();
        statusManager?.ClearAllEffects();
        if (bodyCollider != null) bodyCollider.enabled = true;

        if (myPool != null) {
            myPool.ReturnToPool(this);
        } else {
            gameObject.SetActive(false);
        }
    }

    private IEnumerator AfterDeathRoutine() {
        yield return new WaitForSeconds(0.65f);
        deathRoutine = null;
        if (myPool != null) {
            myPool.ReturnToPool(this);
        } else {
            gameObject.SetActive(false);
        }
    }

    private void OnDisable() {
        UnsubscribeEvents();
        ResetAttackMotion();
        if (deathRoutine != null) {
            StopCoroutine(deathRoutine);
            deathRoutine = null;
        }
        StopAllCoroutines();
    }
}
