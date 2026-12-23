using System;
using System.Collections;
using MyLib.Combat;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Rendering;

public class BoneTitan : MonoBehaviour, IArmored, IBossController {
    private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
    private static readonly int AnimSpecialAlt = Animator.StringToHash("SpecialAlt");
    private static readonly int AnimIsDead = Animator.StringToHash("IsDead");

    [Header("Dependencies")]
    [SerializeField] private UnitHealth healthComponent;
    [SerializeField] private BossData bossData;
    [SerializeField] private Animator animator;
    [SerializeField] private SortingGroup sortingGroup;
    [SerializeField] private SpriteHitFlash hitFlash;
    public LayerMask enemyLayer;

    [Header("Visual Hierarchy")]
    public Transform visualsTransform;

    [Header("Titan Combat Tuning")]
    [SerializeField] private float attackAnimationDuration = 1.6f;
    [SerializeField] private float stompRadius = 4f;
    [SerializeField] private int stompDamage = 80;
    [SerializeField] private Vector2 cleaveBoxSize = new Vector2(3f, 2f);
    [SerializeField] private int cleaveDamage = 120;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.65f;
    [SerializeField] private float siegeInterval = 2.0f;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Heavy;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 0.8f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 8f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public UnitHealth HealthComponent => healthComponent;

    private IState currentState;
    private readonly Collider2D[] hitResults = new Collider2D[32];
    private ContactFilter2D enemyFilter;
    private Coroutine activeRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private float currentFacingSign = -1f;
    private float siegeTimer;
    private bool battleActive;
    private bool registeredEvents;
    private bool useStompNext = true;

