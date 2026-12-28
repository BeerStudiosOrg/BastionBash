using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss Colour Shield state machine & flat-cartoon visual overlay (Balance Pass 2).
/// - Exact thresholds at 66% and 33% HP; cannot be skipped by excess damage.
/// - Shield HP = 8% of boss max HP; armor multipliers do NOT apply to shield damage.
/// - Defers visual/active shield until the boss finishes any mid-ability / airborne action.
/// - While shielded: 50% move speed, 1.5x basic attack cooldown, abilities paused.
/// - On break: 1.5s stun, then returns to normal.
/// - Fires throttled blocked feedback (<=1/s) and no-progress reminders (6s, then every 10s).
/// </summary>
public class BossColorShield : MonoBehaviour {
    [Header("Visual Sprites (Flat Cartoon Dark Outline)")]
    [SerializeField] private Sprite shieldFillSprite;
    [SerializeField] private Sprite shieldRimSprite;
    [SerializeField] private Sprite shieldOutlineSprite;
    [SerializeField] private Sprite stunStarsSprite;
    [SerializeField] private Sprite barBgSprite;
    [SerializeField] private Sprite barFillSprite;
    [SerializeField] private Sprite bluntIconSprite;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;

    [Header("Stalemate Countdown Overhead UI")]
    [SerializeField] private DamageTypeBadgeUI badgePrefab;
    [SerializeField] private Sprite countdownPillSprite;
    [SerializeField] private TMP_FontAsset countdownFont;
    [SerializeField] private Material countdownFontMat;
    [SerializeField] private Vector3 countdownOffset = new Vector3(0f, 3.75f, 0f);

    [Header("Visual Framing")]
    [SerializeField] private Vector3 shellOffset = new Vector3(0f, 1.05f, 0f);
    [SerializeField] private Vector2 shellScale = new Vector2(2.75f, 2.75f);
    [SerializeField] private Vector3 barOffset = new Vector3(0f, 3.15f, 0f);
    [SerializeField] private float barWidth = 1.95f;

    private UnitHealth health;
    private IBossController boss;
    private CampaignBalance.BossShieldPhase[] phases = System.Array.Empty<CampaignBalance.BossShieldPhase>();
    private int nextPhaseIndex;
    private int waveNumber;
    private string bossDisplayName = "Boss";

    private bool pendingActivation;
    private int pendingPhaseIndex = -1;
    private bool shieldActive;
    private DamageType activeType;
    private int shieldHp;
    private int shieldMaxHp;
    private float stunRemaining;
    private float blockedFeedbackCooldown;
    private float noProgressTimer;
    private float stalemateTimer;
    private bool stalemateExpired;
    private int lastCountdownSecondsShown = -1;
    private bool initialReminderSent;
    private bool battlePlaying = true;
    private float bobPhase;
    private MonetizationManager cachedMonetization;

    // Runtime visual nodes (pure SpriteRenderers + flat world-space countdown pill, zero particles/glow/gradients)
    private Transform shellRoot;
    private SpriteRenderer fillSr;
    private SpriteRenderer rimSr;
    private SpriteRenderer outlineSr;
    private Transform barRoot;
    private SpriteRenderer barBgSr;
    private SpriteRenderer barFillSr;
    private SpriteRenderer barIconSr;
    private Transform barIconBadgeBg;
    private SpriteRenderer barIconBadgeBgSr;
    private SpriteRenderer stunStarsSr;
    private Canvas countdownCanvas;
    private Image countdownPillBg;
    private DamageTypeBadgeUI countdownBadge;
    private TextMeshProUGUI countdownLabel;
    private bool visualsBuilt;

    private static BossColorShield activeShieldInstance;
    public static bool TryGetActiveShield(out DamageType requiredType) {
        if (activeShieldInstance != null && activeShieldInstance.shieldActive) {
            requiredType = activeShieldInstance.activeType;
            return true;
        }
        requiredType = DamageType.Piercing;
        return false;
    }

