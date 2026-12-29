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
    [SerializeField] private DamageTypeBadgeUI damageTypeBadgePrefab;
    [SerializeField] private Image[] foeThumbImages = new Image[0];
    [SerializeField] private TextMeshProUGUI[] foeCountTexts = new TextMeshProUGUI[0];
    [SerializeField] private Image counterDamageIcon;
    [SerializeField] private DamageTypeBadgeUI counterDamageBadge;
    [SerializeField] private Image[] counterTroopImages = new Image[0];
    [SerializeField] private GameObject counterLockedBadge;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;
    [SerializeField] private Sprite bluntIconSprite;
    private GameObject bossShieldScoutObj;
    private Transform bossShieldScoutRoot;

    [Header("Shared Hearthwood Style Assets")]
    [SerializeField] private Sprite panelParchmentSprite;
    [SerializeField] private Sprite headerRibbonSprite;
    [SerializeField] private Sprite cardFrameSprite;
    [SerializeField] private Sprite pillSprite;
    [SerializeField] private Sprite btnCrimsonSprite;
    [SerializeField] private Sprite barFrameSprite;
    [SerializeField] private Sprite barMaskSprite;
    [SerializeField] private Sprite barFillSprite;
    [SerializeField] private Sprite closeXSprite;
    [SerializeField] private Sprite lockIconSprite;
    [SerializeField] private Sprite checkIconSprite;
    [SerializeField] private TMP_FontAsset headingFont;
    [SerializeField] private Material headingMat;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Material parchmentMat;
    [SerializeField] private Material labelMat;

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
    private Button starPillButton;
    private GameObject starMilestonesPopup;
    private Image starPopupProgressFill;
    private TextMeshProUGUI starPopupHeaderText;
    private readonly List<(Image rowBg, Image badgeBg, Image statusIcon, TextMeshProUGUI statusText)> starMilestoneRows =
        new List<(Image, Image, Image, TextMeshProUGUI)>(5);

    private GameObject nextUnlockTeaserObj;
    private Image nextUnlockTeaserIcon;
    private TextMeshProUGUI nextUnlockTeaserText;

    public bool IsRemoveAdsPopupOpen => removeAdsPopup != null && removeAdsPopup.activeInHierarchy;
    public bool IsStarMilestonesPopupOpen => starMilestonesPopup != null && starMilestonesPopup.activeInHierarchy;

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
        WireStarPillButton();
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged += HandleAudioMuteChanged;
        if (monetizationManager != null) monetizationManager.StoreStateUpdated += HandleStoreStateUpdated;
        if (howToPlayUI != null) {
            howToPlayUI.Opened += HandleHowToPlayOpened;
            howToPlayUI.Closed += HandleHowToPlayClosed;
        }
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        SettingsManager.OnAudioMuteChanged -= HandleAudioMuteChanged;
        if (monetizationManager != null) monetizationManager.StoreStateUpdated -= HandleStoreStateUpdated;
        if (howToPlayUI != null) {
            howToPlayUI.Opened -= HandleHowToPlayOpened;
            howToPlayUI.Closed -= HandleHowToPlayClosed;
        }
        CloseStarMilestonesPopup();
    }

    private void HandleHowToPlayOpened() {
        UpdateNextUnlockTeaserVisibility();
    }

    private void HandleHowToPlayClosed() {
        UpdateNextUnlockTeaserVisibility();
    }

    private void UpdateNextUnlockTeaserVisibility() {
        if (nextUnlockTeaserObj == null) return;
        bool onMenu = gameManager == null || gameManager.CurrentState == GameState.MainMenu;
        bool modalOpen = (howToPlayUI != null && howToPlayUI.IsOpen) ||
                         IsRemoveAdsPopupOpen ||
                         IsStarMilestonesPopupOpen;
        nextUnlockTeaserObj.SetActive(onMenu && !modalOpen);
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
            if (nextUnlockTeaserObj != null) nextUnlockTeaserObj.SetActive(false);
            howToPlayUI.Open();
        }
    }

    private void OnHowToPlayClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        CloseStarMilestonesPopup();
        if (nextUnlockTeaserObj != null) nextUnlockTeaserObj.SetActive(false);
        howToPlayUI?.Open();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        bool show = evt.state == GameState.MainMenu;
        if (menuPanel != null) menuPanel.SetActive(show);
        if (show) {
            CloseRemoveAdsPopup();
            CloseStarMilestonesPopup();
            if (profileManager != null) selectedWave = profileManager.SelectedWave;
            if (statusNoticeText != null) statusNoticeText.text = string.Empty;
            RefreshUI(false);
        } else {
            CloseRemoveAdsPopup();
            CloseStarMilestonesPopup();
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
        CloseStarMilestonesPopup();
        howToPlayUI?.CloseSilently();
        if (menuPanel != null) menuPanel.SetActive(false);
        gameManager?.StartWave(selectedWave);
    }

    private void OnShopClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        CloseStarMilestonesPopup();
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
                removeAdsPopupPriceText.text = $"REMOVE ADS ({monetizationManager.RemoveAdsPriceLabel})";
            }
            removeAdsPopup.SetActive(true);
            removeAdsPopup.transform.SetAsLastSibling();
            UpdateNextUnlockTeaserVisibility();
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
        UpdateNextUnlockTeaserVisibility();
    }

    public void CloseStarMilestonesPopup() {
        if (starMilestonesPopup != null && starMilestonesPopup.activeSelf) {
            starMilestonesPopup.SetActive(false);
        }
        UpdateNextUnlockTeaserVisibility();
    }

    private void WireStarPillButton() {
        if (totalStarsText == null) return;
        Transform pill = totalStarsText.transform.parent;
        if (pill == null) return;
        Image pillImg = pill.GetComponent<Image>();
        if (pillImg != null) pillImg.raycastTarget = true;
        starPillButton = pill.GetComponent<Button>();
        if (starPillButton == null) {
            starPillButton = pill.gameObject.AddComponent<Button>();
            if (pillImg != null) starPillButton.targetGraphic = pillImg;
        }
        starPillButton.onClick.RemoveListener(OnStarPillClicked);
        starPillButton.onClick.AddListener(OnStarPillClicked);
    }

    private void OnStarPillClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        CloseRemoveAdsPopup();
        EnsureStarMilestonesPopup();
        if (starMilestonesPopup == null) return;
        bool openNext = !starMilestonesPopup.activeSelf;
        starMilestonesPopup.SetActive(openNext);
        if (openNext) {
            RefreshStarMilestonesPopup();
            starMilestonesPopup.transform.SetAsLastSibling();
        }
        UpdateNextUnlockTeaserVisibility();
    }

    private void EnsureStarMilestonesPopup() {
        if (starMilestonesPopup != null || menuPanel == null) return;
        TMP_FontAsset hFont = headingFont != null ? headingFont : (totalStarsText != null ? totalStarsText.font : TMP_Settings.defaultFontAsset);
        TMP_FontAsset bFont = bodyFont != null ? bodyFont : (scoutReportText != null ? scoutReportText.font : hFont);

        var overlay = new GameObject("StarMilestonesPopup", typeof(RectTransform), typeof(Image), typeof(Button));
        overlay.layer = menuPanel.layer;
        var overlayRt = overlay.GetComponent<RectTransform>();
        // Parent directly to the root Canvas (outside SafeArea) so the unified 0.68 dim scrim spans edge-to-edge (UI-20).
        Canvas rootCanvas = menuPanel.GetComponentInParent<Canvas>();
        Transform overlayParent = rootCanvas != null ? rootCanvas.transform : menuPanel.transform;
        overlayRt.SetParent(overlayParent, false);
        StretchFull(overlayRt);
        overlay.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.10f, 0.68f);
        overlay.GetComponent<Button>().onClick.AddListener(CloseStarMilestonesPopup);

        // SafeArea wrapper inside the full-bleed scrim so the card respects notch insets (UI-20).
        var safeGo = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
        safeGo.layer = menuPanel.layer;
        var safeRt = safeGo.GetComponent<RectTransform>();
        safeRt.SetParent(overlay.transform, false);
        StretchFull(safeRt);

        // Parchment card frame with corner studs (exact WaveSelectorCard sprite)
        var card = MakeSlicedImage("Card", safeGo.transform, panelParchmentSprite, Color.white);
        var cardRt = card.rectTransform;
        cardRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardRt.anchoredPosition = new Vector2(0f, 12f);
        cardRt.sizeDelta = new Vector2(768f, 568f);
        card.gameObject.AddComponent<UIPanelAnimator>();

        // Wider wooden ribbon header overlapping top edge with generous margin from gold rivets (UI-20)
        var header = MakeSlicedImage("HeaderRibbon", card.transform, headerRibbonSprite, Color.white);
        var headerRt = header.rectTransform;
        headerRt.anchorMin = new Vector2(0.5f, 1f);
        headerRt.anchorMax = new Vector2(0.5f, 1f);
        headerRt.anchoredPosition = new Vector2(0f, 16f);
        headerRt.sizeDelta = new Vector2(532f, 74f);

        starPopupHeaderText = CreateRuntimeTMP("Title", header.transform, hFont, headingMat, "STAR MILESTONES  0 / 120", 30f, UIStyleTokens.HeaderTextGold, TextAlignmentOptions.Center);
        starPopupHeaderText.rectTransform.anchorMin = Vector2.zero;
        starPopupHeaderText.rectTransform.anchorMax = Vector2.one;
        starPopupHeaderText.rectTransform.offsetMin = new Vector2(44f, 4f);
        starPopupHeaderText.rectTransform.offsetMax = new Vector2(-44f, -2f);

        // Red beveled rounded close button tucked cleanly inside top-right corner clear of stud & header (UI-20)
        var closeBtnGo = MakeSlicedImage("CloseBtn", card.transform, btnCrimsonSprite, Color.white);
        closeBtnGo.raycastTarget = true;
        var closeRt = closeBtnGo.rectTransform;
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.anchoredPosition = new Vector2(-44f, -44f);
        closeRt.sizeDelta = new Vector2(58f, 58f);
        var closeBtn = closeBtnGo.gameObject.AddComponent<Button>();
        closeBtn.targetGraphic = closeBtnGo;
        closeBtnGo.gameObject.AddComponent<UIButtonJuice>();
        closeBtn.onClick.AddListener(CloseStarMilestonesPopup);
        if (closeXSprite != null) {
            var xIcon = CreateIcon("CloseIcon", closeBtnGo.transform, closeXSprite, Vector2.zero, new Vector2(28f, 28f));
            xIcon.color = UIStyleTokens.CtaWhiteText;
        } else {
            var closeLbl = CreateRuntimeTMP("X", closeBtnGo.transform, hFont, headingMat, "X", 28f, UIStyleTokens.CtaWhiteText, TextAlignmentOptions.Center);
            StretchFull(closeLbl.rectTransform);
        }

        // Capsule progress bar (exact CampBarBg / CampBarFill sprites) clipped inside inner mask, with 5 threshold notches
        var barBg = MakeSlicedImage("ProgressBg", card.transform, barFrameSprite, Color.white);
        barBg.pixelsPerUnitMultiplier = 64f / 36f;
        var barBgRt = barBg.rectTransform;
        barBgRt.anchorMin = new Vector2(0.5f, 1f);
        barBgRt.anchorMax = new Vector2(0.5f, 1f);
        barBgRt.anchoredPosition = new Vector2(-22f, -66f);
        barBgRt.sizeDelta = new Vector2(588f, 36f);

        Transform fillParent = barBg.transform;
        Vector2 fillOffMin = new Vector2(6f, 6f);
        Vector2 fillOffMax = new Vector2(-6f, -6f);
        if (barMaskSprite != null) {
            var maskImg = MakeSlicedImage("FillMask", barBg.transform, barMaskSprite, Color.white);
            maskImg.pixelsPerUnitMultiplier = 64f / 36f;
            StretchFull(maskImg.rectTransform);
            var mask = maskImg.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            fillParent = maskImg.transform;
            fillOffMin = Vector2.zero;
            fillOffMax = Vector2.zero;
        }

        var barFill = CreateIcon("ProgressFill", fillParent, barFillSprite, Vector2.zero, Vector2.zero);
        var barFillRt = barFill.rectTransform;
        barFillRt.anchorMin = Vector2.zero;
        barFillRt.anchorMax = Vector2.one;
        barFillRt.offsetMin = fillOffMin;
        barFillRt.offsetMax = fillOffMax;
        barFill.color = UIStyleTokens.StarEarned;
        barFill.preserveAspect = false;
        if (barFillSprite != null) {
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillOrigin = 0;
        }
        starPopupProgressFill = barFill;

        // Clip notches strictly inside bar fill mask height so nothing pokes above/below rounded border (UI-20)
        var notchTrack = new GameObject("ThresholdNotches", typeof(RectTransform));
        notchTrack.layer = menuPanel.layer;
        var notchTrackRt = notchTrack.GetComponent<RectTransform>();
        notchTrackRt.SetParent(fillParent, false);
        notchTrackRt.anchorMin = Vector2.zero;
        notchTrackRt.anchorMax = Vector2.one;
        notchTrackRt.offsetMin = new Vector2(4f, 0f);
        notchTrackRt.offsetMax = new Vector2(-4f, 0f);

        int maxStars = Mathf.Max(1, PlayerProfileManager.TotalCampaignWaves * CampaignBalance.MaxStars);
        for (int i = 0; i < StarMilestoneManager.Perks.Length; i++) {
            float ratio = (float)StarMilestoneManager.Perks[i].requiredStars / maxStars;
            var notch = new GameObject($"Notch_{StarMilestoneManager.Perks[i].requiredStars}", typeof(RectTransform), typeof(Image));
            notch.layer = menuPanel.layer;
            var nRt = notch.GetComponent<RectTransform>();
            nRt.SetParent(notchTrackRt, false);
            nRt.anchorMin = new Vector2(ratio, 0f);
            nRt.anchorMax = new Vector2(ratio, 1f);
            nRt.pivot = new Vector2(0.5f, 0.5f);
            nRt.anchoredPosition = Vector2.zero;
            nRt.sizeDelta = new Vector2(3f, 0f);
            var nImg = notch.GetComponent<Image>();
            nImg.color = UIStyleTokens.OutlineEspresso;
            nImg.raycastTarget = false;
        }

        // 5 rounded 9-slice rows matching ScoutWell / card frame style
        starMilestoneRows.Clear();
        for (int i = 0; i < StarMilestoneManager.Perks.Length; i++) {
            StarMilestonePerk perk = StarMilestoneManager.Perks[i];
            var row = MakeSlicedImage($"PerkRow_{perk.requiredStars}", card.transform, cardFrameSprite, new Color32(0xE8, 0xD8, 0xB8, 0xFF));
            var rowRt = row.rectTransform;
            rowRt.anchorMin = new Vector2(0.5f, 1f);
            rowRt.anchorMax = new Vector2(0.5f, 1f);
            rowRt.anchoredPosition = new Vector2(0f, -138f - i * 82f);
            rowRt.sizeDelta = new Vector2(660f, 70f);

            var badge = MakeSlicedImage("StarBadge", row.transform, pillSprite, UIStyleTokens.WoodHeader);
            var badgeRt = badge.rectTransform;
            badgeRt.anchorMin = new Vector2(0f, 0.5f);
            badgeRt.anchorMax = new Vector2(0f, 0.5f);
            badgeRt.anchoredPosition = new Vector2(60f, 0f);
            badgeRt.sizeDelta = new Vector2(96f, 42f);

            if (starFilledSprite != null) {
                var badgeStar = CreateIcon("StarIcon", badge.transform, starFilledSprite, new Vector2(-24f, 0f), new Vector2(24f, 24f));
                badgeStar.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                badgeStar.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                var badgeTxt = CreateRuntimeTMP("Req", badge.transform, hFont, headingMat, $"{perk.requiredStars}", 22f, UIStyleTokens.CtaWhiteText, TextAlignmentOptions.Center);
                badgeTxt.rectTransform.anchorMin = Vector2.zero;
                badgeTxt.rectTransform.anchorMax = Vector2.one;
                badgeTxt.rectTransform.offsetMin = new Vector2(30f, 1f);
                badgeTxt.rectTransform.offsetMax = new Vector2(-8f, -1f);
            } else {
                var badgeTxt = CreateRuntimeTMP("Req", badge.transform, hFont, headingMat, $"{perk.requiredStars}", 22f, UIStyleTokens.CtaWhiteText, TextAlignmentOptions.Center);
                StretchFull(badgeTxt.rectTransform);
            }

            var titleTmp = CreateRuntimeTMP("PerkTitle", row.transform, hFont, null, perk.shortLabel, 21f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Left);
            titleTmp.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            titleTmp.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleTmp.rectTransform.offsetMin = new Vector2(122f, 0f);
            titleTmp.rectTransform.offsetMax = new Vector2(-150f, -6f);

            var descTmp = CreateRuntimeTMP("PerkDesc", row.transform, bFont, parchmentMat, perk.description, 14f, UIStyleTokens.InkMuted, TextAlignmentOptions.Left);
            descTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
            descTmp.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            descTmp.rectTransform.offsetMin = new Vector2(122f, 6f);
            descTmp.rectTransform.offsetMax = new Vector2(-150f, 0f);
            descTmp.enableAutoSizing = true;
            descTmp.fontSizeMin = 11f;
            descTmp.fontSizeMax = 14f;

            var statusIcon = CreateIcon("StatusIcon", row.transform, lockIconSprite, Vector2.zero, new Vector2(28f, 28f));
            statusIcon.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            statusIcon.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            statusIcon.rectTransform.anchoredPosition = new Vector2(-118f, 0f);

            var statusTxt = CreateRuntimeTMP("Status", row.transform, hFont, null, "LOCKED", 17f, UIStyleTokens.InkMuted, TextAlignmentOptions.Left);
            statusTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            statusTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
            statusTxt.rectTransform.offsetMin = new Vector2(-98f, 0f);
            statusTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);

            starMilestoneRows.Add((row, badge, statusIcon, statusTxt));
        }

        starMilestonesPopup = overlay;
        overlay.SetActive(false);
    }

    private void RefreshStarMilestonesPopup() {
        if (profileManager == null || starMilestonesPopup == null) return;
        int total = profileManager.TotalStars;
        int max = profileManager.MaxPossibleStars;
        if (starPopupHeaderText != null) {
            starPopupHeaderText.text = $"STAR MILESTONES  {total} / {max}";
        }
        if (starPopupProgressFill != null) {
            float ratio = max > 0 ? Mathf.Clamp01((float)total / max) : 0f;
            if (starPopupProgressFill.sprite != null) {
                starPopupProgressFill.fillAmount = ratio;
            } else {
                var fillRt = starPopupProgressFill.rectTransform;
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = new Vector2(ratio, 1f);
            }
        }
        for (int i = 0; i < starMilestoneRows.Count && i < StarMilestoneManager.Perks.Length; i++) {
            bool unlocked = total >= StarMilestoneManager.Perks[i].requiredStars;
            var (rowBg, badgeBg, statusIcon, statusTxt) = starMilestoneRows[i];
            if (rowBg != null) rowBg.color = unlocked ? new Color32(0xDD, 0xF2, 0xD2, 0xFF) : new Color32(0xE8, 0xD8, 0xB8, 0xFF);
            if (badgeBg != null) badgeBg.color = unlocked ? UIStyleTokens.CtaGreen : UIStyleTokens.WoodHeader;
            if (statusIcon != null) {
                Sprite s = unlocked ? checkIconSprite : lockIconSprite;
                statusIcon.sprite = s;
                statusIcon.gameObject.SetActive(s != null);
            }
            if (statusTxt != null) {
                statusTxt.text = unlocked ? "DONE" : $"{StarMilestoneManager.Perks[i].requiredStars - total} LEFT";
                statusTxt.color = unlocked ? UIStyleTokens.DeltaGreen : UIStyleTokens.InkMuted;
            }
        }
    }

    private void EnsureNextUnlockTeaser() {
        if (nextUnlockTeaserObj != null || menuPanel == null) return;
        TMP_FontAsset hFont = headingFont != null ? headingFont : (totalStarsText != null ? totalStarsText.font : TMP_Settings.defaultFontAsset);

        // Rounded parchment capsule pill matching Gold/Stars pills; shifted up to stay clear of the bottom AdMob 320x50 banner on wide/notched screens.
        var pill = MakeSlicedImage("NextUnlockTeaser", menuPanel.transform, pillSprite, Color.white);
        var rt = pill.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -328f);
        rt.sizeDelta = new Vector2(376f, 48f);

        nextUnlockTeaserIcon = CreateIcon("TeaserIcon", pill.transform, starFilledSprite, new Vector2(28f, 0f), new Vector2(32f, 32f));
        nextUnlockTeaserIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        nextUnlockTeaserIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);

        nextUnlockTeaserText = CreateRuntimeTMP("TeaserText", pill.transform, hFont, null, "", 17f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Center);
        nextUnlockTeaserText.rectTransform.anchorMin = Vector2.zero;
        nextUnlockTeaserText.rectTransform.anchorMax = Vector2.one;
        nextUnlockTeaserText.rectTransform.offsetMin = new Vector2(50f, 2f);
        nextUnlockTeaserText.rectTransform.offsetMax = new Vector2(-16f, -2f);
        nextUnlockTeaserText.textWrappingMode = TextWrappingModes.NoWrap;
        nextUnlockTeaserText.enableAutoSizing = true;
        nextUnlockTeaserText.fontSizeMin = 12f;
        nextUnlockTeaserText.fontSizeMax = 17f;
        nextUnlockTeaserObj = pill.gameObject;
    }

    private void RefreshNextUnlockTeaser() {
        if (profileManager == null) return;
        EnsureNextUnlockTeaser();
        if (nextUnlockTeaserObj == null) return;

        NextUnlockTeaserInfo teaser = profileManager.GetNextUnlockTeaser(selectedWave);
        nextUnlockTeaserText.text = teaser.label;

        if (nextUnlockTeaserIcon != null) {
            if (teaser.isTroop && teaser.icon != null) {
                nextUnlockTeaserIcon.gameObject.SetActive(true);
                nextUnlockTeaserIcon.sprite = teaser.icon;
                // Softened slate-brown silhouette so locked troop shape stays readable (UI-14).
                nextUnlockTeaserIcon.color = new Color32(0x4A, 0x42, 0x3A, 0xF5);
                nextUnlockTeaserText.rectTransform.offsetMin = new Vector2(50f, 2f);
            } else if (starFilledSprite != null) {
                nextUnlockTeaserIcon.gameObject.SetActive(true);
                nextUnlockTeaserIcon.sprite = starFilledSprite;
                nextUnlockTeaserIcon.color = Color.white;
                nextUnlockTeaserText.rectTransform.offsetMin = new Vector2(50f, 2f);
            } else {
                nextUnlockTeaserIcon.gameObject.SetActive(false);
                nextUnlockTeaserText.rectTransform.offsetMin = new Vector2(16f, 2f);
            }
        }
        UpdateNextUnlockTeaserVisibility();
    }

    private Image MakeSlicedImage(string name, Transform parent, Sprite sprite, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Image CreateIcon(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI CreateRuntimeTMP(string name, Transform parent, TMP_FontAsset font, Material sharedMat, string text, float size, Color color, TextAlignmentOptions align) {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        if (sharedMat != null) tmp.fontSharedMaterial = sharedMat;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void StretchFull(RectTransform rt) {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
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
        if (selectedWaveText != null) {
            selectedWaveText.text = $"WAVE {selectedWave}";
            selectedWaveText.ForceMeshUpdate(true);
            if (selectedWaveText.transform.parent is RectTransform titleRowRt) {
                LayoutRebuilder.ForceRebuildLayoutImmediate(titleRowRt);
            }
        }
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
        RefreshNextUnlockTeaser();
        if (starMilestonesPopup != null && starMilestonesPopup.activeSelf) {
            RefreshStarMilestonesPopup();
        }
        if (gameManager == null || gameManager.CurrentState == GameState.MainMenu) {
            EventBus.Publish(new ChapterThemeChangedEvent { chapterIndex = chapter });
        }

        if (removeAdsButton != null && monetizationManager != null) {
            bool purchased = monetizationManager.IsRemoveAdsPurchased;
            removeAdsButton.gameObject.SetActive(!purchased);
            removeAdsButton.interactable = !purchased;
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

        // Counters are always visible (no ??? lock gate per fix brief A3.2).
        const bool showCounter = true;
        WaveData data = waveManager != null ? waveManager.GetWaveData(selectedWave) : null;
        if (scoutReportText != null) {
            scoutReportText.textWrappingMode = TextWrappingModes.Normal;
            scoutReportText.overflowMode = TextOverflowModes.Overflow;
            scoutReportText.text = data != null ? CampaignBalance.BuildScoutWellCaption(data, isBossWave) : string.Empty;
        }

        RefreshVisualScoutRows(data, showCounter);
        RefreshBossShieldScoutRow(isBossWave);
    }

    private void RefreshBossShieldScoutRow(bool isBossWave) {
        if (!isBossWave || selectedWave < 10) {
            if (bossShieldScoutObj != null) bossShieldScoutObj.SetActive(false);
            return;
        }
        var phases = CampaignBalance.GetBossShieldPhases(selectedWave);
        if (phases == null || phases.Length == 0) {
            if (bossShieldScoutObj != null) bossShieldScoutObj.SetActive(false);
            return;
        }
        EnsureBossShieldScoutPanel();
        if (bossShieldScoutObj == null || bossShieldScoutRoot == null) return;

        for (int i = bossShieldScoutRoot.childCount - 1; i >= 0; i--) {
            Destroy(bossShieldScoutRoot.GetChild(i).gameObject);
        }

        TMP_FontAsset hFont = headingFont != null ? headingFont : TMP_Settings.defaultFontAsset;
        for (int p = 0; p < phases.Length; p++) {
            var phase = phases[p];
            var rowGo = new GameObject($"ShieldPhase_{p}", typeof(RectTransform));
            rowGo.layer = bossShieldScoutRoot.gameObject.layer;
            var rRt = rowGo.GetComponent<RectTransform>();
            rRt.SetParent(bossShieldScoutRoot, false);
            rRt.sizeDelta = new Vector2(276f, 44f);

            var pct = CreateRuntimeTMP("Pct", rowGo.transform, hFont, null, $"{Mathf.RoundToInt(phase.thresholdRatio * 100f)}%", 15f, UIStyleTokens.InkMuted, TextAlignmentOptions.Left);
            pct.rectTransform.anchorMin = new Vector2(0f, 0f);
            pct.rectTransform.anchorMax = new Vector2(0f, 1f);
            pct.rectTransform.pivot = new Vector2(0f, 0.5f);
            pct.rectTransform.anchoredPosition = new Vector2(4f, 0f);
            pct.rectTransform.sizeDelta = new Vector2(44f, 0f);

            if (damageTypeBadgePrefab != null) {
                var badge = Instantiate(damageTypeBadgePrefab, rowGo.transform);
                var bRt = badge.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0.5f);
                bRt.anchorMax = new Vector2(0f, 0.5f);
                bRt.pivot = new Vector2(0f, 0.5f);
                bRt.anchoredPosition = new Vector2(46f, 0f);
                bRt.sizeDelta = new Vector2(114f, 32f);
                badge.SetDamageType(phase.breakType, iconOnly: false);
            }

            float px = 166f;
            int shownTroops = 0;
            int totalMatches = 0;
            if (profileManager != null) {
                var sorted = profileManager.GetTroopsSortedByUnlockOrder();
                foreach (var td in sorted) {
                    if (td == null || td.DamageType != phase.breakType || !profileManager.IsTroopUnlocked(td.TroopName) || td.TroopIcon == null) continue;
                    totalMatches++;
                    if (shownTroops >= 3) continue;
                    var img = CreateIcon($"T_{td.TroopName}", rowGo.transform, td.TroopIcon, Vector2.zero, new Vector2(34f, 34f));
                    img.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    img.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    img.rectTransform.pivot = new Vector2(0f, 0.5f);
                    img.rectTransform.anchoredPosition = new Vector2(px, 0f);
                    px += 35f;
                    shownTroops++;
                }
                if (totalMatches > shownTroops) {
                    var more = CreateRuntimeTMP("More", rowGo.transform, hFont, null, $"+{totalMatches - shownTroops}", 13f, UIStyleTokens.InkMuted, TextAlignmentOptions.Left);
                    more.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    more.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    more.rectTransform.pivot = new Vector2(0f, 0.5f);
                    more.rectTransform.anchoredPosition = new Vector2(px + 2f, 0f);
                    more.rectTransform.sizeDelta = new Vector2(30f, 24f);
                }
            }
        }
        bossShieldScoutObj.SetActive(true);
    }

    private void EnsureBossShieldScoutPanel() {
        if (bossShieldScoutObj != null || menuPanel == null) return;
        TMP_FontAsset hFont = headingFont != null ? headingFont : TMP_Settings.defaultFontAsset;
        var card = MakeSlicedImage("BossShieldScoutCard", menuPanel.transform, cardFrameSprite, new Color(0.94f, 0.89f, 0.78f, 1f));
        var rt = card.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        // Align consistently with a 24px gutter right of WaveSelectorCard (half-width 360 + 24 + half 152 = 536) (UI-10).
        rt.anchoredPosition = new Vector2(536f, 44f);
        rt.sizeDelta = new Vector2(304f, 158f);

        var title = CreateRuntimeTMP("Title", card.transform, hFont, null, "BOSS SHIELDS (ORDER)", 16f, new Color32(0x8F, 0x1D, 0x17, 0xFF), TextAlignmentOptions.Center);
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(0f, -22f);
        title.rectTransform.sizeDelta = new Vector2(-16f, 26f);

        var divGo = new GameObject("Divider", typeof(RectTransform), typeof(Image));
        divGo.layer = menuPanel.layer;
        var dRt = divGo.GetComponent<RectTransform>();
        dRt.SetParent(card.transform, false);
        dRt.anchorMin = new Vector2(0f, 1f);
        dRt.anchorMax = new Vector2(1f, 1f);
        dRt.anchoredPosition = new Vector2(0f, -38f);
        dRt.sizeDelta = new Vector2(-28f, 2f);
        var dImg = divGo.GetComponent<Image>();
        dImg.color = new Color32(0x5E, 0x45, 0x33, 0x55);
        dImg.raycastTarget = false;

        var rootGo = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup));
        rootGo.layer = menuPanel.layer;
        var vRt = rootGo.GetComponent<RectTransform>();
        vRt.SetParent(card.transform, false);
        vRt.anchorMin = Vector2.zero;
        vRt.anchorMax = Vector2.one;
        vRt.offsetMin = new Vector2(12f, 12f);
        vRt.offsetMax = new Vector2(-12f, -40f);
        var vlg = rootGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 6f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = false;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = false;
        vlg.childForceExpandHeight = false;

        bossShieldScoutObj = card.gameObject;
        bossShieldScoutRoot = rootGo.transform;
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
                // Toggle pill backing sibling if added by UI-09 setup
                var pill = foeCountTexts[i].transform.parent != null ? foeCountTexts[i].transform.parent.Find($"CountPill_{i}") : null;
                if (pill != null) pill.gameObject.SetActive(has);
            }
        }
        // Show "+N" overflow chip when wave has >3 distinct enemy types (UI-09).
        if (foeThumbImages.Length > 0 && foeThumbImages[0] != null) {
            Transform scoutWell = foeThumbImages[0].transform.parent;
            if (scoutWell != null) {
                int extraTypes = order.Count - foeThumbImages.Length;
                Transform moreChip = scoutWell.Find("FoeMoreChip");
                if (extraTypes > 0) {
                    if (moreChip == null) {
                        TMP_FontAsset hFont = headingFont != null ? headingFont : TMP_Settings.defaultFontAsset;
                        var chipGo = new GameObject("FoeMoreChip", typeof(RectTransform), typeof(Image));
                        chipGo.layer = scoutWell.gameObject.layer;
                        var cRt = chipGo.GetComponent<RectTransform>();
                        cRt.SetParent(scoutWell, false);
                        cRt.anchorMin = new Vector2(0.5f, 0.5f);
                        cRt.anchorMax = new Vector2(0.5f, 0.5f);
                        cRt.anchoredPosition = new Vector2(-46f, 22f);
                        cRt.sizeDelta = new Vector2(32f, 22f);
                        var cImg = chipGo.GetComponent<Image>();
                        cImg.sprite = pillSprite;
                        cImg.type = pillSprite != null && pillSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                        cImg.pixelsPerUnitMultiplier = 2.4f;
                        cImg.color = UIStyleTokens.OutlineEspresso;
                        cImg.raycastTarget = false;
                        var mTmp = CreateRuntimeTMP("Txt", chipGo.transform, hFont, null, $"+{extraTypes}", 13f, UIStyleTokens.HeaderTextGold, TextAlignmentOptions.Center);
                        StretchFull(mTmp.rectTransform);
                        moreChip = chipGo.transform;
                    } else {
                        var mTmp = moreChip.GetComponentInChildren<TextMeshProUGUI>();
                        if (mTmp != null) mTmp.text = $"+{extraTypes}";
                    }
                    moreChip.gameObject.SetActive(true);
                } else if (moreChip != null) {
                    moreChip.gameObject.SetActive(false);
                }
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
        if (counterDamageBadge != null) {
            counterDamageBadge.gameObject.SetActive(true);
            counterDamageBadge.SetDamageType(s.recommendedDamage, iconOnly: false);
            if (counterDamageIcon != null) counterDamageIcon.gameObject.SetActive(false);
        } else if (counterDamageIcon != null) {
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
