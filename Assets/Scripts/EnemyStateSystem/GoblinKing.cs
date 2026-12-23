using System;
using System.Collections;
using MyLib.Combat;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Rendering;

public class GoblinKing : MonoBehaviour, IArmored, IBossController {
    private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
    private static readonly int AnimIsDead = Animator.StringToHash("IsDead");

    [Header("Dependencies")]
    [SerializeField] private UnitHealth healthComponent;
    [SerializeField] private BossData bossData;
    [SerializeField] private Animator animator;
    [SerializeField] private SortingGroup sortingGroup;
    [SerializeField] private SpriteHitFlash hitFlash;

    [Header("Targeting")]
    [Tooltip("The layer containing the player's troops")]
    public LayerMask enemyLayer;
    [Tooltip("The layer containing the enemy troops (to apply the buff)")]
    public LayerMask allyLayer;

    [Header("Visual Hierarchy")]
    public Transform visualsTransform;

    [Header("Horn & Siege Tuning")]
    [SerializeField] private float hornAnimationDuration = 1.5f;
    [SerializeField] private float buffDuration = 4f;
    [SerializeField] private float buffPercentage = 30f; // 30% speed increase
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.25f;
    [SerializeField] private float siegeInterval = 1.8f;
    [SerializeField] private int siegeDamage = 45;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Heavy;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 2.0f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 10f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public float buffRadius => bossData != null ? bossData.AbilityRadius : 5f;
    public UnitHealth HealthComponent => healthComponent;

    private TroopPool runnerPool;
    private IState currentState;
    private ContactFilter2D allyFilter;
    private ContactFilter2D enemyFilter;
    private readonly Collider2D[] buffHitResults = new Collider2D[24];
    private readonly Collider2D[] siegeHitResults = new Collider2D[32];
    private Coroutine activeRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private float siegeTimer;
    private bool battleActive;
    private bool registeredEvents;

    private void Awake() {
        if (healthComponent == null) healthComponent = GetComponent<UnitHealth>();
        if (animator == null) animator = GetComponent<Animator>();
        if (sortingGroup == null) sortingGroup = GetComponent<SortingGroup>();
        if (hitFlash == null) hitFlash = GetComponent<SpriteHitFlash>();
        bodyCollider = GetComponent<Collider2D>();

        visualsTransform = BossCombatHelper.ResolveAbilityVisualTransform(transform, visualsTransform);
        facingTransform = BossCombatHelper.ResolveFacingTransform(transform, visualsTransform);
        baseFacingScale = BossCombatHelper.CaptureAbsScale(facingTransform);

        allyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        allyFilter.SetLayerMask(allyLayer);
        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        enemyFilter.SetLayerMask(enemyLayer);
    }

    private void OnEnable() {
        SubscribeEvents();
    }

    private void SubscribeEvents() {
        if (registeredEvents) return;
        if (healthComponent != null) {
            healthComponent.OnDeath.AddListener(HandleDeath);
            healthComponent.OnDamaged.AddListener(HandleDamaged);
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
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        registeredEvents = false;
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        battleActive = (evt.state == GameState.WavePlaying);
        if (evt.state != GameState.WavePlaying && evt.state != GameState.WavePaused) {
            if (activeRoutine != null) {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
            SetMovingAnimation(false);
            currentState?.Exit();
            currentState = null;
        }
    }

    private void HandleDamaged() {
        hitFlash?.PlayFlash();
    }

    public void InitializeBoss(TroopPool goblinRunnerPool) {
        runnerPool = goblinRunnerPool;
        battleActive = true;
        siegeTimer = 0.15f;
        allyFilter.SetLayerMask(allyLayer);
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 1200;
            healthComponent.Initialize(maxHp);
        }

        if (sortingGroup != null) {
            sortingGroup.sortingOrder = Mathf.RoundToInt(-transform.position.y * 100f) + 5;
        }

        EventBus.Publish(new UnitSpawnedEvent {
            faction = Faction.Enemy,
            worldPosition = transform.position,
            isBoss = true
        });
        EventBus.Publish(new BossSpawnedEvent {
            bossName = bossData != null ? bossData.BossName : "Goblin King",
            health = healthComponent
        });

        ChangeState(new BossMoveState(this));
    }

    public void SetMovingAnimation(bool isMoving) {
        if (animator != null) animator.SetBool(AnimIsMoving, isMoving);
    }

    public bool HasTroopTargetInRange() {
        return BossCombatHelper.HasTroopTargetInRange(transform.position, engageRange, enemyFilter, siegeHitResults, out _);
    }

    public void FaceLeftOrCombatTarget() {
        float facing = -1f;
        if (BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, siegeHitResults, out Collider2D targetCol, out _, out _)) {
            facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, targetCol, -1f);
        }
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, siegeHitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        float facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        BossCombatHelper.ExecuteDirectionalCleave(
            transform.position,
            primaryTarget,
            0.55f,
            1.75f,
            facing,
            enemyFilter,
            siegeHitResults,
            siegeDamage,
            DamageType.Slashing
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        Vector3 hitPt = primaryTarget != null ? (Vector3)primaryTarget.ClosestPoint(transform.position) : transform.position + Vector3.right * (facing * 1.2f);
        EventBus.Publish(new UnitAttackedEvent {
            attackerFaction = Faction.Enemy,
            damageType = DamageType.Slashing,
            worldPosition = transform.position + Vector3.up * 0.6f,
            targetPosition = hitPt + Vector3.up * 0.4f,
            isRanged = false,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Goblin King"
        });
    }