    public bool IsShieldActive => shieldActive;
    public bool IsPendingActivation => pendingActivation;
    public bool IsStunned => stunRemaining > 0f;
    public float StunRemaining => stunRemaining;
    public DamageType CurrentShieldType => activeType;
    public int CurrentShieldHp => shieldHp;
    public int MaxShieldHp => shieldMaxHp;
    public int NextPhaseIndex => nextPhaseIndex;
    public int WaveNumber => waveNumber;
    public string BossDisplayName => bossDisplayName;
    public float StalemateIdleSeconds => stalemateTimer;
    public bool IsStalemateExpired => stalemateExpired;
    public bool IsCountdownActive => shieldActive && !stalemateExpired && stalemateTimer >= CampaignBalance.BossShieldStalemateGraceSeconds;
    public float CountdownSecondsRemaining => IsCountdownActive
        ? Mathf.Max(0f, CampaignBalance.BossShieldStalemateGraceSeconds + CampaignBalance.BossShieldStalemateCountdownSeconds - stalemateTimer)
        : CampaignBalance.BossShieldStalemateCountdownSeconds;

    public float MoveSpeedMultiplier => IsStunned ? 0f : (shieldActive ? CampaignBalance.BossShieldSpeedMultiplier : 1f);
    public float AttackCooldownMultiplier => shieldActive ? CampaignBalance.BossShieldAttackCooldownMultiplier : 1f;
    public bool ShouldPauseAbilities => shieldActive || IsStunned || pendingActivation;

    public void ConfigureVisualSprites(
        Sprite fill, Sprite rim, Sprite outline, Sprite stunStars,
        Sprite barBg, Sprite barFill,
        Sprite bluntIcon, Sprite slashIcon, Sprite pierceIcon,
        Vector3 shellOff, Vector2 shellSz, Vector3 overheadBarOff) {
        shieldFillSprite = fill;
        shieldRimSprite = rim;
        shieldOutlineSprite = outline;
        stunStarsSprite = stunStars;
        barBgSprite = barBg;
        barFillSprite = barFill;
        bluntIconSprite = bluntIcon;
        slashIconSprite = slashIcon;
        pierceIconSprite = pierceIcon;
        shellOffset = shellOff;
        shellScale = shellSz;
        barOffset = overheadBarOff;
        RebuildVisualsIfReady();
    }

    private void Awake() {
        health = GetComponent<UnitHealth>();
        boss = GetComponent<IBossController>();
        if (health != null) health.ShieldInterceptor = this;
    }

    private void OnEnable() {
        if (health == null) health = GetComponent<UnitHealth>();
        if (boss == null) boss = GetComponent<IBossController>();
        if (health != null) health.ShieldInterceptor = this;
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        if (activeShieldInstance == this) activeShieldInstance = null;
        if (health != null && health.ShieldInterceptor == this) {
            health.ShieldInterceptor = null;
        }
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        battlePlaying = evt.state == GameState.WavePlaying;
        if (evt.state == GameState.MainMenu || evt.state == GameState.WaveWin || evt.state == GameState.WaveLost) {
            if (evt.state != GameState.WaveLost) {
                ClearVisuals();
            }
        }
    }

    public void InitializeForBoss(int wave, string displayName, int maxHp) {
        waveNumber = wave;
        bossDisplayName = string.IsNullOrEmpty(displayName) ? "Boss" : displayName;
        phases = CampaignBalance.GetBossShieldPhases(wave);
        if (phases.Length == 0) phases = CampaignBalance.GetBossShieldPhasesForName(bossDisplayName);
        if (health == null) health = GetComponent<UnitHealth>();
        if (boss == null) boss = GetComponent<IBossController>();
        if (health != null) health.ShieldInterceptor = this;
        ResetForMaxHealth(maxHp);
        EnsureVisuals();
        UpdateVisualState();
    }

