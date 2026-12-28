using System.Collections.Generic;
using MyLib.Events;
using UnityEngine;

public struct WaveRewardResult {
    public int waveNumber;
    public int goldEarned;
    public bool isFirstClear;
    public string newlyUnlockedTroopName;
    public int stars;
    public int previousBestStars;
    public int starBonusGold;
    public int previousTotalStars;
    public int newTotalStars;
    public string newlyUnlockedPerkLabel;
}

public struct NextUnlockTeaserInfo {
    public bool hasTarget;
    public bool isTroop;
    public string troopName;
    public Sprite icon;
    public string label;
}

public class PlayerProfileManager : MonoBehaviour {
    public const int MaxUpgradeLevel = 10;
    public const int TotalCampaignWaves = 40;

    [Header("Game Database")]
    [SerializeField] private List<TroopData> allAvailableTroops = new List<TroopData>();

    private PlayerData savedData;

    private static readonly (string troopName, int waveMilestone, int earlyGoldCost)[] UnlockSchedule = {
        ("Man_Sword", 0, 0),
        ("Man_Knife", 2, 140),
        ("Man_Bow", 5, 300),
        ("Man_StoneShield", 7, 550),
        ("Man_Spear", 14, 1100),
        ("Man_Crossbow", 19, 1900),
        ("Man_StoneHammer", 27, 3200)
    };

    public int WavesCleared {
        get { EnsureInitialized(); return savedData.wavesCleared; }
    }
    public int SelectedWave {
        get { EnsureInitialized(); return Mathf.Clamp(savedData.selectedWave, 1, TotalCampaignWaves); }
    }
    public int MaxReachableWave => Mathf.Clamp(WavesCleared + 1, 1, TotalCampaignWaves);
    public int Gold {
        get { EnsureInitialized(); return savedData.gold; }
    }
    public bool RemoveAdsPurchased {
        get { EnsureInitialized(); return savedData.removeAdsPurchased; }
    }
    public float MusicVolume {
        get { EnsureInitialized(); return Mathf.Clamp01(savedData.musicVolume); }
    }
    public float SfxVolume {
        get { EnsureInitialized(); return Mathf.Clamp01(savedData.sfxVolume); }
    }
    public void SetMusicVolume(float volume) {
        EnsureInitialized();
        savedData.hasAudioMixSettings = true;
        savedData.musicVolume = Mathf.Clamp01(volume);
        SaveManager.SaveAsync(savedData);
    }
    public void SetSfxVolume(float volume) {
        EnsureInitialized();
        savedData.hasAudioMixSettings = true;
        savedData.sfxVolume = Mathf.Clamp01(volume);
        SaveManager.SaveAsync(savedData);
    }
    public IReadOnlyList<TroopData> AllAvailableTroops => allAvailableTroops;
    public bool TutorialSeen {
        get { EnsureInitialized(); return savedData.tutorialSeen; }
    }
    public bool BossShieldTutorialSeen {
        get { EnsureInitialized(); return savedData.bossShieldTutorialSeen; }
    }
    public int TotalStars {
        get {
            EnsureInitialized();
            int total = 0;
            for (int i = 0; i < savedData.waveStars.Count; i++) total += savedData.waveStars[i];
            return total;
        }
    }
    public int MaxPossibleStars => TotalCampaignWaves * CampaignBalance.MaxStars;
    public float GoldMultiplier => StarMilestoneManager.GetGoldMultiplier(TotalStars);
    public float EnergyRegenMultiplier => StarMilestoneManager.GetEnergyRegenMultiplier(TotalStars);
    public int MaxEnergyBonus => StarMilestoneManager.GetMaxEnergyBonus(TotalStars);
    public float CitadelHpMultiplier => StarMilestoneManager.GetCitadelHpMultiplier(TotalStars);
    public float StartingEnergyBonus => StarMilestoneManager.GetStartingEnergyBonus(TotalStars);

