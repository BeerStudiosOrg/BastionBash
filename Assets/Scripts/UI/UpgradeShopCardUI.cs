using System;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpgradeShopCardUI : MonoBehaviour {
    [SerializeField] private Image cardFrameImage;
    [SerializeField] private Image portraitImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI statsText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private Button actionButton;
    [SerializeField] private Image actionButtonImage;
    [SerializeField] private Sprite upgradeSprite;
    [SerializeField] private Sprite unlockSprite;
    [SerializeField] private Sprite disabledSprite;
    [SerializeField] private UIButtonJuice actionJuice;
    [SerializeField] private TextMeshProUGUI actionButtonText;

    private TroopData troopData;
    private PlayerProfileManager profileManager;
    private Action onActionCompleted;

    private void Awake() {
        if (actionJuice == null && actionButton != null) actionJuice = actionButton.GetComponent<UIButtonJuice>();
        if (actionButton != null) {
            actionButton.onClick.AddListener(OnActionClicked);
        }
    }

    public void Bind(TroopData data, PlayerProfileManager profile, Action refreshCallback) {
        troopData = data;
        profileManager = profile;
        onActionCompleted = refreshCallback;
        Refresh();
    }

    public void Refresh() {
        if (troopData == null || profileManager == null) return;

        if (portraitImage != null && troopData.TroopIcon != null) {
            portraitImage.sprite = troopData.TroopIcon;
            portraitImage.preserveAspect = true;
        }

        string displayName = TroopDisplay.FormatName(troopData.TroopName);
        bool unlocked = profileManager.IsTroopUnlocked(troopData.TroopName);
        int level = profileManager.GetTroopLevel(troopData.TroopName);

        float mult = TroopBrain.GetUpgradeMultiplier(level);
        int scaledHp = Mathf.RoundToInt(troopData.MaxHealth * mult);
        int scaledDmg = Mathf.RoundToInt(troopData.AttackDamage * mult);
        bool canPreviewNext = unlocked && level < PlayerProfileManager.MaxUpgradeLevel;
        float nextMult = TroopBrain.GetUpgradeMultiplier(level + 1);
        string hpNext = canPreviewNext ? $"<color=#217534>→{Mathf.RoundToInt(troopData.MaxHealth * nextMult)}</color>" : string.Empty;
        string dmgNext = canPreviewNext ? $"<color=#217534>→{Mathf.RoundToInt(troopData.AttackDamage * nextMult)}</color>" : string.Empty;
        string dmgColor = CampaignBalance.DamageTypeHexColorOnLight(troopData.DamageType);
        string range = troopData.AttackRange >= TroopCombat.RangedAttackThreshold ? "Ranged" : "Melee";

        if (nameText != null) nameText.text = $"{displayName}  <size=78%><color=#1D608C>•  {troopData.Cost} Energy  •  {range}</color></size>";
        if (statsText != null) {
            statsText.text =
                $"<color=#2E1F14>HP {scaledHp}{hpNext}  |  DMG {scaledDmg}{dmgNext}</color> <color={dmgColor}>{CampaignBalance.DamageTypeLabel(troopData.DamageType)}</color>  <color=#5C4430>|  {CampaignBalance.ArmorTypeLabel(troopData.ArmorType)}  |</color>  <color=#9C6006>Strong vs {TroopDisplay.StrongAgainst(troopData.DamageType)}</color>";
        }

        if (portraitImage != null) {
            portraitImage.color = unlocked ? Color.white : new Color(0.60f, 0.56f, 0.50f, 0.92f);
        }
        if (cardFrameImage != null) {
            cardFrameImage.color = unlocked ? Color.white : new Color(0.88f, 0.84f, 0.76f, 1f);
        }

        if (!unlocked) {
            int waveReq = profileManager.GetUnlockWaveRequirement(troopData.TroopName);
            int unlockCost = profileManager.GetUnlockGoldCost(troopData.TroopName);
            bool canUnlock = profileManager.Gold >= unlockCost;
            if (levelText != null) {
                levelText.text = $"LOCKED  (Free at Wave {waveReq})";
                levelText.color = new Color(0.64f, 0.34f, 0.10f, 1f);
            }
            if (actionButtonText != null) actionButtonText.text = $"UNLOCK  {unlockCost} G";
            if (actionButton != null) actionButton.interactable = canUnlock;
            if (actionButtonImage != null) {
                actionButtonImage.sprite = canUnlock && unlockSprite != null ? unlockSprite : (disabledSprite != null ? disabledSprite : actionButtonImage.sprite);
                actionButtonImage.color = canUnlock ? Color.white : new Color(0.76f, 0.74f, 0.70f, 1f);
            }
        } else if (level >= PlayerProfileManager.MaxUpgradeLevel) {
            if (levelText != null) {
                levelText.text = "MAX LEVEL 10  •  MASTERED";
                levelText.color = new Color(0.62f, 0.38f, 0.04f, 1f);
            }
            if (actionButtonText != null) actionButtonText.text = "MAXED";
            if (actionButton != null) actionButton.interactable = false;
            if (actionButtonImage != null) {
                actionButtonImage.sprite = disabledSprite != null ? disabledSprite : actionButtonImage.sprite;
                actionButtonImage.color = new Color(0.88f, 0.80f, 0.60f, 1f);
            }
        } else {
            int upgradeCost = profileManager.GetUpgradeCost(troopData.TroopName);
            bool canUpgrade = profileManager.Gold >= upgradeCost;
            if (levelText != null) {
                levelText.text = $"LV {level} / {PlayerProfileManager.MaxUpgradeLevel}   (+12% HP & DMG per level)";
                levelText.color = new Color(0.11f, 0.38f, 0.55f, 1f);
            }
            if (actionButtonText != null) actionButtonText.text = $"UPGRADE  {upgradeCost} G";
            if (actionButton != null) actionButton.interactable = canUpgrade;
            if (actionButtonImage != null) {
                actionButtonImage.sprite = canUpgrade && upgradeSprite != null ? upgradeSprite : (disabledSprite != null ? disabledSprite : actionButtonImage.sprite);
                actionButtonImage.color = canUpgrade ? Color.white : new Color(0.76f, 0.74f, 0.70f, 1f);
            }
        }
    }

    private void OnActionClicked() {
        if (troopData == null || profileManager == null) return;
        actionJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());

        bool changed = profileManager.IsTroopUnlocked(troopData.TroopName)
            ? profileManager.TryUpgradeTroop(troopData.TroopName)
            : profileManager.TryUnlockTroopWithGold(troopData.TroopName);

        if (changed) {
            onActionCompleted?.Invoke();
        }
    }
}
