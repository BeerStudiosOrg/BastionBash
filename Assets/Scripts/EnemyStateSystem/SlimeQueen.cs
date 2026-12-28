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

    [Header("Modular Visual Hierarchy (§2)")]
    public Transform visualsTransform;
    public Transform shadowTransform;
    [SerializeField] private Transform bodyMain;
    [SerializeField] private Transform facePart;
    [SerializeField] private Transform crownPart;
    [SerializeField] private Transform capeBack;
    [SerializeField] private Transform scepterHand;

    [Header("Jump & Siege Tuning")]
    public float jumpHeight = 2.8f;
    public float jumpDuration = 0.50f;
    public float squishAmount = 0.65f;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.25f;
    [SerializeField] private float siegeInterval = 2.0f;
    [SerializeField] private int siegeDamage = 22;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Light;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 1.5f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 12f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public bool IsActionBusy => activeRoutine != null;
    public BossColorShield ColorShield => colorShield;
    public int jumpDamage => bossData != null ? bossData.AbilityDamage : 50;
    public float jumpAoERadius => bossData != null ? bossData.AbilityRadius : 3.5f;
    public UnitHealth HealthComponent => healthComponent;

    private BossColorShield colorShield;

    private TroopPool smallSlimePool;
    private IState currentState;
    private ContactFilter2D enemyFilter;
    private readonly Collider2D[] slamHitResults = new Collider2D[32];
    private Coroutine activeRoutine;
    private Coroutine meleeSwingRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private Vector3 baseBodyScale = Vector3.one;
    private Vector3 baseFaceLocalPos;
    private Vector3 baseCrownLocalPos;
    private Vector3 baseShadowScale = Vector3.one;
    private Vector3 baseShadowLocalPos;
    private float crownLagY;
    private float crownVelY;
    private float hopPhase;
    private bool isMovingFlag;
    private float siegeTimer;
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
        if (bodyMain != null) baseBodyScale = bodyMain.localScale;
        if (facePart != null) baseFaceLocalPos = facePart.localPosition;
        if (crownPart != null) {
            baseCrownLocalPos = crownPart.localPosition;
            crownLagY = baseCrownLocalPos.y;
        }
        if (shadowTransform != null) {
            baseShadowScale = shadowTransform.localScale;
            baseShadowLocalPos = shadowTransform.localPosition;
        }

        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        enemyFilter.SetLayerMask(enemyLayer);
    }

    private void ResolveParts() {
        if (visualsTransform == null) return;
        if (bodyMain == null) bodyMain = visualsTransform.Find("Body_Main");
        if (facePart == null) facePart = visualsTransform.Find("Face");
        if (crownPart == null) crownPart = visualsTransform.Find("Crown");
        if (capeBack == null) capeBack = visualsTransform.Find("Cape_Back");
        if (scepterHand == null) scepterHand = visualsTransform.Find("Scepter_Hand");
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
        if (meleeSwingRoutine != null) { StopCoroutine(meleeSwingRoutine); meleeSwingRoutine = null; }
    }

    private void HandleDamaged() {
        // Tiered flash driven from UnitDamagedEvent; fallback for direct damage
    }

    public IState GetSpecialAbilityState() => new BossJumpState(this);

    public void InitializeBoss(TroopPool slimePool) {
        smallSlimePool = slimePool;
        battleActive = true;
        siegeTimer = 0.15f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        // Native left-facing modular sprite!
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f, nativeFacesLeft: true);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 1150;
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
        isMovingFlag = isMoving;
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
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, slamHitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        float facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        BossCombatHelper.ExecuteDirectionalCleave(
            transform.position, primaryTarget, 0.55f, 1.75f, facing,
            enemyFilter, slamHitResults, siegeDamage, DamageType.Blunt
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        if (meleeSwingRoutine != null) StopCoroutine(meleeSwingRoutine);
        meleeSwingRoutine = StartCoroutine(ScepterCleaveRoutine());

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

    private IEnumerator ScepterCleaveRoutine() {
        // Native left-facing rig: -Z winds back RIGHT, +Z chops forward LEFT
        if (scepterHand == null) { meleeSwingRoutine = null; yield break; }
        float t = 0f;
        while (t < 0.12f) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.12f);
            scepterHand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, -52f, u));
            if (bodyMain != null) bodyMain.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -4f, u));
            yield return null;
        }
        t = 0f;
        while (t < 0.08f) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.08f);
            scepterHand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-52f, 88f, u));
            if (bodyMain != null) bodyMain.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-4f, 6f, u));
            yield return null;
        }
        t = 0f;
        while (t < 0.18f) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.18f);
            scepterHand.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(88f, -12f, u));
            if (bodyMain != null) bodyMain.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(6f, 0f, u));
            yield return null;
        }
        scepterHand.localRotation = Quaternion.Euler(0f, 0f, -12f);
        if (bodyMain != null) bodyMain.localRotation = Quaternion.identity;
        meleeSwingRoutine = null;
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

        const float windupDur = 0.35f;
        const float leapDur = 0.50f;
        const float recoverDur = 0.22f;

        void ResetParts() {
            visualsTransform.localPosition = Vector3.zero;
            if (bodyMain != null) bodyMain.localScale = baseBodyScale;
            if (facePart != null) facePart.localPosition = baseFaceLocalPos;
            if (shadowTransform != null) {
                shadowTransform.localPosition = baseShadowLocalPos;
                shadowTransform.localScale = baseShadowScale;
            }
        }

        // Phase 1: Windup (0.35s) — windup pulse flash + squash (1.35, 0.65) + face shift down + filling Telegraph_Circle
        hitFlash?.PlayWindupFlash(windupDur, SpriteHitFlash.BossWindupRedColor);
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slam_telegraph",
            worldPosition = transform.position,
            radius = jumpAoERadius,
            shakeCamera = false,
            duration = windupDur + leapDur
        });

        float t = 0f;
        while (t < windupDur) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetParts(); activeRoutine = null; yield break;
            }
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / windupDur);
            if (bodyMain != null) {
                bodyMain.localScale = new Vector3(
                    Mathf.Lerp(baseBodyScale.x, baseBodyScale.x * 1.35f, u),
                    Mathf.Lerp(baseBodyScale.y, baseBodyScale.y * squishAmount, u),
                    baseBodyScale.z);
            }
            if (facePart != null) {
                facePart.localPosition = baseFaceLocalPos + Vector3.down * (0.20f * u);
            }
            yield return null;
        }

        // Phase 2: Parabolic Leap (0.50s) — stretch (0.85, 1.25), ground shadow pinned & shrinks to 50%
        t = 0f;
        while (t < leapDur) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetParts(); activeRoutine = null; yield break;
            }
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / leapDur);
            float yOff = 4f * jumpHeight * u * (1f - u);
            visualsTransform.localPosition = new Vector3(0f, yOff, 0f);
            float arcNorm = Mathf.Clamp01(yOff / Mathf.Max(0.1f, jumpHeight));
            if (bodyMain != null) {
                bodyMain.localScale = new Vector3(
                    Mathf.Lerp(baseBodyScale.x * 1.0f, baseBodyScale.x * 0.85f, arcNorm),
                    Mathf.Lerp(baseBodyScale.y * 1.0f, baseBodyScale.y * 1.25f, arcNorm),
                    baseBodyScale.z);
            }
            if (facePart != null) {
                facePart.localPosition = baseFaceLocalPos + Vector3.up * (0.14f * arcNorm);
            }
            if (shadowTransform != null) {
                shadowTransform.localScale = Vector3.Lerp(baseShadowScale, baseShadowScale * 0.50f, arcNorm);
            }
            yield return null;
        }

        visualsTransform.localPosition = Vector3.zero;
        if (shadowTransform != null) {
            shadowTransform.localPosition = baseShadowLocalPos;
            shadowTransform.localScale = baseShadowScale;
        }
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
            ResetParts(); activeRoutine = null; yield break;
        }

        // Phase 3: Impact — snap (1.45, 0.55) + VFX + camera shake + AoE damage
        if (bodyMain != null) {
            bodyMain.localScale = new Vector3(baseBodyScale.x * 1.45f, baseBodyScale.y * 0.55f, baseBodyScale.z);
        }
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_slime_slam",
            worldPosition = transform.position,
            radius = jumpAoERadius,
            shakeCamera = true
        });
        onSlamCallback?.Invoke();

        // Spring back over 0.22s
        t = 0f;
        while (t < recoverDur) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                ResetParts(); activeRoutine = null; yield break;
            }
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / recoverDur);
            float ease = 1f - Mathf.Pow(1f - u, 3f);
            if (bodyMain != null) {
                bodyMain.localScale = Vector3.Lerp(
                    new Vector3(baseBodyScale.x * 1.45f, baseBodyScale.y * 0.55f, baseBodyScale.z),
                    baseBodyScale, ease);
            }
            if (facePart != null) {
                facePart.localPosition = Vector3.Lerp(baseFaceLocalPos + Vector3.down * 0.18f, baseFaceLocalPos, ease);
            }
            yield return null;
        }

        ResetParts();
        activeRoutine = null;
        onComplete?.Invoke();
    }

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null && (colorShield == null || !colorShield.IsStunned)) {
            float cdMult = colorShield != null ? colorShield.AttackCooldownMultiplier : 1f;
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime / cdMult);
        }

        // Sine-driven bouncy idle/march cycle with damped Crown lag (0.06s) per §2
        if (activeRoutine == null && bodyMain != null) {
            float speed = isMovingFlag ? 7.0f : 3.2f;
            hopPhase += Time.deltaTime * speed;
            float s = Mathf.Sin(hopPhase);
            float stretch = (s + 1f) * 0.5f;
            bodyMain.localScale = new Vector3(
                Mathf.Lerp(baseBodyScale.x * 1.12f, baseBodyScale.x * 0.90f, stretch),
                Mathf.Lerp(baseBodyScale.y * 0.88f, baseBodyScale.y * 1.14f, stretch),
                baseBodyScale.z);
            float hopY = isMovingFlag ? Mathf.Abs(Mathf.Sin(hopPhase * 0.5f)) * 0.18f : 0f;
            visualsTransform.localPosition = new Vector3(0f, hopY, 0f);
            if (facePart != null) {
                facePart.localPosition = baseFaceLocalPos + Vector3.up * ((stretch - 0.5f) * 0.14f);
            }
            if (crownPart != null) {
                float targetY = baseCrownLocalPos.y + (stretch - 0.5f) * 0.14f;
                crownLagY = Mathf.SmoothDamp(crownLagY, targetY, ref crownVelY, 0.06f);
                crownPart.localPosition = new Vector3(baseCrownLocalPos.x, crownLagY, baseCrownLocalPos.z);
            }
            if (capeBack != null) {
                capeBack.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(hopPhase * 0.7f) * (isMovingFlag ? 9f : 4f));
            }
        }

        if (colorShield != null && colorShield.IsStunned) {
            SetMovingAnimation(false);
            return;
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
            BossCombatHelper.ApplyCalculatedDamageToCollider(transform.position, col, rawDamage, damageType);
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
        StopActiveCoroutines();

        if (animator != null) {
            animator.SetBool(AnimIsMoving, false);
            animator.SetBool(AnimIsDead, true);
        }

        const int slimesToSpawn = 5;
        const float spreadRadiusX = 1.6f;
        const float spreadRadiusY = 0.28f;
        float angleStep = 360f / slimesToSpawn;
        BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
        BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

        // Spawn 5 baby slimes (50% HP, 75% dmg) immediately + parabolic burst VFX!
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
                smallSlime.Initialize(smallSlimePool, enemyLayer, -1f, Faction.Enemy, 1, 0.50f, 0.75f);
                // Short parabolic hop from boss center out to spawnPos
                if (CombatVFXManager.Instance != null) {
                    CombatVFXManager.Instance.StartCoroutine(SlimePopHop(smallSlime.transform, transform.position, spawnPos));
                }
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

    private static IEnumerator SlimePopHop(Transform slime, Vector3 start, Vector3 end) {
        if (slime == null) yield break;
        const float dur = 0.28f;
        float t = 0f;
        while (t < dur && slime != null && slime.gameObject.activeInHierarchy) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / dur);
            Vector3 p = Vector3.Lerp(start, end, u);
            p.y += 4f * 0.65f * u * (1f - u);
            slime.position = p;
            yield return null;
        }
        if (slime != null && slime.gameObject.activeInHierarchy) slime.position = end;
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
