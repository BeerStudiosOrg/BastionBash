using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ADMOB_SDK
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
#endif
#if UNITY_IAP
using System.Threading.Tasks;
using UnityEngine.Purchasing;
#endif

/// <summary>
/// Ethical monetization facade coordinating Ads (Banner, Interstitial, Opt-in Rewarded) and $0.99 Remove Ads IAP.
/// Uses clean interfaces backed by built-in simulated preview flows when external SDK defines (ADMOB_SDK / UNITY_IAP) are not yet active
/// or when running inside the Unity Editor for local playtesting.
/// </summary>
public class MonetizationManager : MonoBehaviour, IAdService, IIAPService {
    public const string RemoveAdsProductId = "com.siegefront.remove_ads";

    [Header("Dependencies")]
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private GameManager gameManager;

    [Header("Ethical Cadence")]
    [SerializeField] private int wavesPerInterstitial = 3;
    [SerializeField] private float simulatedAdSeconds = 1.5f;

    [Header("AdMob Android Ad Unit IDs (Live Production IDs)")]
    [SerializeField] private string androidBannerAdUnitId = "ca-app-pub-2709050600623754/3412908929";
    [SerializeField] private string androidInterstitialAdUnitId = "ca-app-pub-2709050600623754/3360249676";
    [SerializeField] private string androidRewardedAdUnitId = "ca-app-pub-2709050600623754/1069128251";

    [Header("Optional UI Preview Elements")]
    [SerializeField] private GameObject bannerBarObject;
    [SerializeField] private GameObject simulatedAdOverlay;
    [SerializeField] private TextMeshProUGUI simulatedAdTitleText;
    [SerializeField] private TextMeshProUGUI simulatedAdCountdownText;
    [SerializeField] private Button simulatedAdSkipButton;
    [SerializeField] private Sprite toastPillSprite;
    [SerializeField] private TMP_FontAsset toastFont;

    private int wavesSinceInterstitial;
    private bool rewardedGoldUsedThisVictory;
    private Coroutine activeAdCoroutine;
    private Action<bool> pendingRewardCallback;
    private Action pendingInterstitialCallback;
    private bool hasPausedTimeScaleForAd;
    private float preAdTimeScale = 1f;
    private bool pausedAudioForAd;
    private bool preAdAudioPaused;
    private bool wasWavePlayingBeforeAd;
    private string localizedRemoveAdsPrice = "$0.99";

    public bool IsFullscreenAdActive { get; private set; }

    public event Action StoreStateUpdated;

#if ADMOB_SDK
    private BannerView bannerView;
    private InterstitialAd interstitialAd;
    private RewardedAd rewardedAd;
    private bool adMobInitialized;
    private bool adMobInitializing;
    private bool bannerShouldBeVisible;
    private bool bannerLoaded;
    private bool isLoadingInterstitial;
    private bool isLoadingRewarded;
#endif

#if UNITY_IAP
    private StoreController storeController;
    private CatalogProvider catalogProvider;
    private Product removeAdsProduct;
    private bool iapInitialized;
    private bool iapConnecting;
    private bool isPurchaseInFlight;
    private Action<bool, string> pendingPurchaseCallback;
    private Action<bool, string> pendingRestoreCallback;
    private readonly HashSet<string> processedOrderIds = new HashSet<string>();
#endif

    public bool IsBannerVisible => bannerBarObject != null && bannerBarObject.activeSelf && !IsRemoveAdsActive;
    public bool IsAdOverlayActive => simulatedAdOverlay != null && simulatedAdOverlay.activeInHierarchy;
    public bool IsRemoveAdsActive => profileManager != null && profileManager.RemoveAdsPurchased;
    public bool IsRemoveAdsPurchased => IsRemoveAdsActive;
    public string RemoveAdsPriceLabel => localizedRemoveAdsPrice;
    public string AndroidBannerAdUnitId => androidBannerAdUnitId;
    public string AndroidInterstitialAdUnitId => androidInterstitialAdUnitId;
    public string AndroidRewardedAdUnitId => androidRewardedAdUnitId;
    public bool CanUseRewardedEnergy => true; // Repeated +30 energy surge allowed per wave per balance spec §8.
    public bool CanUseRewardedDoubleGold => !rewardedGoldUsedThisVictory;

