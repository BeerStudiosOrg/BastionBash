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
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private AnimatedCounterTMP goldCounter;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button speedButton;
    [SerializeField] private Image speedButtonBg;
    [SerializeField] private Sprite speedNormalSprite;
    [SerializeField] private Sprite speedFastSprite;
    [SerializeField] private TextMeshProUGUI speedButtonLabel;
    [SerializeField] private Button muteButton;
    [SerializeField] private Image muteButtonIcon;
    [SerializeField] private Sprite soundOnSprite;
    [SerializeField] private Sprite soundOffSprite;
    [SerializeField] private TextMeshProUGUI muteButtonLabel;

    [Header("Toast Banner")]
    [SerializeField] private GameObject alertBannerObject;
    [SerializeField] private TextMeshProUGUI alertBannerText;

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

    private void Awake() {
        if (hudContainer != null) {
            hudCanvasGroup = hudContainer.GetComponent<CanvasGroup>();
            if (hudCanvasGroup == null) hudCanvasGroup = hudContainer.AddComponent<CanvasGroup>();
        }
        if (alertBannerObject != null) alertBannerObject.SetActive(false);
        if (bossHpBannerObject != null) bossHpBannerObject.SetActive(false);
        if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
        if (hudContainer != null) hudContainer.SetActive(false);

        if (goldCounter != null) goldCounter.ConfigureFormat("{0} G");

        if (pauseButton != null) pauseButton.onClick.AddListener(OnPauseClicked);
        if (speedButton != null) speedButton.onClick.AddListener(OnSpeedClicked);
        if (muteButton != null) muteButton.onClick.AddListener(OnMuteClicked);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<WaveStartedEvent>(HandleWaveStarted);
        EventBus.Subscribe<BossSpawnedEvent>(HandleBossSpawned);
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged += HandleAudioMuteChanged;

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
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged -= HandleAudioMuteChanged;

        if (playerCave != null && playerCave.HealthComponent != null) {
            playerCave.HealthComponent.OnHealthChanged.RemoveListener(UpdatePlayerCaveHp);
        }
        if (enemyCave != null && enemyCave.HealthComponent != null) {
            enemyCave.HealthComponent.OnHealthChanged.RemoveListener(UpdateEnemyCaveHp);
        }
        UnsubscribeBossHealth();
    }

    private void Start() {
        if (!hasReceivedStateEvent) {
            bool visible = gameManager != null &&
                (gameManager.CurrentState == GameState.WavePlaying || gameManager.CurrentState == GameState.WavePaused);
            if (hudContainer != null) hudContainer.SetActive(visible);
        }
        SetHudInteractable(gameManager != null && gameManager.CurrentState == GameState.WavePlaying);
        RefreshControlLabels();
        RefreshGold(true);
    }

    private void Update() {
        if (hudContainer != null && !hudContainer.activeInHierarchy) return;
        progressRefreshTimer -= Time.unscaledDeltaTime;
        if (progressRefreshTimer > 0f) return;
        progressRefreshTimer = 0.2f;
        RefreshWaveProgress();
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
                enemiesLeftText.text = $"<color=#FF7A7A>BOSS</color> + {Mathf.Max(0, alive - 1)} FOES";
            } else if (foes == 0) {
                enemiesLeftText.text = (waveManager.IsCurrentWaveBoss && !waveManager.BossHasSpawned)
                    ? "<color=#FF7A7A>BOSS INCOMING</color>"
                    : "<color=#8CFFB0>STORM THE GATE!</color>";
            } else {
                enemiesLeftText.text = $"FOES LEFT  {foes}";
            }
        }
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool visible = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        if (hudContainer != null) hudContainer.SetActive(visible);
        SetHudInteractable(evt.state == GameState.WavePlaying);
        if (!visible) {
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
            enemyTargetLabel.text = evt.isBossWave ? "ENEMY STRONGHOLD (BOSS WAVE)" : "ENEMY STRONGHOLD";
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
        if (waveProgressFill != null) waveProgressFill.fillAmount = 0f;
        progressRefreshTimer = 0f;

        RefreshGold(true);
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

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) => RefreshGold(false);

    private void RefreshGold(bool instant) {
        if (profileManager == null) return;
        if (goldCounter != null) {
            goldCounter.SetValue(profileManager.Gold, instant);
        } else if (goldText != null) {
            goldText.text = $"{profileManager.Gold} G";
        }
    }

    private void HandleAudioMuteChanged(bool _) => RefreshControlLabels();

    private void RefreshControlLabels() {
        bool isFast = gameManager != null && gameManager.BattleSpeedMultiplier > 1.25f;
        if (speedButtonLabel != null && gameManager != null) {
            speedButtonLabel.text = $"{Mathf.RoundToInt(gameManager.BattleSpeedMultiplier)}x";
        }
        if (speedButtonBg != null && speedNormalSprite != null && speedFastSprite != null) {
            speedButtonBg.sprite = isFast ? speedFastSprite : speedNormalSprite;
        }
        bool muted = audioController != null && audioController.IsMuted;
        if (muteButtonLabel != null && audioController != null) {
            muteButtonLabel.text = muted ? "MUTED" : "SFX ON";
        }
        if (muteButtonIcon != null && soundOnSprite != null && soundOffSprite != null) {
            muteButtonIcon.sprite = muted ? soundOffSprite : soundOnSprite;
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

    private void OnMuteClicked() {
        audioController?.ToggleMute();
        EventBus.Publish(new UIClickEvent());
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
        bossIntroNameText.text = $"{bossNameUpper} APPROACHES!";
        bossIntroBannerObject.SetActive(true);
        yield return new WaitForSecondsRealtime(2.6f);
        if (bossIntroBannerObject != null) bossIntroBannerObject.SetActive(false);
        bossIntroCoroutine = null;
    }
}
