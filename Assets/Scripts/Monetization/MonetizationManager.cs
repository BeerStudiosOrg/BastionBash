using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ethical monetization facade coordinating Ads (Banner, Interstitial, Opt-in Rewarded) and $0.99 Remove Ads IAP.
/// Uses clean interfaces backed by built-in simulated preview flows when external SDK defines (ADMOB_SDK / UNITY_IAP) are not yet installed.
/// </summary>
public class MonetizationManager : MonoBehaviour, IAdService, IIAPService {
    public const string RemoveAdsProductId = "com.siegefront.remove_ads";

    [Header("Dependencies")]
    [SerializeField] private PlayerProfileManager profileManager;

    [Header("Ethical Cadence")]
    [SerializeField] private int wavesPerInterstitial = 3;
    [SerializeField] private float simulatedAdSeconds = 1.5f;

    [Header("Optional UI Preview Elements")]
    [SerializeField] private GameObject bannerBarObject;
    [SerializeField] private GameObject simulatedAdOverlay;
    [SerializeField] private TextMeshProUGUI simulatedAdTitleText;
    [SerializeField] private TextMeshProUGUI simulatedAdCountdownText;
    [SerializeField] private Button simulatedAdSkipButton;

    private int wavesSinceInterstitial;
    private bool rewardedEnergyUsedThisWave;
    private bool rewardedGoldUsedThisVictory;
    private Coroutine activeAdCoroutine;
    private Action<bool> pendingRewardCallback;
    private Action pendingInterstitialCallback;
    private bool hasPausedTimeScaleForAd;
    private float preAdTimeScale = 1f;

    public bool IsBannerVisible => bannerBarObject != null && bannerBarObject.activeSelf && !IsRemoveAdsActive;
    public bool IsAdOverlayActive => simulatedAdOverlay != null && simulatedAdOverlay.activeInHierarchy;
    public bool IsRemoveAdsActive => profileManager != null && profileManager.RemoveAdsPurchased;
    public bool IsRemoveAdsPurchased => IsRemoveAdsActive;
    public string RemoveAdsPriceLabel => "$0.99";
    public bool CanUseRewardedEnergy => !rewardedEnergyUsedThisWave;
    public bool CanUseRewardedDoubleGold => !rewardedGoldUsedThisVictory;

    private void Awake() {
        Initialize(IsRemoveAdsActive);
        if (simulatedAdOverlay != null) simulatedAdOverlay.SetActive(false);
        if (simulatedAdSkipButton != null) {
            simulatedAdSkipButton.onClick.AddListener(CompleteSimulatedAdEarly);
        }
    }

    public void Initialize(bool alreadyPurchased) {
        if (alreadyPurchased) {
            HideBanner();
        }
#if ADMOB_SDK
        // Placeholder hook: MobileAds.Initialize(initStatus => { });
#endif
#if UNITY_IAP
        // Placeholder hook: UnityPurchasing.Initialize(...)
#endif
    }

    public void ResetWaveAdLimits() {
        rewardedEnergyUsedThisWave = false;
        rewardedGoldUsedThisVictory = false;
    }

    public void SetRemoveAds(bool removed) {
        profileManager?.SetRemoveAdsPurchased(removed);
        if (removed) HideBanner();
    }

    public void ShowBanner() {
        if (IsRemoveAdsActive) {
            HideBanner();
            return;
        }
        if (bannerBarObject != null) bannerBarObject.SetActive(true);
    }

    public void HideBanner() {
        if (bannerBarObject != null) bannerBarObject.SetActive(false);
    }

    public bool ShouldShowInterstitialAfterWave(int waveNumber) {
        if (IsRemoveAdsActive) return false;
        if (waveNumber < 3) return false;

        wavesSinceInterstitial++;
        if (wavesSinceInterstitial >= wavesPerInterstitial) {
            wavesSinceInterstitial = 0;
            return true;
        }
        return false;
    }

    public void ShowInterstitial(Action onClosed) {
        if (IsRemoveAdsActive) {
            onClosed?.Invoke();
            return;
        }

#if ADMOB_SDK
        // Real SDK hook: Show loaded InterstitialAd and invoke onClosed on OnAdFullScreenContentClosed.
#endif
        if (!gameObject.activeInHierarchy) {
            onClosed?.Invoke();
            return;
        }

        CleanupActiveAd();
        pendingInterstitialCallback = onClosed;
        activeAdCoroutine = StartCoroutine(SimulateAdRoutine("Sponsored Interstitial (Preview)", false, null, onClosed));
    }

