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

    [Header("Modular Visual Hierarchy (§2)")]
    public Transform visualsTransform;
    [SerializeField] private Transform cloakBody;
    [SerializeField] private Transform staffHand;
    [SerializeField] private Transform staffOrb;

    [Header("Summon & Siege Tuning")]
    public const int MaxLivingSkeletons = 8;
    [SerializeField] private float castAnimationDuration = 1.0f;
    [SerializeField] private int skeletonsToSummon = 4;
    [SerializeField] private int maxLivingSkeletons = MaxLivingSkeletons;
    [SerializeField] private float summonRadius = 2f;
    [SerializeField] private float stopPositionX = BattlefieldBounds.DefaultBossStopX;
    [SerializeField] private float engageRange = 2.65f;
    [SerializeField] private float siegeInterval = 2.0f;
    [SerializeField] private int siegeDamage = 40;

    public ArmorType Armor => bossData != null ? bossData.ArmorType : ArmorType.Unarmored;
    public float MoveSpeed => bossData != null ? bossData.MoveSpeed : 1.0f;
    public float AbilityCooldown => bossData != null ? bossData.AbilityCooldown : 15f;
    public float StopPositionX => BattlefieldBounds.GetBossStopPositionX(stopPositionX);
    public float EngageRange => engageRange;
    public bool IsActionBusy => activeRoutine != null;
    public BossColorShield ColorShield => colorShield;
    public UnitHealth HealthComponent => healthComponent;

    private BossColorShield colorShield;

    private TroopPool skeletonPool;
    private readonly System.Collections.Generic.List<(TroopBrain unit, int generation)> livingSummons = new System.Collections.Generic.List<(TroopBrain, int)>(MaxLivingSkeletons);
    private IState currentState;

    public int LivingSummonCount {
        get {
            PruneLivingSummons();
            return livingSummons.Count;
        }
    }

    private void PruneLivingSummons() {
        for (int i = livingSummons.Count - 1; i >= 0; i--) {
            var entry = livingSummons[i];
            if (entry.unit == null || !entry.unit.IsAlive || entry.unit.SpawnGeneration != entry.generation) {
                livingSummons.RemoveAt(i);
            }
        }
    }
    private ContactFilter2D enemyFilter;
    private readonly Collider2D[] siegeHitResults = new Collider2D[32];
    private Coroutine activeRoutine;
    private Coroutine thrustRoutine;
    private Collider2D bodyCollider;
    private Transform facingTransform;
    private Vector3 baseFacingScale = Vector3.one;
    private Vector3 baseStaffPos;
    private Vector3 baseOrbScale = Vector3.one;
    private float hoverPhase;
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

        if (staffHand != null) baseStaffPos = staffHand.localPosition;
        if (staffOrb != null) baseOrbScale = staffOrb.localScale;

        enemyFilter = new ContactFilter2D { useLayerMask = true, useTriggers = false };
        enemyFilter.SetLayerMask(enemyLayer);
    }

    private void ResolveParts() {
        if (visualsTransform == null) return;
        if (cloakBody == null) cloakBody = visualsTransform.Find("Cloak_Body");
        if (staffHand == null) staffHand = visualsTransform.Find("Staff_Hand");
        if (staffOrb == null) staffOrb = visualsTransform.Find("Staff_Orb");
        if (staffOrb == null && staffHand != null) staffOrb = staffHand.Find("Staff_Orb");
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
        if (thrustRoutine != null) { StopCoroutine(thrustRoutine); thrustRoutine = null; }
    }

    private void HandleDamaged() { }

    public void InitializeBoss(TroopPool skellyPool) {
        skeletonPool = skellyPool;
        battleActive = true;
        siegeTimer = 0.15f;
        enemyFilter.SetLayerMask(enemyLayer);
        if (bodyCollider != null) bodyCollider.enabled = true;
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, -1f, nativeFacesLeft: true);

        if (healthComponent != null) {
            int maxHp = bossData != null ? bossData.MaxHealth : 2800;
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
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);
    }

    public void TickCombatAttack(float deltaTime) {
        if (!BossCombatHelper.FindBestCombatTarget(transform.position, engageRange, enemyFilter, siegeHitResults, out Collider2D primaryTarget, out _, out _)) {
            return;
        }

        float facing = BossCombatHelper.ComputeFacingSignTowards(transform.position, primaryTarget, -1f);
        BossCombatHelper.ApplyFacing(facingTransform, baseFacingScale, facing, nativeFacesLeft: true);

        if (siegeTimer > 0f) return;

        siegeTimer = siegeInterval;
        BossCombatHelper.ExecuteDirectionalCleave(
            transform.position, primaryTarget, 0.55f, 1.75f, facing,
            enemyFilter, siegeHitResults, siegeDamage, DamageType.Blunt
        );

        if (animator != null) animator.SetTrigger(AnimAttack);
        if (thrustRoutine != null) StopCoroutine(thrustRoutine);
        thrustRoutine = StartCoroutine(StaffThrustRoutine());

        Vector3 hitPt = primaryTarget != null ? (Vector3)primaryTarget.ClosestPoint(transform.position) : transform.position + Vector3.right * (facing * 1.3f);
        Vector3 orbOrigin = staffOrb != null ? staffOrb.position : transform.position + Vector3.up * 1.25f;
        EventBus.Publish(new UnitAttackedEvent {
            attackerFaction = Faction.Enemy,
            damageType = DamageType.Blunt,
            worldPosition = orbOrigin,
            targetPosition = hitPt + Vector3.up * 0.45f,
            isRanged = true,
            isBoss = true,
            unitName = bossData != null ? bossData.BossName : "Necromancer"
        });
    }

    private IEnumerator StaffThrustRoutine() {
        if (staffHand == null) { thrustRoutine = null; yield break; }
        float t = 0f;
        Vector3 thrust = baseStaffPos + new Vector3(-0.26f, 0.08f, 0f);
        while (t < 0.09f) {
            t += Time.deltaTime;
            staffHand.localPosition = Vector3.Lerp(baseStaffPos, thrust, Mathf.Clamp01(t / 0.09f));
            yield return null;
        }
        t = 0f;
        while (t < 0.16f) {
            t += Time.deltaTime;
            staffHand.localPosition = Vector3.Lerp(thrust, baseStaffPos, Mathf.Clamp01(t / 0.16f));
            yield return null;
        }
        staffHand.localPosition = baseStaffPos;
        thrustRoutine = null;
    }

    public void TickSiegeAttack(float deltaTime) => TickCombatAttack(deltaTime);

    private void Update() {
        if (!battleActive || (healthComponent != null && healthComponent.IsDead)) return;
        if (siegeTimer > 0f && activeRoutine == null && (colorShield == null || !colorShield.IsStunned)) {
            float cdMult = colorShield != null ? colorShield.AttackCooldownMultiplier : 1f;
            siegeTimer = Mathf.Max(0f, siegeTimer - Time.deltaTime / cdMult);
        }

        // Spec §2: continuous sine-wave vertical float (±0.08 wu) + ±3 deg cloak sway + independent orb bob
        hoverPhase += Time.deltaTime * 2.6f;
        if (activeRoutine == null && visualsTransform != null) {
            visualsTransform.localPosition = new Vector3(0f, 0.22f + Mathf.Sin(hoverPhase) * 0.08f, 0f);
            if (cloakBody != null) cloakBody.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(hoverPhase * 0.8f) * 3f);
        }
        if (staffOrb != null) {
            float pulse = 1f + Mathf.Sin(hoverPhase * 2.1f) * 0.06f;
            staffOrb.localScale = baseOrbScale * pulse;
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

    public IState GetSpecialAbilityState() => new BossSummonState(this);

    public void ExecuteCastAnimation(Action onCastComplete) {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(CastRoutine(onCastComplete));
    }

    private IEnumerator CastRoutine(Action onCastComplete) {
        if (animator != null) animator.SetTrigger(AnimAttack);

        const float windupDur = 0.40f;
        // Spec §2: cyan-white windup flash, raise Staff_Hand straight upward, rapid vertical bob
        hitFlash?.PlayWindupFlash(windupDur, SpriteHitFlash.NecroWindupCyanColor);
        EventBus.Publish(new SpecialAbilityTriggeredEvent {
            abilityKey = "boss_summon",
            worldPosition = transform.position + Vector3.up * 1.1f,
            radius = summonRadius,
            shakeCamera = false,
            duration = windupDur
        });

        float elapsed = 0f;
        while (elapsed < windupDur) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) {
                if (staffHand != null) staffHand.localPosition = baseStaffPos;
                activeRoutine = null;
                yield break;
            }
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / windupDur);
            if (staffHand != null) staffHand.localPosition = baseStaffPos + Vector3.up * (0.42f * u);
            if (visualsTransform != null) {
                visualsTransform.localPosition = new Vector3(0f, 0.22f + Mathf.Sin(elapsed * 28f) * 0.11f, 0f);
            }
            yield return null;
        }

        onCastComplete?.Invoke();

        float recover = Mathf.Max(0.2f, castAnimationDuration - windupDur);
        float t = 0f;
        while (t < recover) {
            if (!battleActive || (healthComponent != null && healthComponent.IsDead)) break;
            t += Time.deltaTime;
            if (staffHand != null) {
                staffHand.localPosition = Vector3.Lerp(baseStaffPos + Vector3.up * 0.42f, baseStaffPos, Mathf.Clamp01(t / recover));
            }
            yield return null;
        }
        if (staffHand != null) staffHand.localPosition = baseStaffPos;
        activeRoutine = null;
    }

    public void ExecuteSummon() {
        PruneLivingSummons();
        int cap = Mathf.Max(0, maxLivingSkeletons);
        int spawnCount = Mathf.Clamp(cap - livingSummons.Count, 0, Mathf.Max(0, skeletonsToSummon));

        if (skeletonPool != null && spawnCount > 0) {
            float angleStep = 360f / spawnCount;
            BattlefieldBounds.GetLaneXBounds(out float minX, out float maxX);
            BattlefieldBounds.GetLaneYBounds(out float minY, out float maxY);

            for (int i = 0; i < spawnCount; i++) {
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
                livingSummons.Add((skeleton, skeleton.SpawnGeneration));
                // Spec §2: pop summoned skeleton Scale Y: 0.2 -> 1.15 -> 1.0 out of cyan-purple portal!
                if (CombatVFXManager.Instance != null) {
                    CombatVFXManager.Instance.StartCoroutine(SkeletonEmergencePop(skeleton.transform));
                }
                EventBus.Publish(new SpecialAbilityTriggeredEvent {
                    abilityKey = "boss_summon_portal",
                    worldPosition = spawnPos,
                    radius = 0.9f,
                    shakeCamera = false,
                    duration = 0.95f
                });
            }
        }

        ChangeState(new BossMoveState(this));
    }

    private static IEnumerator SkeletonEmergencePop(Transform skel) {
        if (skel == null) yield break;
        Vector3 target = Vector3.one;
        float t = 0f;
        while (t < 0.16f && skel != null && skel.gameObject.activeInHierarchy) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.16f);
            skel.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1.15f, u), 1f);
            yield return null;
        }
        t = 0f;
        while (t < 0.10f && skel != null && skel.gameObject.activeInHierarchy) {
            t += Time.deltaTime;
            float u = Mathf.Clamp01(t / 0.10f);
            skel.localScale = new Vector3(1f, Mathf.Lerp(1.15f, 1.0f, u), 1f);
            yield return null;
        }
        if (skel != null) skel.localScale = target;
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
            unitName = bossData != null ? bossData.BossName : "Necromancer"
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
