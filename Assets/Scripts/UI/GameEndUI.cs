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
    [SerializeField] private Button nextWaveButton;
    [SerializeField] private Button doubleGoldAdButton;
    [SerializeField] private TextMeshProUGUI doubleGoldButtonText;
    [SerializeField] private Button victoryShopButton;
    [SerializeField] private Button victoryMenuButton;
    [SerializeField] private Image[] victoryStarImages = new Image[0];
    [SerializeField] private TextMeshProUGUI victoryStatsText;

    [Header("Defeat Controls")]
    [SerializeField] private TextMeshProUGUI defeatSummaryText;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button defeatShopButton;
    [SerializeField] private Button defeatMenuButton;
    [SerializeField] private TextMeshProUGUI defeatStatsText;

    private static readonly Color StarEarnedColor = new Color(0.96f, 0.74f, 0.16f, 1f);
    private static readonly Color StarEmptyColor = new Color(0.76f, 0.68f, 0.54f, 0.95f);

    private WaveRewardResult latestReward;
    private int doubledBonusGold;
    private Coroutine starRoutine;

    private void Awake() {
        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (defeatPanel != null) defeatPanel.SetActive(false);

        if (nextWaveButton != null) nextWaveButton.onClick.AddListener(OnNextWaveClicked);
        if (doubleGoldAdButton != null) doubleGoldAdButton.onClick.AddListener(OnDoubleGoldAdClicked);
        if (victoryShopButton != null) victoryShopButton.onClick.AddListener(OnShopClicked);
        if (victoryMenuButton != null) victoryMenuButton.onClick.AddListener(OnMenuClicked);

        if (retryButton != null) retryButton.onClick.AddListener(OnRetryClicked);
        if (defeatShopButton != null) defeatShopButton.onClick.AddListener(OnShopClicked);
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
            PopulateVictory();
        } else if (stateChangedEvent.state == GameState.WaveLost) {
            if (victoryPanel != null) victoryPanel.SetActive(false);
            if (defeatPanel != null) defeatPanel.SetActive(true);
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

        if (victoryStatsText != null) victoryStatsText.text = BuildStatsLine();
        if (nextWaveButton != null) {
            nextWaveButton.gameObject.SetActive(latestReward.waveNumber < PlayerProfileManager.TotalCampaignWaves);
        }
        RefreshDoubleGoldButton();
        PlayStarReveal(latestReward.stars);
    }

    private void RenderVictorySummary() {
        if (victorySummaryText == null) return;

        int totalGold = latestReward.goldEarned + doubledBonusGold;
        string bonusTag = latestReward.isFirstClear ? "  <size=80%><color=#217534>(FIRST CLEAR +50%)</color></size>" : string.Empty;
        string doubledTag = doubledBonusGold > 0 ? "  <size=80%><color=#A8550A>(2x BONUS!)</color></size>" : string.Empty;
        string starLine = latestReward.starBonusGold > 0
            ? $"\n<size=85%><color=#9C6006>NEW BEST: {latestReward.stars} STARS  +{latestReward.starBonusGold} BONUS GOLD</color></size>"
            : (latestReward.stars < CampaignBalance.MaxStars && latestReward.stars > 0
                ? "\n<size=80%><color=#6B5038>Protect your citadel better to earn more stars!</color></size>"
                : string.Empty);
        string unlockLine = string.IsNullOrEmpty(latestReward.newlyUnlockedTroopName)
            ? string.Empty
            : $"\n<size=85%><color=#1D608C>NEW TROOP UNLOCKED: {TroopDisplay.FormatName(latestReward.newlyUnlockedTroopName).ToUpperInvariant()}!</color></size>";
        string campaignNote = latestReward.waveNumber >= PlayerProfileManager.TotalCampaignWaves
            ? "\n<size=85%><color=#9C6006>ALL 40 CAMPAIGN WAVES CONQUERED!</color></size>"
            : string.Empty;

        victorySummaryText.text =
            $"<color=#2E1F14>WAVE {latestReward.waveNumber} CLEARED!</color>\n<size=125%><color=#9C6006>+{totalGold} GOLD</color></size>{bonusTag}{doubledTag}{starLine}{unlockLine}{campaignNote}";
    }

    private void PopulateDefeat() {
        latestReward = gameManager != null ? gameManager.LastWaveReward : default;
        if (defeatSummaryText != null) {
            WaveData waveData = waveManager != null ? waveManager.GetWaveData(latestReward.waveNumber) : null;
            string tip;
            if (waveData != null) {
                CampaignBalance.ScoutSummary scout = CampaignBalance.Scout(waveData);
                tip = $"TIP: This wave is weak to <color={CampaignBalance.DamageTypeHexColorOnLight(scout.recommendedDamage)}>" +
                      $"{CampaignBalance.DamageTypeLabel(scout.recommendedDamage).ToUpperInvariant()}</color> damage. Upgrade in the Armory!";
            } else {
                tip = "Upgrade warriors in the Armory or counter enemy armor types!";
            }
            defeatSummaryText.text =
                $"<color=#8C231C>WAVE {latestReward.waveNumber} FAILED</color>\n<size=120%><color=#9C6006>+{latestReward.goldEarned} CONSOLATION GOLD</color></size>\n<size=85%><color=#4A3525>{tip}</color></size>";
        }
        if (defeatStatsText != null) defeatStatsText.text = BuildStatsLine();
    }

    private string BuildStatsLine() {
        if (statsTracker == null) return string.Empty;
        BattleStats stats = statsTracker.Current;
        return $"<color=#6B5038>SLAIN</color> <color=#2E1F14>{stats.enemiesSlain}</color>    <color=#6B5038>DEPLOYED</color> <color=#2E1F14>{stats.troopsDeployed}</color>    " +
               $"<color=#6B5038>LOST</color> <color=#2E1F14>{stats.troopsLost}</color>    <color=#6B5038>TIME</color> <color=#2E1F14>{stats.FormattedTime}</color>";
    }

    private void PlayStarReveal(int stars) {
        if (victoryStarImages == null || victoryStarImages.Length == 0) return;
        for (int i = 0; i < victoryStarImages.Length; i++) {
            if (victoryStarImages[i] == null) continue;
            victoryStarImages[i].color = StarEmptyColor;
            victoryStarImages[i].transform.localScale = Vector3.one;
        }
        if (starRoutine != null) StopCoroutine(starRoutine);
        if (isActiveAndEnabled) starRoutine = StartCoroutine(StarRevealRoutine(stars));
        else ApplyStarsInstant(stars);
    }

    private void ApplyStarsInstant(int stars) {
        for (int i = 0; i < victoryStarImages.Length; i++) {
            if (victoryStarImages[i] != null) victoryStarImages[i].color = i < stars ? StarEarnedColor : StarEmptyColor;
        }
    }

    private IEnumerator StarRevealRoutine(int stars) {
        yield return new WaitForSecondsRealtime(0.25f);
        for (int i = 0; i < victoryStarImages.Length && i < stars; i++) {
            Image star = victoryStarImages[i];
            if (star == null) continue;
            star.color = StarEarnedColor;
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
            doubleGoldButtonText.text = canDouble ? $"2x GOLD (+{latestReward.goldEarned}G Ad)" : "2x GOLD CLAIMED";
        }
    }

    private void OnDoubleGoldAdClicked() {
        if (monetizationManager == null || profileManager == null || !monetizationManager.CanUseRewardedDoubleGold) return;
        EventBus.Publish(new UIClickEvent());
        doubleGoldAdButton.interactable = false;

        monetizationManager.ShowRewardedAd("double_gold", success => {
            if (success && latestReward.goldEarned > 0 && doubledBonusGold == 0) {
                doubledBonusGold = latestReward.goldEarned;
                profileManager.AddGold(doubledBonusGold);
                RenderVictorySummary();
            }
            RefreshDoubleGoldButton();
        });
    }

    private void OnNextWaveClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.StartNextWave();
    }

    private void OnRetryClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.RestartWave();
    }

    private void OnShopClicked() {
        EventBus.Publish(new UIClickEvent());
        GameState expectedState = gameManager != null ? gameManager.CurrentState : GameState.WaveWin;
        GameObject reopenTarget = expectedState == GameState.WaveWin
            ? victoryPanel
            : defeatPanel;
        if (reopenTarget != null) reopenTarget.SetActive(false);

        upgradeShopUI?.OpenShop(() => {
            if (reopenTarget != null && (gameManager == null || gameManager.CurrentState == expectedState)) {
                reopenTarget.SetActive(true);
            }
        });
    }

    private void OnMenuClicked() {
        EventBus.Publish(new UIClickEvent());
        gameManager?.EnterMainMenu();
    }
}
