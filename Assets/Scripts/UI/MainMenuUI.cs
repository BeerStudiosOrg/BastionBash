using System.Collections.Generic;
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
    [SerializeField] private Sprite starFilledSprite;
    [SerializeField] private Sprite starEmptySprite;
    [SerializeField] private TextMeshProUGUI totalStarsText;

    [Header("Chapter Node Trail (10 nodes per chapter)")]
    [SerializeField] private Image[] chapterNodeImages = new Image[0];
    [SerializeField] private TextMeshProUGUI[] chapterNodeLabels = new TextMeshProUGUI[0];

    [Header("Visual Scout Rows")]
    [SerializeField] private Image[] foeThumbImages = new Image[0];
    [SerializeField] private TextMeshProUGUI[] foeCountTexts = new TextMeshProUGUI[0];
    [SerializeField] private Image counterDamageIcon;
    [SerializeField] private Image[] counterTroopImages = new Image[0];
    [SerializeField] private GameObject counterLockedBadge;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;
    [SerializeField] private Sprite bluntIconSprite;

    [Header("Buttons")]
    [SerializeField] private Button battleButton;
    [SerializeField] private Image battleButtonBg;
    [SerializeField] private Sprite normalBattleSprite;
    [SerializeField] private Sprite bossBattleSprite;
    [SerializeField] private TextMeshProUGUI battleButtonText;
    [SerializeField] private Button prevWaveButton;
    [SerializeField] private Image prevWaveButtonBg;
    [SerializeField] private TextMeshProUGUI prevWaveButtonLabel;
    [SerializeField] private Button nextWaveButton;
    [SerializeField] private Image nextWaveButtonBg;
    [SerializeField] private TextMeshProUGUI nextWaveButtonLabel;
    [SerializeField] private Sprite arrowEnabledSprite;
    [SerializeField] private Sprite arrowDisabledSprite;
    [SerializeField] private Button shopButton;
    [SerializeField] private GameObject armoryUpgradeBadge;
    [SerializeField] private Button soundButton;
    [SerializeField] private Image soundButtonIcon;
    [SerializeField] private Sprite soundOnSprite;
    [SerializeField] private Sprite soundOffSprite;
    [SerializeField] private Button removeAdsButton;
    [SerializeField] private Image removeAdsButtonIcon;
    [SerializeField] private Button howToPlayButton;

    [Header("Remove Ads Info Popup")]
    [SerializeField] private GameObject removeAdsPopup;
    [SerializeField] private TextMeshProUGUI removeAdsPopupPriceText;
    [SerializeField] private Button removeAdsConfirmBtn;
    [SerializeField] private Button removeAdsCancelBtn;

    private static readonly Color NodeClearedColor = new Color32(0x4C, 0xB8, 0x3B, 0xFF);
    private static readonly Color NodeSelectedColor = new Color32(0xF7, 0xB9, 0x28, 0xFF);
    private static readonly Color NodeLockedColor = new Color32(0xC9, 0xB4, 0x90, 0xFF);
    private static readonly Color NodeBossColor = new Color32(0xDC, 0x49, 0x3A, 0xFF);

    private int selectedWave = 1;
    private bool hasReceivedStateEvent;

    public bool IsRemoveAdsPopupOpen => removeAdsPopup != null && removeAdsPopup.activeInHierarchy;

    private void Awake() {
        if (goldCounter != null) goldCounter.ConfigureFormat("{0}");
        if (battleButton != null) battleButton.onClick.AddListener(OnBattleClicked);
        if (prevWaveButton != null) prevWaveButton.onClick.AddListener(() => AdjustWave(-1));
        if (nextWaveButton != null) nextWaveButton.onClick.AddListener(() => AdjustWave(1));
        if (shopButton != null) shopButton.onClick.AddListener(OnShopClicked);
        if (soundButton != null) soundButton.onClick.AddListener(OnSoundClicked);
        if (removeAdsButton != null) removeAdsButton.onClick.AddListener(OnRemoveAdsClicked);
        if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OnHowToPlayClicked);
        if (removeAdsConfirmBtn != null) removeAdsConfirmBtn.onClick.AddListener(OnRemoveAdsConfirmed);
        if (removeAdsCancelBtn != null) removeAdsCancelBtn.onClick.AddListener(CloseRemoveAdsPopup);
        if (removeAdsPopup != null) removeAdsPopup.SetActive(false);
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
    private void HandleAudioMuteChanged(bool _) => RefreshSoundVisual();

    private void RefreshSoundVisual() {
        bool muted = audioController != null && audioController.IsMuted;
        if (soundButtonIcon != null && soundOnSprite != null && soundOffSprite != null) {
            soundButtonIcon.sprite = muted ? soundOffSprite : soundOnSprite;
        }
    }

    private void Start() {
        if (profileManager != null) selectedWave = profileManager.SelectedWave;
        if (!hasReceivedStateEvent && menuPanel != null && gameManager != null) {
            menuPanel.SetActive(gameManager.CurrentState == GameState.MainMenu);
        }
        RefreshUI(true);

        if (profileManager != null && !profileManager.TutorialSeen && howToPlayUI != null &&
            gameManager != null && gameManager.CurrentState == GameState.MainMenu) {
            howToPlayUI.Open();
        }
    }

    private void OnHowToPlayClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        howToPlayUI?.Open();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool show = evt.state == GameState.MainMenu;
        if (menuPanel != null) menuPanel.SetActive(show);
        if (show) {
            CloseRemoveAdsPopup();
            if (profileManager != null) selectedWave = profileManager.SelectedWave;
            if (statusNoticeText != null) statusNoticeText.text = string.Empty;
            RefreshUI(false);
        } else {
            CloseRemoveAdsPopup();
        }
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) => RefreshUI(false);

    private void AdjustWave(int delta) {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        int maxReachable = profileManager != null ? profileManager.MaxReachableWave : 1;
        selectedWave = Mathf.Clamp(selectedWave + delta, 1, maxReachable);
        profileManager?.SetSelectedWave(selectedWave);
        RefreshUI(false);
    }

    private void OnBattleClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        howToPlayUI?.CloseSilently();
        if (menuPanel != null) menuPanel.SetActive(false);
        gameManager?.StartWave(selectedWave);
    }

    private void OnShopClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        howToPlayUI?.CloseSilently();
        if (upgradeShopUI != null) {
            upgradeShopUI.OpenShop(() => {
                if (gameManager != null && gameManager.CurrentState == GameState.MainMenu && menuPanel != null) {
                    menuPanel.SetActive(true);
                    RefreshUI(false);
                }
            });
            if (menuPanel != null) menuPanel.SetActive(false);
        }
    }

    private void OnSoundClicked() {
        HapticsHelper.LightImpact();
        audioController?.ToggleMute();
        EventBus.Publish(new UIClickEvent());
        RefreshUI(false);
    }

    private void OnRemoveAdsClicked() {
        if (monetizationManager != null && monetizationManager.IsRemoveAdsPurchased) return;
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        if (removeAdsPopup != null) {
            if (removeAdsPopupPriceText != null && monetizationManager != null) {
                removeAdsPopupPriceText.text = $"REMOVE BANNERS ({monetizationManager.RemoveAdsPriceLabel})";
            }
            removeAdsPopup.SetActive(true);
            removeAdsPopup.transform.SetAsLastSibling();
        } else {
            OnRemoveAdsConfirmed();
        }
    }

    private void OnRemoveAdsConfirmed() {
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        monetizationManager?.PurchaseRemoveAds((success, msg) => {
            if (statusNoticeText != null) statusNoticeText.text = msg;
            RefreshUI(false);
        });
    }

    public void CloseRemoveAdsPopup() {
        if (removeAdsPopup != null && removeAdsPopup.activeSelf) {
            removeAdsPopup.SetActive(false);
        }
    }

    public void RefreshUI() => RefreshUI(false);

    public void RefreshUI(bool instantCounters) {
        if (profileManager != null) {
            int maxReachable = profileManager.MaxReachableWave;
            selectedWave = Mathf.Clamp(selectedWave, 1, maxReachable);

            if (goldCounter != null) {
                goldCounter.SetValue(profileManager.Gold, instantCounters);
            } else if (goldText != null) {
                goldText.text = profileManager.Gold.ToString();
            }

            if (progressText != null) {
                progressText.text = $"{profileManager.WavesCleared} / {PlayerProfileManager.TotalCampaignWaves}";
            }
            if (campaignProgressFill != null) {
                campaignProgressFill.fillAmount = Mathf.Clamp01((float)profileManager.WavesCleared / PlayerProfileManager.TotalCampaignWaves);
            }
            ApplyWaveArrowVisual(prevWaveButton, prevWaveButtonBg, prevWaveButtonLabel, selectedWave > 1);
            ApplyWaveArrowVisual(nextWaveButton, nextWaveButtonBg, nextWaveButtonLabel, selectedWave < maxReachable);
            if (armoryUpgradeBadge != null) {
                armoryUpgradeBadge.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
            }
        }

        bool isBossWave = selectedWave % 10 == 0;
        int chapter = (selectedWave - 1) / 10;
        string chapterName = chapter switch {
            0 => "CHAPTER I • SLIME MIRE",
            1 => "CHAPTER II • GOBLIN STRONGHOLD",
            2 => "CHAPTER III • NECROPOLIS CRYPT",
            _ => "CHAPTER IV • OBSIDIAN CITADEL"
        };

        if (bossWaveBadgeObject != null) bossWaveBadgeObject.SetActive(isBossWave);
        if (selectedWaveText != null) selectedWaveText.text = $"WAVE {selectedWave}";
        if (chapterLabelText != null) chapterLabelText.text = chapterName;
        if (battleButtonBg != null && normalBattleSprite != null && bossBattleSprite != null) {
            battleButtonBg.sprite = isBossWave ? bossBattleSprite : normalBattleSprite;
        }
        if (battleButtonText != null) {
            battleButtonText.text = isBossWave ? $"BOSS WAVE {selectedWave}" : $"BATTLE  WAVE {selectedWave}";
        }

        RefreshChapterNodes(chapter);
        RefreshSoundVisual();
        RefreshStarsAndScouting(isBossWave);
        if (gameManager == null || gameManager.CurrentState == GameState.MainMenu) {
            EventBus.Publish(new ChapterThemeChangedEvent { chapterIndex = chapter });
        }

        if (removeAdsButton != null && monetizationManager != null) {
            bool purchased = monetizationManager.IsRemoveAdsPurchased;
            removeAdsButton.interactable = !purchased;
            if (removeAdsButtonIcon != null) {
                removeAdsButtonIcon.color = purchased ? new Color(1f, 1f, 1f, 0.42f) : Color.white;
            }
            Image rmBg = removeAdsButton.GetComponent<Image>();
            if (rmBg != null) {
                rmBg.color = purchased ? new Color(0.75f, 0.75f, 0.75f, 0.55f) : Color.white;
            }
        }
    }

    private void ApplyWaveArrowVisual(Button btn, Image bg, TextMeshProUGUI label, bool enabled) {
        if (btn != null) btn.interactable = enabled;
        if (bg != null) {
            if (arrowEnabledSprite != null && arrowDisabledSprite != null) {
                bg.sprite = enabled ? arrowEnabledSprite : arrowDisabledSprite;
            }
            bg.color = enabled ? Color.white : new Color(0.68f, 0.68f, 0.72f, 0.72f);
        }
        if (label != null) {
            label.color = enabled ? new Color32(0xFF, 0xFB, 0xF2, 0xFF) : new Color(0.82f, 0.82f, 0.86f, 0.50f);
        }
    }

    private void RefreshChapterNodes(int chapter) {
        if (chapterNodeImages == null || chapterNodeImages.Length == 0 || profileManager == null) return;
        int baseWave = chapter * 10;
        for (int i = 0; i < chapterNodeImages.Length; i++) {
            int waveNum = baseWave + i + 1;
            if (chapterNodeImages[i] != null) {
                bool isSelected = waveNum == selectedWave;
                bool isCleared = waveNum <= profileManager.WavesCleared;
                bool isBoss = i == 9;
                if (isSelected) chapterNodeImages[i].color = NodeSelectedColor;
                else if (isCleared) chapterNodeImages[i].color = NodeClearedColor;
                else if (isBoss) chapterNodeImages[i].color = NodeBossColor;
                else chapterNodeImages[i].color = NodeLockedColor;
                chapterNodeImages[i].rectTransform.localScale = isSelected ? Vector3.one * 1.24f : (isBoss ? Vector3.one * 1.12f : Vector3.one);
            }
            if (chapterNodeLabels != null && i < chapterNodeLabels.Length && chapterNodeLabels[i] != null) {
                chapterNodeLabels[i].text = waveNum.ToString();
            }
        }
    }

    private void RefreshStarsAndScouting(bool isBossWave) {
        int stars = profileManager != null ? profileManager.GetWaveStars(selectedWave) : 0;
        for (int i = 0; i < waveStarImages.Length; i++) {
            if (waveStarImages[i] == null) continue;
            bool earned = i < stars;
            if (starFilledSprite != null && starEmptySprite != null) {
                waveStarImages[i].sprite = earned ? starFilledSprite : starEmptySprite;
                waveStarImages[i].color = Color.white;
            } else {
                waveStarImages[i].color = earned ? UIStyleTokens.StarEarned : UIStyleTokens.StarEmpty;
            }
        }

        if (totalStarsText != null && profileManager != null) {
            totalStarsText.text = $"{profileManager.TotalStars} / {profileManager.MaxPossibleStars}";
        }

        bool showCounter = profileManager == null || profileManager.IsCounterUnlockedForWave(selectedWave);
        WaveData data = waveManager != null ? waveManager.GetWaveData(selectedWave) : null;
        if (scoutReportText != null) {
            scoutReportText.text = data != null ? CampaignBalance.BuildScoutReport(data, isBossWave, showCounter) : string.Empty;
        }

        RefreshVisualScoutRows(data, showCounter);
    }

    private void RefreshVisualScoutRows(WaveData data, bool showCounter) {
        // 1. Enemy thumbnail counts (top 3 distinct enemies in this wave)
        var counts = new Dictionary<TroopData, int>();
        var order = new List<TroopData>();
        if (data != null && data.SpawnList != null) {
            foreach (TroopSpawnData sp in data.SpawnList) {
                if (sp.Data == null) continue;
                if (!counts.ContainsKey(sp.Data)) {
                    counts[sp.Data] = 0;
                    order.Add(sp.Data);
                }
                counts[sp.Data]++;
            }
        }

        for (int i = 0; i < foeThumbImages.Length; i++) {
            bool has = i < order.Count && order[i].TroopIcon != null;
            if (foeThumbImages[i] != null) {
                foeThumbImages[i].gameObject.SetActive(has);
                if (has) {
                    foeThumbImages[i].sprite = order[i].TroopIcon;
                    foeThumbImages[i].preserveAspect = true;
                }
            }
            if (foeCountTexts != null && i < foeCountTexts.Length && foeCountTexts[i] != null) {
                foeCountTexts[i].gameObject.SetActive(has);
                if (has) foeCountTexts[i].text = $"×{counts[order[i]]}";
            }
        }

        // 2. Counter damage icon + matching player troop thumbnails (unlocked only after losing once or clearing the wave)
        if (counterLockedBadge != null) counterLockedBadge.SetActive(!showCounter);

        if (!showCounter || data == null) {
            if (counterDamageIcon != null) counterDamageIcon.gameObject.SetActive(false);
            if (counterTroopImages != null) {
                for (int i = 0; i < counterTroopImages.Length; i++) {
                    if (counterTroopImages[i] != null) counterTroopImages[i].gameObject.SetActive(false);
                }
            }
            return;
        }

        CampaignBalance.ScoutSummary s = CampaignBalance.Scout(data);
        if (counterDamageIcon != null) {
            counterDamageIcon.gameObject.SetActive(true);
            counterDamageIcon.sprite = s.recommendedDamage switch {
                DamageType.Blunt => bluntIconSprite,
                DamageType.Slashing => slashIconSprite,
                _ => pierceIconSprite
            };
            counterDamageIcon.preserveAspect = true;
        }

        if (counterTroopImages != null && counterTroopImages.Length > 0 && profileManager != null) {
            int placed = 0;
            foreach (TroopData td in profileManager.AllAvailableTroops) {
                if (td == null || td.DamageType != s.recommendedDamage || td.TroopIcon == null) continue;
                if (placed >= counterTroopImages.Length) break;
                if (counterTroopImages[placed] != null) {
                    counterTroopImages[placed].gameObject.SetActive(true);
                    counterTroopImages[placed].sprite = td.TroopIcon;
                    counterTroopImages[placed].preserveAspect = true;
                }
                placed++;
            }
            for (int i = placed; i < counterTroopImages.Length; i++) {
                if (counterTroopImages[i] != null) counterTroopImages[i].gameObject.SetActive(false);
            }
        }
    }
}
