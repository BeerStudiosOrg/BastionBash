using System;
using System.Collections;
using MyLib.Combat;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Rendering;

public class Necromancer : MonoBehaviour, IArmored, IBossController {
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
    public LayerMask enemyLayer;

    [Header("Visual Hierarchy")]
    public Transform visualsTransform;

    [Header("Summon & Siege Tuning")]
    [SerializeField] private float castAnimationDuration = 2.0f;
    [SerializeField] private int skeletonsToSummon = 4;
    [SerializeField] private float summonRadius = 2f;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.25f;
    [SerializeField] private float siegeInterval = 2.0f;
    [SerializeField] private int siegeDamage = 40;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Unarmored;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 1.0f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 15f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public UnitHealth HealthComponent => healthComponent;

    private TroopPool skeletonPool;
    private IState currentState;
    private ContactFilter2D enemyFilter;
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

    public void InitializeBoss(TroopPool skellyPool) {
        skeletonPool = skellyPool;
        battleActive = true;
        siegeTimer = 0.15f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 1000;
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
            bossName = bossData != null ? bossData.BossName : "Necromancer",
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
            DamageType.Blunt
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        Vector3 hitPt = primaryTarget != null ? (Vector3)primaryTarget.ClosestPoint(transform.position) : transform.position + Vector3.right * (facing * 1.3f);
        EventBus.Publish(new UnitAttackedEvent {
            attackerFaction = Faction.Enemy,
            damageType = DamageType.Blunt,
            worldPosition = transform.position + Vector3.up * 0.85f,
            targetPosition = hitPt + Vector3.up * 0.45f,
            isRanged = true,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Necromancer"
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
        return new BossSummonState(this);
    }

    public void ExecuteCastAnimation(Action onCastComplete) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(CastRoutine(onCastComplete));
    }

    private IEnumerator CastRoutine(Action onCastComplete) {
        if (animator != null) animator.SetTrigger(AnimAttack);

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_summon",
            worldPosition = transform.position + Vector3.up * 0.8f,
            radius = summonRadius,
            shakeCamera = false,
            duration = castAnimationDuration
        });

        float elapsed = 0f;
        Vector3 baseScale = visualsTransform != null ? visualsTransform.localScale : Vector3.one;
        while (elapsed < castAnimationDuration) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                if (visualsTransform != null) {
                    visualsTransform.localPosition = Vector3.zero;
                    visualsTransform.localScale = baseScale;
                }
                activeRoutine = null;
                yield break;
            }
            elapsed += Time.deltaTime;
            if (visualsTransform != null) {
                float bob = Mathf.Sin(elapsed * 8f) * 0.08f;
                visualsTransform.localPosition = new Vector3(0f, Mathf.Abs(bob), 0f);
                visualsTransform.localScale = baseScale * (1f + bob * 0.5f);
            }
            yield return null;
        }

        if (visualsTransform != null) {
            visualsTransform.localPosition = Vector3.zero;
            visualsTransform.localScale = baseScale;
        }
        activeRoutine = null;
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) yield break;
        onCastComplete?.Invoke();
    }

    public void ExecuteSummon() {
        float angleStep = 360f / skeletonsToSummon;

        if (skeletonPool != null) {
            BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
            BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

            for (int i = 0; i < skeletonsToSummon; i++) {
                TroopBrain skeleton = skeletonPool.Get();
                if (skeleton == null) continue;

                float currentAngle = angleStep * i * Mathf.Deg2Rad;
                Vector2 offset = new Vector2(
                    Mathf.Cos(currentAngle) * summonRadius,
                    Mathf.Sin(currentAngle) * 0.28f
                );

                Vector3 spawnPos = new Vector3(
                    Mathf.Clamp(transform.position.x + offset.x, minX + 0.25f, maxX - 0.25f),
                    Mathf.Clamp(transform.position.y + offset.y, minY, maxY),
                    0f
                );

                skeleton.transform.position = spawnPos;
                skeleton.gameObject.SetActive(true);
                skeleton.Initialize(skeletonPool, enemyLayer, -1f, Faction.Enemy);
                EventBus.Publish(new SpecialAbilityTriggeredEvent {
                    abilityKey = "boss_summon_portal",
                    worldPosition = spawnPos,
                    radius = 0.9f,
                    shakeCamera = false,
                    duration = 0.55f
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
            unitName = bossData != null ? bossData.BossName : "Necromancer"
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
