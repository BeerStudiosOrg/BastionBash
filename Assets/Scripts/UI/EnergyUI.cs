using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class EnergyUI : MonoBehaviour {
    [SerializeField] private GameObject containerObject;
    [SerializeField] private Image fillBar;
    [SerializeField] private TextMeshProUGUI energyText;
    [SerializeField] private BattleManager battleManager;
    [SerializeField] private GameManager gameManager;

    [Header("Opt-in Rewarded Ad Boost")]
    [SerializeField] private Button energyBoostButton;
    [SerializeField] private UIButtonJuice energyBoostJuice;
    [SerializeField] private TextMeshProUGUI energyBoostLabel;
    [SerializeField] private MonetizationManager monetizationManager;
    [SerializeField] private float rewardedEnergyAmount = 30f;

    private int lastDisplayedWhole = -1;
    private bool isBattleActive;
    private bool hasReceivedStateEvent;
    private float smoothFill;
    private CanvasGroup containerCanvasGroup;

    private void Awake() {
        if (containerObject != null) {
            containerCanvasGroup = containerObject.GetComponent<CanvasGroup>();
            if (containerCanvasGroup == null) containerCanvasGroup = containerObject.AddComponent<CanvasGroup>();
            containerObject.SetActive(false);
        }
        SetInteractable(false);
        if (energyBoostJuice == null && energyBoostButton != null) {
            energyBoostJuice = energyBoostButton.GetComponent<UIButtonJuice>();
        }
        if (energyBoostButton != null) {
            energyBoostButton.onClick.AddListener(OnEnergyBoostClicked);
        }
    }

    private void OnEnable() {
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void Start() {
        if (!hasReceivedStateEvent && gameManager != null) {
            isBattleActive = gameManager.CurrentState == GameState.WavePlaying || gameManager.CurrentState == GameState.WavePaused;
            if (containerObject != null) containerObject.SetActive(isBattleActive);
        }
        SetInteractable(gameManager != null && gameManager.CurrentState == GameState.WavePlaying);
        RefreshBoostButton();
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        hasReceivedStateEvent = true;
        isBattleActive = evt.state == GameState.WavePlaying || evt.state == GameState.WavePaused;
        if (containerObject != null) containerObject.SetActive(isBattleActive);
        SetInteractable(evt.state == GameState.WavePlaying);
        if (evt.state == GameState.WavePlaying) {
            lastDisplayedWhole = -1;
            if (battleManager != null && battleManager.MaxEnergy > 0) {
                smoothFill = battleManager.currentEnergy / battleManager.MaxEnergy;
                if (fillBar != null) fillBar.fillAmount = smoothFill;
            }
            RefreshBoostButton();
        }
    }

    private void Update() {
        if (!isBattleActive || battleManager == null) return;

        if (fillBar != null && battleManager.MaxEnergy > 0) {
            float target = Mathf.Clamp01(battleManager.currentEnergy / battleManager.MaxEnergy);
            smoothFill = Mathf.Lerp(smoothFill, target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            fillBar.fillAmount = smoothFill;
        }

        int whole = Mathf.FloorToInt(battleManager.currentEnergy);
        if (whole != lastDisplayedWhole) {
            lastDisplayedWhole = whole;
            if (energyText != null) {
                energyText.text = $"{whole} / {battleManager.MaxEnergy}";
            }
        }
    }

    private void OnEnergyBoostClicked() {
        if (monetizationManager == null || battleManager == null || !monetizationManager.CanUseRewardedEnergy) return;
        energyBoostJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());

        if (energyBoostButton != null) energyBoostButton.interactable = false;
        monetizationManager.ShowRewardedAd("energy_surge", success => {
            if (success) {
                battleManager.EnergyBurst(rewardedEnergyAmount);
            }
            RefreshBoostButton();
        });
    }

    private void SetInteractable(bool interactable) {
        if (containerCanvasGroup == null) return;
        containerCanvasGroup.interactable = interactable;
        containerCanvasGroup.blocksRaycasts = interactable;
    }

    private void RefreshBoostButton() {
        if (energyBoostButton == null) return;
        bool available = monetizationManager != null && monetizationManager.CanUseRewardedEnergy;
        energyBoostButton.interactable = available;
        if (energyBoostLabel != null) {
            energyBoostLabel.text = available ? "+30 ENERGY (AD)" : "BOOST USED";
        }
    }
}