    private bool deferredInitStarted;
    private Coroutine deferredSdkInitRoutine;
    private GameObject toastCanvasObj;
    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastLabel;
    private Coroutine toastRoutine;

    private void Awake() {
        Initialize(IsRemoveAdsActive);
        if (simulatedAdOverlay != null) simulatedAdOverlay.SetActive(false);
        if (simulatedAdSkipButton != null) {
            simulatedAdSkipButton.onClick.AddListener(CompleteSimulatedAdEarly);
        }
        MyLib.Events.EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateForToast);
    }

    private void HandleGameStateForToast(GameStateChangedEvent evt) {
        if (evt.state == GameState.WavePaused || evt.state == GameState.WaveWin || evt.state == GameState.WaveLost) {
            if (toastRoutine != null) { StopCoroutine(toastRoutine); toastRoutine = null; }
            if (toastCanvasObj != null) toastCanvasObj.SetActive(false);
        }
    }

    private void Start() {
        if (!deferredInitStarted) {
            if (SplashIntroController.IsAnySplashPlaying) {
                deferredSdkInitRoutine = StartCoroutine(WaitForSplashThenInitSdks());
            } else {
                StartDeferredSdks();
            }
        }
    }

    private IEnumerator WaitForSplashThenInitSdks() {
        // Wait until splash finishes so AdMob WebView / GMS focus switch cannot interrupt startup playback.
        float safetyTimer = 0f;
        while (SplashIntroController.IsAnySplashPlaying && safetyTimer < 10f) {
            safetyTimer += Time.unscaledDeltaTime;
            yield return null;
        }
        deferredSdkInitRoutine = null;
        StartDeferredSdks();
    }

    /// <summary>Initializes AdMob and Unity IAP once the animated splash intro has exited.</summary>
    public void StartDeferredSdks() {
        if (deferredInitStarted) return;
        deferredInitStarted = true;
        if (deferredSdkInitRoutine != null) {
            StopCoroutine(deferredSdkInitRoutine);
            deferredSdkInitRoutine = null;
        }
#if ADMOB_SDK
        if (!Application.isEditor) {
            InitializeAdMob();
        }
#endif
#if UNITY_IAP
        if (!Application.isEditor) {
            InitializeIap();
        }
#endif
    }

    public void Initialize(bool alreadyPurchased) {
        if (alreadyPurchased) {
            HideBanner();
        }
        // AdMob WebView & IAP initialization are deferred to StartDeferredSdks() after the splash intro finishes.
    }

    public void ResetWaveAdLimits() {
        rewardedGoldUsedThisVictory = false;
    }

    public void SetRemoveAds(bool removed) {
        profileManager?.SetRemoveAdsPurchased(removed);
        if (removed) {
            HideBanner();
#if ADMOB_SDK
            DestroyBannerView();
#endif
        }
    }

    public void ShowBanner() {
        if (IsRemoveAdsActive) {
            HideBanner();
            return;
        }
#if ADMOB_SDK
        bannerShouldBeVisible = true;
        if (bannerBarObject != null) {
            bannerBarObject.SetActive(true);
            SetPlaceholderTextVisible(!bannerLoaded);
        }
        if (!Application.isEditor && adMobInitialized) {
            if (bannerView == null) {
                LoadAndShowBanner();
            } else {
                bannerView.Show();
            }
        }
#else
        if (bannerBarObject != null) {
            bannerBarObject.SetActive(true);
            SetPlaceholderTextVisible(true);
        }
#endif
    }

    public void HideBanner() {
#if ADMOB_SDK
        bannerShouldBeVisible = false;
        bannerView?.Hide();
#endif
        if (bannerBarObject != null) bannerBarObject.SetActive(false);
    }

    private void SetPlaceholderTextVisible(bool visible) {
        if (bannerBarObject == null) return;
        // Keep AdBannerBar as an invisible safe-area dock so Google AdMob's native banner
        // never collides with or sits on top of a redundant "SPONSORED" frame box.
        Image bg = bannerBarObject.GetComponent<Image>();
        if (bg != null) {
            bg.enabled = false;
        }
        TMP_Text placeholder = bannerBarObject.GetComponentInChildren<TMP_Text>(true);
        if (placeholder != null) {
            placeholder.gameObject.SetActive(false);
        }
    }

    public bool ShouldShowInterstitialAfterWave(int waveNumber) {
        return ShouldShowInterstitialAfterWave(waveNumber, -1, false);
    }

    public bool ShouldShowInterstitialAfterWave(int waveNumber, int nextWaveNumber, bool isAfterDefeat) {
        if (IsRemoveAdsActive) return false;
        if (isAfterDefeat) return false;
        if (nextWaveNumber > 0 && nextWaveNumber % 10 == 0) return false;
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
        if (!Application.isEditor) {
            if (interstitialAd != null && interstitialAd.CanShowAd()) {
                ShowLoadedInterstitial(onClosed);
                return;
            }
            // Do not soft-lock wave progression if the interstitial has not loaded yet.
            LoadInterstitial();
            onClosed?.Invoke();
            return;
        }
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
        if (!Application.isEditor) {
            if (rewardedAd != null && rewardedAd.CanShowAd()) {
                ShowLoadedRewardedAd(placementId, onCompleted);
                return;
            }
            LoadRewarded();
            ShowNoticeToast("Ad not ready — try again in a moment");
            onCompleted?.Invoke(false);
            return;
        }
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
        // Only double_gold is capped once per victory; energy_surge remains reusable per wave.
        if (placementId == "double_gold") rewardedGoldUsedThisVictory = true;
    }

    public void PurchaseRemoveAds(Action<bool, string> onCompleted) {
        if (IsRemoveAdsPurchased) {
            onCompleted?.Invoke(true, "Remove Ads already active.");
            return;
        }

#if UNITY_IAP
        if (!Application.isEditor) {
            if (!iapInitialized || storeController == null) {
                InitializeIap();
                onCompleted?.Invoke(false, "Store is still connecting. Please try again.");
                return;
            }
            if (isPurchaseInFlight) {
                onCompleted?.Invoke(false, "Purchase is already in progress.");
                return;
            }

            isPurchaseInFlight = true;
            pendingPurchaseCallback = onCompleted;
            if (removeAdsProduct != null) {
                storeController.PurchaseProduct(removeAdsProduct);
            } else {
                storeController.PurchaseProduct(RemoveAdsProductId);
            }
            return;
        }
#endif
        SetRemoveAds(true);
        onCompleted?.Invoke(true, "Remove Ads unlocked! (Local Preview IAP)");
    }

    public void RestorePurchases(Action<bool, string> onCompleted) {
#if UNITY_IAP
        if (!Application.isEditor) {
            if (!iapInitialized || storeController == null) {
                bool localRestored = IsRemoveAdsPurchased;
                onCompleted?.Invoke(localRestored, localRestored ? "Purchases restored." : "Store is unavailable offline.");
                return;
            }

            pendingRestoreCallback = onCompleted;
            storeController.RestoreTransactions((success, error) => {
                if (!success && !string.IsNullOrEmpty(error)) {
                    Debug.LogWarning($"[MonetizationManager] RestoreTransactions warning: {error}");
                }
                storeController.FetchPurchases();
            });
            return;
        }
#endif
        bool restored = IsRemoveAdsPurchased;
        onCompleted?.Invoke(restored, restored ? "Purchases restored." : "No prior purchases found.");
    }

    private void CompleteSimulatedAdEarly() {
        if (activeAdCoroutine != null) {
            StopCoroutine(activeAdCoroutine);
            activeAdCoroutine = null;
        }
        if (simulatedAdOverlay != null) simulatedAdOverlay.SetActive(false);
        EndAdPause();

        var rewardCb = pendingRewardCallback;
        var interstitialCb = pendingInterstitialCallback;
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;

        rewardCb?.Invoke(true);
        interstitialCb?.Invoke();
    }

    private IEnumerator SimulateAdRoutine(string title, bool isRewarded, Action<bool> rewardCallback, Action closedCallback) {
        if (simulatedAdOverlay == null) {
            BeginAdPause();
            yield return new WaitForSecondsRealtime(0.25f);
            EndAdPause();
            activeAdCoroutine = null;
            pendingRewardCallback = null;
            pendingInterstitialCallback = null;
            if (isRewarded) rewardCallback?.Invoke(true);
            else closedCallback?.Invoke();
            yield break;
        }

        BeginAdPause();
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
        EndAdPause();
        activeAdCoroutine = null;
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;

        if (isRewarded) rewardCallback?.Invoke(true);
        else closedCallback?.Invoke();
    }

    private void BeginAdPause() {
        IsFullscreenAdActive = true;
        if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
        wasWavePlayingBeforeAd = gameManager != null && gameManager.CurrentState == GameState.WavePlaying;
        PauseTimeScaleForAd();
        if (!pausedAudioForAd) {
            preAdAudioPaused = AudioListener.pause;
            pausedAudioForAd = true;
            AudioListener.pause = true;
        }
    }

    private void EndAdPause() {
        IsFullscreenAdActive = false;
        if (pausedAudioForAd) {
            pausedAudioForAd = false;
            AudioListener.pause = preAdAudioPaused;
        }
        RestoreAdTimeScale();
        if (wasWavePlayingBeforeAd && gameManager != null && gameManager.CurrentState == GameState.WavePaused) {
            gameManager.ResumeWave();
        }
        wasWavePlayingBeforeAd = false;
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
        EndAdPause();
        pendingRewardCallback = null;
        pendingInterstitialCallback = null;
    }

    private void OnDisable() {
        CleanupActiveAd();
    }

    private void OnDestroy() {
        MyLib.Events.EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateForToast);
        if (IsFullscreenAdActive || hasPausedTimeScaleForAd || pausedAudioForAd) {
            EndAdPause();
        }