    public void ShowRewardedAd(string placementId, Action<bool> onCompleted) {
#if ADMOB_SDK
        // Real SDK hook: Show RewardedAd for placementId and grant reward on user-earned callback.
#endif
        if (!gameObject.activeInHierarchy) {
            MarkPlacementUsed(placementId);
            onCompleted?.Invoke(true);
            return;
        }

        CleanupActiveAd();
        string title = placementId == "energy_surge"
            ? "Rewarded Ad Preview: +30 Energy Surge"
            : "Rewarded Ad Preview: 2x Victory Gold";
        pendingRewardCallback = result => {
            if (result) MarkPlacementUsed(placementId);
            onCompleted?.Invoke(result);
        };
        activeAdCoroutine = StartCoroutine(SimulateAdRoutine(title, true, pendingRewardCallback, null));
    }

    private void MarkPlacementUsed(string placementId) {
        if (placementId == "energy_surge") rewardedEnergyUsedThisWave = true;
        if (placementId == "double_gold") rewardedGoldUsedThisVictory = true;
    }

    public void PurchaseRemoveAds(Action<bool, string> onCompleted) {
        if (IsRemoveAdsPurchased) {
            onCompleted?.Invoke(true, "Remove Ads already active.");
            return;
        }

#if UNITY_IAP
        // Real SDK hook: InitiatePurchase(RemoveAdsProductId)
#endif
        SetRemoveAds(true);
        onCompleted?.Invoke(true, "Remove Ads unlocked! (Local Preview IAP)");
    }

    public void RestorePurchases(Action<bool, string> onCompleted) {
        bool restored = IsRemoveAdsPurchased;
        onCompleted?.Invoke(restored, restored ? "Purchases restored." : "No prior purchases found.");
    }

    private void CompleteSimulatedAdEarly() {
        if (activeAdCoroutine != null) {
            StopCoroutine(activeAdCoroutine);
            activeAdCoroutine = null;
        }
        if (simulatedAdOverlay != null) simulatedAdOverlay.SetActive(false);
        RestoreAdTimeScale();

        var rewardCb = pendingRewardCallback;
        var interstitialCb = pendingInterstitialCallback;
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;

        rewardCb?.Invoke(true);
        interstitialCb?.Invoke();
    }

    private IEnumerator SimulateAdRoutine(string title, bool isRewarded, Action<bool> rewardCallback, Action closedCallback) {
        if (simulatedAdOverlay == null) {
            yield return new WaitForSecondsRealtime(0.25f);
            activeAdCoroutine = null;
            pendingRewardCallback = null;
            pendingInterstitialCallback = null;
            if (isRewarded) rewardCallback?.Invoke(true);
            else closedCallback?.Invoke();
            yield break;
        }

        PauseTimeScaleForAd();
        simulatedAdOverlay.SetActive(true);
        if (simulatedAdTitleText != null) simulatedAdTitleText.text = title;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && simulatedAdSkipButton != null) {
            es.SetSelectedGameObject(simulatedAdSkipButton.gameObject);
        }

        float remaining = simulatedAdSeconds;
        while (remaining > 0f) {
            if (simulatedAdCountdownText != null) {
                simulatedAdCountdownText.text = $"Granting reward in {Mathf.CeilToInt(remaining)}s...";
            }
            remaining -= Time.unscaledDeltaTime;
            yield return null;
        }

        simulatedAdOverlay.SetActive(false);
        RestoreAdTimeScale();
        activeAdCoroutine = null;
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;

        if (isRewarded) rewardCallback?.Invoke(true);
        else closedCallback?.Invoke();
    }

    private void PauseTimeScaleForAd() {
        if (!hasPausedTimeScaleForAd && Time.timeScale > 0f) {
            preAdTimeScale = Time.timeScale;
            hasPausedTimeScaleForAd = true;
            Time.timeScale = 0f;
        }
    }

    private void RestoreAdTimeScale() {
        if (!hasPausedTimeScaleForAd) return;
        hasPausedTimeScaleForAd = false;
        if (Mathf.Approximately(Time.timeScale, 0f)) {
            Time.timeScale = preAdTimeScale;
        }
    }

    private void CleanupActiveAd() {
        if (activeAdCoroutine != null) {
            StopCoroutine(activeAdCoroutine);
            activeAdCoroutine = null;
        }
        if (simulatedAdOverlay != null) simulatedAdOverlay.SetActive(false);
        RestoreAdTimeScale();
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;
    }

    private void OnDisable() {
        CleanupActiveAd();
    }
}

