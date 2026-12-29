using System;
using System.Collections.Generic;
using MyLib.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 2-Column Master-Detail Armory & Upgrades modal.
/// Left column: scrollable 2-column troop roster grid with portrait, energy cost, level/lock & upgrade badge.
/// Right column: spacious selected-unit inspector with icon-driven stat deltas, armor matchup, and 3D CTA.
/// </summary>
public class UpgradeShopUI : MonoBehaviour {
    [Header("Container & Roster")]
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private PlayerProfileManager profileManager;
    [SerializeField] private Transform cardsContainer;
    [SerializeField] private UpgradeShopCardUI cardPrefab;
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private AnimatedCounterTMP goldCounter;
    [SerializeField] private Button closeButton;

    [Header("Selected Unit Inspector")]
    [SerializeField] private Image inspectorPortrait;
    [SerializeField] private TextMeshProUGUI inspectorNameText;
    [SerializeField] private TextMeshProUGUI inspectorLevelBadgeText;
    [SerializeField] private TextMeshProUGUI inspectorRangeTagText;
    [SerializeField] private Image inspectorDamageIcon;
    [SerializeField] private TextMeshProUGUI inspectorDamageLabel;
    [SerializeField] private DamageTypeBadgeUI inspectorDamageBadge;
    [SerializeField] private Image inspectorArmorIcon;
    [SerializeField] private TextMeshProUGUI inspectorArmorLabel;
    [SerializeField] private Image inspectorStrongVsIcon;
    [SerializeField] private TextMeshProUGUI inspectorStrongVsText;
    [SerializeField] private Image inspectorWeakVsIcon;
    [SerializeField] private TextMeshProUGUI inspectorWeakVsText;
    [SerializeField] private TextMeshProUGUI inspectorHpText;
    [SerializeField] private TextMeshProUGUI inspectorDmgText;
    [SerializeField] private TextMeshProUGUI inspectorCostText;
    [SerializeField] private Image inspectorLevelBarFill;
    [SerializeField] private TextMeshProUGUI inspectorLevelProgressText;
    [SerializeField] private TextMeshProUGUI inspectorLockNoteText;
    [SerializeField] private Button actionButton;
    [SerializeField] private Image actionButtonImage;
    [SerializeField] private Image actionCoinIcon;
    [SerializeField] private TextMeshProUGUI actionButtonText;
    [SerializeField] private UIButtonJuice actionJuice;
    [SerializeField] private ScrollRect rosterScrollRect;
    [SerializeField] private Image scrollFadeBottom;

    [Header("Button & Semantic Sprites")]
    [SerializeField] private Sprite upgradeBtnSprite;
    [SerializeField] private Sprite unlockBtnSprite;
    [SerializeField] private Sprite disabledBtnSprite;
    [SerializeField] private Sprite slashIconSprite;
    [SerializeField] private Sprite pierceIconSprite;
    [SerializeField] private Sprite bluntIconSprite;
    [SerializeField] private Sprite armorNoneSprite;
    [SerializeField] private Sprite armorLightSprite;
    [SerializeField] private Sprite armorHeavySprite;
    [SerializeField] private Material headingMat;
    [SerializeField] private Material goldBtnMat;

    private readonly List<UpgradeShopCardUI> cards = new List<UpgradeShopCardUI>(8);
    private TroopData selectedTroop;
    private Action onClosedCallback;

    public bool IsOpen => shopPanel != null && shopPanel.activeInHierarchy;
    public string SelectedTroopName => selectedTroop != null ? selectedTroop.TroopName : string.Empty;

    private void Awake() {
        if (goldCounter != null) goldCounter.ConfigureFormat("{0}");
        if (closeButton != null) closeButton.onClick.AddListener(CloseShop);
        if (actionButton != null) actionButton.onClick.AddListener(OnInspectorActionClicked);
        if (rosterScrollRect != null) rosterScrollRect.onValueChanged.AddListener(HandleRosterScrolled);
        if (shopPanel != null) shopPanel.SetActive(false);
    }

