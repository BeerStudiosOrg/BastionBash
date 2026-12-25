using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using MyLib.Events;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Reusable C6 Balance Playtest Harness for Siege Front.
/// Runs 6 fresh-save campaign strategies (W1..W40), the W8 fresh-save check,
/// and the maxed-roster Chapter 4 matrix (W31..W40) with zero ads, zero IAP, and zero cheats.
/// Uses isolated temporary save files so the player's real save.json is never mutated.
///
/// Invoke in Play Mode via menu: Tools/SiegeFront/Run C6 Balance Playtest Harness
/// Or from CLI: uloop execute-dynamic-code --code "SiegeFrontPlaytestHarness.StartFullSuite(); return \"STARTED\";"
/// </summary>
public static class SiegeFrontPlaytestHarness {
    public const string DefaultReportPath = "Logs/C6_BalanceReport.txt";

    private const float SimTimeScale = 16f;
    private const float MaxWaveSimSeconds = 200f;
    private const float DeployTickInterval = 0.35f; // simulated seconds between deploy checks
    private const int MaxRetriesPerWave = 2;
    private const int MaxFarmRunsPerWall = 3;

    public static bool IsRunning { get; private set; }
    public static string LastSummary { get; private set; } = string.Empty;
    public static string LastReportPath { get; private set; } = DefaultReportPath;

    private static StringBuilder report;
    private static Queue<Action> jobs;
    private static Action activeTick;
    private static int lastFrame = -1;
    private static string tempSavePath;
    private static bool previousRunInBackground;

    private static GameManager gm;
    private static BattleManager bm;
    private static WaveManager wm;
    private static PlayerProfileManager pm;
    private static Dictionary<string, TroopData> troopByName;

    [MenuItem("Tools/SiegeFront/Run C6 Balance Playtest Harness")]
    public static void MenuRunFullSuite() {
        if (!EditorApplication.isPlaying) {
            Debug.LogWarning("[C6Harness] Enter Play Mode with GameScene loaded before running the harness.");
            return;
        }
        StartFullSuite(DefaultReportPath);
    }

    public static void StopHarness() {
        EditorApplication.update -= UpdateLoop;
        activeTick = null;
        jobs = null;
        IsRunning = false;
        Time.timeScale = 1f;
        SaveManager.SetCustomPathForTesting(null);
        Application.runInBackground = previousRunInBackground;
    }

    public static void StartCh4MatrixOnly(string reportPath = "Logs/C6_Ch4Matrix.txt") {
        if (!EditorApplication.isPlaying) { Debug.LogError("[C6Harness] Must be in Play Mode."); return; }
        StopHarness();
        if (!BindSceneManagers()) { Debug.LogError("[C6Harness] Missing managers."); return; }
        previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        LastReportPath = reportPath;
        tempSavePath = Path.Combine(Path.GetTempPath(), $"sf_c6_ch4_{Guid.NewGuid():N}.json");
        SaveManager.SetCustomPathForTesting(tempSavePath);
        Time.timeScale = SimTimeScale;
        IsRunning = true;
        var splash = GameObject.Find("SplashScreen"); if (splash != null) splash.SetActive(false);

        report = new StringBuilder(4096);
        report.AppendLine($"=== C6 CH4 MATRIX ONLY ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) regenGrowth={CampaignBalance.EnergyRegenGrowthPerWave} ===");
        foreach (var kv in troopByName.OrderBy(k => k.Value.Cost)) {
            report.AppendLine($"  {kv.Value.TroopName,-16} cost={kv.Value.Cost,2} hp={kv.Value.MaxHealth,3} dmg={kv.Value.AttackDamage,3} cd={kv.Value.AttackCooldown:F1}");
        }
        var ch4Matrix = new Dictionary<string, Dictionary<int, (bool won, float dur, float hpRatio)>>();
        jobs = new Queue<Action>();
        string[] ch4Comps = {
            "only_sword", "only_knife", "only_spear", "only_bow", "only_crossbow", "only_hammer", "only_shield",
            "mix_tank_pierce", "mix_tank_blunt", "mix_counter_auto", "mix_slash_pierce"
        };
        foreach (string comp in ch4Comps) {
            string c = comp;
            jobs.Enqueue(() => BeginCh4CompRun(c, dict => ch4Matrix[c] = dict));
        }
        jobs.Enqueue(() => FinishSuite(new List<CampaignRunResult>(), false, 0, ch4Matrix, true));
        lastFrame = -1;
        EditorApplication.update += UpdateLoop;
        AdvanceJob();
    }

