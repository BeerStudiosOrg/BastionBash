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

    [Header("Modular Visual Hierarchy (§2)")]
    public Transform visualsTransform;
    [SerializeField] private Transform torsoRibs;
    [SerializeField] private Transform headHelm;
    [SerializeField] private Transform footFront;
    [SerializeField] private Transform footBack;
    [SerializeField] private Transform weaponGiantAxe;

    [Header("Titan Combat Tuning")]
    [SerializeField] private float attackAnimationDuration = 1.15f;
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
    public bool IsActionBusy => activeRoutine != null;
    public BossColorShield ColorShield => colorShield;
    public UnitHealth HealthComponent => healthComponent;

    private BossColorShield colorShield;

    private IState currentState;
    private readonly Collider2D[] hitResults = new Collider2D[32];
    private ContactFilter2D enemyFilter;
    private Coroutine activeRoutine;
    private Coroutine cleaveRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private Vector3 baseFootFrontPos, baseFootBackPos;
    private Quaternion baseAxeRot = Quaternion.identity;
    private Quaternion baseTorsoRot = Quaternion.identity;
    private float walkPhase;
    private int lastStepHalf;
    private bool isMovingFlag;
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
        colorShield = GetComponent<BossColorShield>();
        bodyCollider = GetComponent<Collider2D>();

        visualsTransform = BossCombatHelper.ResolveAbilityVisualTransform(transform, visualsTransform);
        facingTransform = BossCombatHelper.ResolveFacingTransform(transform, visualsTransform);
        baseFacingScale = BossCombatHelper.CaptureAbsScale(facingTransform);
        ResolveParts();

        if (footFront != null) baseFootFrontPos = footFront.localPosition;
        if (footBack != null) baseFootBackPos = footBack.localPosition;
        if (weaponGiantAxe != null) baseAxeRot = weaponGiantAxe.localRotation;
        if (torsoRibs != null) baseTorsoRot = torsoRibs.localRotation;

        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        enemyFilter.SetLayerMask(enemyLayer);
    }

    private void ResolveParts() {
        if (visualsTransform == null) return;
        if (torsoRibs == null) torsoRibs = visualsTransform.Find("Torso_Ribs");
        if (headHelm == null) headHelm = visualsTransform.Find("Head_Helm");
        if (footFront == null) footFront = visualsTransform.Find("Foot_Front");
        if (footBack == null) footBack = visualsTransform.Find("Foot_Back");
        if (weaponGiantAxe == null) weaponGiantAxe = visualsTransform.Find("Weapon_GiantAxe");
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

    public void InitializeBoss() {
        battleActive = true;
        siegeTimer = 0.15f;
        useStompNext = true;
        currentFacingSign = -1f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign, nativeFacesLeft: true);

        if (bossData != null) {
            stompRadius = Mathf.Max(1f, bossData.AbilityRadius);
            stompDamage = bossData.AbilityDamage > 0 ? bossData.AbilityDamage : 80;
            cleaveDamage = Mathf.RoundToInt(stompDamage * 1.5f);
        }

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 7000;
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
        isMovingFlag = isMoving;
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
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign, nativeFacesLeft: true);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, hitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        currentFacingSign = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, currentFacingSign, nativeFacesLeft: true);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        Vector2 boxCenter = (Vector2)transform.position + new Vector2(currentFacingSign * 1.35f, 0f);
        int count = Physics2D.OverlapBox(boxCenter, cleaveBoxSize, 0f, enemyFilter, hitResults);
        bool hitPrimary = false;
        for (int i = 0; i < count; i++) {
            if (hitResults[i] == primaryTarget) { hitPrimary = true; break; }
        }
        DealDamageToResults(count, Mathf.RoundToInt(stompDamage * 0.75f));
        if (!hitPrimary) {
            BossCombatHelper.ApplyCalculatedDamageToCollider(transform.position, primaryTarget, Mathf.RoundToInt(stompDamage * 0.75f), DamageType.Blunt);
        }

        if (animator != null) animator.SetTrigger(AnimAttack);
        if (cleaveRoutine != null) StopCoroutine(cleaveRoutine);
        cleaveRoutine = StartCoroutine(BaseSiegeCleaveRoutine());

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

    private IEnumerator BaseSiegeCleaveRoutine() {
        // Native left-facing rig: -Z winds back overhead RIGHT, +Z chops forward LEFT
        if (weaponGiantAxe == null) { cleaveRoutine = null; yield break; }
        float t = 0f;
        while (t < 0.20f) {
            t += Time.deltaTime;
            weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -50f, Mathf.Clamp01(t / 0.20f)));
            yield return null;
        }
        t = 0f;
        while (t < 0.08f) {
            t += Time.deltaTime;
            weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-50f, 100f, Mathf.Clamp01(t / 0.08f)));
            yield return null;
        }
        t = 0f;
        while (t < 0.22f) {
            t += Time.deltaTime;
            weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(100f, 0f, Mathf.Clamp01(t / 0.22f)));
            yield return null;
        }
        weaponGiantAxe.localRotation = baseAxeRot;
        cleaveRoutine = null;
    }

    public void TickSiegeAttack(float deltaTime) => TickCombatAttack(deltaTime);

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null && (colorShield == null || !colorShield.IsStunned)) {
            float cdMult = colorShield != null ? colorShield.AttackCooldownMultiplier : 1f;
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime / cdMult);
        }

        // Spec §2: slow heavy alternating boot-step with ±3 deg torso tilt + 2 Part_DustPuff on each boot plant
        if (activeRoutine == null && isMovingFlag) {
            walkPhase += Time.deltaTime * 4.2f;
            float w = Mathf.Sin(walkPhase);
            int half = Mathf.FloorToInt(walkPhase / Mathf.PI);
            if (half != lastStepHalf) {
                lastStepHalf = half;
                CombatVFXManager.Instance?.SpawnDustBurst(transform.position + Vector3.down * 0.05f, 2, 0.9f, 0.34f);
            }
            if (footFront != null) footFront.localPosition = baseFootFrontPos + Vector3.up * Mathf.Max(0f, w * 0.16f);
            if (footBack != null) footBack.localPosition = baseFootBackPos + Vector3.up * Mathf.Max(0f, -w * 0.16f);
            if (torsoRibs != null) torsoRibs.localRotation = baseTorsoRot * Quaternion.Euler(0f, 0f, w * 3f);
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
        if (animator != null) animator.SetTrigger(isStomp ? AnimSpecialAlt : AnimAttack);

        float windup = isStomp ? 0.50f : 0.55f;
        void ResetTitanPose() {
            if (torsoRibs != null) torsoRibs.localRotation = baseTorsoRot;
            if (footFront != null) footFront.localPosition = baseFootFrontPos;
            if (weaponGiantAxe != null) weaponGiantAxe.localRotation = baseAxeRot;
        }

        // Spec §2: crimson-white windup pulse flash + Telegraph_Circle (Stomp) / Telegraph_Box (Cleave)
        hitFlash?.PlayWindupFlash(windup, SpriteHitFlash.BossWindupRedColor);
        if (isStomp) {
            EventBus.Publish(new SpecialAbilityTriggeredEvent {
                abilityKey = "boss_stomp_telegraph",
                worldPosition = transform.position,
                radius = stompRadius,
                shakeCamera = false,
                duration = windup
            });
        } else {
            Vector3 boxCenter = transform.position + Vector3.right * (currentFacingSign * cleaveBoxSize.x * 0.5f);
            CombatVFXManager.Instance?.SpawnTelegraphBox(boxCenter + Vector3.down * 0.12f, cleaveBoxSize, currentFacingSign, windup);
            EventBus.Publish(new SpecialAbilityTriggeredEvent {
                abilityKey = "boss_cleave_telegraph",
                worldPosition = boxCenter,
                radius = cleaveBoxSize.x,
                shakeCamera = false,
                duration = windup,
                audioOnly = true
            });
        }

        float elapsed = 0f;
        while (elapsed < windup) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetTitanPose(); activeRoutine = null; yield break;
            }
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / windup);
            if (isStomp) {
                if (footFront != null) footFront.localPosition = baseFootFrontPos + Vector3.up * (0.65f * u);
                if (torsoRibs != null) torsoRibs.localRotation = baseTorsoRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 10f, u));
            } else {
                if (weaponGiantAxe != null) weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -92f, u));
            }
            yield return null;
        }

        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
            ResetTitanPose(); activeRoutine = null; yield break;
        }

        // Fast impact slam (0.06s stomp / 0.07s cleave)
        float slamDur = isStomp ? 0.06f : 0.07f;
        elapsed = 0f;
        while (elapsed < slamDur) {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / slamDur);
            if (isStomp) {
                if (footFront != null) footFront.localPosition = Vector3.Lerp(baseFootFrontPos + Vector3.up * 0.65f, baseFootFrontPos, u);
                if (torsoRibs != null) torsoRibs.localRotation = baseTorsoRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(10f, -4f, u));
            } else {
                if (weaponGiantAxe != null) weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-92f, 110f, u));
            }
            yield return null;
        }

        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = isStomp ? "boss_slam" : "boss_cleave",
            worldPosition = isStomp ? transform.position : transform.position + Vector3.right * (currentFacingSign * 1.2f),
            radius = isStomp ? stompRadius : 2.5f,
            shakeCamera = true
        });
        onStrikeComplete?.Invoke();

        float recover = Mathf.Max(0.22f, attackAnimationDuration - windup - slamDur);
        elapsed = 0f;
        while (elapsed < recover) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetTitanPose(); activeRoutine = null; yield break;
            }
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / recover);
            if (isStomp) {
                if (torsoRibs != null) torsoRibs.localRotation = baseTorsoRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-4f, 0f, u));
            } else {
                if (weaponGiantAxe != null) weaponGiantAxe.localRotation = baseAxeRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(110f, 0f, u));
            }
            yield return null;
        }

        ResetTitanPose();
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
            BossCombatHelper.ApplyCalculatedDamageToCollider(transform.position, col, damageAmount, DamageType.Blunt);
        }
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
        StopActiveCoroutines();
        Destroy(gameObject);
    }

    private void OnDisable() {
        UnsubscribeEvents();
        StopActiveCoroutines();
        StopAllCoroutines();
    }
}
