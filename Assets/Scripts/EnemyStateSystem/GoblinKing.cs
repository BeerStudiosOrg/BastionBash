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
    public LayerMask enemyLayer;
    public LayerMask allyLayer;

    [Header("Modular Visual Hierarchy (§2)")]
    public Transform visualsTransform;
    [SerializeField] private Transform bodyTorso;
    [SerializeField] private Transform headCrown;
    [SerializeField] private Transform capeBack;
    [SerializeField] private Transform weaponCleaver;
    [SerializeField] private Transform weaponWarHorn;
    [SerializeField] private Transform footFront;
    [SerializeField] private Transform footBack;

    [Header("Horn & Siege Tuning")]
    [SerializeField] private float hornAnimationDuration = 0.85f;
    [SerializeField] private float buffDuration = 4f;
    [SerializeField] private float buffPercentage = 30f;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.25f;
    [SerializeField] private float siegeInterval = 1.8f;
    [SerializeField] private int siegeDamage = 24;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Heavy;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 2.0f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 10f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public bool IsActionBusy => activeRoutine != null;
    public BossColorShield ColorShield => colorShield;
    public float buffRadius => bossData != null ? bossData.AbilityRadius : 5f;
    public UnitHealth HealthComponent => healthComponent;

    private BossColorShield colorShield;

    private TroopPool runnerPool;
    private IState currentState;
    private ContactFilter2D allyFilter;
    private ContactFilter2D enemyFilter;
    private readonly Collider2D[] buffHitResults = new Collider2D[24];
    private readonly Collider2D[] siegeHitResults = new Collider2D[32];
    private Coroutine activeRoutine;
    private Coroutine cleaveRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private Vector3 baseFootFrontPos, baseFootBackPos, baseHornPos;
    private Quaternion baseHornRot = Quaternion.identity;
    private Quaternion baseCleaverRot = Quaternion.identity;
    private Quaternion baseHeadRot = Quaternion.identity;
    private float walkPhase;
    private bool isMovingFlag;
    private float siegeTimer;
    private float lastFacingSign = -1f;
    private bool battleActive;
    private bool registeredEvents;

    private void Awake() {
        if (healthComponent == null) healthComponent = GetComponent<UnitHealth>();
        if (animator == null) animator = GetComponent<Animator>();
        if (sortingGroup == null) sortingGroup = GetComponent<SortingGroup>();
        if (hitFlash == null) hitFlash = GetComponent<SpriteHitFlash>();
        colorShield = GetComponent<BossColorShield>();
        bodyCollider = GetComponent<Collider2D>();

        visualsTransform = BossCombatHelper.ResolveAbilityVisualTransform(transform, visualsTransform);
        facingTransform = BossCombatHelper.ResolveFacingTransform(transform, visualsTransform);
        baseFacingScale = BossCombatHelper.CaptureAbsScale(facingTransform);
        ResolveParts();

        if (footFront != null) baseFootFrontPos = footFront.localPosition;
        if (footBack != null) baseFootBackPos = footBack.localPosition;
        if (weaponWarHorn != null) { baseHornPos = weaponWarHorn.localPosition; baseHornRot = weaponWarHorn.localRotation; }
        if (weaponCleaver != null) baseCleaverRot = weaponCleaver.localRotation;
        if (headCrown != null) baseHeadRot = headCrown.localRotation;

        allyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        allyFilter.SetLayerMask(allyLayer);
        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        enemyFilter.SetLayerMask(enemyLayer);
    }

    private void ResolveParts() {
        if (visualsTransform == null) return;
        if (bodyTorso == null) bodyTorso = visualsTransform.Find("Body_Torso");
        if (headCrown == null) headCrown = visualsTransform.Find("Head_Crown");
        if (capeBack == null) capeBack = visualsTransform.Find("Cape_Back");
        if (weaponCleaver == null) weaponCleaver = visualsTransform.Find("Weapon_Cleaver");
        if (weaponWarHorn == null) weaponWarHorn = visualsTransform.Find("Weapon_WarHorn");
        if (footFront == null) footFront = visualsTransform.Find("Foot_Front");
        if (footBack == null) footBack = visualsTransform.Find("Foot_Back");
    }

    private void OnEnable() => SubscribeEvents();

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
            StopActiveCoroutines();
            SetMovingAnimation(false);
            currentState?.Exit();
            currentState = null;
        }
    }

    private void StopActiveCoroutines() {
        if (activeRoutine != null) { StopCoroutine(activeRoutine); activeRoutine = null; }
        if (cleaveRoutine != null) { StopCoroutine(cleaveRoutine); cleaveRoutine = null; }
    }

    private void HandleDamaged() { }

    public void InitializeBoss(TroopPool goblinRunnerPool) {
        runnerPool = goblinRunnerPool;
        battleActive = true;
        siegeTimer = 0.15f;
        lastFacingSign = -1f;
        allyFilter.SetLayerMask(allyLayer);
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f, nativeFacesLeft: true);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 2200;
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
        isMovingFlag = isMoving;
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
        lastFacingSign = facing;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, siegeHitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        float facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        lastFacingSign = facing;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        BossCombatHelper.ExecuteDirectionalCleave(
            transform.position, primaryTarget, 0.55f, 1.75f, facing,
            enemyFilter, siegeHitResults, siegeDamage, DamageType.Slashing
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        if (cleaveRoutine != null) StopCoroutine(cleaveRoutine);
        cleaveRoutine = StartCoroutine(CleaverSwingRoutine());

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

    private IEnumerator CleaverSwingRoutine() {
        // Native left-facing rig: -Z winds back RIGHT, +Z chops forward LEFT
        if (weaponCleaver == null) { cleaveRoutine = null; yield break; }
        float t = 0f;
        while (t < 0.14f) {
            t += Time.deltaTime;
            weaponCleaver.localRotation = baseCleaverRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -45f, Mathf.Clamp01(t / 0.14f)));
            yield return null;
        }
        t = 0f;
        while (t < 0.07f) {
            t += Time.deltaTime;
            weaponCleaver.localRotation = baseCleaverRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-45f, 95f, Mathf.Clamp01(t / 0.07f)));
            yield return null;
        }
        t = 0f;
        while (t < 0.16f) {
            t += Time.deltaTime;
            weaponCleaver.localRotation = baseCleaverRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(95f, 0f, Mathf.Clamp01(t / 0.16f)));
            yield return null;
        }
        weaponCleaver.localRotation = baseCleaverRot;
        cleaveRoutine = null;
    }

    public void TickSiegeAttack(float deltaTime) => TickCombatAttack(deltaTime);

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null && (colorShield == null || !colorShield.IsStunned)) {
            float cdMult = colorShield != null ? colorShield.AttackCooldownMultiplier : 1f;
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime / cdMult);
        }

        if (activeRoutine == null) {
            float spd = isMovingFlag ? 7.5f : 2.6f;
            walkPhase += Time.deltaTime * spd;
            float w = Mathf.Sin(walkPhase);
            if (isMovingFlag) {
                if (footFront != null) footFront.localPosition = baseFootFrontPos + Vector3.up * Mathf.Max(0f, w * 0.14f);
                if (footBack != null) footBack.localPosition = baseFootBackPos + Vector3.up * Mathf.Max(0f, -w * 0.14f);
                if (bodyTorso != null) bodyTorso.localRotation = Quaternion.Euler(0f, 0f, w * 4f);
                if (headCrown != null) headCrown.localRotation = baseHeadRot * Quaternion.Euler(0f, 0f, w * 2.5f);
            } else {
                if (footFront != null) footFront.localPosition = baseFootFrontPos;
                if (footBack != null) footBack.localPosition = baseFootBackPos;
                if (bodyTorso != null) bodyTorso.localRotation = Quaternion.Euler(0f, 0f, w * 1.2f);
            }
            if (capeBack != null) capeBack.localRotation = Quaternion.Euler(0f, 0f, w * (isMovingFlag ? 10f : 4f));
        }

        if (colorShield != null && colorShield.IsStunned) {
            SetMovingAnimation(false);
            return;
        }
        currentState?.Update();
    }

    public void ChangeState(IState newState) {
        currentState?.Exit();
        currentState = newState;
        currentState?.Enter();
    }

    public IState GetSpecialAbilityState() => new BossHornState(this);

    public void ExecuteHornAnimation(Action onHornComplete) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(HornRoutine(onHornComplete));
    }

    private IEnumerator HornRoutine(Action onHornComplete) {
        if (animator != null) animator.SetTrigger(AnimAttack);

        const float windupDur = 0.30f;
        float blastHold = Mathf.Max(0.25f, hornAnimationDuration - windupDur);

        var hornSr = weaponWarHorn != null ? weaponWarHorn.GetComponent<SpriteRenderer>() : null;
        int baseHornOrder = hornSr != null ? hornSr.sortingOrder : 2;

        void ResetHornPose() {
            if (weaponWarHorn != null) { weaponWarHorn.localPosition = baseHornPos; weaponWarHorn.localRotation = baseHornRot; }
            if (hornSr != null) hornSr.sortingOrder = baseHornOrder;
            if (weaponCleaver != null) weaponCleaver.localRotation = baseCleaverRot;
            if (headCrown != null) headCrown.localRotation = baseHeadRot;
        }

        // Phase 1: Windup (0.30s) — windup flash, drop cleaver low, raise horn to mouth in front of torso/head, tilt head +15 deg
        hitFlash?.PlayWindupFlash(windupDur, SpriteHitFlash.BossWindupRedColor);
        if (hornSr != null) hornSr.sortingOrder = 7;
        float t = 0f;
        while (t < windupDur) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetHornPose(); activeRoutine = null; yield break;
            }
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / windupDur);
            if (weaponCleaver != null) weaponCleaver.localRotation = baseCleaverRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -55f, u));
            if (weaponWarHorn != null) {
                weaponWarHorn.localPosition = Vector3.Lerp(baseHornPos, baseHornPos + new Vector3(-0.62f, 0.36f, 0f), u);
                weaponWarHorn.localRotation = baseHornRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 22f, u));
            }
            if (headCrown != null) headCrown.localRotation = baseHeadRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 12f, u));
            yield return null;
        }

        // Phase 2: Blast — emit 3 staggered VFX_Horn_WaveRing + golden ground ring matching buffRadius
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_horn",
            worldPosition = transform.position + new Vector3(lastFacingSign * 0.4f, 0.95f, 0f),
            radius = buffRadius,
            shakeCamera = true
        });
        onHornComplete?.Invoke();

        t = 0f;
        while (t < blastHold) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetHornPose(); activeRoutine = null; yield break;
            }
            t += Time.deltaTime;
            yield return null;
        }

        ResetHornPose();
        activeRoutine = null;
    }

    public void ExecuteHornBuffAndSpawn() {
        // 1. Spawn 2 Fast Runners ahead of the King
        if (runnerPool != null) {
            BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
            BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

            for (int i = 0; i < 2; i++) {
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

        Physics2D.SyncTransforms();

        // 2. Apply AoE Speed Buff (+30% for 4.0s) + 2 looping upward VFX_SpeedBuff_Chevron sprites per ally!
        int count = Physics2D.OverlapCircle(transform.position, buffRadius, allyFilter, buffHitResults);
        for (int i = 0; i < count; i++) {
            if (buffHitResults[i].TryGetComponent(out TroopBrain allyBrain) &&
                buffHitResults[i].TryGetComponent(out StatusEffectManager statusManager) &&
                allyBrain.MovementSpeed != null) {
                StatModifier speedBuff = new StatModifier(buffPercentage, ModifierType.PercentageMultiplier);
                statusManager.ApplyEffect(allyBrain.MovementSpeed, speedBuff, buffDuration);
                CombatVFXManager.Instance?.SpawnBuffChevrons(allyBrain.transform, buffDuration);
            }
        }

        ChangeState(new BossMoveState(this));
    }

    private void HandleDeath() {
        if (!battleActive && !gameObject.activeInHierarchy) return;
        battleActive = false;
        if (bodyCollider != null) bodyCollider.enabled = false;
        StopActiveCoroutines();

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
        StopActiveCoroutines();
        Destroy(gameObject);
    }

    private void OnDisable() {
        UnsubscribeEvents();
        StopActiveCoroutines();
        StopAllCoroutines();
    }
}