    public static void StartFullSuite(string reportPath = DefaultReportPath, bool includeCh4Matrix = true) {
        if (!EditorApplication.isPlaying) {
            Debug.LogError("[C6Harness] Must be in Play Mode.");
            return;
        }
        StopHarness();

        if (!BindSceneManagers()) {
            Debug.LogError("[C6Harness] Could not find GameManager/BattleManager/WaveManager/PlayerProfileManager.");
            return;
        }

        previousRunInBackground = Application.runInBackground;
        Application.runInBackground = true;
        LastReportPath = reportPath;
        tempSavePath = Path.Combine(Path.GetTempPath(), $"sf_c6_harness_{Guid.NewGuid():N}.json");
        SaveManager.SetCustomPathForTesting(tempSavePath);
        Time.timeScale = SimTimeScale;
        IsRunning = true;

        var splash = GameObject.Find("SplashScreen");
        if (splash != null) splash.SetActive(false);

        report = new StringBuilder(8192);
        report.AppendLine("=== SIEGE FRONT C6 BALANCE PLAYTEST REPORT ===");
        report.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        report.AppendLine($"Stronghold HP formula: {CampaignBalance.EnemyStrongholdBaseHp} + {CampaignBalance.EnemyStrongholdHpPerWave}*w");
        report.AppendLine($"Kill bounty energy: {CampaignBalance.KillBountyEnergy}");
        report.AppendLine($"Upgrade cost: 90 * level (Lv1->10 one troop = 4050, all 7 = 28350)");
        var bt = AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/BoneTitan.asset");
        report.AppendLine($"Bone Titan HP: {(bt != null ? bt.MaxHealth : -1)}");
        report.AppendLine("Troop stats (L1):");
        foreach (var kv in troopByName.OrderBy(k => k.Value.Cost)) {
            var td = kv.Value;
            float dps = td.AttackDamage / Mathf.Max(0.01f, td.AttackCooldown);
            report.AppendLine($"  {td.TroopName,-16} cost={td.Cost,2} hp={td.MaxHealth,3} dmg={td.AttackDamage,3} cd={td.AttackCooldown:F1} dps={dps:F1} dmgType={td.DamageType} armor={td.ArmorType}");
        }
        report.AppendLine();

        jobs = new Queue<Action>();

        // 1. Six fresh-save strategies
        string[] strategies = {
            "balanced_counter",
            "sword_only",
            "pure_knife",
            "ranged_focus",
            "tank_and_hammer",
            "spread_all_round"
        };
        var stratResults = new List<CampaignRunResult>();
        foreach (string strat in strategies) {
            string s = strat;
            jobs.Enqueue(() => BeginCampaignRun(s, maxRetries: s == "balanced_counter" ? MaxRetriesPerWave : 1,
                allowFarm: s == "balanced_counter", res => stratResults.Add(res)));
        }

        // 2. W8 fresh-save check (no replays, max 2 attempts on W8)
        bool w8FreshPassed = false;
        int w8Attempts = 0;
        jobs.Enqueue(() => BeginW8FreshCheck((ok, att) => { w8FreshPassed = ok; w8Attempts = att; }));

        // 3. Maxed-roster Chapter 4 matrix (W31..W40, all 7 Lv.10, 90 stars)
        var ch4Matrix = new Dictionary<string, Dictionary<int, (bool won, float dur, float hpRatio)>>();
        if (includeCh4Matrix) {
            string[] ch4Comps = {
                "only_sword", "only_knife", "only_spear", "only_bow", "only_crossbow", "only_hammer", "only_shield",
                "mix_tank_pierce", "mix_tank_blunt", "mix_counter_auto", "mix_slash_pierce"
            };
            foreach (string comp in ch4Comps) {
                string c = comp;
                jobs.Enqueue(() => BeginCh4CompRun(c, dict => ch4Matrix[c] = dict));
            }
        }

        // 4. Final summary & write report
        jobs.Enqueue(() => FinishSuite(stratResults, w8FreshPassed, w8Attempts, ch4Matrix, includeCh4Matrix));

        lastFrame = -1;
        EditorApplication.update += UpdateLoop;
        AdvanceJob();
    }

    private static bool BindSceneManagers() {
        gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
        wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        pm = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
        if (gm == null || bm == null || wm == null || pm == null) return false;

        troopByName = new Dictionary<string, TroopData>(StringComparer.OrdinalIgnoreCase);
        foreach (var td in pm.AllAvailableTroops) {
            if (td != null) troopByName[td.TroopName] = td;
        }
        return troopByName.Count > 0;
    }

    private static void ResetSave(PlayerData data) {
        var fi = typeof(PlayerProfileManager).GetField("savedData", BindingFlags.NonPublic | BindingFlags.Instance);
        fi?.SetValue(pm, data);
        SaveManager.Save(data);
    }

    private static void UpdateLoop() {
        if (!EditorApplication.isPlaying) {
            StopHarness();
            return;
        }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;

        if (Time.timeScale != SimTimeScale) Time.timeScale = SimTimeScale;
        activeTick?.Invoke();
    }

