using System.Collections;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameEndUI : MonoBehaviour {
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private GameObject defeatPanel;

    [Header("Dependencies")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private UpgradeShopUI upgradeShopUI;
    [SerializeField] private BattleStatsTracker statsTracker;
    [SerializeField] private WaveManager waveManager;

    [Header("Victory Controls")]
    [SerializeField] private TextMeshProUGUI victorySummaryText;
    [SerializeField] private TextMeshProUGUI victoryHeroGoldText;
    [SerializeField] private TextMeshProUGUI victoryBonusChipsText;
    [SerializeField] private GameObject unlockSpotlightCard;
    [SerializeField] private Image unlockSpotlightPortrait;
    [SerializeField] private TextMeshProUGUI unlockSpotlightText;
    [SerializeField] private Button nextWaveButton;
    [SerializeField] private Button doubleGoldAdButton;
    [SerializeField] private TextMeshProUGUI doubleGoldButtonText;
    [SerializeField] private Button victoryShopButton;
    [SerializeField] private GameObject victoryArmoryBadge;
    [SerializeField] private Button victoryMenuButton;
    [SerializeField] private Image[] victoryStarImages = new Image[0];
    [SerializeField] private Sprite starFilledSprite;
    [SerializeField] private Sprite starEmptySprite;
    [SerializeField] private TextMeshProUGUI victoryStatsText;
    [SerializeField] private TextMeshProUGUI[] victoryStatValues = new TextMeshProUGUI[0]; // 0=Slain 1=Deployed 2=Lost 3=Time

    [Header("Shared Hearthwood Style Assets")]
    [SerializeField] private Sprite headerRibbonSprite;
    [SerializeField] private Sprite cardFrameSprite;
    [SerializeField] private Sprite pillSprite;
    [SerializeField] private TMP_FontAsset headingFont;
    [SerializeField] private Material headingMat;
    [SerializeField] private TMP_FontAsset bodyFont;
    [SerializeField] private Material parchmentMat;

    [Header("Defeat Controls")]
    [SerializeField] private TextMeshProUGUI defeatSummaryText;
    [SerializeField] private Image defeatCounterIcon;
    [SerializeField] private DamageTypeBadgeUI defeatCounterBadge;
    [SerializeField] private TextMeshProUGUI defeatTipText;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;
    [SerializeField] private Sprite bluntIconSprite;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button defeatShopButton;
    [SerializeField] private GameObject defeatArmoryGlow;
    [SerializeField] private Button defeatMenuButton;
    [SerializeField] private TextMeshProUGUI defeatStatsText;
    [SerializeField] private TextMeshProUGUI[] defeatStatValues = new TextMeshProUGUI[0];

    private WaveRewardResult latestReward;
    private int doubledBonusGold;
    private string recommendedCounterTroop;
    private Coroutine starRoutine;
    private GameObject starPerkBannerObj;
    private TextMeshProUGUI starPerkBannerText;
    private GameObject victoryTeaserObj;
    private Image victoryTeaserIcon;
    private TextMeshProUGUI victoryTeaserText;
    private GameObject defeatNearMissObj;
    private TextMeshProUGUI defeatNearMissText;

    private void Awake() {
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (defeatPanel != null) defeatPanel.SetActive(false);

        if (nextWaveButton != null) nextWaveButton.onClick.AddListener(OnNextWaveClicked);
        if (doubleGoldAdButton != null) doubleGoldAdButton.onClick.AddListener(OnDoubleGoldAdClicked);
        if (victoryShopButton != null) victoryShopButton.onClick.AddListener(OnVictoryShopClicked);
        if (victoryMenuButton != null) victoryMenuButton.onClick.AddListener(OnMenuClicked);

        if (retryButton != null) retryButton.onClick.AddListener(OnRetryClicked);
        if (defeatShopButton != null) defeatShopButton.onClick.AddListener(OnDefeatShopClicked);
        if (defeatMenuButton != null) defeatMenuButton.onClick.AddListener(OnMenuClicked);
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChange);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChange);
    }

    private void HandleGameStateChange(GameStateChangedEvent stateChangedEvent) {
        if (stateChangedEvent.state == GameState.WaveWin) {
            if (defeatPanel != null) defeatPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(true);
            HapticsHelper.VictoryDoublePulse();
            PopulateVictory();
        } else if (stateChangedEvent.state == GameState.WaveLost) {
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (defeatPanel != null) defeatPanel.SetActive(true);
            HapticsHelper.MediumImpact();
            PopulateDefeat();
        } else {
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (defeatPanel != null) defeatPanel.SetActive(false);
        }
    }

    private void PopulateVictory() {
        latestReward = gameManager != null ? gameManager.LastWaveReward : default;
        doubledBonusGold = 0;
        RenderVictorySummary();
        PopulateStatsChips(victoryStatValues, victoryStatsText);

        if (victoryArmoryBadge != null) {
            victoryArmoryBadge.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
        }
        if (nextWaveButton != null) {
            nextWaveButton.gameObject.SetActive(latestReward.waveNumber < PlayerProfileManager.TotalCampaignWaves);
        }
        RefreshVictoryPerkAndTeaser();
        RefreshDoubleGoldButton();
        PlayStarReveal(latestReward.stars);
        if (!string.IsNullOrEmpty(latestReward.newlyUnlockedTroopName) ||
            !string.IsNullOrEmpty(latestReward.newlyUnlockedPerkLabel)) {
            EventBus.Publish(new UnlockFanfareEvent());
        }
    }

    private void RefreshVictoryPerkAndTeaser() {
        bool hasPerk = !string.IsNullOrEmpty(latestReward.newlyUnlockedPerkLabel);
        if (hasPerk) EnsureVictoryPerkBanner();
        if (starPerkBannerObj != null) {
            starPerkBannerObj.SetActive(hasPerk);
            if (hasPerk && starPerkBannerText != null) {
                starPerkBannerText.text = $"STAR PERK UNLOCKED: {latestReward.newlyUnlockedPerkLabel.ToUpperInvariant()}!";
            }
        }

        if (profileManager == null || victoryPanel == null) return;
        EnsureVictoryTeaser();
        if (victoryTeaserObj == null) return;

        bool hasTroopUnlock = !string.IsNullOrEmpty(latestReward.newlyUnlockedTroopName);
        int nextWave = Mathf.Clamp(latestReward.waveNumber + 1, 1, PlayerProfileManager.TotalCampaignWaves);
        NextUnlockTeaserInfo teaser = profileManager.GetNextUnlockTeaser(nextWave);
        victoryTeaserText.text = teaser.label;

        var rt = victoryTeaserObj.GetComponent<RectTransform>();
        if (rt != null) {
            // Keep VictoryNextUnlockTeaser cleanly INSIDE VictoryPanel at all times — zero AdBannerBar overlap (UI-39)!
            rt.anchoredPosition = hasTroopUnlock ? new Vector2(0f, -33f) : new Vector2(0f, 10f);
            rt.sizeDelta = hasTroopUnlock ? new Vector2(428f, 40f) : new Vector2(440f, 48f);
        }

        if (victoryTeaserIcon != null) {
            if (teaser.isTroop && teaser.icon != null) {
                victoryTeaserIcon.gameObject.SetActive(true);
                victoryTeaserIcon.sprite = teaser.icon;
                // Softened slate-brown silhouette so locked troop shape stays readable (UI-14).
                victoryTeaserIcon.color = new Color32(0x4A, 0x42, 0x3A, 0xF5);
                victoryTeaserText.rectTransform.offsetMin = new Vector2(54f, 2f);
            } else if (starFilledSprite != null) {
                victoryTeaserIcon.gameObject.SetActive(true);
                victoryTeaserIcon.sprite = starFilledSprite;
                victoryTeaserIcon.color = Color.white;
                victoryTeaserText.rectTransform.offsetMin = new Vector2(54f, 2f);
            } else {
                victoryTeaserIcon.gameObject.SetActive(false);
                victoryTeaserText.rectTransform.offsetMin = new Vector2(16f, 2f);
            }
        }
        victoryTeaserObj.SetActive(true);
    }

    private void EnsureVictoryPerkBanner() {
        if (starPerkBannerObj != null || victoryPanel == null) return;
        TMP_FontAsset hFont = headingFont != null ? headingFont : (victorySummaryText != null ? victorySummaryText.font : TMP_Settings.defaultFontAsset);
        var banner = MakeEndSliced("StarPerkUnlockedBanner", victoryPanel.transform, headerRibbonSprite, Color.white);
        var rt = banner.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        // Tuck StarPerkUnlockedBanner cleanly INSIDE VictoryPanel below stars — zero top-edge clip on 21:9 + notch (UI-39)!
        rt.anchoredPosition = new Vector2(0f, -136f);
        rt.sizeDelta = new Vector2(560f, 38f);

        starPerkBannerText = CreateEndTMP("Text", banner.transform, hFont, headingMat, "", 18f, UIStyleTokens.HeaderTextGold, TextAlignmentOptions.Center);
        starPerkBannerText.rectTransform.anchorMin = Vector2.zero;
        starPerkBannerText.rectTransform.anchorMax = Vector2.one;
        starPerkBannerText.rectTransform.offsetMin = new Vector2(36f, 2f);
        starPerkBannerText.rectTransform.offsetMax = new Vector2(-36f, -2f);
        starPerkBannerText.textWrappingMode = TextWrappingModes.NoWrap;
        starPerkBannerText.enableAutoSizing = true;
        starPerkBannerText.fontSizeMin = 12f;
        starPerkBannerText.fontSizeMax = 18f;
        starPerkBannerObj = banner.gameObject;
    }

    private void EnsureVictoryTeaser() {
        if (victoryTeaserObj != null || victoryPanel == null) return;
        TMP_FontAsset hFont = headingFont != null ? headingFont : (victorySummaryText != null ? victorySummaryText.font : TMP_Settings.defaultFontAsset);
        var pill = MakeEndSliced("VictoryNextUnlockTeaser", victoryPanel.transform, pillSprite, Color.white);
        var rt = pill.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -12f);
        rt.sizeDelta = new Vector2(440f, 58f);

        var iconGo = new GameObject("TeaserIcon", typeof(RectTransform), typeof(Image));
        iconGo.layer = victoryPanel.layer;
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.SetParent(pill.transform, false);
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(30f, 0f);
        iconRt.sizeDelta = new Vector2(34f, 34f);
        victoryTeaserIcon = iconGo.GetComponent<Image>();
        victoryTeaserIcon.preserveAspect = true;
        victoryTeaserIcon.raycastTarget = false;

        victoryTeaserText = CreateEndTMP("Text", pill.transform, hFont, null, "", 17f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Center);
        victoryTeaserText.rectTransform.anchorMin = Vector2.zero;
        victoryTeaserText.rectTransform.anchorMax = Vector2.one;
        victoryTeaserText.rectTransform.offsetMin = new Vector2(54f, 2f);
        victoryTeaserText.rectTransform.offsetMax = new Vector2(-16f, -2f);
        victoryTeaserText.textWrappingMode = TextWrappingModes.NoWrap;
        victoryTeaserText.enableAutoSizing = true;
        victoryTeaserText.fontSizeMin = 12f;
        victoryTeaserText.fontSizeMax = 17f;
        victoryTeaserObj = pill.gameObject;
    }

    private void EnsureDefeatNearMissReadout() {
        if (defeatNearMissObj != null || defeatPanel == null) return;
        TMP_FontAsset bFont = bodyFont != null ? bodyFont : (defeatSummaryText != null ? defeatSummaryText.font : TMP_Settings.defaultFontAsset);
        // Parchment well matching FOES / COUNTER ScoutWell style.
        var well = MakeEndSliced("NearMissReadout", defeatPanel.transform, cardFrameSprite, new Color(0.94f, 0.89f, 0.78f, 1f));
        var rt = well.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, 166f);
        rt.sizeDelta = new Vector2(460f, 48f);

        defeatNearMissText = CreateEndTMP("Text", well.transform, bFont, parchmentMat, "", 20f, new Color32(0xA4, 0x28, 0x20, 0xFF), TextAlignmentOptions.Center);
        defeatNearMissText.rectTransform.anchorMin = Vector2.zero;
        defeatNearMissText.rectTransform.anchorMax = Vector2.one;
        defeatNearMissText.rectTransform.offsetMin = new Vector2(18f, 4f);
        defeatNearMissText.rectTransform.offsetMax = new Vector2(-18f, -4f);
        defeatNearMissObj = well.gameObject;
    }

    private static Image MakeEndSliced(string name, Transform parent, Sprite sprite, Color color) {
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

    private static TextMeshProUGUI CreateEndTMP(string name, Transform parent, TMP_FontAsset font, Material sharedMat, string text, float size, Color color, TextAlignmentOptions align) {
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

    private void RenderVictorySummary() {
        int totalGold = latestReward.goldEarned + doubledBonusGold;
        if (victoryHeroGoldText != null) {
            victoryHeroGoldText.text = $"+{totalGold}";
        }
        if (victoryBonusChipsText != null) {
            string chips = string.Empty;
            if (latestReward.isFirstClear) chips += "<color=#1E7A28>FIRST CLEAR +50%</color>   ";
            if (latestReward.starBonusGold > 0) chips += $"<color=#9C6006>{latestReward.stars}-STAR +{latestReward.starBonusGold}</color>   ";
            if (doubledBonusGold > 0) chips += "<color=#A8550A>2x BONUS!</color>";
            if (string.IsNullOrEmpty(chips) && latestReward.waveNumber >= PlayerProfileManager.TotalCampaignWaves) {
                chips = "<color=#9C6006>ALL 40 WAVES CONQUERED!</color>";
            }
            string trimmedChips = chips.Trim();
            victoryBonusChipsText.text = trimmedChips;
            // Center gold/summary slightly lower when bonus row is empty so card doesn't show a bare lower void (UI-40)
            bool hasChips = !string.IsNullOrEmpty(trimmedChips);
            victoryBonusChipsText.gameObject.SetActive(hasChips);
            if (victorySummaryText != null) {
                var srt = victorySummaryText.rectTransform;
                // Anchor is top-center (0.5, 1), so negative Y sits below the top border of VictorySummaryCard.
                srt.anchoredPosition = new Vector2(srt.anchoredPosition.x, hasChips ? -22f : -30f);
            }
            if (victoryHeroGoldText != null && victoryHeroGoldText.transform.parent != null) {
                var hrt = victoryHeroGoldText.rectTransform;
                float goldY = hasChips ? 0f : -14f;
                hrt.anchoredPosition = new Vector2(hrt.anchoredPosition.x, goldY);
                var coinTr = victoryHeroGoldText.transform.parent.Find("RewardCoin") as RectTransform;
                if (coinTr != null) {
                    coinTr.anchoredPosition = new Vector2(coinTr.anchoredPosition.x, goldY);
                }
            }
        }

        if (victorySummaryText != null) {
            victorySummaryText.text = $"WAVE {latestReward.waveNumber} CLEARED!";
        }

        bool hasUnlock = !string.IsNullOrEmpty(latestReward.newlyUnlockedTroopName);
        if (unlockSpotlightCard != null) {
            unlockSpotlightCard.SetActive(hasUnlock);
            if (hasUnlock) {
                if (unlockSpotlightText != null) {
                    unlockSpotlightText.text = $"NEW TROOP: {TroopDisplay.FormatName(latestReward.newlyUnlockedTroopName).ToUpperInvariant()}!";
                    unlockSpotlightText.ForceMeshUpdate(true);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(unlockSpotlightText.rectTransform);
                }
                if (unlockSpotlightCard.transform is RectTransform spotRt) {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(spotRt);
                }
                if (unlockSpotlightPortrait != null && profileManager != null) {
                    foreach (TroopData td in profileManager.AllAvailableTroops) {
                        if (td != null && td.TroopName == latestReward.newlyUnlockedTroopName) {
                            unlockSpotlightPortrait.sprite = td.TroopIcon;
                            unlockSpotlightPortrait.preserveAspect = true;
                            break;
                        }
                    }
                }
            }
        }
    }

    private void PopulateDefeat() {
        latestReward = gameManager != null ? gameManager.LastWaveReward : default;
        recommendedCounterTroop = null;

        WaveData waveData = waveManager != null ? waveManager.GetWaveData(latestReward.waveNumber) : null;
        DamageType recommended = DamageType.Slashing;
        string tipText;
        bool shieldHeld = gameManager != null && gameManager.LastDefeatShieldActive;
        if (shieldHeld) {
            DamageType reqType = gameManager.LastDefeatShieldType;
            recommended = reqType;
            recommendedCounterTroop = UpgradeShopUI.FindBestRecommendedTroopName(profileManager, reqType);
            tipText = $"The shield held. Bring a <color={CampaignBalance.ShieldBadgeHexColor(reqType)}>{CampaignBalance.ShieldTypeFullName(reqType)}</color> troop.";
        } else if (waveData != null) {
            CampaignBalance.ScoutSummary scout = CampaignBalance.Scout(waveData);
            recommended = scout.recommendedDamage;
            recommendedCounterTroop = UpgradeShopUI.FindBestRecommendedTroopName(profileManager, recommended);
            string troopHint = recommendedCounterTroop != null ? $"Upgrade {TroopDisplay.FormatName(recommendedCounterTroop)}!" : "Upgrade in the Armory!";
            tipText = $"Weak to <color={CampaignBalance.DamageTypeHexColorOnLight(recommended)}>{CampaignBalance.DamageTypeLabel(recommended).ToUpperInvariant()}</color> — {troopHint}";
        } else {
            tipText = "Upgrade warriors in the Armory or counter enemy armor!";
        }

        if (defeatCounterBadge != null) {
            defeatCounterBadge.gameObject.SetActive(true);
            defeatCounterBadge.SetDamageType(recommended, iconOnly: false);
            if (defeatCounterIcon != null) defeatCounterIcon.gameObject.SetActive(false);
        } else if (defeatCounterIcon != null) {
            defeatCounterIcon.sprite = recommended switch {
                DamageType.Blunt => bluntIconSprite,
                DamageType.Slashing => slashIconSprite,
                _ => pierceIconSprite
            };
            defeatCounterIcon.preserveAspect = true;
        }
        if (defeatTipText != null) defeatTipText.text = tipText;
        if (defeatSummaryText != null) {
            defeatSummaryText.text = $"WAVE {latestReward.waveNumber} FAILED  •  +{latestReward.goldEarned}";
            defeatSummaryText.ForceMeshUpdate();
            var coinTr = defeatSummaryText.transform.parent != null
                ? defeatSummaryText.transform.parent.Find("DefeatGoldIcon") as RectTransform
                : null;
            if (coinTr != null) {
                float textW = defeatSummaryText.preferredWidth;
                float y = defeatSummaryText.rectTransform.anchoredPosition.y;
                coinTr.anchoredPosition = new Vector2(textW * 0.5f + 18f, y);
                coinTr.gameObject.SetActive(true);
            }
        }
        EnsureDefeatNearMissReadout();
        if (defeatNearMissObj != null && defeatNearMissText != null) {
            string objName = gameManager != null && !string.IsNullOrEmpty(gameManager.LastDefeatObjectiveName)
                ? gameManager.LastDefeatObjectiveName
                : "Enemy Stronghold";
            float ratio = gameManager != null ? gameManager.LastDefeatObjectiveHpRatio : 0f;
            defeatNearMissText.text = ratio < 0f
                ? objName
                : $"{objName}: {Mathf.Clamp(Mathf.RoundToInt(ratio * 100f), 0, 100)}% HP left";
            defeatNearMissObj.SetActive(true);
        }
        if (defeatArmoryGlow != null) {
            defeatArmoryGlow.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
        }

        PopulateStatsChips(defeatStatValues, defeatStatsText);
    }

    private void PopulateStatsChips(TextMeshProUGUI[] chipValues, TextMeshProUGUI legacyStatsText) {
        if (statsTracker == null) return;
        BattleStats stats = statsTracker.Current;
        if (chipValues != null && chipValues.Length >= 4) {
            if (chipValues[0] != null) chipValues[0].text = stats.enemiesSlain.ToString();
            if (chipValues[1] != null) chipValues[1].text = stats.troopsDeployed.ToString();
            if (chipValues[2] != null) chipValues[2].text = stats.troopsLost.ToString();
            if (chipValues[3] != null) {
                float par = gameManager != null && gameManager.LastWaveParSeconds > 0f
                    ? gameManager.LastWaveParSeconds
                    : CampaignBalance.GetParSeconds(latestReward.waveNumber);
                chipValues[3].textWrappingMode = TextWrappingModes.NoWrap;
                chipValues[3].enableAutoSizing = true;
                chipValues[3].fontSizeMin = 10f;
                chipValues[3].fontSizeMax = 17f;
                chipValues[3].text = $"{stats.FormattedTime} / {CampaignBalance.FormatTime(par)}";
            }
        }
        if (legacyStatsText != null) {
            float par = gameManager != null && gameManager.LastWaveParSeconds > 0f
                ? gameManager.LastWaveParSeconds
                : CampaignBalance.GetParSeconds(latestReward.waveNumber);
            legacyStatsText.text = $"<color=#5E4533>SLAIN</color> <color=#332117>{stats.enemiesSlain}</color>    " +
                                   $"<color=#5E4533>DEPLOYED</color> <color=#332117>{stats.troopsDeployed}</color>    " +
                                   $"<color=#5E4533>LOST</color> <color=#332117>{stats.troopsLost}</color>    " +
                                   $"<color=#5E4533>TIME</color> <color=#332117>{stats.FormattedTime} (PAR {CampaignBalance.FormatTime(par)})</color>";
        }
    }

    private void PlayStarReveal(int stars) {
        if (victoryStarImages == null || victoryStarImages.Length == 0) return;
        for (int i = 0; i < victoryStarImages.Length; i++) {
            if (victoryStarImages[i] == null) continue;
            if (starEmptySprite != null) {
                victoryStarImages[i].sprite = starEmptySprite;
                victoryStarImages[i].color = Color.white;
            } else {
                victoryStarImages[i].color = UIStyleTokens.StarEmpty;
            }
            victoryStarImages[i].transform.localScale = Vector3.one;
        }
        if (starRoutine != null) StopCoroutine(starRoutine);
        if (isActiveAndEnabled) starRoutine = StartCoroutine(StarRevealRoutine(stars));
        else ApplyStarsInstant(stars);
    }

    private void ApplyStarsInstant(int stars) {
        for (int i = 0; i < victoryStarImages.Length; i++) {
            if (victoryStarImages[i] == null) continue;
            bool earned = i < stars;
            if (starFilledSprite != null && starEmptySprite != null) {
                victoryStarImages[i].sprite = earned ? starFilledSprite : starEmptySprite;
                victoryStarImages[i].color = Color.white;
            } else {
                victoryStarImages[i].color = earned ? UIStyleTokens.StarEarned : UIStyleTokens.StarEmpty;
            }
        }
    }

    private IEnumerator StarRevealRoutine(int stars) {
        yield return new WaitForSecondsRealtime(0.20f);
        for (int i = 0; i < victoryStarImages.Length && i < stars; i++) {
            Image star = victoryStarImages[i];
            if (star == null) continue;
            if (starFilledSprite != null) {
                star.sprite = starFilledSprite;
                star.color = Color.white;
            } else {
                star.color = UIStyleTokens.StarEarned;
            }
            EventBus.Publish(new StarAwardedEvent { starIndex = i });

            const float popDuration = 0.22f;
            float t = 0f;
            while (t < popDuration) {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / popDuration);
                float scale = 1f + Mathf.Sin(k * Mathf.PI) * 0.45f;
                star.transform.localScale = Vector3.one * scale;
                yield return null;
            }
            star.transform.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(0.08f);
        }
        starRoutine = null;
    }

    private void RefreshDoubleGoldButton() {
        if (doubleGoldAdButton == null) return;
        bool canDouble = monetizationManager != null && monetizationManager.CanUseRewardedDoubleGold;
        doubleGoldAdButton.interactable = canDouble;
        if (doubleGoldButtonText != null) {
            doubleGoldButtonText.text = canDouble ? $"2x GOLD (+{latestReward.goldEarned})" : "2x CLAIMED";
            doubleGoldButtonText.color = canDouble ? UIStyleTokens.CtaGoldText : UIStyleTokens.CtaWhiteText;
        }
    }

    private void OnDoubleGoldAdClicked() {
        if (monetizationManager == null || profileManager == null || !monetizationManager.CanUseRewardedDoubleGold) return;
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        doubleGoldAdButton.interactable = false;

        monetizationManager.ShowRewardedAd("double_gold", success => {
            if (success && latestReward.goldEarned > 0 && doubledBonusGold == 0) {
                doubledBonusGold = latestReward.goldEarned;
                profileManager.AddGold(doubledBonusGold);
                RenderVictorySummary();
                if (victoryArmoryBadge != null) victoryArmoryBadge.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
            }
            RefreshDoubleGoldButton();
        });
    }

    private void OnNextWaveClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        gameManager?.StartNextWave();
    }

    private void OnRetryClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        gameManager?.RestartWave();
    }

    private void OnVictoryShopClicked() {
        OpenArmoryWithReturn(victoryPanel, GameState.WaveWin, null);
    }

    private void OnDefeatShopClicked() {
        // Smart Armory Nudge: auto-select the recommended counter troop on Defeat!
        OpenArmoryWithReturn(defeatPanel, GameState.WaveLost, recommendedCounterTroop);
    }

    private void OpenArmoryWithReturn(GameObject reopenTarget, GameState expectedState, string preselectTroop) {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        if (reopenTarget != null) reopenTarget.SetActive(false);
        upgradeShopUI?.OpenShop(() => {
            if (reopenTarget != null && (gameManager == null || gameManager.CurrentState == expectedState)) {
                reopenTarget.SetActive(true);
                if (victoryArmoryBadge != null) victoryArmoryBadge.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
                if (defeatArmoryGlow != null) defeatArmoryGlow.SetActive(UpgradeShopUI.HasAnyAffordableAction(profileManager));
            }
        }, preselectTroop);
    }

    private void OnMenuClicked() {
        HapticsHelper.LightImpact();
        EventBus.Publish(new UIClickEvent());
        gameManager?.EnterMainMenu();
    }
}
