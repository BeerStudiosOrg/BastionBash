using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TroopButton : MonoBehaviour {
    [SerializeField] private Button myButton;
    [SerializeField] private Image cardFrameImage;
    [SerializeField] private Image costBadgeImage;
    [SerializeField] private UIButtonJuice buttonJuice;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI typeText;
    [SerializeField] private Image iconImage;
    [SerializeField] private CanvasGroup canvasGroup;

    private TroopData myData;
    private int currentEnergy = int.MaxValue;
    private bool wasAffordable;

    private void Awake() {
        if (myButton == null) myButton = GetComponent<Button>();
        if (buttonJuice == null) buttonJuice = GetComponent<UIButtonJuice>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    private void OnEnable() {
        if (myButton != null) {
            myButton.onClick.RemoveListener(OnButtonClicked);
            myButton.onClick.AddListener(OnButtonClicked);
        }
        EventBus.Subscribe<EnergyWholeChangedEvent>(HandleEnergyChanged);
    }

    private void OnDisable() {
        if (myButton != null) {
            myButton.onClick.RemoveListener(OnButtonClicked);
        }
        EventBus.Unsubscribe<EnergyWholeChangedEvent>(HandleEnergyChanged);
    }

    public void Initialize(TroopData data, int upgradeLevel = 1, int initialWholeEnergy = 0) {
        myData = data;
        currentEnergy = initialWholeEnergy;
        wasAffordable = false;

        if (myData == null) return;

        if (costText != null) costText.text = myData.Cost.ToString();
        if (nameText != null) nameText.text = FormatDisplayName(myData.TroopName);
        if (levelText != null) levelText.text = $"Lv.{upgradeLevel}";
        if (typeText != null) typeText.text = TroopDisplay.FormatTypeTag(myData);
        if (iconImage != null && myData.TroopIcon != null) {
            iconImage.sprite = myData.TroopIcon;
            iconImage.preserveAspect = true;
        }

        RefreshAffordability(true);
    }

    private void HandleEnergyChanged(EnergyWholeChangedEvent evt) {
        SetEnergy(evt.currentWholeEnergy);
    }

    public void SetEnergy(int wholeEnergy) {
        currentEnergy = wholeEnergy;
        RefreshAffordability(false);
    }

    private void RefreshAffordability(bool suppressPulse) {
        if (myData == null) return;
        bool canAfford = currentEnergy >= myData.Cost;

        if (myButton != null) myButton.interactable = canAfford;
        if (canvasGroup != null) canvasGroup.alpha = canAfford ? 1f : 0.56f;
        if (cardFrameImage != null) {
            cardFrameImage.color = canAfford ? Color.white : new Color(0.84f, 0.80f, 0.72f, 1f);
        }
        if (costBadgeImage != null) {
            costBadgeImage.color = canAfford
                ? new Color(0.22f, 0.64f, 0.84f, 1f)
                : new Color(0.58f, 0.36f, 0.32f, 1f);
        }

        if (!suppressPulse && canAfford && !wasAffordable) {
            buttonJuice?.TriggerPulse();
        }
        wasAffordable = canAfford;
    }

    private void OnButtonClicked() {
        if (myData == null) return;
        buttonJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());
        EventBus.Publish(new SpawnTroopEvent { Data = myData });
    }

    private static string FormatDisplayName(string rawName) => TroopDisplay.FormatName(rawName);
}