    public void ConfigurePhasesForTesting(CampaignBalance.BossShieldPhase[] customPhases, int maxHp, int wave = 10, string name = "Test Boss") {
        phases = customPhases ?? System.Array.Empty<CampaignBalance.BossShieldPhase>();
        waveNumber = wave;
        bossDisplayName = name;
        if (health == null) health = GetComponent<UnitHealth>();
        if (boss == null) boss = GetComponent<IBossController>();
        if (health != null) health.ShieldInterceptor = this;
        ResetForMaxHealth(maxHp);
    }

    public void ResetForMaxHealth(int maxHp) {
        nextPhaseIndex = 0;
        pendingActivation = false;
        pendingPhaseIndex = -1;
        shieldActive = false;
        shieldHp = 0;
        shieldMaxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * CampaignBalance.BossShieldHpFraction));
        stunRemaining = 0f;
        blockedFeedbackCooldown = 0f;
        noProgressTimer = 0f;
        stalemateTimer = 0f;
        stalemateExpired = false;
        lastCountdownSecondsShown = -1;
        initialReminderSent = false;
        battlePlaying = true;
        if (activeShieldInstance == this) activeShieldInstance = null;
        UpdateVisualState();
    }

    /// <summary>
    /// Intercepts incoming damage before boss HP is reduced.
    /// Returns the actual HP damage to subtract from boss health.
    /// </summary>
    public int InterceptDamage(
        int currentHp,
        int maxHp,
        int rawDamage,
        int armorAdjustedDamage,
        DamageType damageType,
        bool hasDamageType,
        out bool blockedByShield,
        out bool shieldJustBroken) {

        blockedByShield = false;
        shieldJustBroken = false;

        if (phases == null || phases.Length == 0 || maxHp <= 0) {
            return armorAdjustedDamage;
        }

        // Pending shield (waiting for boss airborne/ability action to end): HP already at threshold; block further HP loss.
        if (pendingActivation) {
            blockedByShield = true;
            return 0;
        }

        if (shieldActive) {
            if (!hasDamageType || damageType != activeType) {
                blockedByShield = true;
                if (blockedFeedbackCooldown <= 0f) {
                    blockedFeedbackCooldown = CampaignBalance.BossShieldBlockedFeedbackCooldown;
                    EventBus.Publish(new BossShieldHitBlockedEvent {
                        worldPosition = transform.position + new Vector3(0f, shellOffset.y + 0.65f, 0f),
                        requiredType = activeType
                    });
                }
                return 0;
            }

            // Matching type damages shield using RAW damage (no armor multiplier) and resets stalemate timer!
            int dmgToShield = Mathf.Max(1, rawDamage);
            shieldHp = Mathf.Max(0, shieldHp - dmgToShield);
            noProgressTimer = 0f;
            ResetStalemateTimer();
            initialReminderSent = false;

            if (shieldHp <= 0) {
                shieldActive = false;
                if (activeShieldInstance == this) activeShieldInstance = null;
                shieldJustBroken = true;
                stunRemaining = CampaignBalance.BossShieldBreakStunSeconds;
                nextPhaseIndex++;
                UpdateVisualState();
                EventBus.Publish(new BossShieldChangedEvent {
                    active = false,
                    requiredType = activeType,
                    currentHp = 0,
                    maxHp = shieldMaxHp,
                    justActivated = false,
                    justBroken = true,
                    waveNumber = waveNumber,
                    bossName = bossDisplayName
                });
            } else {
                UpdateVisualState();
                EventBus.Publish(new BossShieldChangedEvent {
                    active = true,
                    requiredType = activeType,
                    currentHp = shieldHp,
                    maxHp = shieldMaxHp,
                    justActivated = false,
                    justBroken = false,
                    waveNumber = waveNumber,
                    bossName = bossDisplayName
                });
            }
            return 0; // Boss HP cannot drop on shield-break hit either.
        }

        // Shield is DOWN: clamp damage so excess damage cannot skip the next threshold!
        if (nextPhaseIndex < phases.Length) {
            int thresholdHp = Mathf.CeilToInt(maxHp * phases[nextPhaseIndex].thresholdRatio);
            int minAllowedHp = Mathf.Clamp(thresholdHp, 1, maxHp);
            int projectedHp = currentHp - Mathf.Max(0, armorAdjustedDamage);

            if (projectedHp <= minAllowedHp) {
                int allowedHpDamage = Mathf.Max(0, currentHp - minAllowedHp);
                TryTriggerPhaseShield(nextPhaseIndex, maxHp);
                return allowedHpDamage;
            }
        }

        return armorAdjustedDamage;
    }

    private void TryTriggerPhaseShield(int phaseIndex, int maxHp) {
        if (phaseIndex < 0 || phaseIndex >= phases.Length) return;
        shieldMaxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * CampaignBalance.BossShieldHpFraction));

        if (boss != null && boss.IsActionBusy) {
            pendingActivation = true;
            pendingPhaseIndex = phaseIndex;
            return;
        }
        ActivateShieldNow(phaseIndex);
    }

    private void ActivateShieldNow(int phaseIndex) {
        pendingActivation = false;
        pendingPhaseIndex = -1;
        activeType = phases[phaseIndex].breakType;
        shieldHp = shieldMaxHp;
        shieldActive = true;
        activeShieldInstance = this;
        noProgressTimer = 0f;
        stalemateTimer = 0f;
        stalemateExpired = false;
        lastCountdownSecondsShown = -1;
        initialReminderSent = false;
        blockedFeedbackCooldown = 0f;

        EnsureVisuals();
        UpdateVisualState();

        EventBus.Publish(new BossShieldChangedEvent {
            active = true,
            requiredType = activeType,
            currentHp = shieldHp,
            maxHp = shieldMaxHp,
            justActivated = true,
            justBroken = false,
            waveNumber = waveNumber,
            bossName = bossDisplayName
        });
    }

    private void Update() {
        if (!battlePlaying || Time.timeScale <= 0f) return;
        if (cachedMonetization == null) cachedMonetization = FindAnyObjectByType<MonetizationManager>();
        if (cachedMonetization != null && cachedMonetization.IsFullscreenAdActive) return;

        float dt = Time.deltaTime;
        if (blockedFeedbackCooldown > 0f) {
            blockedFeedbackCooldown = Mathf.Max(0f, blockedFeedbackCooldown - dt);
        }

        if (pendingActivation && (boss == null || !boss.IsActionBusy)) {
            if (health != null && !health.IsDead) {
                ActivateShieldNow(pendingPhaseIndex);
            }
        }

        if (stunRemaining > 0f) {
            stunRemaining = Mathf.Max(0f, stunRemaining - dt);
            bobPhase += dt * 7f;
            if (stunStarsSr != null) {
                stunStarsSr.enabled = stunRemaining > 0f;
                stunStarsSr.transform.localPosition = barOffset + new Vector3(Mathf.Sin(bobPhase) * 0.14f, -0.32f + Mathf.Cos(bobPhase * 1.4f) * 0.05f, -0.05f);
            }
            if (stunRemaining <= 0f) UpdateVisualState();
        }

        if (shieldActive) {
            noProgressTimer += dt;
            float waitTarget = initialReminderSent
                ? CampaignBalance.BossShieldReminderRepeatSeconds
                : CampaignBalance.BossShieldReminderInitialSeconds;
            if (noProgressTimer >= waitTarget) {
                noProgressTimer = 0f;
                initialReminderSent = true;
                EventBus.Publish(new BossShieldReminderEvent { requiredType = activeType });
            }
            AdvanceStalemateTimer(dt);
        }
    }

    private void LateUpdate() {
        // Keep overhead bar & stalemate countdown unflipped and safely below the top HUD across 16:9 and 20:9.
        if (barRoot != null && barRoot.gameObject.activeSelf) {
            if (barRoot.lossyScale.x < 0f) {
                Vector3 s = barRoot.localScale;
                s.x = -s.x;
                barRoot.localScale = s;
            }
            barRoot.localPosition = barOffset;
        }
        if (countdownCanvas != null && countdownCanvas.gameObject.activeSelf) {
            if (countdownCanvas.transform.lossyScale.x < 0f) {
                Vector3 s = countdownCanvas.transform.localScale;
                s.x = -s.x;
                countdownCanvas.transform.localScale = s;
            }
            countdownCanvas.transform.localPosition = countdownOffset;
        }

        Camera cam = Camera.main;
        if (cam == null) return;
        float zDist = Mathf.Abs(cam.transform.position.z - transform.position.z);
        if (barRoot != null && barRoot.gameObject.activeSelf) {
            float maxBarWorldY = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.72f, zDist)).y;
            if (barRoot.position.y > maxBarWorldY) {
                Vector3 p = barRoot.position;
                p.y = maxBarWorldY;
                barRoot.position = p;
            }
        }
        if (countdownCanvas != null && countdownCanvas.gameObject.activeSelf) {
            float maxCdWorldY = cam.ViewportToWorldPoint(new Vector3(0.5f, 0.795f, zDist)).y;
            if (countdownCanvas.transform.position.y > maxCdWorldY) {
                Vector3 p = countdownCanvas.transform.position;
                p.y = maxCdWorldY;
                countdownCanvas.transform.position = p;
            }
        }
    }

    private void ResetStalemateTimer() {
        bool wasCounting = lastCountdownSecondsShown >= 0;
        stalemateTimer = 0f;
        stalemateExpired = false;
        lastCountdownSecondsShown = -1;
        if (countdownCanvas != null) countdownCanvas.gameObject.SetActive(false);
        if (wasCounting) {
            EventBus.Publish(new BossShieldCountdownEvent { active = false, secondsRemaining = 0, requiredType = activeType });
        }
    }

    private void AdvanceStalemateTimer(float dt) {
        if (!shieldActive || stalemateExpired || dt <= 0f) return;
        stalemateTimer += dt;
        float grace = CampaignBalance.BossShieldStalemateGraceSeconds;
        float totalLimit = grace + CampaignBalance.BossShieldStalemateCountdownSeconds;

        if (stalemateTimer >= totalLimit) {
            stalemateExpired = true;
            lastCountdownSecondsShown = 0;
            if (countdownCanvas != null) countdownCanvas.gameObject.SetActive(false);
            EventBus.Publish(new BossShieldCountdownEvent { active = false, secondsRemaining = 0, requiredType = activeType });
            EventBus.Publish(new BossShieldStalemateDefeatEvent { requiredType = activeType, bossName = bossDisplayName });
            return;
        }

        if (stalemateTimer >= grace) {
            int secsLeft = Mathf.Clamp(Mathf.CeilToInt(totalLimit - stalemateTimer), 1, Mathf.CeilToInt(CampaignBalance.BossShieldStalemateCountdownSeconds));
            if (secsLeft != lastCountdownSecondsShown) {
                lastCountdownSecondsShown = secsLeft;
                UpdateCountdownVisual(true, secsLeft);
                EventBus.Publish(new BossShieldCountdownEvent { active = true, secondsRemaining = secsLeft, requiredType = activeType });
            }
        }
    }

    /// <summary>Public tick helper for EditMode unit tests (where Update doesn't run).</summary>
    public void SimulateTick(float dt, bool ignorePausedState = false) {
        if (!ignorePausedState && (!battlePlaying || Time.timeScale <= 0f)) return;
        if (cachedMonetization == null) cachedMonetization = FindAnyObjectByType<MonetizationManager>();
        if (cachedMonetization != null && cachedMonetization.IsFullscreenAdActive) return;
        if (blockedFeedbackCooldown > 0f) blockedFeedbackCooldown = Mathf.Max(0f, blockedFeedbackCooldown - dt);
        if (pendingActivation && (boss == null || !boss.IsActionBusy)) {
            ActivateShieldNow(pendingPhaseIndex);
        }
        if (stunRemaining > 0f) {
            stunRemaining = Mathf.Max(0f, stunRemaining - dt);
        }
        if (shieldActive) {
            noProgressTimer += dt;
            float waitTarget = initialReminderSent
                ? CampaignBalance.BossShieldReminderRepeatSeconds
                : CampaignBalance.BossShieldReminderInitialSeconds;
            if (noProgressTimer >= waitTarget) {
                noProgressTimer = 0f;
                initialReminderSent = true;
                EventBus.Publish(new BossShieldReminderEvent { requiredType = activeType });
            }
            AdvanceStalemateTimer(dt);
        }
    }

    public void SetBattlePlayingForTesting(bool playing) {
        battlePlaying = playing;
    }

    private void RebuildVisualsIfReady() {
        if (!visualsBuilt) return;
        if (shellRoot != null) Destroy(shellRoot.gameObject);
        if (barRoot != null) Destroy(barRoot.gameObject);
        if (stunStarsSr != null) Destroy(stunStarsSr.gameObject);
        if (countdownCanvas != null) Destroy(countdownCanvas.gameObject);
        visualsBuilt = false;
        EnsureVisuals();
        UpdateVisualState();
    }

    private void EnsureVisuals() {
        if (visualsBuilt) return;
        visualsBuilt = true;

        var shellGo = new GameObject("ShieldVisualRoot");
        shellGo.transform.SetParent(transform, false);
        shellGo.transform.localPosition = shellOffset;
        shellGo.transform.localScale = new Vector3(shellScale.x, shellScale.y, 1f);
        shellRoot = shellGo.transform;

        // Flat fill dome + crisp rim + dark espresso outline (NO glow, NO gradient, NO particles!)
        fillSr = MakeSr("ShieldFill", shellRoot, shieldFillSprite, 28);
        rimSr = MakeSr("ShieldRim", shellRoot, shieldRimSprite, 29);
        outlineSr = MakeSr("ShieldOutline", shellRoot, shieldOutlineSprite, 30);

        // Overhead shield bar + colour pill + damage-type icon
        var barGo = new GameObject("ShieldOverheadBar");
        barGo.transform.SetParent(transform, false);
        barGo.transform.localPosition = barOffset;
        barRoot = barGo.transform;

        barBgSr = MakeSr("Bg", barRoot, barBgSprite, 45);
        barBgSr.transform.localScale = new Vector3(barWidth, 0.24f, 1f);
        barBgSr.color = new Color32(0x2A, 0x1C, 0x14, 0xFF);

        barFillSr = MakeSr("Fill", barRoot, barFillSprite, 46);
        barFillSr.transform.localScale = new Vector3(barWidth - 0.08f, 0.16f, 1f);

        var badgeGo = new GameObject("TypeBadgeBg");
        badgeGo.transform.SetParent(barRoot, false);
        badgeGo.transform.localPosition = new Vector3(-barWidth * 0.5f - 0.28f, 0f, -0.02f);
        barIconBadgeBg = badgeGo.transform;
        barIconBadgeBgSr = badgeGo.AddComponent<SpriteRenderer>();
        barIconBadgeBgSr.sprite = barBgSprite;
        barIconBadgeBgSr.sortingOrder = 47;
        badgeGo.transform.localScale = new Vector3(0.42f, 0.42f, 1f);

        barIconSr = MakeSr("TypeIcon", badgeGo.transform, bluntIconSprite, 48);
        barIconSr.transform.localScale = new Vector3(0.84f, 0.84f, 1f);
        barIconSr.transform.localPosition = new Vector3(0f, 0f, -0.01f);

        stunStarsSr = MakeSr("StunStars", transform, stunStarsSprite, 49);
        stunStarsSr.transform.localPosition = barOffset + new Vector3(0f, -0.32f, -0.05f);
        stunStarsSr.transform.localScale = new Vector3(0.75f, 0.75f, 1f);

        // Flat cartoon world-space stalemate countdown above the overhead bar
        var cdGo = new GameObject("ShieldCountdownCanvas", typeof(RectTransform), typeof(Canvas));
        cdGo.transform.SetParent(transform, false);
        cdGo.transform.localPosition = countdownOffset;
        cdGo.transform.localScale = new Vector3(0.0082f, 0.0082f, 1f);
        countdownCanvas = cdGo.GetComponent<Canvas>();
        countdownCanvas.renderMode = RenderMode.WorldSpace;
        countdownCanvas.sortingOrder = 55;
        var cdRt = cdGo.GetComponent<RectTransform>();
        cdRt.sizeDelta = new Vector2(468f, 64f);

        var pillGo = new GameObject("CountdownPill", typeof(RectTransform), typeof(Image), typeof(Outline));
        pillGo.transform.SetParent(cdGo.transform, false);
        var pRt = pillGo.GetComponent<RectTransform>();
        pRt.anchorMin = Vector2.zero;
        pRt.anchorMax = Vector2.one;
        pRt.offsetMin = Vector2.zero;
        pRt.offsetMax = Vector2.zero;
        countdownPillBg = pillGo.GetComponent<Image>();
        countdownPillBg.sprite = countdownPillSprite;
        countdownPillBg.type = countdownPillSprite != null && countdownPillSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        countdownPillBg.color = UIStyleTokens.BadgePierce;
        countdownPillBg.raycastTarget = false;
        var ol = pillGo.GetComponent<Outline>();
        ol.effectColor = UIStyleTokens.OutlineEspresso;
        ol.effectDistance = new Vector2(3f, -3f);

        if (badgePrefab != null) {
            countdownBadge = Instantiate(badgePrefab, pillGo.transform);
            countdownBadge.name = "CountdownDamageBadge";
            var bRt = countdownBadge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 0.5f);
            bRt.anchorMax = new Vector2(0f, 0.5f);
            bRt.pivot = new Vector2(0f, 0.5f);
            bRt.anchoredPosition = new Vector2(10f, 0f);
            bRt.sizeDelta = new Vector2(142f, 40f);
        }

        var lblGo = new GameObject("CountdownText", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblGo.transform.SetParent(pillGo.transform, false);
        var lRt = lblGo.GetComponent<RectTransform>();
        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = new Vector2(badgePrefab != null ? 156f : 16f, 2f);
        lRt.offsetMax = new Vector2(-14f, -2f);
        countdownLabel = lblGo.GetComponent<TextMeshProUGUI>();
        if (countdownFont != null) countdownLabel.font = countdownFont;
        if (countdownFontMat != null) countdownLabel.fontSharedMaterial = countdownFontMat;
        countdownLabel.fontSize = 28f;
        countdownLabel.color = Color.white;
        countdownLabel.alignment = TextAlignmentOptions.Center;
        countdownLabel.textWrappingMode = TextWrappingModes.NoWrap;
        countdownLabel.enableAutoSizing = true;
        countdownLabel.fontSizeMin = 18f;
        countdownLabel.fontSizeMax = 28f;
        countdownLabel.raycastTarget = false;

        cdGo.SetActive(false);
    }

    private void UpdateCountdownVisual(bool active, int secondsLeft) {
        if (countdownCanvas == null) return;
        countdownCanvas.gameObject.SetActive(active);
        if (!active) return;
        if (countdownPillBg != null) countdownPillBg.color = UIStyleTokens.BadgeColor(activeType);
        if (countdownBadge != null) countdownBadge.SetDamageType(activeType, iconOnly: false);
        if (countdownLabel != null) countdownLabel.text = $"Break the shield!  {secondsLeft}";
    }

    private static SpriteRenderer MakeSr(string name, Transform parent, Sprite sprite, int sortOrder) {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortOrder;
        return sr;
    }

    private void UpdateVisualState() {
        if (!visualsBuilt) return;

        Color c = UIStyleTokens.BadgeColor(activeType);
        if (shellRoot != null) shellRoot.gameObject.SetActive(shieldActive);
        if (barRoot != null) barRoot.gameObject.SetActive(shieldActive);
        if (stunStarsSr != null) stunStarsSr.enabled = stunRemaining > 0f;

        if (!shieldActive) {
            if (countdownCanvas != null) countdownCanvas.gameObject.SetActive(false);
            return;
        }
        UpdateCountdownVisual(IsCountdownActive, Mathf.Clamp(Mathf.CeilToInt(CountdownSecondsRemaining), 1, 10));

        if (fillSr != null) fillSr.color = new Color(c.r, c.g, c.b, 0.42f);
        if (rimSr != null) rimSr.color = new Color(c.r, c.g, c.b, 0.96f);
        if (outlineSr != null) outlineSr.color = UIStyleTokens.OutlineEspresso;

        float ratio = shieldMaxHp > 0 ? Mathf.Clamp01((float)shieldHp / shieldMaxHp) : 0f;
        float fullW = Mathf.Max(0.05f, barWidth - 0.08f);
        if (barFillSr != null) {
            barFillSr.color = c;
            barFillSr.transform.localScale = new Vector3(fullW * ratio, 0.16f, 1f);
            barFillSr.transform.localPosition = new Vector3(-(1f - ratio) * fullW * 0.5f, 0f, -0.01f);
        }
        if (barIconBadgeBgSr != null) {
            barIconBadgeBgSr.color = c;
        }
        if (barIconSr != null) {
            barIconSr.sprite = activeType switch {
                DamageType.Blunt => bluntIconSprite,
                DamageType.Slashing => slashIconSprite,
                _ => pierceIconSprite
            };
            barIconSr.color = Color.white;
        }
    }

    private void ClearVisuals() {
        if (shellRoot != null) shellRoot.gameObject.SetActive(false);
        if (barRoot != null) barRoot.gameObject.SetActive(false);
        if (stunStarsSr != null) stunStarsSr.enabled = false;
        if (countdownCanvas != null) countdownCanvas.gameObject.SetActive(false);
    }

    /// <summary>Forces a shield phase active immediately for screenshot/visual inspection.</summary>
    public void ForceShowPhaseForPreview(int phaseIndex, int maxHp) {
        if (phases == null || phases.Length == 0) return;
        phaseIndex = Mathf.Clamp(phaseIndex, 0, phases.Length - 1);
        shieldMaxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * CampaignBalance.BossShieldHpFraction));
        ActivateShieldNow(phaseIndex);
        shieldHp = Mathf.RoundToInt(shieldMaxHp * 0.72f);
        UpdateVisualState();
    }

    /// <summary>Forces the stalemate countdown banner visible above the boss for visual inspection.</summary>
    public void ForceShowCountdownForPreview(int phaseIndex, int maxHp, int secondsLeft = 7) {
        ForceShowPhaseForPreview(phaseIndex, maxHp);
        float total = CampaignBalance.BossShieldStalemateGraceSeconds + CampaignBalance.BossShieldStalemateCountdownSeconds;
        stalemateTimer = total - Mathf.Clamp(secondsLeft, 1, 10);
        lastCountdownSecondsShown = Mathf.Clamp(secondsLeft, 1, 10);
        UpdateCountdownVisual(true, lastCountdownSecondsShown);
        LateUpdate();
    }
}