    private static void AdvanceJob() {
        activeTick = null;
        if (jobs == null || jobs.Count == 0) {
            StopHarness();
            return;
        }
        jobs.Dequeue().Invoke();
    }

    private sealed class CampaignRunResult {
        public string strategy;
        public int highestCleared;
        public int stalledWave;
        public int maxRetriesUsed;
        public int totalFarmRuns;
        public int threeStarCount;
        public int clearedRegularCount;
        public int regIn30to60;
        public float regDurSum;
        public float regDurMin = float.MaxValue;
        public float regDurMax;
        public int maxLevelAtW14;
        public float bossTimeW10, bossTimeW20, bossTimeW30, bossTimeW40;
        public readonly List<string> retriesNote = new List<string>();
        public readonly List<string> slowOrFastWaves = new List<string>();
        public string finalLevels = "";
    }

    private static void BeginCampaignRun(string strategy, int maxRetries, bool allowFarm, Action<CampaignRunResult> onDone) {
        ResetSave(SaveManager.CreateDefaultData());
        var res = new CampaignRunResult { strategy = strategy };

        int wave = 1;
        int retriesOnWave = 0;
        int farmRunsOnWave = 0;
        bool isFarming = false;
        int farmTargetWave = 1;
        int deployIndex = 0;
        float deployTimer = 0f;
        float simElapsed = 0f;
        bool waitingEnd = false;
        bool waveStarted = false;

        void StartAttempt(int w, bool farming) {
            isFarming = farming;
            farmTargetWave = w;
            deployIndex = 0;
            deployTimer = 0.05f;
            simElapsed = 0f;
            waitingEnd = false;
            waveStarted = true;
            gm.StartWave(w);
        }

        void DoUpgrades(int nextWave) {
            // Natural unlocks happen on wave clear. Early Gold unlocks are only bought if part of strategy.
            if (strategy == "pure_knife" && !pm.IsTroopUnlocked("Man_Knife")) {
                pm.TryUnlockTroopWithGold("Man_Knife");
            }
            if (strategy == "balanced_counter") {
                ApplyBalancedUpgrades(nextWave);
                return;
            }
            if (strategy == "spread_all_round") {
                for (int k = 0; k < 20; k++) {
                    var unlocked = pm.GetUnlockedTroops().Where(t => pm.GetTroopLevel(t.TroopName) < PlayerProfileManager.MaxUpgradeLevel)
                        .OrderBy(t => pm.GetTroopLevel(t.TroopName)).ThenBy(t => pm.GetUpgradeCost(t.TroopName)).FirstOrDefault();
                    if (unlocked == null || !pm.TryUpgradeTroop(unlocked.TroopName)) break;
                }
                return;
            }

            string[] prio = strategy switch {
                "sword_only" => new[] { "Man_Sword" },
                "pure_knife" => new[] { "Man_Knife", "Man_Sword" },
                "ranged_focus" => new[] { "Man_Crossbow", "Man_Bow", "Man_StoneShield", "Man_Sword" },
                "tank_and_hammer" => new[] { "Man_StoneHammer", "Man_StoneShield", "Man_Spear", "Man_Sword" },
                _ => new[] { "Man_Sword" }
            };
            for (int k = 0; k < 20; k++) {
                bool did = false;
                foreach (string name in prio) {
                    if (pm.IsTroopUnlocked(name) && pm.TryUpgradeTroop(name)) { did = true; break; }
                }
                if (!did) break;
            }
        }

        DoUpgrades(wave);
        StartAttempt(wave, false);

        activeTick = () => {
            if (!waveStarted) return;
            simElapsed += Time.deltaTime;

            if (gm.CurrentState == GameState.WavePlaying) {
                deployTimer -= Time.deltaTime;
                if (deployTimer <= 0f) {
                    deployTimer = DeployTickInterval;
                    TryDeployForStrategy(strategy, farmTargetWave, ref deployIndex);
                }
                if (simElapsed >= MaxWaveSimSeconds) {
                    // Timeout counts as loss (prevents infinite stall)
                    FinishAttempt(false);
                }
            } else if (!waitingEnd && (gm.CurrentState == GameState.WaveWin || gm.CurrentState == GameState.WaveLost)) {
                waitingEnd = true;
                FinishAttempt(gm.CurrentState == GameState.WaveWin);
            }
        };

        void FinishAttempt(bool won) {
            if (isFarming) {
                if (won) res.totalFarmRuns++;
                DoUpgrades(wave);
                StartAttempt(wave, false);
                return;
            }

            if (won) {
                res.highestCleared = Math.Max(res.highestCleared, wave);
                int stars = gm.LastWaveReward.stars;
                if (stars == 3) res.threeStarCount++;
                if (wave % 10 != 0) {
                    res.clearedRegularCount++;
                    res.regDurSum += simElapsed;
                    if (simElapsed < res.regDurMin) res.regDurMin = simElapsed;
                    if (simElapsed > res.regDurMax) res.regDurMax = simElapsed;
                    if (simElapsed >= 30f && simElapsed <= 60f) res.regIn30to60++;
                    else res.slowOrFastWaves.Add($"W{wave}:{simElapsed:F0}s");
                } else {
                    if (wave == 10) res.bossTimeW10 = simElapsed;
                    if (wave == 20) res.bossTimeW20 = simElapsed;
                    if (wave == 30) res.bossTimeW30 = simElapsed;
                    if (wave == 40) res.bossTimeW40 = simElapsed;
                }
                if (retriesOnWave > 0) res.retriesNote.Add($"W{wave}:{retriesOnWave}r");
                if (retriesOnWave > res.maxRetriesUsed) res.maxRetriesUsed = retriesOnWave;

                if (wave == 14) {
                    res.maxLevelAtW14 = pm.GetUnlockedTroops().Max(t => pm.GetTroopLevel(t.TroopName));
                }

                if (wave >= 40) {
                    res.finalLevels = FormatTroopLevels();
                    AppendCampaignResult(res);
                    onDone?.Invoke(res);
                    AdvanceJob();
                    return;
                }

                wave++;
                retriesOnWave = 0;
                farmRunsOnWave = 0;
                DoUpgrades(wave);
                StartAttempt(wave, false);
            } else {
                if (retriesOnWave < maxRetries) {
                    retriesOnWave++;
                    DoUpgrades(wave);
                    StartAttempt(wave, false);
                } else if (allowFarm && farmRunsOnWave < MaxFarmRunsPerWall && wave > 1) {
                    farmRunsOnWave++;
                    int bestFarm = Math.Max(1, wave - 1);
                    for (int fw = wave - 1; fw >= 1; fw--) {
                        if (pm.GetWaveStars(fw) == 3) { bestFarm = fw; break; }
                    }
                    retriesOnWave = 0;
                    StartAttempt(bestFarm, true);
                } else {
                    res.stalledWave = wave;
                    if (res.maxLevelAtW14 == 0) {
                        res.maxLevelAtW14 = pm.GetUnlockedTroops().Max(t => pm.GetTroopLevel(t.TroopName));
                    }
                    res.finalLevels = FormatTroopLevels();
                    AppendCampaignResult(res);
                    onDone?.Invoke(res);
                    AdvanceJob();
                }
            }
        }
    }