    private void HandleRosterScrolled(Vector2 normalizedPos) {
        if (scrollFadeBottom == null || rosterScrollRect == null) return;
        bool canScroll = rosterScrollRect.content != null && rosterScrollRect.viewport != null &&
                         rosterScrollRect.content.rect.height > rosterScrollRect.viewport.rect.height + 4f;
        float alpha = canScroll ? Mathf.Clamp01(normalizedPos.y * 6f) : 0f;
        Color c = scrollFadeBottom.color;
        c.a = alpha;
        scrollFadeBottom.color = c;
        scrollFadeBottom.enabled = alpha > 0.02f;
    }

    private void OnEnable() {
        EventBus.Subscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        EventBus.Subscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void OnDisable() {
        EventBus.Unsubscribe<CampaignUpdatedEvent>(HandleCampaignUpdated);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleGameStateChanged);
    }

    private void HandleGameStateChanged(GameStateChangedEvent evt) {
        if (evt.state == GameState.WavePlaying && IsOpen) {
            CloseShopSilently();
        }
    }

    private void HandleCampaignUpdated(CampaignUpdatedEvent _) {
        if (shopPanel != null && shopPanel.activeSelf) {
            RefreshAll(false);
        }
    }

    public void OpenShop(Action onClosed = null) {
        OpenShop(onClosed, null);
    }