    public NextUnlockTeaserInfo GetNextUnlockTeaser(int currentWaveNumber) {
        EnsureInitialized();
        int clampedWave = Mathf.Clamp(currentWaveNumber, 1, TotalCampaignWaves);

        for (int i = 0; i < UnlockSchedule.Length; i++) {
            var entry = UnlockSchedule[i];
            if (IsTroopUnlocked(entry.troopName)) continue;

            int availableOnWave = entry.waveMilestone + 1;
            int remaining = Mathf.Max(1, availableOnWave - clampedWave);
            string waveWord = remaining == 1 ? "Wave" : "Waves";
            Sprite icon = null;
            for (int t = 0; t < allAvailableTroops.Count; t++) {
                if (allAvailableTroops[t] != null && allAvailableTroops[t].TroopName == entry.troopName) {
                    icon = allAvailableTroops[t].TroopIcon;
                    break;
                }
            }
            return new NextUnlockTeaserInfo {
                hasTarget = true,
                isTroop = true,
                troopName = entry.troopName,
                icon = icon,
                label = $"Next Troop: {remaining} {waveWord} to {TroopDisplay.FormatName(entry.troopName)}"
            };
        }

        int totalStars = TotalStars;
        if (StarMilestoneManager.TryGetNextPerk(totalStars, out StarMilestonePerk perk)) {
            int starsNeeded = perk.requiredStars - totalStars;
            string starWord = starsNeeded == 1 ? "Star" : "Stars";
            return new NextUnlockTeaserInfo {
                hasTarget = true,
                isTroop = false,
                label = $"Next Perk: {starsNeeded} {starWord} to {perk.shortLabel}"
            };
        }

        return new NextUnlockTeaserInfo {
            hasTarget = false,
            isTroop = false,
            label = "All Troops & Star Perks Unlocked!"
        };
    }

    public bool IsCounterUnlockedForWave(int waveNumber) {
        EnsureInitialized();
        if (waveNumber < 1) return false;
        if (waveNumber <= savedData.wavesCleared) return true;
        return savedData.lostWaves != null && savedData.lostWaves.Contains(waveNumber);
    }

    public bool HasLostWave(int waveNumber) {
        EnsureInitialized();
        return savedData.lostWaves != null && savedData.lostWaves.Contains(waveNumber);
    }

    public int GetWaveStars(int waveNumber) {
        EnsureInitialized();
        int index = waveNumber - 1;
        if (index < 0 || index >= savedData.waveStars.Count) return 0;
        return Mathf.Clamp(savedData.waveStars[index], 0, CampaignBalance.MaxStars);
    }

    public void MarkTutorialSeen() {
        EnsureInitialized();
        if (savedData.tutorialSeen) return;
        savedData.tutorialSeen = true;
        SaveManager.SaveAsync(savedData);
    }

    public void MarkBossShieldTutorialSeen() {
        EnsureInitialized();
        if (savedData.bossShieldTutorialSeen) return;
        savedData.bossShieldTutorialSeen = true;
        SaveManager.SaveAsync(savedData);
    }

    /// <summary>Returns all roster troops sorted by unlock wave from UnlockSchedule (earliest first), keeping locked troops in order.</summary>
    public List<TroopData> GetTroopsSortedByUnlockOrder() {
        EnsureInitialized();
        var sorted = new List<TroopData>(allAvailableTroops.Count);
        for (int i = 0; i < allAvailableTroops.Count; i++) {
            if (allAvailableTroops[i] != null) sorted.Add(allAvailableTroops[i]);
        }
        sorted.Sort((a, b) => {
            int cmp = GetUnlockWaveRequirement(a.TroopName).CompareTo(GetUnlockWaveRequirement(b.TroopName));
            if (cmp != 0) return cmp;
            cmp = a.Cost.CompareTo(b.Cost);
            if (cmp != 0) return cmp;
            return string.Compare(a.TroopName, b.TroopName, System.StringComparison.Ordinal);
        });
        return sorted;
    }

    /// <summary>Returns the number of stars newly earned above the previous best.</summary>
    private int RecordStars(int waveNumber, int stars, out int previousBest) {
        previousBest = GetWaveStars(waveNumber);
        int clamped = Mathf.Clamp(stars, 0, CampaignBalance.MaxStars);
        if (clamped <= previousBest || waveNumber < 1) return 0;

        while (savedData.waveStars.Count < waveNumber) savedData.waveStars.Add(0);
        savedData.waveStars[waveNumber - 1] = clamped;
        return clamped - previousBest;
    }

    private void Awake() {
        savedData = SaveManager.Load();
    }

    public List<TroopData> GetUnlockedTroops() {
        EnsureInitialized();
        List<TroopData> unlockedAssets = new List<TroopData>();

        foreach (TroopData troop in allAvailableTroops) {
            if (troop != null && savedData.unlockedTroopNames.Contains(troop.TroopName)) {
                unlockedAssets.Add(troop);
            }
        }

        // Preserve any custom names if not matched in loop order
        if (unlockedAssets.Count == 0 && allAvailableTroops.Count > 0 && allAvailableTroops[0] != null) {
            unlockedAssets.Add(allAvailableTroops[0]);
        }

        return unlockedAssets;
    }