    private static void BeginW8FreshCheck(Action<bool, int> onDone) {
        ResetSave(SaveManager.CreateDefaultData());
        int wave = 1;
        int w8Attempts = 0;
        int deployIndex = 0;
        float deployTimer = 0f;
        float simElapsed = 0f;
        bool done = false;

        void UpgradeAndStart(int w) {
            ApplyBalancedUpgrades(w);
            deployIndex = 0;
            deployTimer = 0.05f;
            simElapsed = 0f;
            if (w == 8) w8Attempts++;
            gm.StartWave(w);
        }

        UpgradeAndStart(1);

        activeTick = () => {
            if (done) return;
            simElapsed += Time.deltaTime;
            if (gm.CurrentState == GameState.WavePlaying) {
                deployTimer -= Time.deltaTime;
                if (deployTimer <= 0f) {
                    deployTimer = DeployTickInterval;
                    TryDeployForStrategy("balanced_counter", wave, ref deployIndex);
                }
                if (simElapsed >= MaxWaveSimSeconds) {
                    HandleEnd(false);
                }
            } else if (gm.CurrentState == GameState.WaveWin || gm.CurrentState == GameState.WaveLost) {
                HandleEnd(gm.CurrentState == GameState.WaveWin);
            }
        };

        void HandleEnd(bool won) {
            if (wave < 8) {
                if (won) {
                    wave++;
                    UpgradeAndStart(wave);
                } else {
                    // Fresh run couldn't reach W8 without retry; allow 1 retry on pre-W8 waves
                    done = true;
                    onDone?.Invoke(false, w8Attempts);
                    AdvanceJob();
                }
            } else {
                if (won) {
                    done = true;
                    onDone?.Invoke(true, w8Attempts);
                    AdvanceJob();
                } else if (w8Attempts < 2) {
                    UpgradeAndStart(8);
                } else {
                    done = true;
                    onDone?.Invoke(false, w8Attempts);
                    AdvanceJob();
                }
            }
        }
    }