    private void Awake() {
        if (healthComponent == null) healthComponent = GetComponent<UnitHealth>();
        if (animator == null) animator = GetComponent<Animator>();
        if (sortingGroup == null) sortingGroup = GetComponent<SortingGroup>();
        if (hitFlash == null) hitFlash = GetComponent<SpriteHitFlash>();
        bodyCollider = GetComponent<Collider2D>();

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

    public void InitializeBoss() {
        battleActive = true;
        siegeTimer = 0.15f;
        useStompNext = true;
        currentFacingSign = -1f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign);

        if (bossData != null) {
            stompRadius = Mathf.Max(1f, bossData.AbilityRadius);
            stompDamage = bossData.AbilityDamage > 0 ? bossData.AbilityDamage : 80;
            cleaveDamage = Mathf.RoundToInt(stompDamage * 1.5f);
        }

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 3000;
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
            bossName = bossData != null ? bossData.BossName : "Bone Titan",
            health = healthComponent
        });

        ChangeState(new BossMoveState(this));
    }

    public void SetMovingAnimation(bool isMoving) {
        if (animator != null) animator.SetBool(AnimIsMoving, isMoving);
    }

    public bool HasTroopTargetInRange() {
        return BossCombatHelper.HasTroopTargetInRange(transform.position, engageRange, enemyFilter, hitResults, out _);
    }

    public void FaceLeftOrCombatTarget() {
        float facing = -1f;
        if (BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, hitResults, out Collider2D targetCol, out _, out _)) {
            facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, targetCol, -1f);
        }
        currentFacingSign = facing;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, hitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        currentFacingSign = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(currentFacingSign * 1.35f, 0f);
        int count = Physics2D.OverlapBox(boxCenter, cleaveBoxSize, 0f, enemyFilter, hitResults);
        bool hitPrimary = false;
        for (int i = 0; i < count; i++) {
            if (hitResults[i] == primaryTarget) {
                hitPrimary = true;
                break;
            }
        }
        DealDamageToResults(count, Mathf.RoundToInt(stompDamage * 0.75f));
        if (!hitPrimary) {
            BossCombatHelper.ApplyCalculatedDamageToCollider(transform.position, primaryTarget, Mathf.RoundToInt(stompDamage * 0.75f), DamageType.Blunt);
        }

        if (animator != null) animator.SetTrigger(AnimAttack);
        Vector3 hitPt = primaryTarget != null ? (Vector3)primaryTarget.ClosestPoint(transform.position) : transform.position + Vector3.right * (currentFacingSign * 1.4f);
        EventBus.Publish(new UnitAttackedEvent {
            attackerFaction = Faction.Enemy,
            damageType = DamageType.Blunt,
            worldPosition = transform.position + Vector3.up * 0.95f,
            targetPosition = hitPt + Vector3.up * 0.45f,
            isRanged = false,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Bone Titan"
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
        bool isStomp = useStompNext;
        useStompNext = !useStompNext;
        return new BossTitanStrikeState(this, isStomp);
    }

    public void ExecuteAttackAnimation(bool isStomp, Action onStrikeComplete, Action onRecoveryComplete = null) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(AttackRoutine(isStomp, onStrikeComplete, onRecoveryComplete));
    }

    private IEnumerator AttackRoutine(bool isStomp, Action onStrikeComplete, Action onRecoveryComplete) {
        if (animator != null) {
            animator.SetTrigger(isStomp ? AnimSpecialAlt : AnimAttack);
        }

        float elapsed = 0f;
        Vector3 baseScale = visualsTransform != null ? visualsTransform.localScale : Vector3.one;
        float windup = attackAnimationDuration * 0.65f;
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = isStomp ? "boss_stomp_telegraph" : "boss_cleave_telegraph",
            worldPosition = isStomp ? transform.position : transform.position + Vector3.right * (currentFacingSign * 1.35f),
            radius = isStomp ? stompRadius : 2.2f,
            shakeCamera = false,
            duration = windup
        });
        while (elapsed < windup) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                if (visualsTransform != null) visualsTransform.localScale = baseScale;
                activeRoutine = null;
                yield break;
            }
            elapsed += Time.deltaTime;
            if (visualsTransform != null) {
                float charge = 1f + (elapsed / windup) * 0.14f;
                visualsTransform.localScale = baseScale * charge;
            }
            yield return null;
        }

        if (visualsTransform != null) visualsTransform.localScale = baseScale;
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
            activeRoutine = null;
            yield break;
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = isStomp ? "boss_slam" : "boss_cleave",
            worldPosition = isStomp ? transform.position : transform.position + Vector3.right * (currentFacingSign * 1.2f),
            radius = isStomp ? stompRadius : 2.5f,
            shakeCamera = true
        });

        onStrikeComplete?.Invoke();

        float recover = attackAnimationDuration - windup;
        float recoverElapsed = 0f;
        while (recoverElapsed < recover) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                activeRoutine = null;
                yield break;
            }
            recoverElapsed += Time.deltaTime;
            yield return null;
        }
        activeRoutine = null;
        onRecoveryComplete?.Invoke();
    }

    public void ApplyStompImpact() {
        int count = Physics2D.OverlapCircle(transform.position, stompRadius, enemyFilter, hitResults);
        DealDamageToResults(count, stompDamage);
    }

    public void ApplyCleaveImpact() {
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(currentFacingSign * cleaveBoxSize.x * 0.5f, 0f);
        int count = Physics2D.OverlapBox(boxCenter, cleaveBoxSize, 0f, enemyFilter, hitResults);
        DealDamageToResults(count, cleaveDamage);
    }

    public void ExecuteStomp() {
        ApplyStompImpact();
        ChangeState(new BossMoveState(this));
    }

    public void ExecuteCleave() {
        ApplyCleaveImpact();
        ChangeState(new BossMoveState(this));
    }

    private void DealDamageToResults(int count, int damageAmount) {
        for (int i = 0; i < count; i++) {
            Collider2D col = hitResults[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (!col.TryGetComponent(out IDamageable damageable) ||
                (damageable is UnityEngine.Object unityObj && unityObj == null) ||
                !damageable.IsTargetable) continue;

            int finalDamage = damageAmount;
            float multiplier = 1f;
            if (damageable is IArmored armoredTarget) {
                finalDamage = CombatCalculator.CalculateDamage(damageAmount, DamageType.Blunt, armoredTarget.Armor, out multiplier);
            }

            bool isCave = col.TryGetComponent<CaveBase>(out _);
            Vector3 popupPos = isCave
                ? (Vector3)col.ClosestPoint(transform.position) + Vector3.up * 0.7f
                : col.transform.position + Vector3.up * 0.7f;

            damageable.DamageTaken(finalDamage);
            EventBus.Publish(new UnitDamagedEvent {
                targetFaction = Faction.Player,
                worldPosition = popupPos,
                damage = finalDamage,
                multiplier = multiplier,
                damageType = DamageType.Blunt,
                isCave = isCave
            });
        }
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
            abilityKey = "cave_destroyed",
            worldPosition = transform.position,
            radius = stompRadius,
            shakeCamera = true
        });
        EventBus.Publish(new UnitDiedEvent {
            faction = Faction.Enemy,
            worldPosition = transform.position,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Bone Titan"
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