    public bool IsTroopUnlocked(string troopName) {
        EnsureInitialized();
        return savedData.unlockedTroopNames.Contains(troopName);
    }

    public int GetTroopLevel(string troopName) {
        EnsureInitialized();
        for (int i = 0; i < savedData.troopLevels.Count; i++) {
            if (savedData.troopLevels[i].troopName == troopName) {
                return Mathf.Clamp(savedData.troopLevels[i].level, 1, MaxUpgradeLevel);
            }
        }
        return 1;
    }

    public static int GetUpgradeCostForLevel(int currentLevel) {
        int lv = Mathf.Max(1, currentLevel);
        int extra = lv - 1;
        return 90 * lv + 25 * extra * extra;
    }

    public int GetUpgradeCost(string troopName) {
        int currentLevel = GetTroopLevel(troopName);
        if (currentLevel >= MaxUpgradeLevel) return 0;
        return GetUpgradeCostForLevel(currentLevel);
    }

    public int GetUnlockGoldCost(string troopName) {
        for (int i = 0; i < UnlockSchedule.Length; i++) {
            if (UnlockSchedule[i].troopName == troopName) {
                return UnlockSchedule[i].earlyGoldCost;
            }
        }
        return 150;
    }

    public int GetUnlockWaveRequirement(string troopName) {
        for (int i = 0; i < UnlockSchedule.Length; i++) {
            if (UnlockSchedule[i].troopName == troopName) {
                return UnlockSchedule[i].waveMilestone;
            }
        }
        return 1;
    }

    public bool TryUnlockTroopWithGold(string troopName) {
        EnsureInitialized();
        if (IsTroopUnlocked(troopName)) return false;

        int cost = GetUnlockGoldCost(troopName);
        if (savedData.gold < cost) return false;

        savedData.gold -= cost;
        savedData.unlockedTroopNames.Add(troopName);
        SetTroopLevelInternal(troopName, 1);
        SaveAndBroadcast(troopName);
        EventBus.Publish(new UnlockFanfareEvent());
        return true;
    }

    public bool TryUpgradeTroop(string troopName) {
        EnsureInitialized();
        if (!IsTroopUnlocked(troopName)) return false;

        int currentLevel = GetTroopLevel(troopName);
        if (currentLevel >= MaxUpgradeLevel) return false;

        int cost = GetUpgradeCost(troopName);
        if (savedData.gold < cost) return false;

        savedData.gold -= cost;
        SetTroopLevelInternal(troopName, currentLevel + 1);
        SaveAndBroadcast(string.Empty);
        EventBus.Publish(new UpgradePurchasedEvent());
        return true;
    }

    public void SetSelectedWave(int waveNumber) {
        EnsureInitialized();
        savedData.selectedWave = Mathf.Clamp(waveNumber, 1, MaxReachableWave);
        SaveManager.SaveAsync(savedData);
    }

    public void AddGold(int amount) {
        if (amount <= 0) return;
        EnsureInitialized();
        savedData.gold += amount;
        SaveAndBroadcast(string.Empty);
        EventBus.Publish(new GoldAwardedEvent { amount = amount });
    }

    public void SetRemoveAdsPurchased(bool purchased) {
        EnsureInitialized();
        savedData.removeAdsPurchased = purchased;
        SaveAndBroadcast(string.Empty);
    }

    public WaveRewardResult RecordWaveVictory(int waveNumber, bool isBossWave) {
        return RecordWaveVictory(waveNumber, isBossWave, 0);
    }

