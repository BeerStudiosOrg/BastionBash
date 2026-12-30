using System.Collections;
using MyLib.Events;
using MyLib.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleHUDUI : MonoBehaviour {
    [Header("Container")]
    [SerializeField] private GameObject hudContainer;

    [Header("Managers")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private CaveBase playerCave;
    [SerializeField] private CaveBase enemyCave;
    [SerializeField] private WaveManager waveManager;

    [Header("Wave Progress")]
    [SerializeField] private Image waveProgressFill;
    [SerializeField] private TextMeshProUGUI enemiesLeftText;

    [Header("Player Citadel Health HUD")]
    [SerializeField] private Image playerCaveFill;
    [SerializeField] private SmoothHealthBar playerCaveSmoothBar;
    [SerializeField] private TextMeshProUGUI playerCaveHpText;
    [SerializeField] private Sprite starTickSprite;

    [Header("Enemy Stronghold Health HUD")]
    [SerializeField] private GameObject enemyTargetPanel;
    [SerializeField] private Image enemyTargetFill;
    [SerializeField] private SmoothHealthBar enemyTargetSmoothBar;
    [SerializeField] private TextMeshProUGUI enemyTargetLabel;
    [SerializeField] private TextMeshProUGUI enemyTargetHpText;

    [Header("Dedicated Boss Health & Intro Banner")]
    [SerializeField] private GameObject bossHpBannerObject;
    [SerializeField] private SmoothHealthBar bossHpSmoothBar;
    [SerializeField] private TextMeshProUGUI bossNameText;
    [SerializeField] private TextMeshProUGUI bossHpText;
    [SerializeField] private GameObject bossIntroBannerObject;
    [SerializeField] private TextMeshProUGUI bossIntroNameText;

    [Header("Wave & Controls")]
    [SerializeField] private TextMeshProUGUI waveTitleText;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button speedButton;
    [SerializeField] private Image speedButtonBg;
    [SerializeField] private Sprite speedNormalSprite;
    [SerializeField] private Sprite speedFastSprite;
    [SerializeField] private TextMeshProUGUI speedButtonLabel;

    [Header("Toast Banner")]
    [SerializeField] private GameObject alertBannerObject;
    [SerializeField] private TextMeshProUGUI alertBannerText;

    [Header("Balance Pass 2: Timer, Par & Boss Shield Teaching")]
    [SerializeField] private DamageTypeBadgeUI badgePrefab;
    [SerializeField] private TextMeshProUGUI timerParText;
    [SerializeField] private GameObject bossShieldHudRow;
    [SerializeField] private Image bossShieldHudFill;
    [SerializeField] private DamageTypeBadgeUI bossShieldHudBadge;
    [SerializeField] private TextMeshProUGUI bossShieldHudText;
    [SerializeField] private GameObject shieldReminderBanner;
    [SerializeField] private Image shieldReminderBg;
    [SerializeField] private DamageTypeBadgeUI shieldReminderBadge;
    [SerializeField] private TextMeshProUGUI shieldReminderText;
    [SerializeField] private GameObject firstShieldCardOverlay;
    [SerializeField] private TextMeshProUGUI firstShieldCardText;
    [SerializeField] private DamageTypeBadgeUI firstShieldCardBadge;
    [SerializeField] private Transform firstShieldPortraitsRoot;
    [SerializeField] private Button firstShieldGotItButton;

    public bool IsShieldTutorialOpen => firstShieldCardOverlay != null && firstShieldCardOverlay.activeInHierarchy;
    private float preTutorialTimeScale = 1f;
    private bool pausedForShieldTutorial;
    private DamageType? activeShieldTutorialType;
    private DamageType? pendingShieldTutorialType;
    private MonetizationManager cachedMonetization;
    private bool monetizationSearched;
    private Coroutine shieldReminderCoroutine;
    private int lastTimerWhole = -1;
    private float activeParSeconds = 45f;

    private UnitHealth trackedBossHealth;
    private Coroutine alertCoroutine;
    private Coroutine bossIntroCoroutine;
    private bool hasReceivedStateEvent;
    private int lastPlayerHp = int.MaxValue;
    private int lastEnemyHp = int.MaxValue;
    private int lastBossHp = int.MaxValue;
    private float progressRefreshTimer;
    private int lastFoesShown = -1;
    private bool lastBossAliveShown;
    private CanvasGroup hudCanvasGroup;
    private bool starTicksCreated;

    private void Awake() {
        if (hudContainer != null) {
            hudCanvasGroup = hudContainer.GetComponent<CanvasGroup>();
            if (hudCanvasGroup == null) hudCanvasGroup = hudContainer.AddComponent<CanvasGroup>();
        }
        EnsureStarThresholdTicks();
        if (alertBannerObject != null) alertBannerObject.SetActive(false);
        if (bossHpBannerObject != null) bossHpBannerObject.SetActive(false);
        if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
        if (hudContainer != null) hudContainer.SetActive(false);

        if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
        if (speedButton != null) speedButton.onClick.AddListener(OnSpeedClicked);
        if (firstShieldGotItButton != null) firstShieldGotItButton.onClick.AddListener(DismissShieldTutorial);
        if (firstShieldCardOverlay != null) firstShieldCardOverlay.SetActive(false);
        if (bossShieldHudRow != null) bossShieldHudRow.SetActive(false);
        if (shieldReminderBanner != null) shieldReminderBanner.SetActive(false);
    }

    private void EnsureStarThresholdTicks() {
        if (starTicksCreated || playerCaveFill == null) return;
        Transform barTrack = playerCaveFill.transform.parent;
        if (barTrack != null && barTrack.GetComponent<Mask>() != null) {
            barTrack = barTrack.parent;
        }
        if (barTrack == null) return;
        starTicksCreated = true;

        Transform existing = barTrack.Find("StarThresholdTicks");
        if (existing != null) return;

        var overlayGo = new GameObject("StarThresholdTicks", typeof(RectTransform));
        overlayGo.layer = barTrack.gameObject.layer;
        var overlayRt = overlayGo.GetComponent<RectTransform>();
        overlayRt.SetParent(barTrack, false);
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = new Vector2(10f, 3f);
        overlayRt.offsetMax = new Vector2(-10f, -3f);
        overlayRt.SetAsLastSibling();

        CreateStarTick(overlayRt, "TwoStarTick_50", CampaignBalance.TwoStarHealthRatio);
        CreateStarTick(overlayRt, "ThreeStarTick_80", CampaignBalance.ThreeStarHealthRatio);
    }

    private void CreateStarTick(RectTransform parent, string tickName, float ratio) {
        var tickGo = new GameObject(tickName, typeof(RectTransform), typeof(Image), typeof(Outline));
        tickGo.layer = parent.gameObject.layer;
        var rt = tickGo.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(ratio, 0f);
        rt.anchorMax = new Vector2(ratio, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(3.5f, 0f); // Clipped strictly inside bar height (UI-35)

        var img = tickGo.GetComponent<Image>();
        img.color = UIStyleTokens.StarEarned;
        img.raycastTarget = false;

        var outline = tickGo.GetComponent<Outline>();
        outline.effectColor = UIStyleTokens.OutlineEspresso;
        outline.effectDistance = new Vector2(1f, -1f);

        if (starTickSprite != null) {
            var starGo = new GameObject("StarIcon", typeof(RectTransform), typeof(Image));
            starGo.layer = parent.gameObject.layer;
            var sRt = starGo.GetComponent<RectTransform>();
            sRt.SetParent(rt, false);
            sRt.anchorMin = new Vector2(0.5f, 1f);
            sRt.anchorMax = new Vector2(0.5f, 1f);
            sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(0f, 2f); // Docked cleanly on upper rim (UI-35)
            sRt.sizeDelta = new Vector2(16f, 16f);
            var sImg = starGo.GetComponent<Image>();
            sImg.sprite = starTickSprite;
            sImg.preserveAspect = true;
            sImg.raycastTarget = false;
        }
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Subscribe<BossSpawnedEvent>(HandleBossSpawned);
        EventBus.Subscribe<BossShieldChangedEvent>(HandleBossShieldChanged);
        EventBus.Subscribe<BossShieldReminderEvent>(HandleBossShieldReminder);

        if (playerCave != null && playerCave.HealthComponent != null) {
            playerCave.HealthComponent.OnHealthChanged.AddListener(UpdatePlayerCaveHp);
        }
        if (enemyCave != null && enemyCave.HealthComponent != null) {
            enemyCave.HealthComponent.OnHealthChanged.AddListener(UpdateEnemyCaveHp);
        }
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Unsubscribe<BossSpawnedEvent>(HandleBossSpawned);
        EventBus.Unsubscribe<BossShieldChangedEvent>(HandleBossShieldChanged);
        EventBus.Unsubscribe<BossShieldReminderEvent>(HandleBossShieldReminder);

        if (playerCave != null && playerCave.HealthComponent != null) {
            playerCave.HealthComponent.OnHealthChanged.RemoveListener(UpdatePlayerCaveHp);
        }
        if (enemyCave != null && enemyCave.HealthComponent != null) {
            enemyCave.HealthComponent.OnHealthChanged.RemoveListener(UpdateEnemyCaveHp);
        }
        UnsubscribeBossHealth();
        if (IsShieldTutorialOpen || pausedForShieldTutorial) {
            pendingShieldTutorialType = null;
            activeShieldTutorialType = null;
            CloseShieldTutorialSilently(restoreTimeScale: true);
        }
    }

    private void Start() {
        if (!hasReceivedStateEvent) {
            bool visible = gameManager != null &&
                (gameManager.CurrentState == GameState.WavePlaying || gameManager.CurrentState == GameState.WavePaused);
            if (hudContainer != null) hudContainer.SetActive(visible);
        }
        SetHudInteractable(gameManager != null && gameManager.CurrentState == GameState.WavePlaying && !IsShieldTutorialOpen && !pausedForShieldTutorial);
        RefreshControlLabels();
    }

    private void Update() {
        if (hudContainer != null && !hudContainer.activeInHierarchy) return;
        progressRefreshTimer -= Time.unscaledDeltaTime;
        if (progressRefreshTimer > 0f) return;
        progressRefreshTimer = 0.2f;
        RefreshWaveProgress();
        RefreshTimerParDisplay();
    }

    private void RefreshTimerParDisplay() {
        if (timerParText == null || waveManager == null) return;
        float elapsed = waveManager.WaveElapsedTime;
        int whole = Mathf.FloorToInt(elapsed);
        if (whole == lastTimerWhole) return;
        lastTimerWhole = whole;
        string parStr = CampaignBalance.FormatTime(activeParSeconds);
        string tStr = CampaignBalance.FormatTime(elapsed);
        string color = elapsed <= activeParSeconds * CampaignBalance.ThreeStarParMultiplier
            ? "#8CFFB0"
            : (elapsed <= activeParSeconds * CampaignBalance.TwoStarParMultiplier ? "#FFE6A3" : "#FF9B8C");
        timerParText.text = $"<color={color}>{tStr}</color> / PAR {parStr}";
    }

    private void HandleBossShieldChanged(BossShieldChangedEvent evt) {
        if (bossShieldHudRow != null) {
            bossShieldHudRow.SetActive(evt.active);
            if (evt.active) {
                if (bossShieldHudFill != null) {
                    bossShieldHudFill.color = UIStyleTokens.ShieldVfxColor(evt.requiredType);
                    bossShieldHudFill.fillAmount = evt.maxHp > 0 ? Mathf.Clamp01((float)evt.currentHp / evt.maxHp) : 0f;
                }
                if (bossShieldHudBadge != null) {
                    bossShieldHudBadge.SetDamageType(evt.requiredType, iconOnly: false);
                }
                if (bossShieldHudText != null) {
                    bossShieldHudText.text = $"{evt.currentHp} / {evt.maxHp}";
                    bossShieldHudText.color = UIStyleTokens.CtaWhiteText;
                }
            }
        }
        if (!evt.active && shieldReminderBanner != null) {
            if (shieldReminderCoroutine != null) { StopCoroutine(shieldReminderCoroutine); shieldReminderCoroutine = null; }
            shieldReminderBanner.SetActive(false);
        }
        if (evt.justActivated && profileManager != null && !profileManager.BossShieldTutorialSeen) {
            if ((gameManager != null && gameManager.CurrentState != GameState.WavePlaying) || IsFullscreenAdActive()) {
                pendingShieldTutorialType = evt.requiredType;
            } else {
                ShowFirstShieldTutorial(evt.requiredType);
            }
        }
    }

    private bool IsFullscreenAdActive() {
        if (!monetizationSearched && cachedMonetization == null) {
            monetizationSearched = true;
            cachedMonetization = FindAnyObjectByType<MonetizationManager>();
        }
        return cachedMonetization != null && cachedMonetization.IsFullscreenAdActive;
    }

    private void HandleBossShieldReminder(BossShieldReminderEvent evt) {
        if (shieldReminderBanner == null || shieldReminderText == null || !gameObject.activeInHierarchy) return;
        if (shieldReminderCoroutine != null) StopCoroutine(shieldReminderCoroutine);
        shieldReminderCoroutine = StartCoroutine(ShieldReminderRoutine(evt.requiredType));
    }

    private IEnumerator ShieldReminderRoutine(DamageType requiredType) {
        if (shieldReminderBadge != null) shieldReminderBadge.SetDamageType(requiredType, iconOnly: true);
        if (shieldReminderBg != null) shieldReminderBg.color = UIStyleTokens.BadgeColor(requiredType);
        shieldReminderText.text = $"Deploy a {CampaignBalance.ShieldTypeFullName(requiredType)} troop!";
        shieldReminderBanner.SetActive(true);
        yield return new WaitForSecondsRealtime(3.2f);
        if (shieldReminderBanner != null) shieldReminderBanner.SetActive(false);
        shieldReminderCoroutine = null;
    }

    private void ShowFirstShieldTutorial(DamageType requiredType) {
        if (firstShieldCardOverlay == null) return;
        pendingShieldTutorialType = null;
        activeShieldTutorialType = requiredType;
        string colorName = CampaignBalance.ShieldColorName(requiredType);
        string typeName = CampaignBalance.ShieldTypeFullName(requiredType);
        if (firstShieldCardText != null) {
            firstShieldCardText.text = $"Shield up! Only {colorName} ({typeName}) attacks break it.";
        }
        if (firstShieldCardBadge != null) {
            firstShieldCardBadge.SetDamageType(requiredType, iconOnly: false);
        }
        if (firstShieldPortraitsRoot != null && profileManager != null) {
            for (int i = firstShieldPortraitsRoot.childCount - 1; i >= 0; i--) {
                Destroy(firstShieldPortraitsRoot.GetChild(i).gameObject);
            }
            foreach (var td in profileManager.GetTroopsSortedByUnlockOrder()) {
                if (td == null || td.DamageType != requiredType || !profileManager.IsTroopUnlocked(td.TroopName)) continue;
                var go = new GameObject($"Portrait_{td.TroopName}", typeof(RectTransform), typeof(Image));
                go.layer = firstShieldPortraitsRoot.gameObject.layer;
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(firstShieldPortraitsRoot, false);
                rt.sizeDelta = new Vector2(82f, 82f);
                var img = go.GetComponent<Image>();
                img.sprite = td.TroopIcon;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }
        }
        if (!pausedForShieldTutorial) {
            preTutorialTimeScale = Time.timeScale > 0f
                ? Time.timeScale
                : (gameManager != null ? gameManager.BattleSpeedMultiplier : 1f);
            pausedForShieldTutorial = true;
        }
        Time.timeScale = 0f;
        SetHudInteractable(false);
        firstShieldCardOverlay.SetActive(true);
        firstShieldCardOverlay.transform.SetAsLastSibling();
    }

    public void DismissShieldTutorial() {
        if (!IsShieldTutorialOpen && !pausedForShieldTutorial) return;
        EventBus.Publish(new UIClickEvent());
        pendingShieldTutorialType = null;
        activeShieldTutorialType = null;
        if (firstShieldCardOverlay != null) firstShieldCardOverlay.SetActive(false);
        profileManager?.MarkBossShieldTutorialSeen();
        RestoreAfterShieldTutorial();
    }

    private void CloseShieldTutorialSilently(bool restoreTimeScale) {
        if (firstShieldCardOverlay != null) firstShieldCardOverlay.SetActive(false);
        if (restoreTimeScale) {
            RestoreAfterShieldTutorial();
        } else {
            pausedForShieldTutorial = false;
        }
    }

    private void RestoreAfterShieldTutorial() {
        if (!pausedForShieldTutorial) return;
        pausedForShieldTutorial = false;
        if ((gameManager == null || gameManager.CurrentState == GameState.WavePlaying) && !IsFullscreenAdActive()) {
            float targetScale = gameManager != null ? gameManager.BattleSpeedMultiplier : preTutorialTimeScale;
            Time.timeScale = targetScale > 0f ? targetScale : 1f;
            SetHudInteractable(true);
        }
    }

    private void RefreshWaveProgress() {
        if (waveManager == null) return;

        int total = Mathf.Max(1, waveManager.TotalScheduledSpawns);
        int pending = waveManager.PendingSpawnCount;
        int alive = waveManager.ActiveEnemyCount;
        int foes = pending + alive;
        float defeated = Mathf.Clamp01((float)(total - Mathf.Min(total, foes)) / total);

        if (waveProgressFill != null) {
            waveProgressFill.fillAmount = Mathf.MoveTowards(waveProgressFill.fillAmount, defeated, 0.25f);
        }
        bool bossAlive = waveManager.IsCurrentWaveBoss && waveManager.BossHasSpawned &&
                         trackedBossHealth != null && !trackedBossHealth.IsDead;
        if (enemiesLeftText != null && (foes != lastFoesShown || bossAlive != lastBossAliveShown)) {
            lastFoesShown = foes;
            lastBossAliveShown = bossAlive;
            if (bossAlive) {
                enemiesLeftText.text = $"BOSS + {Mathf.Max(0, alive - 1)} FOES";
            } else if (foes == 0) {
                enemiesLeftText.text = (waveManager.IsCurrentWaveBoss && !waveManager.BossHasSpawned)
                    ? "BOSS INCOMING"
                    : "STORM THE GATE!";
            } else {
                enemiesLeftText.text = $"FOES LEFT  {foes}";
            }
        }
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool visible = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        if (hudContainer != null) hudContainer.SetActive(visible);

        if (evt.state == GameState.WavePlaying) {
            if (pendingShieldTutorialType.HasValue && profileManager != null && !profileManager.BossShieldTutorialSeen && !IsFullscreenAdActive()) {
                ShowFirstShieldTutorial(pendingShieldTutorialType.Value);
            } else if (IsShieldTutorialOpen || pausedForShieldTutorial) {
                Time.timeScale = 0f;
                SetHudInteractable(false);
            } else {
                SetHudInteractable(true);
            }
        } else if (evt.state == GameState.WavePaused) {
            SetHudInteractable(false);
            if (IsShieldTutorialOpen || pausedForShieldTutorial) {
                if (activeShieldTutorialType.HasValue) {
                    pendingShieldTutorialType = activeShieldTutorialType.Value;
                }
                CloseShieldTutorialSilently(restoreTimeScale: false);
            }
        } else {
            SetHudInteractable(false);
            if (alertCoroutine != null) {
                StopCoroutine(alertCoroutine);
                alertCoroutine = null;
            }
            if (alertBannerObject != null) alertBannerObject.SetActive(false);
            if (bossIntroCoroutine != null) {
                StopCoroutine(bossIntroCoroutine);
                bossIntroCoroutine = null;
            }
            if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
            if (bossShieldHudRow != null) bossShieldHudRow.SetActive(false);
            if (shieldReminderBanner != null) shieldReminderBanner.SetActive(false);
            pendingShieldTutorialType = null;
            activeShieldTutorialType = null;
            CloseShieldTutorialSilently(restoreTimeScale: false);
        }
        RefreshControlLabels();
    }

    private void SetHudInteractable(bool interactable) {
        if (hudCanvasGroup == null) return;
        hudCanvasGroup.interactable = interactable;
        hudCanvasGroup.blocksRaycasts = interactable;
    }

    private void HandleWaveStarted(WaveStartedEvent evt) {
        UnsubscribeBossHealth();

        if (bossIntroCoroutine != null) {
            StopCoroutine(bossIntroCoroutine);
            bossIntroCoroutine = null;
        }
        if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
        if (bossHpBannerObject != null) bossHpBannerObject.SetActive(false);
        if (enemyTargetPanel != null) enemyTargetPanel.SetActive(true);

        if (waveTitleText != null) {
            waveTitleText.text = evt.isBossWave
                ? $"BOSS  {evt.waveNumber} / {PlayerProfileManager.TotalCampaignWaves}"
                : $"WAVE {evt.waveNumber} / {PlayerProfileManager.TotalCampaignWaves}";
        }
        if (enemyTargetLabel != null) {
            enemyTargetLabel.text = evt.isBossWave ? "BOSS STRONGHOLD" : "ENEMY STRONGHOLD";
        }

        if (playerCave != null && playerCave.HealthComponent != null) {
            lastPlayerHp = playerCave.HealthComponent.CurrentHealth;
            float ratio = playerCave.HealthComponent.MaxHealth > 0
                ? (float)playerCave.HealthComponent.CurrentHealth / playerCave.HealthComponent.MaxHealth
                : 1f;
            if (playerCaveSmoothBar != null) playerCaveSmoothBar.SetInstant(ratio);
            UpdatePlayerCaveHp(playerCave.HealthComponent.CurrentHealth, playerCave.HealthComponent.MaxHealth);
        }
        if (enemyCave != null && enemyCave.HealthComponent != null) {
            lastEnemyHp = enemyCave.HealthComponent.CurrentHealth;
            float ratio = enemyCave.HealthComponent.MaxHealth > 0
                ? (float)enemyCave.HealthComponent.CurrentHealth / enemyCave.HealthComponent.MaxHealth
                : 1f;
            if (enemyTargetSmoothBar != null) enemyTargetSmoothBar.SetInstant(ratio);
            UpdateEnemyCaveHp(enemyCave.HealthComponent.CurrentHealth, enemyCave.HealthComponent.MaxHealth);
        }

        lastFoesShown = -1;
        lastBossAliveShown = false;
        lastTimerWhole = -1;
        activeParSeconds = CampaignBalance.GetParSeconds(evt.waveNumber);
        if (bossShieldHudRow != null) bossShieldHudRow.SetActive(false);
        if (shieldReminderBanner != null) shieldReminderBanner.SetActive(false);
        pendingShieldTutorialType = null;
        activeShieldTutorialType = null;
        if (IsShieldTutorialOpen || pausedForShieldTutorial) {
            CloseShieldTutorialSilently(restoreTimeScale: true);
        }
        if (waveProgressFill != null) waveProgressFill.fillAmount = 0f;
        progressRefreshTimer = 0f;
        RefreshTimerParDisplay();

        RefreshControlLabels();
        ShowToast(evt.isBossWave ? $"BOSS WAVE {evt.waveNumber} INCOMING!" : evt.waveTitle.ToUpperInvariant(), 2.2f);
    }

    private void HandleBossSpawned(BossSpawnedEvent evt) {
        UnsubscribeBossHealth();
        trackedBossHealth = evt.health;

        string formattedName = string.IsNullOrEmpty(evt.bossName) ? "OVERLORD" : evt.bossName.ToUpperInvariant();
        if (enemyTargetPanel != null) enemyTargetPanel.SetActive(false);
        if (bossHpBannerObject != null) bossHpBannerObject.SetActive(true);
        if (bossNameText != null) bossNameText.text = $"BOSS • {formattedName}";
        if (enemyTargetLabel != null) enemyTargetLabel.text = $"BOSS: {formattedName}";

        if (trackedBossHealth != null) {
            lastBossHp = trackedBossHealth.CurrentHealth;
            float initRatio = trackedBossHealth.MaxHealth > 0
                ? (float)trackedBossHealth.CurrentHealth / trackedBossHealth.MaxHealth
                : 1f;
            if (bossHpSmoothBar != null) bossHpSmoothBar.SetInstant(initRatio);

            trackedBossHealth.OnHealthChanged.AddListener(UpdateBossHp);
            UpdateBossHp(trackedBossHealth.CurrentHealth, trackedBossHealth.MaxHealth);
        }

        ShowBossIntro(formattedName);
    }

    private void UnsubscribeBossHealth() {
        if (trackedBossHealth != null) {
            trackedBossHealth.OnHealthChanged.RemoveListener(UpdateBossHp);
            trackedBossHealth = null;
        }
    }

    private void UpdatePlayerCaveHp(int current, int max) {
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        bool tookDamage = current < lastPlayerHp;
        lastPlayerHp = current;

        if (playerCaveSmoothBar != null) {
            playerCaveSmoothBar.SetTarget(ratio, tookDamage);
        } else if (playerCaveFill != null) {
            playerCaveFill.fillAmount = ratio;
        }

        if (playerCaveHpText != null) playerCaveHpText.text = $"{current} / {max}";
    }

    private void UpdateEnemyCaveHp(int current, int max) {
        if (trackedBossHealth != null) return;
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        bool tookDamage = current < lastEnemyHp;
        lastEnemyHp = current;

        if (enemyTargetSmoothBar != null) {
            enemyTargetSmoothBar.SetTarget(ratio, tookDamage);
        } else if (enemyTargetFill != null) {
            enemyTargetFill.fillAmount = ratio;
        }

        if (enemyTargetHpText != null) enemyTargetHpText.text = $"{current} / {max}";
    }

    private void UpdateBossHp(int current, int max) {
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        bool tookDamage = current < lastBossHp;
        lastBossHp = current;

        if (bossHpSmoothBar != null) bossHpSmoothBar.SetTarget(ratio, tookDamage);
        if (bossHpText != null) bossHpText.text = $"{current} / {max}";
        if (enemyTargetFill != null) enemyTargetFill.fillAmount = ratio;
        if (enemyTargetHpText != null) enemyTargetHpText.text = $"{current} / {max}";
    }

    private void RefreshControlLabels() {
        bool isFast = gameManager != null && gameManager.BattleSpeedMultiplier > 1.25f;
        if (speedButtonLabel != null && gameManager != null) {
            speedButtonLabel.text = $"{Mathf.RoundToInt(gameManager.BattleSpeedMultiplier)}x";
            speedButtonLabel.color = isFast ? UIStyleTokens.CtaGoldText : UIStyleTokens.CtaWhiteText;
        }
        if (speedButtonBg != null && speedNormalSprite != null && speedFastSprite != null) {
            speedButtonBg.sprite = isFast ? speedFastSprite : speedNormalSprite;
        }
    }

    private void OnPauseClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.PauseWave();
    }

    private void OnSpeedClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.ToggleBattleSpeed();
        RefreshControlLabels();
    }

    private void ShowToast(string message, float duration) {
        if (alertBannerObject == null || alertBannerText == null || !gameObject.activeInHierarchy) return;
        if (alertCoroutine != null) StopCoroutine(alertCoroutine);
        alertCoroutine = StartCoroutine(ToastRoutine(message, duration));
    }

    private IEnumerator ToastRoutine(string message, float duration) {
        alertBannerText.text = message;
        alertBannerObject.SetActive(true);
        yield return new WaitForSecondsRealtime(duration);
        if (alertBannerObject != null) alertBannerObject.SetActive(false);
        alertCoroutine = null;
    }

    private void ShowBossIntro(string bossNameUpper) {
        if (bossIntroBannerObject == null || bossIntroNameText == null || !gameObject.activeInHierarchy) {
            ShowToast($"WARNING: {bossNameUpper} EMERGED!", 2.5f);
            return;
        }
        if (alertCoroutine != null) {
            StopCoroutine(alertCoroutine);
            alertCoroutine = null;
            if (alertBannerObject != null) alertBannerObject.SetActive(false);
        }
        if (bossIntroCoroutine != null) StopCoroutine(bossIntroCoroutine);
        bossIntroCoroutine = StartCoroutine(BossIntroRoutine(bossNameUpper));
    }

    private IEnumerator BossIntroRoutine(string bossNameUpper) {
        bossIntroNameText.text = $"{bossNameUpper} APPEARS!";
        bossIntroBannerObject.SetActive(true);
        yield return new WaitForSecondsRealtime(1.2f);
        if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
        bossIntroCoroutine = null;
    }
}
