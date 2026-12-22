using MyLib.Events;
using MyLib.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MainMenuUI : MonoBehaviour {
    [Header("Container")]
    [SerializeField] private GameObject menuPanel;

    [Header("Dependencies")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private GameAudioController audioController;
    [SerializeField] private UpgradeShopUI upgradeShopUI;
    [SerializeField] private QuitUI quitUI;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private HowToPlayUI howToPlayUI;

    [Header("Info Displays")]
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private AnimatedCounterTMP goldCounter;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private Image campaignProgressFill;
    [SerializeField] private TextMeshProUGUI selectedWaveText;
    [SerializeField] private TextMeshProUGUI chapterLabelText;
    [SerializeField] private GameObject bossWaveBadgeObject;
    [SerializeField] private TextMeshProUGUI statusNoticeText;
    [SerializeField] private TextMeshProUGUI scoutReportText;
    [SerializeField] private Image[] waveStarImages = new Image[0];
    [SerializeField] private TextMeshProUGUI totalStarsText;

    [Header("Buttons")]
    [SerializeField] private Button battleButton;
    [SerializeField] private Image battleButtonBg;
    [SerializeField] private Sprite normalBattleSprite;
    [SerializeField] private Sprite bossBattleSprite;
    [SerializeField] private TextMeshProUGUI battleButtonText;
    [SerializeField] private Button prevWaveButton;
    [SerializeField] private Button nextWaveButton;
    [SerializeField] private Button shopButton;
    [SerializeField] private Button soundButton;
    [SerializeField] private Image soundButtonIcon;
    [SerializeField] private Sprite soundOnSprite;
    [SerializeField] private Sprite soundOffSprite;
    [SerializeField] private TextMeshProUGUI soundButtonText;
    [SerializeField] private Button removeAdsButton;
    [SerializeField] private TextMeshProUGUI removeAdsButtonText;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button howToPlayButton;

    private static readonly Color StarEarnedColor = new Color(0.96f, 0.74f, 0.16f, 1f);
    private static readonly Color StarEmptyColor = new Color(0.76f, 0.68f, 0.54f, 0.90f);

    private int selectedWave = 1;
    private bool hasReceivedStateEvent;

    private void Awake() {
        if (goldCounter != null) goldCounter.ConfigureFormat("{0} GOLD");
        if (battleButton != null) battleButton.onClick.AddListener(OnBattleClicked);
        if (prevWaveButton != null) prevWaveButton.onClick.AddListener(() => AdjustWave(-1));
        if (nextWaveButton != null) nextWaveButton.onClick.AddListener(() => AdjustWave(1));
        if (shopButton != null) shopButton.onClick.AddListener(OnShopClicked);
        if (soundButton != null) soundButton.onClick.AddListener(OnSoundClicked);
        if (removeAdsButton != null) removeAdsButton.onClick.AddListener(OnRemoveAdsClicked);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitClicked);
        if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OnHowToPlayClicked);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged += HandleAudioMuteChanged;
        if (monetizationManager != null) monetizationManager.StoreStateUpdated += HandleStoreStateUpdated;
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged -= HandleAudioMuteChanged;
        if (monetizationManager != null) monetizationManager.StoreStateUpdated -= HandleStoreStateUpdated;
    }

    private void HandleStoreStateUpdated() => RefreshUI(false);

    private void HandleAudioMuteChanged(bool _) {
        RefreshSoundVisual();
    }

    private void RefreshSoundVisual() {
        bool muted = audioController != null && audioController.IsMuted;
        if (soundButtonText != null) {
            soundButtonText.text = muted ? "SOUND: OFF" : "SOUND: ON";
        }
        if (soundButtonIcon != null && soundOnSprite != null && soundOffSprite != null) {
            soundButtonIcon.sprite = muted ? soundOffSprite : soundOnSprite;
        }
    }

    private void Start() {
        if (profileManager != null) {
            selectedWave = profileManager.SelectedWave;
        }
        if (!hasReceivedStateEvent && menuPanel != null && gameManager != null) {
            menuPanel.SetActive(gameManager.CurrentState == GameState.MainMenu);
        }
        RefreshUI(true);

        // First launch: teach the rock-paper-scissors armor matrix before the very first battle.
        if (profileManager != null && !profileManager.TutorialSeen && howToPlayUI != null &&
            gameManager != null && gameManager.CurrentState == GameState.MainMenu) {
            howToPlayUI.Open();
        }
    }

    private void OnHowToPlayClicked() {
        EventBus.Publish(new UIClickEvent());
        howToPlayUI?.Open();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool show = evt.state == GameState.MainMenu;
        if (menuPanel != null) menuPanel.SetActive(show);
        if (show) {
            if (profileManager != null) selectedWave = profileManager.SelectedWave;
            if (statusNoticeText != null) statusNoticeText.text = string.Empty;
            RefreshUI(true);
        }
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) => RefreshUI(false);

    private void AdjustWave(int delta) {
        EventBus.Publish(new UIClickEvent());
        int maxReachable = profileManager != null ? profileManager.MaxReachableWave : 1;
        selectedWave = Mathf.Clamp(selectedWave + delta, 1, maxReachable);
        profileManager?.SetSelectedWave(selectedWave);
        RefreshUI(false);
    }

    private void OnBattleClicked() {
        EventBus.Publish(new UIClickEvent());
        howToPlayUI?.CloseSilently();
        if (menuPanel != null) menuPanel.SetActive(false);
        gameManager?.StartWave(selectedWave);
    }

    private void OnShopClicked() {
        EventBus.Publish(new UIClickEvent());
        howToPlayUI?.CloseSilently();
        if (upgradeShopUI != null) {
            upgradeShopUI.OpenShop(() => {
                if (gameManager != null && gameManager.CurrentState == GameState.MainMenu && menuPanel != null) {
                    menuPanel.SetActive(true);
                    RefreshUI(true);
                }
            });
            if (menuPanel != null) menuPanel.SetActive(false);
        }
    }

    private void OnSoundClicked() {
        audioController?.ToggleMute();
        EventBus.Publish(new UIClickEvent());
        RefreshUI(false);
    }

    private void OnRemoveAdsClicked() {
        EventBus.Publish(new UIClickEvent());
        monetizationManager?.PurchaseRemoveAds((success, msg) => {
            if (statusNoticeText != null) statusNoticeText.text = msg;
            RefreshUI(false);
        });
    }

    private void OnQuitClicked() {
        EventBus.Publish(new UIClickEvent());
        howToPlayUI?.CloseSilently();
        quitUI?.OpenQuitDialog();
    }

    public void RefreshUI() => RefreshUI(false);

    public void RefreshUI(bool instantCounters) {
        if (profileManager != null) {
            int maxReachable = profileManager.MaxReachableWave;
            selectedWave = Mathf.Clamp(selectedWave, 1, maxReachable);

            if (goldCounter != null) {
                goldCounter.SetValue(profileManager.Gold, instantCounters);
            } else if (goldText != null) {
                goldText.text = $"{profileManager.Gold} GOLD";
            }

            if (progressText != null) {
                progressText.text = $"Cleared: {profileManager.WavesCleared} / {PlayerProfileManager.TotalCampaignWaves}";
            }
            if (campaignProgressFill != null) {
                campaignProgressFill.fillAmount = Mathf.Clamp01((float)profileManager.WavesCleared / PlayerProfileManager.TotalCampaignWaves);
            }
            if (prevWaveButton != null) prevWaveButton.interactable = selectedWave > 1;
            if (nextWaveButton != null) nextWaveButton.interactable = selectedWave < maxReachable;
        }

        bool isBossWave = selectedWave % 10 == 0;
        int chapter = (selectedWave - 1) / 10;
        string chapterName = chapter switch {
            0 => "CHAPTER I • SLIME MIRE",
            1 => "CHAPTER II • GOBLIN STRONGHOLD",
            2 => "CHAPTER III • NECROPOLIS CRYPT",
            _ => "CHAPTER IV • OBSIDIAN CITADEL"
        };

        if (bossWaveBadgeObject != null) {
            bossWaveBadgeObject.SetActive(isBossWave);
        }
        if (selectedWaveText != null) {
            selectedWaveText.text = isBossWave ? $"WAVE {selectedWave} • BOSS" : $"WAVE {selectedWave}";
        }
        if (chapterLabelText != null) {
            chapterLabelText.text = chapterName;
        }
        if (battleButtonBg != null && normalBattleSprite != null && bossBattleSprite != null) {
            battleButtonBg.sprite = isBossWave ? bossBattleSprite : normalBattleSprite;
        }
        if (battleButtonText != null) {
            battleButtonText.text = isBossWave ? $"CHALLENGE BOSS — WAVE {selectedWave}" : $"BATTLE WAVE {selectedWave}";
        }
        RefreshSoundVisual();
        RefreshStarsAndScouting(isBossWave);
        if (gameManager == null || gameManager.CurrentState == GameState.MainMenu) {
            EventBus.Publish(new ChapterThemeChangedEvent { chapterIndex = chapter });
        }

        if (removeAdsButton != null && monetizationManager != null) {
            bool purchased = monetizationManager.IsRemoveAdsPurchased;
            removeAdsButton.interactable = !purchased;
            if (removeAdsButtonText != null) {
                removeAdsButtonText.text = purchased ? "ADS REMOVED" : $"REMOVE ADS ({monetizationManager.RemoveAdsPriceLabel})";
            }
        }
    }

    private void RefreshStarsAndScouting(bool isBossWave) {
        int stars = profileManager != null ? profileManager.GetWaveStars(selectedWave) : 0;
        for (int i = 0; i < waveStarImages.Length; i++) {
            if (waveStarImages[i] != null) {
                waveStarImages[i].color = i < stars ? StarEarnedColor : StarEmptyColor;
            }
        }

        if (totalStarsText != null && profileManager != null) {
            totalStarsText.text = $"{profileManager.TotalStars} / {profileManager.MaxPossibleStars}";
        }

        if (scoutReportText != null) {
            WaveData data = waveManager != null ? waveManager.GetWaveData(selectedWave) : null;
            scoutReportText.text = data != null
                ? CampaignBalance.BuildScoutReport(data, isBossWave)
                : string.Empty;
        }
    }
}