    /// <param name="stars">Star rating earned this attempt (1-3). 0 skips star tracking (legacy callers/tests).</param>
    public WaveRewardResult RecordWaveVictory(int waveNumber, bool isBossWave, int stars) {
        EnsureInitialized();

        bool isFirstClear = waveNumber > savedData.wavesCleared;
        if (isFirstClear) {
            savedData.wavesCleared = Mathf.Clamp(waveNumber, 0, TotalCampaignWaves);
        }
        savedData.selectedWave = Mathf.Clamp(waveNumber + 1, 1, MaxReachableWave);

        int previousTotalStars = TotalStars;
        int baseReward = isBossWave ? 150 + waveNumber * 12 : 40 + waveNumber * 8;
        int prePerkGold = isFirstClear ? Mathf.RoundToInt(baseReward * 1.5f) : baseReward;

        int newStars = RecordStars(waveNumber, stars, out int previousBest);
        int newTotalStars = TotalStars;
        int starBonus = CampaignBalance.GetStarBonusGold(waveNumber, newStars);
        prePerkGold += starBonus;

        // 15-Star Milestone Perk applies +10% on Victory payout (base, first-clear & star bonus), never on Consolation Gold.
        float goldMult = StarMilestoneManager.GetGoldMultiplier(newTotalStars);
        int totalGold = goldMult > 1f ? Mathf.RoundToInt(prePerkGold * goldMult) : prePerkGold;
        savedData.gold += totalGold;

        var newPerks = StarMilestoneManager.GetNewlyUnlockedPerks(previousTotalStars, newTotalStars);
        string perkLabel = string.Empty;
        if (newPerks.Count > 0) {
            var labels = new List<string>(newPerks.Count);
            for (int i = 0; i < newPerks.Count; i++) {
                labels.Add(newPerks[i].shortLabel);
            }
            perkLabel = string.Join(" + ", labels);
        }

        string unlockedTroop = CheckAndApplyMilestoneUnlocks(savedData.wavesCleared);
        SaveAndBroadcast(unlockedTroop);

        return new WaveRewardResult {
            waveNumber = waveNumber,
            goldEarned = totalGold,
            isFirstClear = isFirstClear,
            newlyUnlockedTroopName = unlockedTroop,
            stars = Mathf.Clamp(stars, 0, CampaignBalance.MaxStars),
            previousBestStars = previousBest,
            starBonusGold = starBonus,
            previousTotalStars = previousTotalStars,
            newTotalStars = newTotalStars,
            newlyUnlockedPerkLabel = perkLabel
        };
    }

    public WaveRewardResult RecordWaveDefeat(int waveNumber) {
        EnsureInitialized();
        if (waveNumber >= 1) {
            if (savedData.lostWaves == null) savedData.lostWaves = new List<int>();
            if (!savedData.lostWaves.Contains(waveNumber)) {
                savedData.lostWaves.Add(waveNumber);
            }
        }
        int consolationGold = 15 + waveNumber * 2;
        savedData.gold += consolationGold;
        SaveAndBroadcast(string.Empty);

        return new WaveRewardResult {
            waveNumber = waveNumber,
            goldEarned = consolationGold,
            isFirstClear = false,
            newlyUnlockedTroopName = string.Empty
        };
    }

    public void SetDatabase(List<TroopData> troops) {
        allAvailableTroops = troops ?? new List<TroopData>();
    }

    private string CheckAndApplyMilestoneUnlocks(int clearedWave) {
        string latestUnlocked = string.Empty;
        for (int i = 0; i < UnlockSchedule.Length; i++) {
            var entry = UnlockSchedule[i];
            if (entry.waveMilestone <= clearedWave &&
                !savedData.unlockedTroopNames.Contains(entry.troopName) &&
                allAvailableTroops.Exists(t => t != null && t.TroopName == entry.troopName)) {
                savedData.unlockedTroopNames.Add(entry.troopName);
                SetTroopLevelInternal(entry.troopName, 1);
                latestUnlocked = entry.troopName;
            }
        }
        return latestUnlocked;
    }

    private void SetTroopLevelInternal(string troopName, int level) {
        for (int i = 0; i < savedData.troopLevels.Count; i++) {
            if (savedData.troopLevels[i].troopName == troopName) {
                savedData.troopLevels[i] = new TroopUpgradeEntry {
                    troopName = troopName,
                    level = Mathf.Clamp(level, 1, MaxUpgradeLevel)
                };
                return;
            }
        }
        savedData.troopLevels.Add(new TroopUpgradeEntry {
            troopName = troopName,
            level = Mathf.Clamp(level, 1, MaxUpgradeLevel)
        });
    }

    private void SaveAndBroadcast(string unlockedTroop) {
        SaveManager.SaveAsync(savedData);
        EventBus.Publish(new CampaignUpdatedEvent {
            gold = savedData.gold,
            wavesCleared = savedData.wavesCleared,
            unlockedTroopName = unlockedTroop
        });
    }

    private void EnsureInitialized() {
        if (savedData == null) {
            savedData = SaveManager.Load();
        }
    }

    private void OnApplicationPause(bool paused) {
        if (paused) {
            SaveManager.FlushPendingSaves();
        }
    }

    private void OnApplicationQuit() {
        SaveManager.FlushPendingSaves();
    }
}
