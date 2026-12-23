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
}

public class PlayerProfileManager : MonoBehaviour {
    public const int MaxUpgradeLevel = 10;
    public const int TotalCampaignWaves = 40;

    [Header("Game Database")]
    [SerializeField] private List<TroopData> allAvailableTroops = new List<TroopData>();

    private PlayerData savedData;

    private static readonly (string troopName, int waveMilestone, int earlyGoldCost)[] UnlockSchedule = {
        ("Man_Sword", 0, 0),
        ("Man_Knife", 1, 60),
        ("Man_Spear", 3, 100),
        ("Man_Bow", 5, 140),
        ("Man_StoneShield", 8, 200),
        ("Man_Crossbow", 12, 280),
        ("Man_StoneHammer", 16, 360)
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
    public IReadOnlyList<TroopData> AllAvailableTroops => allAvailableTroops;
    public bool TutorialSeen {
        get { EnsureInitialized(); return savedData.tutorialSeen; }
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

    public int GetUpgradeCost(string troopName) {
        int currentLevel = GetTroopLevel(troopName);
        if (currentLevel >= MaxUpgradeLevel) return 0;
        return 50 * currentLevel;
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

        int baseReward = isBossWave ? 150 + waveNumber * 12 : 40 + waveNumber * 8;
        int totalGold = isFirstClear ? Mathf.RoundToInt(baseReward * 1.5f) : baseReward;

        int newStars = RecordStars(waveNumber, stars, out int previousBest);
        int starBonus = CampaignBalance.GetStarBonusGold(waveNumber, newStars);
        totalGold += starBonus;
        savedData.gold += totalGold;

        string unlockedTroop = CheckAndApplyMilestoneUnlocks(savedData.wavesCleared);
        SaveAndBroadcast(unlockedTroop);

        return new WaveRewardResult {
            waveNumber = waveNumber,
            goldEarned = totalGold,
            isFirstClear = isFirstClear,
            newlyUnlockedTroopName = unlockedTroop,
            stars = Mathf.Clamp(stars, 0, CampaignBalance.MaxStars),
            previousBestStars = previousBest,
            starBonusGold = starBonus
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
