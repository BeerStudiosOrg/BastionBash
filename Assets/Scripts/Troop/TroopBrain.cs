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
    private float deathReturnTimer;
    private int attackMotionMode; // 0=none, 1=melee lunge, 2=ranged recoil
    private float attackMotionElapsed;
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
        CacheMotionPivot();
    }

    private void CacheMotionPivot() {
        if (motionPivot == null) {
            motionPivot = transform.Find("VisualRoot");
        }
        if (motionPivot != null && !motionBaseCaptured) {
            motionBasePos = motionPivot.localPosition;
            motionBaseScale = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.x)),
                Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.y)),
                Mathf.Max(0.01f, Mathf.Abs(motionPivot.localScale.z))
            );
            motionBaseCaptured = true;
        }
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

        deathReturnTimer = 0f;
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
        if (Time.timeScale <= 0f) return;

        if (state == TroopState.Dead) {
            if (deathReturnTimer > 0f) {
                deathReturnTimer -= Time.deltaTime;
                if (deathReturnTimer <= 0f) {
                    deathReturnTimer = 0f;
                    if (myPool != null) {
                        myPool.ReturnToPool(this);
                    } else {
                        gameObject.SetActive(false);
                    }
                }
            }
            return;
        }

        if (attackMotionMode != 0) {
            TickAttackMotion(Time.deltaTime);
        }

        if (combatHalted) return;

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
            CacheMotionPivot();
            if (motionPivot != null) {
                ResetAttackMotion();
                bool isRanged = data != null && data.AttackRange >= TroopCombat.RangedAttackThreshold;
                attackMotionMode = isRanged ? 2 : 1;
                attackMotionElapsed = 0f;
            }
        }
    }

    private void ResetAttackMotion() {
        attackMotionMode = 0;
        attackMotionElapsed = 0f;
        if (motionPivot != null && motionBaseCaptured) {
            motionPivot.localPosition = motionBasePos;
            float sign = motionPivot.localScale.x < 0f ? -1f : 1f;
            motionPivot.localScale = new Vector3(motionBaseScale.x * sign, motionBaseScale.y, motionBaseScale.z);
        }
    }

    private void TickAttackMotion(float dt) {
        if (motionPivot == null) {
            attackMotionMode = 0;
            return;
        }
        attackMotionElapsed += dt;
        if (attackMotionMode == 1) {
            float dir = motionPivot.localScale.x < 0f ? -1f : 1f;
            Vector3 peak = motionBasePos + new Vector3(dir * 0.15f, 0f, 0f);
            if (attackMotionElapsed < 0.06f) {
                motionPivot.localPosition = Vector3.Lerp(motionBasePos, peak, Mathf.Clamp01(attackMotionElapsed / 0.06f));
            } else if (attackMotionElapsed < 0.18f) {
                motionPivot.localPosition = Vector3.Lerp(peak, motionBasePos, Mathf.Clamp01((attackMotionElapsed - 0.06f) / 0.12f));
            } else {
                motionPivot.localPosition = motionBasePos;
                attackMotionMode = 0;
            }
        } else if (attackMotionMode == 2) {
            float sign = motionPivot.localScale.x < 0f ? -1f : 1f;
            Vector3 normal = new Vector3(motionBaseScale.x * sign, motionBaseScale.y, motionBaseScale.z);
            Vector3 squash = new Vector3(motionBaseScale.x * 1.14f * sign, motionBaseScale.y * 0.90f, motionBaseScale.z);
            if (attackMotionElapsed < 0.05f) {
                motionPivot.localScale = Vector3.Lerp(normal, squash, Mathf.Clamp01(attackMotionElapsed / 0.05f));
            } else if (attackMotionElapsed < 0.15f) {
                motionPivot.localScale = Vector3.Lerp(squash, normal, Mathf.Clamp01((attackMotionElapsed - 0.05f) / 0.10f));
            } else {
                motionPivot.localScale = normal;
                attackMotionMode = 0;
            }
        }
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

        deathReturnTimer = 0.65f;
    }

    public void ForceDespawn() {
        deathReturnTimer = 0f;
        ResetAttackMotion();
        statusManager?.ClearAllEffects();
        if (bodyCollider != null) bodyCollider.enabled = true;

        if (myPool != null) {
            myPool.ReturnToPool(this);
        } else {
            gameObject.SetActive(false);
        }
    }

    private void OnDisable() {
        UnsubscribeEvents();
        ResetAttackMotion();
        deathReturnTimer = 0f;
    }
}
