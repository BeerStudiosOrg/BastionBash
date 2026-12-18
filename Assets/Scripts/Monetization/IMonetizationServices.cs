using System;

public interface IAdService {
    bool IsBannerVisible { get; }
    bool IsRemoveAdsActive { get; }
    void SetRemoveAds(bool removed);
    void ShowBanner();
    void HideBanner();
    void ShowInterstitial(Action onClosed);
    void ShowRewardedAd(string placementId, Action<bool> onCompleted);
}

public interface IIAPService {
    bool IsRemoveAdsPurchased { get; }
    string RemoveAdsPriceLabel { get; }
    void Initialize(bool alreadyPurchased);
    void PurchaseRemoveAds(Action<bool, string> onCompleted);
    void RestorePurchases(Action<bool, string> onCompleted);
}

