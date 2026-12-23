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

    [Header("Defeat Controls")]
    [SerializeField] private TextMeshProUGUI defeatSummaryText;
    [SerializeField] private Image defeatCounterIcon;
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
        RefreshDoubleGoldButton();
        PlayStarReveal(latestReward.stars);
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
            victoryBonusChipsText.text = chips.Trim();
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
        if (waveData != null) {
            CampaignBalance.ScoutSummary scout = CampaignBalance.Scout(waveData);
            recommended = scout.recommendedDamage;
            recommendedCounterTroop = UpgradeShopUI.FindBestRecommendedTroopName(profileManager, recommended);
            string troopHint = recommendedCounterTroop != null ? $"Upgrade {TroopDisplay.FormatName(recommendedCounterTroop)}!" : "Upgrade in the Armory!";
            tipText = $"Weak to <color={CampaignBalance.DamageTypeHexColorOnLight(recommended)}>{CampaignBalance.DamageTypeLabel(recommended).ToUpperInvariant()}</color> — {troopHint}";
        } else {
            tipText = "Upgrade warriors in the Armory or counter enemy armor!";
        }

        if (defeatCounterIcon != null) {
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
            if (chipValues[3] != null) chipValues[3].text = stats.FormattedTime;
        }
        if (legacyStatsText != null) {
            legacyStatsText.text = $"<color=#5E4533>SLAIN</color> <color=#332117>{stats.enemiesSlain}</color>    " +
                                   $"<color=#5E4533>DEPLOYED</color> <color=#332117>{stats.troopsDeployed}</color>    " +
                                   $"<color=#5E4533>LOST</color> <color=#332117>{stats.troopsLost}</color>    " +
                                   $"<color=#5E4533>TIME</color> <color=#332117>{stats.FormattedTime}</color>";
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
            EventBus.Publish(new UIClickEvent());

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
