using System;
using System.Collections;
using MyLib.Combat;
using MyLib.Events;
using UnityEngine;
using UnityEngine.Rendering;

public class SlimeQueen : MonoBehaviour, IArmored, IBossController {
    private static readonly int AnimIsMoving = Animator.StringToHash("IsMoving");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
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
    public Transform shadowTransform;

    [Header("Jump & Siege Tuning")]
    public float jumpHeight = 3f;
    public float jumpDuration = 1f;
    public float squishAmount = 0.5f;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.25f;
    [SerializeField] private float siegeInterval = 2.0f;
    [SerializeField] private int siegeDamage = 35;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Light;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 1.5f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 12f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public int jumpDamage => bossData != null ? bossData.AbilityDamage : 50;
    public float jumpAoERadius => bossData != null ? bossData.AbilityRadius : 3.5f;
    public UnitHealth HealthComponent => healthComponent;

    private TroopPool smallSlimePool;
    private IState currentState;
    private ContactFilter2D enemyFilter;
    private readonly Collider2D[] slamHitResults = new Collider2D[32];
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

    public IState GetSpecialAbilityState() {
        return new BossJumpState(this);
    }

    public void InitializeBoss(TroopPool slimePool) {
        smallSlimePool = slimePool;
        battleActive = true;
        siegeTimer = 0.15f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 1500;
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
            bossName = bossData != null ? bossData.BossName : "Slime Queen",
            health = healthComponent
        });

        ChangeState(new BossMoveState(this));
    }

    public void SetMovingAnimation(bool isMoving) {
        if (animator != null) animator.SetBool(AnimIsMoving, isMoving);
    }

    public bool HasTroopTargetInRange() {
        return BossCombatHelper.HasTroopTargetInRange(transform.position, engageRange, enemyFilter, slamHitResults, out _);
    }

    public void FaceLeftOrCombatTarget() {
        float facing = -1f;
        if (BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, slamHitResults, out Collider2D targetCol, out _, out _)) {
            facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, targetCol, -1f);
        }
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, slamHitResults, out Collider2D primaryTarget, out _, out _)) {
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
            slamHitResults,
            siegeDamage,
            DamageType.Blunt
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        Vector3 hitPt = primaryTarget != null ? (Vector3)primaryTarget.ClosestPoint(transform.position) : transform.position + Vector3.right * (facing * 1.1f);
        EventBus.Publish(new UnitAttackedEvent {
            attackerFaction = Faction.Enemy,
            damageType = DamageType.Blunt,
            worldPosition = transform.position + Vector3.up * 0.6f,
            targetPosition = hitPt + Vector3.up * 0.4f,
            isRanged = false,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Slime Queen"
        });
    }

    public void TickSiegeAttack(float deltaTime) => TickCombatAttack(deltaTime);

    public void ExecuteJumpAnimation(Action onSlamCallback, Action onComplete = null) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(JumpRoutine(onSlamCallback, onComplete));
    }

    private IEnumerator JumpRoutine(Action onSlamCallback, Action onComplete) {
        if (visualsTransform == null) {
            yield return new WaitForSeconds(0.5f);
            activeRoutine = null;
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) yield break;
            onSlamCallback?.Invoke();
            onComplete?.Invoke();
            yield break;
        }

        Vector3 originalVisualScale = visualsTransform.localScale;
        Vector3 originalShadowScale = shadowTransform != null ? shadowTransform.localScale : Vector3.one;
        Vector3 originalShadowLocalPos = shadowTransform != null ? shadowTransform.localPosition : Vector3.zero;
        bool shadowIsChild = shadowTransform != null && shadowTransform.IsChildOf(visualsTransform);

        void ResetAbilityTransforms() {
            visualsTransform.localPosition = Vector3.zero;
            visualsTransform.localScale = originalVisualScale;
            if (shadowTransform != null) {
                shadowTransform.localPosition = originalShadowLocalPos;
                shadowTransform.localScale = originalShadowScale;
            }
        }

        // Phase 1: Anticipation (Squish Down) + telegraph landing warning ring on floor
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slam_telegraph",
            worldPosition = transform.position,
            radius = jumpAoERadius,
            shakeCamera = false,
            duration = jumpDuration + 0.22f
        });
        float time = 0f;
        while (time < 0.2f) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetAbilityTransforms();
                activeRoutine = null;
                yield break;
            }
            time += Time.deltaTime;
            float t = time / 0.2f;
            visualsTransform.localScale = Vector3.Lerp(
                originalVisualScale,
                new Vector3(originalVisualScale.x * 1.35f, originalVisualScale.y * squishAmount, originalVisualScale.z),
                t
            );
            yield return null;
        }

        // Phase 2: The Leap
        time = 0f;
        float halfDuration = jumpDuration * 0.5f;
        while (time < halfDuration) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetAbilityTransforms();
                activeRoutine = null;
                yield break;
            }
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / halfDuration);
            float easedT = 1f - Mathf.Pow(1f - t, 2f);
            float yOffset = Mathf.Lerp(0f, jumpHeight, easedT);

            visualsTransform.localPosition = new Vector3(0f, yOffset, 0f);
            visualsTransform.localScale = Vector3.Lerp(
                new Vector3(originalVisualScale.x * 1.35f, originalVisualScale.y * squishAmount, originalVisualScale.z),
                originalVisualScale * 1.15f,
                easedT
            );
            if (shadowTransform != null) {
                shadowTransform.localScale = Vector3.Lerp(originalShadowScale, originalShadowScale * 0.45f, easedT);
                if (shadowIsChild) {
                    shadowTransform.localPosition = originalShadowLocalPos - new Vector3(0f, yOffset / Mathf.Max(0.01f, Mathf.Abs(visualsTransform.localScale.y)), 0f);
                }
            }
            yield return null;
        }

        // Phase 3: The Fall
        time = 0f;
        while (time < halfDuration) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetAbilityTransforms();
                activeRoutine = null;
                yield break;
            }
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / halfDuration);
            float easedT = t * t;
            float yOffset = Mathf.Lerp(jumpHeight, 0f, easedT);

            visualsTransform.localPosition = new Vector3(0f, yOffset, 0f);
            visualsTransform.localScale = Vector3.Lerp(
                originalVisualScale * 1.15f,
                new Vector3(originalVisualScale.x * 0.92f, originalVisualScale.y * 1.2f, originalVisualScale.z),
                easedT
            );
            if (shadowTransform != null) {
                shadowTransform.localScale = Vector3.Lerp(originalShadowScale * 0.45f, originalShadowScale, easedT);
                if (shadowIsChild) {
                    shadowTransform.localPosition = originalShadowLocalPos - new Vector3(0f, yOffset / Mathf.Max(0.01f, Mathf.Abs(visualsTransform.localScale.y)), 0f);
                }
            }
            yield return null;
        }

        visualsTransform.localPosition = Vector3.zero;
        if (shadowTransform != null) {
            shadowTransform.localPosition = originalShadowLocalPos;
            shadowTransform.localScale = originalShadowScale;
        }

        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
            ResetAbilityTransforms();
            activeRoutine = null;
            yield break;
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slam",
            worldPosition = transform.position,
            radius = jumpAoERadius,
            shakeCamera = true
        });
        onSlamCallback?.Invoke();

        // Phase 4: Impact Recovery
        time = 0f;
        while (time < 0.15f) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetAbilityTransforms();
                activeRoutine = null;
                yield break;
            }
            time += Time.deltaTime;
            visualsTransform.localScale = Vector3.Lerp(
                new Vector3(originalVisualScale.x * 1.35f, originalVisualScale.y * squishAmount, originalVisualScale.z),
                originalVisualScale,
                Mathf.Clamp01(time / 0.15f)
            );
            yield return null;
        }

        ResetAbilityTransforms();
        activeRoutine = null;
        onComplete?.Invoke();
    }

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null) {
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime);
        }
        currentState?.Update();
    }

    public void ApplySlamImpact() {
        int count = Physics2D.OverlapCircle(transform.position, jumpAoERadius, enemyFilter, slamHitResults);
        ApplyCalculatedDamage(count, jumpDamage, DamageType.Blunt);
    }

    public void ExecuteSlamAoE() {
        ApplySlamImpact();
        ChangeState(new BossMoveState(this));
    }

    private void ApplyCalculatedDamage(int count, int rawDamage, DamageType damageType) {
        for (int i = 0; i < count; i++) {
            Collider2D col = slamHitResults[i];
            if (col == null || !col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (!col.TryGetComponent(out IDamageable damageable) ||
                (damageable is UnityEngine.Object unityObj && unityObj == null) ||
                !damageable.IsTargetable) continue;

            int finalDamage = rawDamage;
            float multiplier = 1f;
            if (damageable is IArmored armoredTarget) {
                finalDamage = CombatCalculator.CalculateDamage(rawDamage, damageType, armoredTarget.Armor, out multiplier);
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
                damageType = damageType,
                isCave = isCave
            });
        }
    }

    public void ChangeState(IState newState) {
        currentState?.Exit();
        currentState = newState;
        currentState?.Enter();
    }

    private void HandleDeath() {
        if (!battleActive && !gameObject.activeInHierarchy) return;
        battleActive = false;
        if (bodyCollider != null) bodyCollider.enabled = false;

        if (animator != null) {
            animator.SetBool(AnimIsMoving, false);
            animator.SetBool(AnimIsDead, true);
        }

        const int slimesToSpawn = 10;
        const float spreadRadiusX = 1.6f;
        const float spreadRadiusY = 0.28f;
        float angleStep = 360f / slimesToSpawn;
        BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
        BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

        if (smallSlimePool != null) {
            for (int i = 0; i < slimesToSpawn; i++) {
                TroopBrain smallSlime = smallSlimePool.Get();
                if (smallSlime == null) continue;

                float currentAngle = angleStep * i * Mathf.Deg2Rad;
                Vector2 offset = new Vector2(
                    Mathf.Cos(currentAngle) * spreadRadiusX,
                    Mathf.Sin(currentAngle) * spreadRadiusY
                );

                Vector3 spawnPos = new Vector3(
                    Mathf.Clamp(transform.position.x + offset.x, minX + 0.25f, maxX - 0.25f),
                    Mathf.Clamp(transform.position.y + offset.y, minY, maxY),
                    0f
                );

                smallSlime.transform.position = spawnPos;
                smallSlime.gameObject.SetActive(true);
                smallSlime.Initialize(smallSlimePool, enemyLayer, -1f, Faction.Enemy);
            }
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slam",
            worldPosition = transform.position,
            radius = jumpAoERadius,
            shakeCamera = true
        });
        EventBus.Publish(new UnitDiedEvent {
            faction = Faction.Enemy,
            worldPosition = transform.position,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Slime Queen"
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