    public void TickSiegeAttack(float deltaTime) => TickCombatAttack(deltaTime);

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null) {
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime);
        }
        currentState?.Update();
    }

    public void ChangeState(IState newState) {
        currentState?.Exit();
        currentState = newState;
        currentState?.Enter();
    }

    public IState GetSpecialAbilityState() {
        return new BossHornState(this);
    }

    public void ExecuteHornAnimation(Action onHornComplete) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(HornRoutine(onHornComplete));
    }

    private IEnumerator HornRoutine(Action onHornComplete) {
        if (animator != null) animator.SetTrigger(AnimAttack);

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_horn",
            worldPosition = transform.position + Vector3.up * 0.8f,
            radius = buffRadius,
            shakeCamera = true
        });

        float elapsed = 0f;
        Vector3 baseScale = visualsTransform != null ? visualsTransform.localScale : Vector3.one;
        while (elapsed < hornAnimationDuration) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                if (visualsTransform != null) visualsTransform.localScale = baseScale;
                activeRoutine = null;
                yield break;
            }
            elapsed += Time.deltaTime;
            if (visualsTransform != null) {
                float pulse = 1f + Mathf.Sin(elapsed * 14f) * 0.08f;
                visualsTransform.localScale = baseScale * pulse;
            }
            yield return null;
        }

        if (visualsTransform != null) visualsTransform.localScale = baseScale;
        activeRoutine = null;
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) yield break;
        onHornComplete?.Invoke();
    }

    public void ExecuteHornBuffAndSpawn() {
        // 1. Spawn 3 Fast Runners ahead of the King
        if (runnerPool != null) {
            BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
            BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

            for (int i = 0; i < 3; i++) {
                TroopBrain runner = runnerPool.Get();
                if (runner == null) continue;

                float yOffset = (i - 1) * 0.22f;
                Vector3 spawnPos = new Vector3(
                    Mathf.Clamp(transform.position.x - 0.8f - (i * 0.45f), minX + 0.25f, maxX - 0.25f),
                    Mathf.Clamp(transform.position.y + yOffset, minY, maxY),
                    0f
                );

                runner.transform.position = spawnPos;
                runner.gameObject.SetActive(true);
                runner.Initialize(runnerPool, enemyLayer, -1f, Faction.Enemy);
            }
        }

        // Sync newly spawned/activated runner transforms before immediate OverlapCircle buff check.
        Physics2D.SyncTransforms();

        // 2. Apply AoE Speed Buff to Allies
        int count = Physics2D.OverlapCircle(transform.position, buffRadius, allyFilter, buffHitResults);
        for (int i = 0; i < count; i++) {
            if (buffHitResults[i].TryGetComponent(out TroopBrain allyBrain) &&
                buffHitResults[i].TryGetComponent(out StatusEffectManager statusManager) &&
                allyBrain.MovementSpeed != null) {
                StatModifier speedBuff = new StatModifier(buffPercentage, ModifierType.PercentageMultiplier);
                statusManager.ApplyEffect(allyBrain.MovementSpeed, speedBuff, buffDuration);
                EventBus.Publish(new SpecialAbilityTriggeredEvent {
                    abilityKey = "boss_horn_buff",
                    worldPosition = allyBrain.transform.position + Vector3.up * 0.35f,
                    radius = 0.8f,
                    shakeCamera = false,
                    duration = 0.85f
                });
            }
        }

        ChangeState(new BossMoveState(this));
    }

    private void HandleDeath() {
        if (!battleActive && !gameObject.activeInHierarchy) return;
        battleActive = false;
        if (bodyCollider != null) bodyCollider.enabled = false;

        if (animator != null) {
            animator.SetBool(AnimIsMoving, false);
            animator.SetBool(AnimIsDead, true);
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slam",
            worldPosition = transform.position,
            radius = 3f,
            shakeCamera = true
        });
        EventBus.Publish(new UnitDiedEvent {
            faction = Faction.Enemy,
            worldPosition = transform.position,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Goblin King"
        });

        Destroy(gameObject);
    }

    public void ForceDespawn() {
        battleActive = false;
        if (bodyCollider != null) bodyCollider.enabled = false;
        if (activeRoutine != null) {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        Destroy(gameObject);
    }

    private void OnDisable() {
        UnsubscribeEvents();
        if (activeRoutine != null) {
            StopCoroutine(activeRoutine);
            activeRoutine = null;
        }
        StopAllCoroutines();
    }
}