#if ADMOB_SDK
        DestroyBannerView();
        DestroyInterstitialAd();
        DestroyRewardedAd();
#endif
#if UNITY_IAP
        UnsubscribeIapEvents();
#endif
    }

#if UNITY_IAP
    private void InitializeIap() {
        if (iapInitialized || iapConnecting) return;
        iapConnecting = true;
        _ = ConnectIapAsync();
    }

    private async Task ConnectIapAsync() {
        try {
            if (storeController == null) {
                storeController = UnityIAPServices.StoreController();
                SubscribeIapEvents();
            }

            await storeController.Connect();

            catalogProvider ??= new CatalogProvider();
            catalogProvider.AddProduct(RemoveAdsProductId, ProductType.NonConsumable);
            catalogProvider.FetchProducts(storeController.FetchProductsWithNoRetries);
            iapInitialized = true;
        } catch (Exception ex) {
            Debug.LogWarning($"[MonetizationManager] Unity IAP initialization error: {ex.Message}");
        } finally {
            iapConnecting = false;
        }
    }

    private void SubscribeIapEvents() {
        if (storeController == null) return;
        storeController.OnStoreConnected += HandleIapStoreConnected;
        storeController.OnStoreDisconnected += HandleIapStoreDisconnected;
        storeController.OnProductsFetched += HandleIapProductsFetched;
        storeController.OnProductsFetchFailed += HandleIapProductsFetchFailed;
        storeController.OnPurchasesFetched += HandleIapPurchasesFetched;
        storeController.OnPurchasesFetchFailed += HandleIapPurchasesFetchFailed;
        storeController.OnPurchasePending += HandleIapPurchasePending;
        storeController.OnPurchaseConfirmed += HandleIapPurchaseConfirmed;
        storeController.OnPurchaseFailed += HandleIapPurchaseFailed;
        storeController.OnPurchaseDeferred += HandleIapPurchaseDeferred;
        storeController.OnCheckEntitlement += HandleIapCheckEntitlement;
    }

    private void UnsubscribeIapEvents() {
        if (storeController == null) return;
        storeController.OnStoreConnected -= HandleIapStoreConnected;
        storeController.OnStoreDisconnected -= HandleIapStoreDisconnected;
        storeController.OnProductsFetched -= HandleIapProductsFetched;
        storeController.OnProductsFetchFailed -= HandleIapProductsFetchFailed;
        storeController.OnPurchasesFetched -= HandleIapPurchasesFetched;
        storeController.OnPurchasesFetchFailed -= HandleIapPurchasesFetchFailed;
        storeController.OnPurchasePending -= HandleIapPurchasePending;
        storeController.OnPurchaseConfirmed -= HandleIapPurchaseConfirmed;
        storeController.OnPurchaseFailed -= HandleIapPurchaseFailed;
        storeController.OnPurchaseDeferred -= HandleIapPurchaseDeferred;
        storeController.OnCheckEntitlement -= HandleIapCheckEntitlement;
    }

    private void HandleIapStoreConnected() {
        iapInitialized = true;
    }

    private void HandleIapStoreDisconnected(StoreConnectionFailureDescription failure) {
        iapInitialized = false;
        Debug.LogWarning($"[MonetizationManager] Store disconnected: {failure.Message} (retryable={failure.IsRetryable})");
    }

    private void HandleIapProductsFetched(List<Product> products) {
        if (products == null) return;
        for (int i = 0; i < products.Count; i++) {
            Product product = products[i];
            if (product?.definition != null && product.definition.id == RemoveAdsProductId) {
                removeAdsProduct = product;
                string priceStr = product.metadata != null ? product.metadata.localizedPriceString : null;
                if (!string.IsNullOrEmpty(priceStr)) {
                    localizedRemoveAdsPrice = priceStr;
                }
                StoreStateUpdated?.Invoke();
                break;
            }
        }

        storeController?.FetchPurchases();
        if (removeAdsProduct != null) {
            storeController?.CheckEntitlement(removeAdsProduct);
        }
    }

    private void HandleIapProductsFetchFailed(ProductFetchFailed failure) {
        Debug.LogWarning($"[MonetizationManager] Products fetch failed: {failure.FailureReason}");
    }

    private void HandleIapPurchasesFetched(Orders orders) {
        if (orders != null && orders.ConfirmedOrders != null) {
            for (int i = 0; i < orders.ConfirmedOrders.Count; i++) {
                if (OrderContainsProduct(orders.ConfirmedOrders[i], RemoveAdsProductId)) {
                    GrantRemoveAdsFromStore();
                    break;
                }
            }
        }

        var restoreCb = pendingRestoreCallback;
        pendingRestoreCallback = null;
        if (restoreCb != null) {
            bool owned = IsRemoveAdsPurchased;
            restoreCb.Invoke(owned, owned ? "Purchases restored!" : "No prior purchases found.");
        }
    }

    private void HandleIapPurchasesFetchFailed(PurchasesFetchFailureDescription failure) {
        Debug.LogWarning($"[MonetizationManager] Purchases fetch failed: {failure.Message}");
        var restoreCb = pendingRestoreCallback;
        pendingRestoreCallback = null;
        restoreCb?.Invoke(IsRemoveAdsPurchased, $"Could not restore purchases: {failure.FailureReason}");
    }

    private void HandleIapCheckEntitlement(Entitlement entitlement) {
        if (entitlement?.Product?.definition?.id == RemoveAdsProductId &&
            entitlement.Status == EntitlementStatus.FullyEntitled) {
            GrantRemoveAdsFromStore();
        }
    }

    private void HandleIapPurchasePending(PendingOrder order) {
        if (order == null || !OrderContainsProduct(order, RemoveAdsProductId)) {
            return;
        }

        string txId = order.Info != null ? order.Info.TransactionID : string.Empty;
        if (string.IsNullOrEmpty(txId) || processedOrderIds.Add(txId)) {
            GrantRemoveAdsFromStore();
        }

        // Persist entitlement cleanly before confirming the pending order with the store.
        SaveManager.FlushPendingSaves();
        if (IsRemoveAdsPurchased) {
            storeController?.ConfirmPurchase(order);
        }

        isPurchaseInFlight = false;
        var cb = pendingPurchaseCallback;
        pendingPurchaseCallback = null;
        cb?.Invoke(true, "Remove Ads unlocked!");
    }

    private void HandleIapPurchaseConfirmed(Order order) {
        if (order is ConfirmedOrder confirmedOrder) {
            if (OrderContainsProduct(confirmedOrder, RemoveAdsProductId)) {
                GrantRemoveAdsFromStore();
            }
        } else if (order is FailedOrder failedOrder) {
            Debug.LogWarning($"[MonetizationManager] Purchase confirmation failed: {failedOrder.FailureReason} - {failedOrder.Details}");
        }
    }

    private void HandleIapPurchaseDeferred(DeferredOrder order) {
        isPurchaseInFlight = false;
        var cb = pendingPurchaseCallback;
        pendingPurchaseCallback = null;
        cb?.Invoke(false, "Purchase pending approval.");
    }

    private void HandleIapPurchaseFailed(FailedOrder failedOrder) {
        isPurchaseInFlight = false;
        var cb = pendingPurchaseCallback;
        pendingPurchaseCallback = null;
        string reason = failedOrder != null ? failedOrder.FailureReason.ToString() : "Unknown";
        cb?.Invoke(false, $"Purchase failed: {reason}");
    }

    private void GrantRemoveAdsFromStore() {
        if (!IsRemoveAdsPurchased) {
            SetRemoveAds(true);
            SaveManager.FlushPendingSaves();
        } else {
            HideBanner();
        }
        StoreStateUpdated?.Invoke();
    }

    private static bool OrderContainsProduct(Order order, string productId) {
        var items = order?.CartOrdered?.Items();
        if (items == null) return false;
        for (int i = 0; i < items.Count; i++) {
            var item = items[i];
            if (item?.Product?.definition != null && item.Product.definition.id == productId) {
                return true;
            }
        }
        return false;
    }
