using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Enlarged icon-first combat troop card with energy-charge rising wipe overlay,
/// brief golden afford flash, damage-type mini-icon socket, and crisp Lv/cost badges.
/// </summary>
public class TroopButton : MonoBehaviour, IPointerClickHandler {
    [SerializeField] private Button myButton;
    [SerializeField] private Image cardFrameImage;
    [SerializeField] private Image costBadgeImage;
    [SerializeField] private UIButtonJuice buttonJuice;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private Image iconImage;
    [SerializeField] private CanvasGroup canvasGroup;

    [Header("Blueprint V2 Icon & Charge Feedback")]
    [SerializeField] private Image damageTypeIcon;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;
    [SerializeField] private Sprite bluntIconSprite;
    [SerializeField] private Image energyChargeWipe;
    [SerializeField] private Image affordGlowImage;

    private TroopData myData;
    private float exactEnergy;
    private int currentEnergy = int.MaxValue;
    private bool wasAffordable;
    private float glowFlashTimer;

    private void Awake() {
        if (myButton == null) myButton = GetComponent<Button>();
        if (buttonJuice == null) buttonJuice = GetComponent<UIButtonJuice>();
        if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
        if (affordGlowImage != null) affordGlowImage.color = new Color(1f, 0.88f, 0.40f, 0f);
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
        exactEnergy = initialWholeEnergy;
        wasAffordable = false;
        glowFlashTimer = 0f;

        if (myData == null) return;

        if (costText != null) costText.text = myData.Cost.ToString();
        if (nameText != null) nameText.text = TroopDisplay.FormatName(myData.TroopName);
        if (levelText != null) levelText.text = $"Lv.{upgradeLevel}";
        if (iconImage != null && myData.TroopIcon != null) {
            iconImage.sprite = myData.TroopIcon;
            iconImage.preserveAspect = true;
        }
        if (damageTypeIcon != null) {
            Sprite s = myData.DamageType switch {
                DamageType.Blunt => bluntIconSprite,
                DamageType.Slashing => slashIconSprite,
                _ => pierceIconSprite
            };
            if (s != null) {
                damageTypeIcon.sprite = s;
                damageTypeIcon.preserveAspect = true;
                damageTypeIcon.enabled = true;
            }
        }
        if (affordGlowImage != null) affordGlowImage.color = new Color(1f, 0.88f, 0.40f, 0f);

        RefreshAffordability(true);
    }

    private void HandleEnergyChanged(EnergyWholeChangedEvent evt) {
        SetEnergy(evt.currentWholeEnergy);
    }

    public void SetEnergy(int wholeEnergy) {
        currentEnergy = wholeEnergy;
        exactEnergy = wholeEnergy;
        RefreshAffordability(false);
    }

    public void SetExactEnergy(float energy) {
        exactEnergy = energy;
        int whole = Mathf.FloorToInt(energy);
        if (whole != currentEnergy) {
            currentEnergy = whole;
            RefreshAffordability(false);
        } else {
            UpdateChargeWipe();
        }
    }

    private void Update() {
        if (glowFlashTimer > 0f && affordGlowImage != null) {
            glowFlashTimer = Mathf.Max(0f, glowFlashTimer - Time.unscaledDeltaTime);
            float t = glowFlashTimer / 0.36f;
            float alpha = Mathf.Sin(t * Mathf.PI) * 0.85f;
            affordGlowImage.color = new Color(1f, 0.88f, 0.40f, alpha);
        }
    }

    private void RefreshAffordability(bool suppressPulse) {
        if (myData == null) return;
        bool canAfford = currentEnergy >= myData.Cost;

        if (myButton != null) myButton.interactable = canAfford;
        if (canvasGroup != null) canvasGroup.alpha = canAfford ? 1f : 0.72f;
        if (cardFrameImage != null) {
            cardFrameImage.color = canAfford ? Color.white : new Color(0.76f, 0.72f, 0.66f, 1f);
        }
        if (iconImage != null) {
            iconImage.color = canAfford ? Color.white : new Color(0.68f, 0.66f, 0.64f, 0.90f);
        }
        if (costBadgeImage != null) {
            costBadgeImage.color = canAfford
                ? UIStyleTokens.EnergyCyan
                : new Color(0.46f, 0.36f, 0.34f, 1f);
        }

        UpdateChargeWipe();

        if (!suppressPulse && canAfford && !wasAffordable) {
            buttonJuice?.TriggerPulse();
            glowFlashTimer = 0.36f;
        }
        wasAffordable = canAfford;
    }

    private void UpdateChargeWipe() {
        if (energyChargeWipe == null || myData == null) return;
        bool canAfford = currentEnergy >= myData.Cost;
        energyChargeWipe.enabled = !canAfford;
        if (!canAfford) {
            float progress = myData.Cost > 0 ? Mathf.Clamp01(exactEnergy / myData.Cost) : 1f;
            energyChargeWipe.fillAmount = 1f - progress; // Dark veil recedes from bottom upward as energy charges.
        }
    }

    public void OnPointerClick(PointerEventData eventData) {
        if (myData == null || !isActiveAndEnabled) return;
        if (myButton != null && !myButton.interactable && currentEnergy < myData.Cost && Time.timeScale > 0f) {
            EventBus.Publish(new EnergyDeniedEvent());
        }
    }

    private void OnButtonClicked() {
        if (myData == null) return;
        HapticsHelper.LightImpact();
        buttonJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());
        EventBus.Publish(new SpawnTroopEvent { Data = myData });
    }
}