    private static void BeginCh4CompRun(string comp, Action<Dictionary<int, (bool won, float dur, float hpRatio)>> onDone) {
        // Maxed roster: all 7 troops Lv.10, Waves 1..30 3-starred (90 stars -> 15/35/60/85 perks active).
        var data = SaveManager.CreateDefaultData();
        data.wavesCleared = 30;
        data.selectedWave = 31;
        data.unlockedTroopNames = new List<string> {
            "Man_Sword", "Man_Knife", "Man_Bow", "Man_StoneShield", "Man_Spear", "Man_Crossbow", "Man_StoneHammer"
        };
        data.troopLevels = new List<TroopUpgradeEntry>();
        foreach (string n in data.unlockedTroopNames) {
            data.troopLevels.Add(new TroopUpgradeEntry { troopName = n, level = 10 });
        }
        data.waveStars = Enumerable.Repeat(3, 30).ToList();
        ResetSave(data);

        var results = new Dictionary<int, (bool won, float dur, float hpRatio)>();
        int wave = 31;
        int deployIndex = 0;
        float deployTimer = 0f;
        float simElapsed = 0f;

        void StartW(int w) {
            deployIndex = 0;
            deployTimer = 0.05f;
            simElapsed = 0f;
            gm.StartWave(w);
        }
        StartW(wave);

        activeTick = () => {
            simElapsed += Time.deltaTime;
            if (gm.CurrentState == GameState.WavePlaying) {
                deployTimer -= Time.deltaTime;
                if (deployTimer <= 0f) {
                    deployTimer = DeployTickInterval;
                    TryDeployForStrategy(comp, wave, ref deployIndex);
                }
                if (simElapsed >= MaxWaveSimSeconds) {
                    RecordAndNext(false);
                }
            } else if (gm.CurrentState == GameState.WaveWin || gm.CurrentState == GameState.WaveLost) {
                RecordAndNext(gm.CurrentState == GameState.WaveWin);
            }
        };

        void RecordAndNext(bool won) {
            float hpRatio = 0f;
            var pCave = wm != null ? wm.GetType().GetField("playerCave", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(wm) as CaveBase : null;
            if (pCave != null && pCave.HealthComponent != null && pCave.HealthComponent.MaxHealth > 0) {
                hpRatio = (float)pCave.HealthComponent.CurrentHealth / pCave.HealthComponent.MaxHealth;
            }
            results[wave] = (won, simElapsed, hpRatio);

            if (wave >= 40) {
                onDone?.Invoke(results);
                AdvanceJob();
                return;
            }
            wave++;
            StartW(wave);
        }
    }

    private static void ApplyBalancedUpgrades(int upcomingWave) {
        // Balanced human-like counter upgrade policy: keep frontline + primary counters advancing evenly,
        // never funneling everything into a single troop!
        var unlocked = pm.GetUnlockedTroops().Select(t => t.TroopName).ToList();
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{upcomingWave}.asset");
        var scout = CampaignBalance.Scout(wave);

        var preferred = new List<string>();
        if (unlocked.Contains("Man_StoneShield")) preferred.Add("Man_StoneShield");
        if (scout.heavy > 0 && unlocked.Contains("Man_StoneHammer")) preferred.Add("Man_StoneHammer");
        if (scout.light > 0) {
            if (unlocked.Contains("Man_Crossbow")) preferred.Add("Man_Crossbow");
            if (unlocked.Contains("Man_Spear")) preferred.Add("Man_Spear");
            if (unlocked.Contains("Man_Bow")) preferred.Add("Man_Bow");
        }
        if (scout.unarmored > 0) {
            if (unlocked.Contains("Man_Knife")) preferred.Add("Man_Knife");
            if (unlocked.Contains("Man_Sword")) preferred.Add("Man_Sword");
        }
        foreach (var n in unlocked) {
            if (!preferred.Contains(n)) preferred.Add(n);
        }

        for (int iter = 0; iter < 25; iter++) {
            // Pick the lowest-level troop among the top preferred counter roles (tie-break by preference order)
            string best = null;
            int bestLv = int.MaxValue;
            int checkCount = Math.Min(preferred.Count, 4);
            for (int i = 0; i < checkCount; i++) {
                string n = preferred[i];
                int lv = pm.GetTroopLevel(n);
                if (lv >= PlayerProfileManager.MaxUpgradeLevel) continue;
                if (lv < bestLv) {
                    bestLv = lv;
                    best = n;
                }
            }
            if (best == null || !pm.TryUpgradeTroop(best)) {
                // Fallback: try any other preferred troop that is still affordable
                bool any = false;
                foreach (var n in preferred) {
                    if (pm.GetTroopLevel(n) < PlayerProfileManager.MaxUpgradeLevel && pm.GetTroopLevel(n) <= bestLv + 1) {
                        if (pm.TryUpgradeTroop(n)) { any = true; break; }
                    }
                }
                if (!any) break;
            }
        }
    }

    private static void TryDeployForStrategy(string strategy, int waveNumber, ref int idx) {
        // Smart non-AFK deployment: prefer the next unit in rotation if affordable, otherwise deploy
        // the next affordable unit in the comp (except wait briefly for Hammer/Shield when energy >= 75% of cost
        // so players naturally save 1-2s for a tank or heavy counter instead of spamming cheap units endlessly).
        bool isSingle = strategy == "sword_only" || strategy == "only_sword" || strategy == "pure_knife" ||
                        strategy == "only_knife" || strategy == "only_spear" || strategy == "only_bow" ||
                        strategy == "only_crossbow" || strategy == "only_hammer" || strategy == "only_shield";
        if (isSingle) {
            string sp = strategy switch {
                "sword_only" or "only_sword" => "Man_Sword",
                "pure_knife" or "only_knife" => pm.IsTroopUnlocked("Man_Knife") ? "Man_Knife" : "Man_Sword",
                "only_spear" => "Man_Spear",
                "only_bow" => "Man_Bow",
                "only_crossbow" => "Man_Crossbow",
                "only_hammer" => "Man_StoneHammer",
                "only_shield" => "Man_StoneShield",
                _ => "Man_Sword"
            };
            if (troopByName.TryGetValue(sp, out TroopData std) && pm.IsTroopUnlocked(sp) && bm.currentEnergy >= std.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = std });
                idx++;
            }
            return;
        }