#endif

    public void ShowNoticeToast(string message, float duration = 2.2f) {
        if (string.IsNullOrEmpty(message) || !gameObject.activeInHierarchy) return;
        EnsureToastVisual();
        if (toastCanvasObj == null || toastLabel == null || toastGroup == null) return;
        toastLabel.text = message;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastNoticeRoutine(duration));
    }

    private void EnsureToastVisual() {
        if (toastCanvasObj != null) return;
        var canvasGo = new GameObject("MonetizationNoticeCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9; // Below Static_Canvas (10) modals/popups (UI-28)
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var pillGo = new GameObject("NoticePill", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        pillGo.transform.SetParent(canvasGo.transform, false);
        var pRt = pillGo.GetComponent<RectTransform>();
        pRt.anchorMin = new Vector2(0.5f, 0f);
        pRt.anchorMax = new Vector2(0.5f, 0f);
        pRt.pivot = new Vector2(0.5f, 0.5f);
        pRt.anchoredPosition = new Vector2(0f, 272f); // Clear of 7-card deployment dock (UI-28)
        pRt.sizeDelta = new Vector2(560f, 62f);
        var bg = pillGo.GetComponent<Image>();
        if (toastPillSprite != null) {
            bg.sprite = toastPillSprite;
            bg.type = toastPillSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = Color.white;
        } else {
            bg.color = new Color32(0x1C, 0x25, 0x2C, 0xF0);
        }
        bg.raycastTarget = false;
        toastGroup = pillGo.GetComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;
        toastGroup.interactable = false;

        var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        lblGo.transform.SetParent(pillGo.transform, false);
        var lRt = lblGo.GetComponent<RectTransform>();
        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = new Vector2(28f, 8f);
        lRt.offsetMax = new Vector2(-28f, -8f);
        toastLabel = lblGo.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset chosenFont = toastFont != null ? toastFont : Resources.Load<TMP_FontAsset>("Fonts & Materials/Nunito-ExtraBold SDF");
        toastLabel.font = chosenFont != null ? chosenFont : TMP_Settings.defaultFontAsset;
        toastLabel.fontSize = 22f;
        toastLabel.color = UIStyleTokens.HeaderTextGold;
        toastLabel.alignment = TextAlignmentOptions.Center;
        toastLabel.textWrappingMode = TextWrappingModes.NoWrap;
        toastLabel.enableAutoSizing = true;
        toastLabel.fontSizeMin = 14f;
        toastLabel.fontSizeMax = 22f;
        toastLabel.raycastTarget = false;

        toastCanvasObj = canvasGo;
        toastCanvasObj.SetActive(false);
    }

    private IEnumerator ToastNoticeRoutine(float duration) {
        toastCanvasObj.SetActive(true);
        const float fadeIn = 0.14f;
        const float fadeOut = 0.25f;
        float t = 0f;
        while (t < fadeIn) {
            t += Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.Clamp01(t / fadeIn);
            yield return null;
        }
        toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(Mathf.Max(0.4f, duration));
        t = 0f;
        while (t < fadeOut) {
            t += Time.unscaledDeltaTime;
            toastGroup.alpha = 1f - Mathf.Clamp01(t / fadeOut);
            yield return null;
        }
        toastGroup.alpha = 0f;
        toastCanvasObj.SetActive(false);
        toastRoutine = null;
    }

#if ADMOB_SDK
    private void InitializeAdMob() {
        if (adMobInitialized || adMobInitializing) return;
        adMobInitializing = true;
        MobileAdsEventExecutor.Initialize();

        var consentRequest = new ConsentRequestParameters {
            TagForUnderAgeOfConsent = false
        };

        ConsentInformation.Update(consentRequest, updateError => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                if (updateError != null) {
                    Debug.LogWarning($"[MonetizationManager] UMP ConsentInformation.Update warning: {updateError.Message}");
                    if (ConsentInformation.CanRequestAds()) {
                        StartMobileAdsSdk();
                    } else {
                        adMobInitializing = false;
                    }
                    return;
                }

                ConsentForm.LoadAndShowConsentFormIfRequired(formError => {
                    MobileAdsEventExecutor.ExecuteInUpdate(() => {
                        if (formError != null) {
                            Debug.LogWarning($"[MonetizationManager] UMP ConsentForm warning: {formError.Message}");
                        }
                        if (ConsentInformation.CanRequestAds()) {
                            StartMobileAdsSdk();
                        } else {
                            adMobInitializing = false;
                        }
                    });
                });
            });
        });
    }

    private void StartMobileAdsSdk() {
        if (adMobInitialized) return;
        MobileAds.Initialize(_ => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                adMobInitialized = true;
                adMobInitializing = false;
                if (!IsRemoveAdsActive && bannerShouldBeVisible) {
                    LoadAndShowBanner();
                }
                if (!IsRemoveAdsActive) {
                    LoadInterstitial();
                }
                LoadRewarded();
            });
        });
    }

    private void LoadAndShowBanner() {
        if (IsRemoveAdsActive || string.IsNullOrEmpty(androidBannerAdUnitId)) return;
        DestroyBannerView();

        bannerView = new BannerView(androidBannerAdUnitId, AdSize.Banner, AdPosition.Bottom);
        bannerView.OnBannerAdLoaded += () => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                bannerLoaded = true;
                if (IsRemoveAdsActive || !bannerShouldBeVisible) {
                    bannerView?.Hide();
                    return;
                }
                SetPlaceholderTextVisible(false);
                bannerView?.Show();
            });
        };
        bannerView.OnBannerAdLoadFailed += error => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                bannerLoaded = false;
                SetPlaceholderTextVisible(true);
                Debug.LogWarning($"[MonetizationManager] Banner failed to load: {error?.GetMessage()}");
            });
        };

        bannerView.LoadAd(new AdRequest());
    }

    private void LoadInterstitial() {
        if (IsRemoveAdsActive || isLoadingInterstitial || !adMobInitialized || string.IsNullOrEmpty(androidInterstitialAdUnitId)) return;
        isLoadingInterstitial = true;
        DestroyInterstitialAd();

        InterstitialAd.Load(androidInterstitialAdUnitId, new AdRequest(), (ad, error) => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                isLoadingInterstitial = false;
                if (error != null || ad == null) {
                    Debug.LogWarning($"[MonetizationManager] Interstitial load failed: {error?.GetMessage()}");
                    return;
                }
                interstitialAd = ad;
            });
        });
    }

    private void ShowLoadedInterstitial(Action onClosed) {
        InterstitialAd ad = interstitialAd;
        interstitialAd = null;
        bool callbackSent = false;

        void FinishInterstitial() {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                if (callbackSent) return;
                callbackSent = true;
                EndAdPause();
                ad?.Destroy();
                LoadInterstitial();
                onClosed?.Invoke();
            });
        }

        ad.OnAdFullScreenContentClosed += FinishInterstitial;
        ad.OnAdFullScreenContentFailed += err => {
            Debug.LogWarning($"[MonetizationManager] Interstitial show failed: {err?.GetMessage()}");
            FinishInterstitial();
        };
        BeginAdPause();
        try {
            ad.Show();
        } catch (Exception ex) {
            Debug.LogWarning($"[MonetizationManager] Interstitial show exception: {ex.Message}");
            FinishInterstitial();
        }
    }

    private void LoadRewarded() {
        if (isLoadingRewarded || !adMobInitialized || string.IsNullOrEmpty(androidRewardedAdUnitId)) return;
        isLoadingRewarded = true;
        DestroyRewardedAd();

        RewardedAd.Load(androidRewardedAdUnitId, new AdRequest(), (ad, error) => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                isLoadingRewarded = false;
                if (error != null || ad == null) {
                    Debug.LogWarning($"[MonetizationManager] Rewarded load failed: {error?.GetMessage()}");
                    return;
                }
                rewardedAd = ad;
            });
        });
    }

    private void ShowLoadedRewardedAd(string placementId, Action<bool> onCompleted) {
        RewardedAd ad = rewardedAd;
        rewardedAd = null;
        bool rewardEarned = false;
        bool adClosed = false;
        bool delivered = false;

        void DeliverResult(bool granted) {
            if (delivered) return;
            delivered = true;
            EndAdPause();
            if (granted) {
                MarkPlacementUsed(placementId);
            }
            ad?.Destroy();
            LoadRewarded();
            onCompleted?.Invoke(granted);
        }

        ad.OnAdFullScreenContentClosed += () => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                adClosed = true;
                if (rewardEarned) {
                    DeliverResult(true);
                } else {
                    StartCoroutine(FinalizeRewardAfterCloseFrame(() => rewardEarned, DeliverResult));
                }
            });
        };

        ad.OnAdFullScreenContentFailed += err => {
            MobileAdsEventExecutor.ExecuteInUpdate(() => {
                Debug.LogWarning($"[MonetizationManager] Rewarded show failed: {err?.GetMessage()}");
                DeliverResult(false);
            });
        };

        BeginAdPause();
        try {
            ad.Show(_ => {
                MobileAdsEventExecutor.ExecuteInUpdate(() => {
                    rewardEarned = true;
                    if (adClosed) {
                        DeliverResult(true);
                    }
                });
            });
        } catch (Exception ex) {
            Debug.LogWarning($"[MonetizationManager] Rewarded show exception: {ex.Message}");
            DeliverResult(false);
        }
    }

    private static IEnumerator FinalizeRewardAfterCloseFrame(Func<bool> earnedCheck, Action<bool> deliver) {
        yield return null;
        deliver(earnedCheck());
    }

    private void DestroyBannerView() {
        bannerLoaded = false;
        if (bannerView != null) {
            bannerView.Destroy();
            bannerView = null;
        }
    }

    private void DestroyInterstitialAd() {
        if (interstitialAd != null) {
            interstitialAd.Destroy();
            interstitialAd = null;
        }
    }

    private void DestroyRewardedAd() {
        if (rewardedAd != null) {
            rewardedAd.Destroy();
            rewardedAd = null;
        }
    }
#endif
}
