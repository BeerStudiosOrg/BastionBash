using System;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compact roster tile inside the Armory's left 2-column scroll grid.
/// Displays portrait, energy cost, level (or lock + wave milestone), green upgrade badge,
/// and golden selection state; tapping opens the unit in the right-hand Inspector.
/// </summary>
public class UpgradeShopCardUI : MonoBehaviour {
    [SerializeField] private Button selectButton;
    [SerializeField] private Image cardFrameImage;
    [SerializeField] private Sprite normalFrameSprite;
    [SerializeField] private Sprite selectedFrameSprite;
    [SerializeField] private Image portraitImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private DamageTypeBadgeUI damageTypeBadge;
    [SerializeField] private GameObject lockOverlay;
    [SerializeField] private GameObject upgradeBadge;
    [SerializeField] private Sprite upgradeBadgeSprite;
    [SerializeField] private Sprite unlockBadgeSprite;
    [SerializeField] private UIButtonJuice cardJuice;

    private TroopData troopData;
    private PlayerProfileManager profileManager;
    private Action<TroopData> onSelected;
    private bool isSelected;

    public TroopData Data => troopData;

    private void Awake() {
        if (selectButton == null) selectButton = GetComponent<Button>();
        if (cardJuice == null) cardJuice = GetComponent<UIButtonJuice>();
        if (selectButton != null) {
            selectButton.onClick.RemoveListener(HandleSelected);
            selectButton.onClick.AddListener(HandleSelected);
        }
    }

    public void Bind(TroopData data, PlayerProfileManager profile, Action<TroopData> selectCallback) {
        troopData = data;
        profileManager = profile;
        onSelected = selectCallback;
        Refresh();
    }

    public void SetSelected(bool selected) {
        isSelected = selected;
        if (cardFrameImage != null) {
            if (selected && selectedFrameSprite != null) cardFrameImage.sprite = selectedFrameSprite;
            else if (!selected && normalFrameSprite != null) cardFrameImage.sprite = normalFrameSprite;
        }
        RefreshVisualTint();
    }

    public void Refresh() {
        if (troopData == null || profileManager == null) return;

        if (portraitImage != null && troopData.TroopIcon != null) {
            portraitImage.sprite = troopData.TroopIcon;
            portraitImage.preserveAspect = true;
        }

        bool unlocked = profileManager.IsTroopUnlocked(troopData.TroopName);
        int level = profileManager.GetTroopLevel(troopData.TroopName);

        if (nameText != null) nameText.text = TroopDisplay.FormatName(troopData.TroopName);
        if (costText != null) costText.text = troopData.Cost.ToString();
        if (damageTypeBadge != null) {
            damageTypeBadge.gameObject.SetActive(true);
            damageTypeBadge.SetDamageType(troopData.DamageType, iconOnly: false);
        }

        bool canAffordAction;
        bool isUnlockBadge = false;
        if (!unlocked) {
            int waveReq = profileManager.GetUnlockWaveRequirement(troopData.TroopName);
            int unlockCost = profileManager.GetUnlockGoldCost(troopData.TroopName);
            canAffordAction = profileManager.Gold >= unlockCost;
            isUnlockBadge = true;
            if (levelText != null) {
                levelText.text = $"Wv.{waveReq}";
                levelText.color = new Color32(0x7A, 0x3D, 0x10, 0xFF);
            }
            if (lockOverlay != null) lockOverlay.SetActive(true);
        } else if (level >= PlayerProfileManager.MaxUpgradeLevel) {
            canAffordAction = false;
            if (levelText != null) {
                levelText.text = "MAX";
                levelText.color = new Color32(0x7A, 0x46, 0x00, 0xFF);
            }
            if (lockOverlay != null) lockOverlay.SetActive(false);
        } else {
            int upgradeCost = profileManager.GetUpgradeCost(troopData.TroopName);
            canAffordAction = profileManager.Gold >= upgradeCost;
            if (levelText != null) {
                levelText.text = $"Lv.{level}";
                levelText.color = UIStyleTokens.InkEspresso;
            }
            if (lockOverlay != null) lockOverlay.SetActive(false);
        }

        if (upgradeBadge != null) {
            upgradeBadge.SetActive(canAffordAction);
            var badgeImg = upgradeBadge.GetComponent<Image>();
            if (badgeImg != null) {
                if (isUnlockBadge) {
                    if (unlockBadgeSprite != null) badgeImg.sprite = unlockBadgeSprite;
                    badgeImg.color = new Color32(0xFF, 0xC8, 0x32, 0xFF); // Distinct gold tint for Unlock Early (UI-25)
                } else {
                    if (upgradeBadgeSprite != null) badgeImg.sprite = upgradeBadgeSprite;
                    badgeImg.color = Color.white;
                }
            }
        }
        RefreshVisualTint();
    }

    private void RefreshVisualTint() {
        bool unlocked = troopData != null && profileManager != null && profileManager.IsTroopUnlocked(troopData.TroopName);
        if (portraitImage != null) {
            portraitImage.color = unlocked ? Color.white : new Color(0.62f, 0.57f, 0.52f, 0.90f);
        }
        if (cardFrameImage != null) {
            if (isSelected) cardFrameImage.color = Color.white;
            else cardFrameImage.color = unlocked ? new Color(0.98f, 0.96f, 0.92f, 1f) : new Color(0.86f, 0.82f, 0.76f, 1f);
        }
    }

    private void HandleSelected() {
        if (troopData == null) return;
        HapticsHelper.LightImpact();
        cardJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());
        onSelected?.Invoke(troopData);
    }
}