        string[] comp = strategy switch {
            "ranged_focus" => new[] { "Man_StoneShield", "Man_Crossbow", "Man_Bow", "Man_Crossbow", "Man_Sword" },
            "tank_and_hammer" => new[] { "Man_StoneShield", "Man_StoneHammer", "Man_Spear", "Man_Sword" },
            "spread_all_round" => pm.GetUnlockedTroops().Select(t => t.TroopName).ToArray(),
            "mix_tank_pierce" => new[] { "Man_StoneShield", "Man_Crossbow", "Man_Spear", "Man_Crossbow" },
            "mix_tank_blunt" => new[] { "Man_StoneShield", "Man_StoneHammer", "Man_Crossbow", "Man_StoneHammer" },
            "mix_slash_pierce" => new[] { "Man_Sword", "Man_Knife", "Man_Bow", "Man_Crossbow" },
            "balanced_counter" or "mix_counter_auto" => GetBalancedCounterPlan(waveNumber),
            _ => new[] { "Man_Sword" }
        };

        var unlockedComp = comp.Where(n => pm.IsTroopUnlocked(n) && troopByName.ContainsKey(n)).ToList();
        if (unlockedComp.Count == 0) unlockedComp.Add("Man_Sword");

        string preferred = unlockedComp[idx % unlockedComp.Count];
        TroopData ptd = troopByName[preferred];
        if (bm.currentEnergy >= ptd.Cost) {
            EventBus.Publish(new SpawnTroopEvent { Data = ptd });
            idx++;
            return;
        }
        // Only hold briefly when close to affording the preferred unit (within 7 energy, ~2.5s) AND we already have units on the field.
        int alivePlayer = UnityEngine.Object.FindAnyObjectByType<DeploymentManager>()?.ActiveTroopCount ?? 0;
        if (alivePlayer > 0 && bm.currentEnergy >= ptd.Cost - 7f) {
            return;
        }
        // Otherwise deploy an affordable unit from the comp right away (preferring ranged DPS or tank, never sitting AFK!).
        for (int k = 1; k < unlockedComp.Count; k++) {
            string alt = unlockedComp[(idx + k) % unlockedComp.Count];
            TroopData atd = troopByName[alt];
            if (bm.currentEnergy >= atd.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = atd });
                idx++;
                return;
            }
        }
    }

    private static string[] GetBalancedCounterPlan(int waveNumber) {
        var wave = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{waveNumber}.asset");
        var scout = CampaignBalance.Scout(wave);
        var plan = new List<string>(6);

        bool hasShield = pm.IsTroopUnlocked("Man_StoneShield");
        bool hasHammer = pm.IsTroopUnlocked("Man_StoneHammer");
        bool hasXbow = pm.IsTroopUnlocked("Man_Crossbow");
        bool hasSpear = pm.IsTroopUnlocked("Man_Spear");
        bool hasBow = pm.IsTroopUnlocked("Man_Bow");
        bool hasKnife = pm.IsTroopUnlocked("Man_Knife");

        // Boss waves: a smart player reads the Boss Scout counter and pairs a tank with that exact counter!
        if (wave != null && wave.IsBossWave && CampaignBalance.TryGetBossScoutInfo(wave, out var bossInfo)) {
            if (hasShield) plan.Add("Man_StoneShield");
            if (bossInfo.counterDamage == DamageType.Blunt) {
                if (hasHammer) plan.Add("Man_StoneHammer");
                if (hasXbow) plan.Add("Man_Crossbow");
                else if (hasBow) plan.Add("Man_Bow");
            } else if (bossInfo.counterDamage == DamageType.Piercing) {
                if (hasXbow) plan.Add("Man_Crossbow");
                else if (hasBow) plan.Add("Man_Bow");
                if (hasSpear) plan.Add("Man_Spear");
            } else {
                if (hasKnife) plan.Add("Man_Knife");
                if (hasXbow) plan.Add("Man_Crossbow");
                else if (hasBow) plan.Add("Man_Bow");
            }
            if (plan.Count == 0) plan.Add("Man_Sword");
            return plan.ToArray();
        }

        // Lead with a frontline tank or cheap counter so opening wave never sits unblocked
        if (hasShield && (scout.heavy > 0 || scout.light >= 3 || waveNumber >= 12)) plan.Add("Man_StoneShield");

        if (scout.heavy > 0 && hasHammer) plan.Add("Man_StoneHammer");
        if (scout.light > 0) {
            if (hasXbow) plan.Add("Man_Crossbow");
            else if (hasSpear) plan.Add("Man_Spear");
            else if (hasBow) plan.Add("Man_Bow");
            else plan.Add("Man_Sword");
        }
        if (scout.heavy > 0 && !hasHammer && hasSpear) plan.Add("Man_Spear");
        if (scout.unarmored >= 3 && scout.unarmored >= scout.light && !plan.Contains("Man_Knife")) {
            plan.Add(hasKnife ? "Man_Knife" : "Man_Sword");
        }
        if (scout.unarmored > 0 && scout.light == 0 && scout.heavy == 0 && !plan.Contains("Man_Knife")) {
            plan.Add(hasKnife ? "Man_Knife" : "Man_Sword");
        }

        if (hasXbow && !plan.Contains("Man_Crossbow") && waveNumber >= 20) plan.Add("Man_Crossbow");
        else if (hasBow && !plan.Contains("Man_Bow") && waveNumber >= 6 && waveNumber < 20) plan.Add("Man_Bow");

        if (plan.Count == 0) plan.Add("Man_Sword");
        return plan.ToArray();
    }

    private static string FormatTroopLevels() {
        return string.Join(", ", pm.GetUnlockedTroops().Select(t => $"{TroopDisplay.FormatName(t.TroopName)}:L{pm.GetTroopLevel(t.TroopName)}"));
    }

    private static void AppendCampaignResult(CampaignRunResult r) {
        float avgDur = r.clearedRegularCount > 0 ? r.regDurSum / r.clearedRegularCount : 0f;
        float pct30to60 = r.clearedRegularCount > 0 ? 100f * r.regIn30to60 / r.clearedRegularCount : 0f;
        float pct3Star = r.highestCleared > 0 ? 100f * r.threeStarCount / r.highestCleared : 0f;
        report.AppendLine($"[{r.strategy}] cleared={r.highestCleared}/40 stalled={(r.stalledWave > 0 ? $"W{r.stalledWave}" : "NONE")} " +
                          $"maxRetries={r.maxRetriesUsed} farms={r.totalFarmRuns} maxLv@W14={r.maxLevelAtW14} " +
                          $"3★={r.threeStarCount}/{r.highestCleared} ({pct3Star:F1}%) " +
                          $"regDur avg={avgDur:F1}s min={(r.clearedRegularCount > 0 ? r.regDurMin : 0):F1}s max={r.regDurMax:F1}s in[30-60s]={pct30to60:F0}% " +
                          $"boss(W10/20/30/40)={r.bossTimeW10:F0}/{r.bossTimeW20:F0}/{r.bossTimeW30:F0}/{r.bossTimeW40:F0}s");
        if (r.retriesNote.Count > 0) report.AppendLine($"    retries: {string.Join(", ", r.retriesNote)}");
        if (r.slowOrFastWaves.Count > 0) report.AppendLine($"    out-of-range reg durations: {string.Join(", ", r.slowOrFastWaves.Take(20))}");
        report.AppendLine($"    final levels: {r.finalLevels}");
    }

    private static void FinishSuite(List<CampaignRunResult> strats, bool w8FreshOk, int w8Att,
        Dictionary<string, Dictionary<int, (bool won, float dur, float hpRatio)>> ch4, bool includeCh4) {

        report.AppendLine();
        report.AppendLine($"[w8_fresh] passed_within_2={w8FreshOk} attempts={w8Att}");

        var bal = strats.FirstOrDefault(s => s.strategy == "balanced_counter");
        var sw = strats.FirstOrDefault(s => s.strategy == "sword_only");
        var kn = strats.FirstOrDefault(s => s.strategy == "pure_knife");

        int ch4WavesWith2Mixed = 0;
        bool anySingleClearsAllCh4 = false;
        float w40MaxDur = -1f;
        bool w40MaxWon = false;

        if (includeCh4 && ch4.Count > 0) {
            report.AppendLine();
            report.AppendLine("=== CHAPTER 4 MAXED-ROSTER MATRIX (all 7 Lv.10, 90 stars) ===");
            report.AppendLine("Comp              | W31 W32 W33 W34 W35 W36 W37 W38 W39 W40 | Cleared | W40 Dur");
            string[] singles = { "only_sword", "only_knife", "only_spear", "only_bow", "only_crossbow", "only_hammer", "only_shield" };
            string[] mixes = { "mix_tank_pierce", "mix_tank_blunt", "mix_counter_auto", "mix_slash_pierce" };

            foreach (var kv in ch4) {
                int wonCount = 0;
                var cells = new List<string>();
                for (int w = 31; w <= 40; w++) {
                    bool ok = kv.Value.TryGetValue(w, out var cell) && cell.won;
                    if (ok) wonCount++;
                    cells.Add(ok ? " W " : " . ");
                }
                var w40 = kv.Value.ContainsKey(40) ? kv.Value[40] : (won: false, dur: 0f, hpRatio: 0f);
                if (singles.Contains(kv.Key) && wonCount == 10) anySingleClearsAllCh4 = true;
                if (kv.Key == "mix_counter_auto") { w40MaxWon = w40.won; w40MaxDur = w40.dur; }
                report.AppendLine($"{kv.Key,-17} | {string.Join(" ", cells)} |  {wonCount,2}/10  | {(w40.won ? $"{w40.dur:F1}s" : $"LOSS@{w40.dur:F0}s")}");
            }

            for (int w = 31; w <= 40; w++) {
                int mixWins = mixes.Count(m => ch4.ContainsKey(m) && ch4[m].TryGetValue(w, out var c) && c.won);
                if (mixWins >= 2) ch4WavesWith2Mixed++;
            }
        }

        report.AppendLine();
        report.AppendLine("=== C6 ACCEPTANCE VERDICTS ===");
        bool vBal = bal != null && bal.highestCleared == 40 && bal.maxRetriesUsed <= 2;
        bool vSw = sw != null && sw.highestCleared <= 20;
        bool vKn = kn != null && kn.highestCleared <= 20;
        float balAvgDur = bal != null && bal.clearedRegularCount > 0 ? bal.regDurSum / bal.clearedRegularCount : 0f;
        bool vDur = bal != null && balAvgDur >= 30f && balAvgDur <= 60f;
        float bal3Star = bal != null && bal.highestCleared > 0 ? 100f * bal.threeStarCount / bal.highestCleared : 0f;
        bool vStars = bal3Star >= 50f && bal3Star <= 70f;
        bool vCh4 = !includeCh4 || (ch4WavesWith2Mixed == 10 && !anySingleClearsAllCh4);
        bool vW40 = !includeCh4 || (w40MaxWon && w40MaxDur >= 60f && w40MaxDur <= 90f);

        report.AppendLine($"[{(vBal ? "PASS" : "FAIL")}] balanced_counter clears W1-40 (max 2 retries): {bal?.highestCleared}/40, maxRetries={bal?.maxRetriesUsed}");
        report.AppendLine($"[{(vSw ? "PASS" : "FAIL")}] sword_only stalls <= W20: cleared={sw?.highestCleared}");
        report.AppendLine($"[{(vKn ? "PASS" : "FAIL")}] pure_knife stalls <= W20: cleared={kn?.highestCleared}");
        report.AppendLine($"[{(vDur ? "PASS" : "FAIL")}] Regular wave duration 30-60s: avg={balAvgDur:F1}s");
        report.AppendLine($"[{(vStars ? "PASS" : "FAIL")}] 3-star rate 50-70%: {bal3Star:F1}%");
        report.AppendLine($"[{(w8FreshOk ? "PASS" : "FAIL")}] W8 fresh save <= 2 attempts: ok={w8FreshOk}, att={w8Att}");
        if (includeCh4) {
            report.AppendLine($"[{(vCh4 ? "PASS" : "FAIL")}] Ch4 maxed (>=2 mixed comps win every wave, no single clears all): {ch4WavesWith2Mixed}/10 waves, anySingleAll={anySingleClearsAllCh4}");
            report.AppendLine($"[{(vW40 ? "PASS" : "FAIL")}] W40 maxed 60-90s: won={w40MaxWon}, dur={w40MaxDur:F1}s");
        }

        string fullText = report.ToString();
        string fullPath = Path.GetFullPath(LastReportPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllText(fullPath, fullText, Encoding.UTF8);
        LastSummary = fullText;
        Debug.Log($"[C6Harness] Finished! Report written to {fullPath}\n{fullText}");
        StopHarness();
    }
}
