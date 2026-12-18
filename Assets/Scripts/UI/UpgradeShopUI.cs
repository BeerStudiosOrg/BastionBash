using System;
using System.Collections.Generic;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeShopUI : MonoBehaviour {
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private Transform cardsContainer;
    [SerializeField] private UpgradeShopCardUI cardPrefab;
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private AnimatedCounterTMP goldCounter;
    [SerializeField] private Button closeButton;

    private readonly List<UpgradeShopCardUI> cards = new List<UpgradeShopCardUI>(8);
    private Action onClosedCallback;

    public bool IsOpen => shopPanel != null && shopPanel.activeInHierarchy;

    private void Awake() {
        if (goldCounter != null) goldCounter.ConfigureFormat("{0} G");
        if (closeButton != null) {
            closeButton.onClick.AddListener(CloseShop);
        }
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    private void OnEnable() {
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) {
        if (shopPanel != null && shopPanel.activeSelf) {
            RefreshAll(false);
        }
    }

    public void OpenShop(Action onClosed = null) {
        onClosedCallback = onClosed;
        BuildCardsIfNeeded();
        if (shopPanel != null) shopPanel.SetActive(true);
        RefreshAll(true);
    }

    public void CloseShop() {
        EventBus.Publish(new UIClickEvent());
        if (shopPanel != null) shopPanel.SetActive(false);
        var cb = onClosedCallback;
        onClosedCallback = null;
        cb?.Invoke();
    }

    private void BuildCardsIfNeeded() {
        if (cardsContainer == null || cardPrefab == null || profileManager == null) return;
        if (cards.Count > 0) return;

        for (int i = cardsContainer.childCount - 1; i >= 0; i--) {
            Destroy(cardsContainer.GetChild(i).gameObject);
        }

        foreach (TroopData troop in profileManager.AllAvailableTroops) {
            if (troop == null) continue;
            UpgradeShopCardUI card = Instantiate(cardPrefab, cardsContainer);
            card.Bind(troop, profileManager, () => RefreshAll(false));
            cards.Add(card);
        }
    }

    public void RefreshAll() => RefreshAll(false);

    public void RefreshAll(bool instant) {
        if (profileManager != null) {
            if (goldCounter != null) {
                goldCounter.SetValue(profileManager.Gold, instant);
            } else if (goldText != null) {
                goldText.text = $"{profileManager.Gold} G";
            }
        }
        for (int i = 0; i < cards.Count; i++) {
            cards[i].Refresh();
        }
    }
}