    public void OpenShop(Action onClosed, string preselectTroopName) {
        onClosedCallback = onClosed;
        BuildCardsIfNeeded();

        if (!string.IsNullOrEmpty(preselectTroopName)) {
            TroopData match = FindTroopByName(preselectTroopName);
            if (match != null) selectedTroop = match;
        }
        if (selectedTroop == null && cards.Count > 0) {
            selectedTroop = cards[0].Data;
        }

        if (shopPanel != null) shopPanel.SetActive(true);
        RefreshAll(true);
        Canvas.ForceUpdateCanvases();
        if (rosterScrollRect != null) HandleRosterScrolled(rosterScrollRect.normalizedPosition);
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null && closeButton != null) {
            es.SetSelectedGameObject(closeButton.gameObject);
        }
    }

    public void SelectTroop(TroopData data) {
        if (data == null) return;
        selectedTroop = data;
        RefreshSelectionAndInspector();
    }

    public void CloseShop() {
        EventBus.Publish(new UIClickEvent());
        if (shopPanel != null) shopPanel.SetActive(false);
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(null);
        var cb = onClosedCallback;
        onClosedCallback = null;
        cb?.Invoke();
    }

    private void CloseShopSilently() {
        if (shopPanel != null) shopPanel.SetActive(false);
        onClosedCallback = null;
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es != null) es.SetSelectedGameObject(null);
    }

    private void BuildCardsIfNeeded() {
        if (cardsContainer == null || cardPrefab == null || profileManager == null) return;
        if (cards.Count > 0) return;

        for (int i = cardsContainer.childCount - 1; i >= 0; i--) {
            Destroy(cardsContainer.GetChild(i).gameObject);
        }

        var orderedTroops = profileManager.GetTroopsSortedByUnlockOrder();
        foreach (TroopData troop in orderedTroops) {
            if (troop == null) continue;
            UpgradeShopCardUI card = Instantiate(cardPrefab, cardsContainer);
            card.Bind(troop, profileManager, SelectTroop);
            cards.Add(card);
        }
    }

    public void RefreshAll() => RefreshAll(false);

    public void RefreshAll(bool instant) {
        if (profileManager != null) {
            if (goldCounter != null) {
                goldCounter.SetValue(profileManager.Gold, instant);
            } else if (goldText != null) {
                goldText.text = profileManager.Gold.ToString();
            }
        }
        for (int i = 0; i < cards.Count; i++) {
            cards[i].Refresh();
        }
        if (selectedTroop == null && cards.Count > 0) {
            selectedTroop = cards[0].Data;
        }
        RefreshSelectionAndInspector();
    }

    private void RefreshSelectionAndInspector() {
        for (int i = 0; i < cards.Count; i++) {
            cards[i].SetSelected(selectedTroop != null && cards[i].Data == selectedTroop);
        }
        if (selectedTroop == null || profileManager == null) return;

        bool unlocked = profileManager.IsTroopUnlocked(selectedTroop.TroopName);
        int level = profileManager.GetTroopLevel(selectedTroop.TroopName);
        float mult = TroopBrain.GetUpgradeMultiplier(level);
        int curHp = Mathf.RoundToInt(selectedTroop.MaxHealth * mult);
        int curDmg = Mathf.RoundToInt(selectedTroop.AttackDamage * mult);

        bool canPreviewNext = unlocked && level < PlayerProfileManager.MaxUpgradeLevel;
        float nextMult = TroopBrain.GetUpgradeMultiplier(level + 1);
        int nextHp = Mathf.RoundToInt(selectedTroop.MaxHealth * nextMult);
        int nextDmg = Mathf.RoundToInt(selectedTroop.AttackDamage * nextMult);

        if (inspectorPortrait != null && selectedTroop.TroopIcon != null) {
            inspectorPortrait.sprite = selectedTroop.TroopIcon;
            inspectorPortrait.preserveAspect = true;
            inspectorPortrait.color = unlocked ? Color.white : new Color(0.62f, 0.58f, 0.52f, 0.92f);
        }
        if (inspectorNameText != null) inspectorNameText.text = TroopDisplay.FormatName(selectedTroop.TroopName).ToUpperInvariant();
        if (inspectorLevelBadgeText != null) inspectorLevelBadgeText.text = unlocked ? $"LV {level}" : "LOCKED";
        if (inspectorRangeTagText != null) inspectorRangeTagText.text = selectedTroop.AttackRange >= TroopCombat.RangedAttackThreshold ? "RANGED" : "MELEE";

        if (inspectorDamageBadge != null) {
            inspectorDamageBadge.gameObject.SetActive(true);
            inspectorDamageBadge.SetDamageType(selectedTroop.DamageType, iconOnly: false);
            if (inspectorDamageIcon != null) inspectorDamageIcon.gameObject.SetActive(false);
            if (inspectorDamageLabel != null) inspectorDamageLabel.gameObject.SetActive(false);
        } else {
            if (inspectorDamageIcon != null) inspectorDamageIcon.sprite = GetDamageSprite(selectedTroop.DamageType);
            if (inspectorDamageLabel != null) {
                inspectorDamageLabel.text = DamageTypeBadgeUI.FullBadgeLabel(selectedTroop.DamageType);
                inspectorDamageLabel.color = UIStyleTokens.BadgeColor(selectedTroop.DamageType);
            }
        }
        if (inspectorArmorIcon != null) inspectorArmorIcon.sprite = GetArmorSprite(selectedTroop.ArmorType);
        if (inspectorArmorLabel != null) inspectorArmorLabel.text = CampaignBalance.ArmorTypeLabel(selectedTroop.ArmorType);

        ArmorType strongArmor = TroopDisplay.StrongAgainstArmorType(selectedTroop.DamageType);
        ArmorType weakArmor = TroopDisplay.WeakAgainstArmorType(selectedTroop.DamageType);
        if (inspectorStrongVsIcon != null) inspectorStrongVsIcon.sprite = GetArmorSprite(strongArmor);
        if (inspectorStrongVsText != null) {
            inspectorStrongVsText.text = $"Strong vs: {CampaignBalance.ArmorTypeLabel(strongArmor)}";
        }
        if (inspectorWeakVsIcon != null) inspectorWeakVsIcon.sprite = GetArmorSprite(weakArmor);
        if (inspectorWeakVsText != null) {
            inspectorWeakVsText.text = $"Weak vs: {CampaignBalance.ArmorTypeLabel(weakArmor)}";
        }

        if (inspectorHpText != null) {
            inspectorHpText.text = canPreviewNext
                ? $"HP:  {curHp}  <size=110%><b>></b></size>  <color=#1E7A28>{nextHp} (+{nextHp - curHp})</color>"
                : $"HP:  {curHp}";
        }
        if (inspectorDmgText != null) {
            inspectorDmgText.text = canPreviewNext
                ? $"DMG:  {curDmg}  <size=110%><b>></b></size>  <color=#1E7A28>{nextDmg} (+{nextDmg - curDmg})</color>"
                : $"DMG:  {curDmg}";
        }
        if (inspectorCostText != null) {
            inspectorCostText.text = $"COST:  {selectedTroop.Cost} Energy";
        }

        if (inspectorLevelBarFill != null) {
            inspectorLevelBarFill.fillAmount = unlocked ? Mathf.Clamp01((float)level / PlayerProfileManager.MaxUpgradeLevel) : 0f;
        }
        if (inspectorLevelProgressText != null) {
            inspectorLevelProgressText.text = unlocked
                ? $"LV {level} / {PlayerProfileManager.MaxUpgradeLevel}"
                : $"UNLOCK TO START LV 1 / {PlayerProfileManager.MaxUpgradeLevel}";
        }

        if (!unlocked) {
            int waveReq = profileManager.GetUnlockWaveRequirement(selectedTroop.TroopName);
            int unlockCost = profileManager.GetUnlockGoldCost(selectedTroop.TroopName);
            bool canUnlock = profileManager.Gold >= unlockCost;
            if (inspectorLockNoteText != null) {
                inspectorLockNoteText.gameObject.SetActive(true);
                inspectorLockNoteText.text = $"Free after Wave {waveReq}";
            }
            if (actionButton != null) actionButton.interactable = canUnlock;
            if (actionCoinIcon != null) {
                actionCoinIcon.gameObject.SetActive(true);
                actionCoinIcon.enabled = true;
                actionCoinIcon.color = canUnlock ? Color.white : new Color(1f, 1f, 1f, 0.42f);
            }
            if (actionButtonText != null) {
                actionButtonText.text = $"UNLOCK EARLY  {unlockCost}";
                actionButtonText.color = canUnlock ? UIStyleTokens.CtaGoldText : new Color32(0xC8, 0xCF, 0xD6, 0xD8);
                Material mat = canUnlock ? goldBtnMat : headingMat;
                if (mat != null) actionButtonText.fontSharedMaterial = mat;
            }
            if (actionButtonImage != null) {
                actionButtonImage.sprite = canUnlock && unlockBtnSprite != null ? unlockBtnSprite : (disabledBtnSprite != null ? disabledBtnSprite : actionButtonImage.sprite);
                actionButtonImage.color = canUnlock ? Color.white : new Color(0.76f, 0.78f, 0.80f, 1f);
            }
        } else if (level >= PlayerProfileManager.MaxUpgradeLevel) {
            if (inspectorLockNoteText != null) {
                inspectorLockNoteText.gameObject.SetActive(true);
                inspectorLockNoteText.text = "MASTERED — MAX LEVEL";
            }
            if (actionButton != null) actionButton.interactable = false;
            if (actionCoinIcon != null) {
                actionCoinIcon.enabled = false;
                actionCoinIcon.gameObject.SetActive(false);
            }
            if (actionButtonText != null) {
                actionButtonText.text = "MAXED";
                actionButtonText.color = new Color32(0xE8, 0xDF, 0xC5, 0xE6);
                if (headingMat != null) actionButtonText.fontSharedMaterial = headingMat;
            }
            if (actionButtonImage != null) {
                actionButtonImage.sprite = disabledBtnSprite != null ? disabledBtnSprite : actionButtonImage.sprite;
                actionButtonImage.color = new Color(0.84f, 0.80f, 0.68f, 1f);
            }
        } else {
            int upgradeCost = profileManager.GetUpgradeCost(selectedTroop.TroopName);
            bool canUpgrade = profileManager.Gold >= upgradeCost;
            if (inspectorLockNoteText != null) inspectorLockNoteText.gameObject.SetActive(false);
            if (actionButton != null) actionButton.interactable = canUpgrade;
            if (actionCoinIcon != null) {
                actionCoinIcon.gameObject.SetActive(true);
                actionCoinIcon.enabled = true;
                actionCoinIcon.color = canUpgrade ? Color.white : new Color(1f, 1f, 1f, 0.42f);
            }
            if (actionButtonText != null) {
                actionButtonText.text = $"UPGRADE  {upgradeCost}";
                actionButtonText.color = canUpgrade ? UIStyleTokens.CtaWhiteText : new Color32(0xC8, 0xCF, 0xD6, 0xD8);
                if (headingMat != null) actionButtonText.fontSharedMaterial = headingMat;
            }
            if (actionButtonImage != null) {
                actionButtonImage.sprite = canUpgrade && upgradeBtnSprite != null ? upgradeBtnSprite : (disabledBtnSprite != null ? disabledBtnSprite : actionButtonImage.sprite);
                actionButtonImage.color = canUpgrade ? Color.white : new Color(0.76f, 0.78f, 0.80f, 1f);
            }
        }
        if (actionButtonText != null) {
            actionButtonText.ForceMeshUpdate(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(actionButtonText.rectTransform);
        }
        if (actionButton != null && actionButton.transform is RectTransform actRt) {
            LayoutRebuilder.ForceRebuildLayoutImmediate(actRt);
        }
    }

    private void OnInspectorActionClicked() {
        if (selectedTroop == null || profileManager == null) return;
        HapticsHelper.LightImpact();
        actionJuice?.TriggerPulse();
        EventBus.Publish(new UIClickEvent());

        bool changed = profileManager.IsTroopUnlocked(selectedTroop.TroopName)
            ? profileManager.TryUpgradeTroop(selectedTroop.TroopName)
            : profileManager.TryUnlockTroopWithGold(selectedTroop.TroopName);

        if (changed) RefreshAll(false);
    }

    private TroopData FindTroopByName(string name) {
        if (profileManager == null) return null;
        foreach (TroopData t in profileManager.AllAvailableTroops) {
            if (t != null && t.TroopName == name) return t;
        }
        return null;
    }

    private Sprite GetDamageSprite(DamageType dt) => dt switch {
        DamageType.Blunt => bluntIconSprite,
        DamageType.Slashing => slashIconSprite,
        _ => pierceIconSprite
    };

    private Sprite GetArmorSprite(ArmorType at) => at switch {
        ArmorType.Heavy => armorHeavySprite,
        ArmorType.Light => armorLightSprite,
        _ => armorNoneSprite
    };

    public static bool HasAnyAffordableAction(PlayerProfileManager profile) {
        if (profile == null) return false;
        foreach (TroopData t in profile.AllAvailableTroops) {
            if (t == null) continue;
            if (profile.IsTroopUnlocked(t.TroopName)) {
                int lv = profile.GetTroopLevel(t.TroopName);
                if (lv < PlayerProfileManager.MaxUpgradeLevel && profile.Gold >= profile.GetUpgradeCost(t.TroopName))
                    return true;
            } else {
                if (profile.Gold >= profile.GetUnlockGoldCost(t.TroopName))
                    return true;
            }
        }
        return false;
    }

    public static string FindBestRecommendedTroopName(PlayerProfileManager profile, DamageType recommendedDamage) {
        if (profile == null) return null;
        string fallbackUnlocked = null;
        string firstAffordableMatch = null;
        string firstMatch = null;
        foreach (TroopData t in profile.AllAvailableTroops) {
            if (t == null) continue;
            if (t.DamageType != recommendedDamage) continue;
            firstMatch ??= t.TroopName;
            bool unlocked = profile.IsTroopUnlocked(t.TroopName);
            if (unlocked) {
                fallbackUnlocked ??= t.TroopName;
                int lv = profile.GetTroopLevel(t.TroopName);
                if (lv < PlayerProfileManager.MaxUpgradeLevel && profile.Gold >= profile.GetUpgradeCost(t.TroopName))
                    firstAffordableMatch ??= t.TroopName;
            } else if (profile.Gold >= profile.GetUnlockGoldCost(t.TroopName)) {
                firstAffordableMatch ??= t.TroopName;
            }
        }
        return firstAffordableMatch ?? fallbackUnlocked ?? firstMatch;
    }
}
