#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Editor-only manual playtest menu for Bastion Bash.
/// Loads an isolated temporary save with typical troops, levels, and Gold for key waves.
/// Never touches the player's real save and never ships in a build (Assets/Scripts/Editor/).
/// </summary>
[InitializeOnLoad]
public static class BastionBashTestMenu {
    private static int pendingWave = -1;
    private static string activeTempSavePath;

    static BastionBashTestMenu() {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state) {
        if (state == PlayModeStateChange.EnteredPlayMode && pendingWave > 0) {
            int wave = pendingWave;
            pendingWave = -1;
            EditorApplication.delayCall += () => ApplyAndStartWave(wave);
        } else if (state == PlayModeStateChange.EnteredEditMode) {
            CleanupTempSave();
        }
    }

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 1 (Tutorial)")]
    private static void TestWave1() => LaunchTestWave(1);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 10 (Slime Queen Boss)")]
    private static void TestWave10() => LaunchTestWave(10);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 17 (Ch2 Peak)")]
    private static void TestWave17() => LaunchTestWave(17);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 24 (Ch3 Mid)")]
    private static void TestWave24() => LaunchTestWave(24);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 30 (Necromancer Boss)")]
    private static void TestWave30() => LaunchTestWave(30);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 34 (Ch4 Spike)")]
    private static void TestWave34() => LaunchTestWave(34);

    [MenuItem("Bastion Bash/Test Wave Saves/Wave 40 (Bone Titan Final Boss)")]
    private static void TestWave40() => LaunchTestWave(40);

    [MenuItem("Bastion Bash/Test Wave Saves/Restore Real Save Path")]
    private static void RestoreRealSaveMenu() {
        CleanupTempSave();
        Debug.Log("[BastionBashTestMenu] Real save path restored.");
    }

    private static void LaunchTestWave(int waveNumber) {
        string tempPath = Path.Combine(Path.GetTempPath(), $"bastionbash_manual_w{waveNumber}.json");
        activeTempSavePath = tempPath;
        SaveManager.SetCustomPathForTesting(tempPath);

        PlayerData data = BuildTypicalSave(waveNumber);
        SaveManager.Save(data);

        if (EditorApplication.isPlaying) {
            ApplyAndStartWave(waveNumber);
        } else {
            pendingWave = waveNumber;
            EditorApplication.isPlaying = true;
        }
    }

    private static void ApplyAndStartWave(int waveNumber) {
        if (string.IsNullOrEmpty(activeTempSavePath)) {
            activeTempSavePath = Path.Combine(Path.GetTempPath(), $"bastionbash_manual_w{waveNumber}.json");
        }
        SaveManager.SetCustomPathForTesting(activeTempSavePath);

        var splash = UnityEngine.Object.FindAnyObjectByType<SplashIntroController>(FindObjectsInactive.Include);
        if (splash != null) splash.gameObject.SetActive(false);

        var pm = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
        var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        if (pm == null || gm == null) {
            Debug.LogWarning("[BastionBashTestMenu] Open GameScene before using test wave saves.");
            return;
        }

        PlayerData data = BuildTypicalSave(waveNumber);
        var fi = typeof(PlayerProfileManager).GetField("savedData", BindingFlags.NonPublic | BindingFlags.Instance);
        fi?.SetValue(pm, data);
        SaveManager.Save(data);

        var howTo = UnityEngine.Object.FindAnyObjectByType<HowToPlayUI>(FindObjectsInactive.Include);
        if (howTo != null && howTo.IsOpen) howTo.Close();

        gm.EnterMainMenu();
        gm.StartWave(waveNumber);

        string levels = string.Join(", ", data.troopLevels.Select(e => $"{TroopDisplay.FormatName(e.troopName)} Lv.{e.level}"));
        Debug.Log($"[BastionBashTestMenu] Loaded TEMPORARY save for Wave {waveNumber} (Gold={data.gold}, Troops: {levels}). Real save untouched -> {activeTempSavePath}");
    }

    private static void CleanupTempSave() {
        SaveManager.FlushPendingSaves();
        SaveManager.SetCustomPathForTesting(null);
        if (!string.IsNullOrEmpty(activeTempSavePath) && File.Exists(activeTempSavePath)) {
            try { File.Delete(activeTempSavePath); } catch { }
        }
        activeTempSavePath = null;
    }

    public static PlayerData BuildTypicalSave(int targetWave) {
        var d = SaveManager.CreateDefaultData();
        int cleared = Math.Max(0, targetWave - 1);
        d.wavesCleared = cleared;
        d.selectedWave = targetWave;
        d.waveStars = Enumerable.Repeat(2, cleared).ToList();
        d.tutorialSeen = true;
        // Let W10 show the first-shield tutorial card if desired; skip it on later waves.
        d.bossShieldTutorialSeen = targetWave > 10;

        (string name, int req)[] sched = {
            ("Man_Sword", 0), ("Man_Knife", 2), ("Man_Bow", 5), ("Man_StoneShield", 7),
            ("Man_Spear", 14), ("Man_Crossbow", 19), ("Man_StoneHammer", 27)
        };
        d.unlockedTroopNames = sched.Where(s => s.req <= cleared).Select(s => s.name).ToList();
        int totalGoldEarned = 60;
        for (int w = 1; w <= cleared; w++) {
            bool isBoss = w % 10 == 0;
            int baseR = isBoss ? 150 + w * 12 : 40 + w * 8;
            int pre = Mathf.RoundToInt(baseR * 1.5f) + CampaignBalance.GetStarBonusGold(w, 2);
            float mult = StarMilestoneManager.GetGoldMultiplier(w * 2);
            totalGoldEarned += Mathf.RoundToInt(pre * mult);
        }
        d.gold = totalGoldEarned;
        d.troopLevels = d.unlockedTroopNames.Select(n => new TroopUpgradeEntry { troopName = n, level = 1 }).ToList();
        while (true) {
            int lowIdx = -1, lowLv = int.MaxValue;
            for (int i = 0; i < d.troopLevels.Count; i++) {
                if (d.troopLevels[i].level < PlayerProfileManager.MaxUpgradeLevel && d.troopLevels[i].level < lowLv) {
                    lowLv = d.troopLevels[i].level;
                    lowIdx = i;
                }
            }
            if (lowIdx < 0) break;
            int cost = PlayerProfileManager.GetUpgradeCostForLevel(lowLv);
            if (d.gold < cost) break;
            d.gold -= cost;
            var e = d.troopLevels[lowIdx];
            e.level++;
            d.troopLevels[lowIdx] = e;
        }
        return d;
    }
}
#endif
