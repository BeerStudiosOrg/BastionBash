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
/// Deterministic, isolated-save Balance Lab for Bastion Bash (Siege Front).
/// Runs the real Unity scene (physics, AI, energy, bounties, bosses, rewards, upgrades)
/// with fixed RNG seeds and realistic bot reaction delays. Never touches the player's real save.
/// </summary>
public static class SiegeFrontBalanceLab {
    public static float SimTimeScale = 10f;
    private const float MaxWaveSimSeconds = 180f;
    private const int BaseSeed = 1337;

    public static bool IsRunning { get; private set; }
    public static string LastStatus { get; private set; } = "IDLE";
    public static string LastReportPath { get; private set; } = string.Empty;

    private static Queue<Action> jobs;
    private static Action activeTick;
    private static int lastFrame = -1;
    private static string tempSavePath;
    private static bool prevRunInBackground;
    private static float prevTimeScale = 1f;
    private static int prevTargetFrameRate = 60;
    private static int prevVSyncCount;
    private static float prevMaxDeltaTime = 0.3333333f;
    private static float prevCaptureDeltaTime;
    private static float prevFixedDeltaTime = 0.02f;
    private static bool useCaptureMode;
    private static float activeCaptureDelta;
    private static float activeSimTimeScale = 1f;
    private static StringBuilder log;
    private static List<Behaviour> disabledForSpeed = new List<Behaviour>();
    private static bool prevAudioPaused;
    private static bool prevLoggerEnabled = true;
    private static bool headlessApplied;

    private static GameManager gm;
    private static BattleManager bm;
    private static WaveManager wm;
    private static DeploymentManager dm;
    private static PlayerProfileManager pm;
    private static MonetizationManager mm;
    private static Dictionary<string, TroopData> troopByName;

    [Serializable]
    public class WaveResult {
        public int wave;
        public bool won;
        public int stars;
        public float duration;
        public float hpRatio;
        public int goldAfter;
        public int totalStarsAfter;
        public string plan;
        public string levels;
        public bool timedOut;
        public int shieldBreaks;
    }

    [Serializable]
    public class BotSummary {
        public string botName;
        public int cleared;
        public int stalledWave;
        public int totalWins;
        public int star3;
        public int star2;
        public int star1;
        public float avgRegDur;
        public float avgBossDur;
        public string bestPlansJson;
        public List<WaveResult> waves = new List<WaveResult>();
    }

    public static void StopLab() {
        EditorApplication.update -= UpdateLoop;
        activeTick = null;
        jobs = null;
        IsRunning = false;
        Time.timeScale = prevTimeScale > 0f ? prevTimeScale : 1f;
        Time.captureDeltaTime = prevCaptureDeltaTime;
        Time.fixedDeltaTime = prevFixedDeltaTime > 0f ? prevFixedDeltaTime : 0.02f;
        activeSimTimeScale = 1f;
        useCaptureMode = false;
        Application.targetFrameRate = prevTargetFrameRate;
        QualitySettings.vSyncCount = prevVSyncCount;
        SetHeadlessMode(false);
        SaveManager.SetCustomPathForTesting(null);
        Application.runInBackground = prevRunInBackground;
    }

    private static void SetHeadlessMode(bool enable) {
        if (enable && !headlessApplied) {
            headlessApplied = true;
            prevAudioPaused = AudioListener.pause;
            prevLoggerEnabled = Debug.unityLogger.logEnabled;
            AudioListener.pause = true;
            Debug.unityLogger.logEnabled = false;
            disabledForSpeed.Clear();
            void DisableIfOn(Behaviour b) {
                if (b != null && b.enabled) { b.enabled = false; disabledForSpeed.Add(b); }
            }
            foreach (var cam in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude)) DisableIfOn(cam);
            foreach (var cv in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) DisableIfOn(cv);
            DisableIfOn(UnityEngine.Object.FindAnyObjectByType<CombatVFXManager>());
            DisableIfOn(UnityEngine.Object.FindAnyObjectByType<DamagePopupManager>());
            DisableIfOn(UnityEngine.Object.FindAnyObjectByType<GameAudioController>());
        } else if (!enable && headlessApplied) {
            headlessApplied = false;
            AudioListener.pause = prevAudioPaused;
            Debug.unityLogger.logEnabled = prevLoggerEnabled;
            foreach (var b in disabledForSpeed) {
                if (b != null) b.enabled = true;
            }
            disabledForSpeed.Clear();
        }
    }

    private static bool Prepare(string reportPath, float timeScale) {
        if (!EditorApplication.isPlaying) {
            Debug.LogError("[BalanceLab] Must be in Play Mode.");
            return false;
        }
        StopLab();
        gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
        bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
        wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        dm = UnityEngine.Object.FindAnyObjectByType<DeploymentManager>();
        pm = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
        mm = UnityEngine.Object.FindAnyObjectByType<MonetizationManager>();
        if (gm == null || bm == null || wm == null || dm == null || pm == null) {
            Debug.LogError("[BalanceLab] Missing required managers.");
            return false;
        }
        // Reset BattleManager base stats defensively in case a previous aborted run mutated serialized state
        typeof(BattleManager).GetField("baseMaxEnergy", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(bm, 100);
        typeof(BattleManager).GetField("baseEnergyRegenRate", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(bm, 2.5f);
        typeof(BattleManager).GetField("baseStartingEnergy", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(bm, 19f);
        typeof(BattleManager).GetField("baseCaptured", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(bm, true);
        var splash = UnityEngine.Object.FindAnyObjectByType<SplashIntroController>(FindObjectsInactive.Include);
        if (splash != null) splash.gameObject.SetActive(false);

        troopByName = new Dictionary<string, TroopData>(StringComparer.OrdinalIgnoreCase);
        foreach (var td in pm.AllAvailableTroops) {
            if (td != null) troopByName[td.TroopName] = td;
        }

        prevRunInBackground = Application.runInBackground;
        prevTimeScale = 1f;
        prevTargetFrameRate = Application.targetFrameRate;
        prevVSyncCount = QualitySettings.vSyncCount;
        prevMaxDeltaTime = Time.maximumDeltaTime;
        prevCaptureDeltaTime = Time.captureDeltaTime;
        prevFixedDeltaTime = Time.fixedDeltaTime;
        Application.runInBackground = true;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        SetTimeScaleForJob(timeScale);
        if (timeScale > 2.5f) SetHeadlessMode(true);
        tempSavePath = Path.Combine(Path.GetTempPath(), $"sf_lab_{Guid.NewGuid():N}.json");
        SaveManager.SetCustomPathForTesting(tempSavePath);
        LastReportPath = reportPath;
        log = new StringBuilder(16384);
        jobs = new Queue<Action>();
        IsRunning = true;
        LastStatus = "RUNNING";
        lastFrame = -1;
        EditorApplication.update += UpdateLoop;
        return true;
    }

    private static void UpdateLoop() {
        if (!EditorApplication.isPlaying) { StopLab(); return; }
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (gm != null && gm.CurrentState == GameState.WavePlaying && (mm == null || !mm.IsFullscreenAdActive)) {
            if (useCaptureMode) {
                if (!Mathf.Approximately(Time.captureDeltaTime, activeCaptureDelta)) Time.captureDeltaTime = activeCaptureDelta;
                if (!Mathf.Approximately(Time.timeScale, activeSimTimeScale)) Time.timeScale = activeSimTimeScale;
            } else if (!Mathf.Approximately(Time.timeScale, SimTimeScale)) {
                Time.timeScale = SimTimeScale;
            }
        }
        if (activeTick == null) return;
        activeTick.Invoke();
    }

    private static void NextJob() {
        activeTick = null;
        if (!string.IsNullOrEmpty(LastReportPath) && log != null) {
            try {
                string fullPartial = Path.GetFullPath(LastReportPath);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPartial));
                File.WriteAllText(fullPartial, log.ToString(), Encoding.UTF8);
            } catch { }
        }
        if (jobs == null || jobs.Count == 0) {
            log.AppendLine("=== DONE ===");
            string full = Path.GetFullPath(LastReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllText(full, log.ToString(), Encoding.UTF8);
            LastStatus = "DONE";
            Debug.Log($"[BalanceLab] DONE -> {full}");
            StopLab();
            return;
        }
        jobs.Dequeue().Invoke();
    }

    private static void ResetSave(PlayerData data) {
        var fi = typeof(PlayerProfileManager).GetField("savedData", BindingFlags.NonPublic | BindingFlags.Instance);
        fi?.SetValue(pm, data);
        SaveManager.Save(data);
    }

    private static PlayerData CloneData(PlayerData src) {
        string json = JsonUtility.ToJson(src);
        return JsonUtility.FromJson<PlayerData>(json);
    }

    private static PlayerData CurrentSaveSnapshot() {
        var fi = typeof(PlayerProfileManager).GetField("savedData", BindingFlags.NonPublic | BindingFlags.Instance);
        var cur = fi?.GetValue(pm) as PlayerData;
        return CloneData(cur ?? SaveManager.CreateDefaultData());
    }

    private static void SetTimeScaleForJob(float scale) {
        if (scale > 2.5f) {
            // Deterministic fixed-step simulation via captureDeltaTime + matched fixedDeltaTime (avoids 2.5x Physics2D calls/frame!).
            // scale >= 40: capture 0.05s * timeScale 2.0 (0.10s/frame, fixedDeltaTime 0.05s) for ~3-4x faster sweeps!
            // scale >= 25: capture 0.05s * timeScale 1.0 (0.05s/frame, fixedDeltaTime 0.05s).
            useCaptureMode = true;
            if (scale >= 40f) {
                activeCaptureDelta = 0.05f;
                activeSimTimeScale = 2.0f;
                SimTimeScale = 2.0f;
                Time.fixedDeltaTime = 0.05f;
            } else {
                float hz = scale >= 25f ? 20f : (scale >= 20f ? 25f : 30f);
                activeCaptureDelta = 1f / hz;
                activeSimTimeScale = 1.0f;
                SimTimeScale = 1.0f;
                Time.fixedDeltaTime = activeCaptureDelta;
            }
            Time.timeScale = activeSimTimeScale;
            Time.captureDeltaTime = activeCaptureDelta;
        } else {
            useCaptureMode = false;
            activeCaptureDelta = 0f;
            activeSimTimeScale = scale;
            SimTimeScale = scale;
            Time.captureDeltaTime = 0f;
            Time.fixedDeltaTime = prevFixedDeltaTime > 0f ? prevFixedDeltaTime : 0.02f;
            Time.timeScale = scale;
        }
    }

    // ------------------------------------------------------------------
    // 1. REAL-TIME VS ACCELERATED PARITY CHECK (ALL 4 BOSS WAVES)
    // ------------------------------------------------------------------
    public static void StartBossSpeedParityCheck(string reportPath = "Logs/Lab_BossSpeedParity.txt") {
        if (!Prepare(reportPath, 1f)) return;
        int[] sampleWaves = { 10, 20, 30, 40 };
        float[] scales = { 1f, 2f, 20f, 25f };
        log.AppendLine("=== BOSS SPEED PARITY CHECK (1x vs 2x vs cap30Hz[20] vs cap25Hz[25], fixed-dt overshoot fix) ===");

        foreach (int w in sampleWaves) {
            int wave = w;
            foreach (float sc in scales) {
                float scale = sc;
                jobs.Enqueue(() => {
                    SetTimeScaleForJob(scale);
                    var data = BuildTypicalProgressionSave(wave);
                    data.bossShieldTutorialSeen = true;
                    ResetSave(data);
                    string modeLbl = scale <= 2.5f ? $"{scale:F0}x" : (scale >= 25f ? "cap25Hz" : "cap30Hz");
                    RunSingleWave(wave, "sensible", "sensible_smart", 0.65f, BaseSeed + wave, 0, wr => {
                        log.AppendLine($"W{wave:00} mode={modeLbl,-7} | won={wr.won} stars={wr.stars} dur={wr.duration:F2}s hp={wr.hpRatio * 100f:F1}% shields={wr.shieldBreaks}{(wr.timedOut ? " TIMEOUT" : "")}");
                        NextJob();
                    }, jitterReaction: false);
                });
            }
        }
        NextJob();
    }

    // ------------------------------------------------------------------
    // 1B. ALL 7 SPAMMERS DIRECTLY ON ALL 4 BOSSES (TYPICAL + MAX FARM)
    // ------------------------------------------------------------------
    public static void StartAllSpammersBossMatrix(string reportPath = "Logs/Lab_BossSpammers.txt", int seedsPerCase = 5, float timeScale = 20f) {
        if (!Prepare(reportPath, timeScale)) return;
        log.AppendLine($"=== ALL 7 SPAMMERS DIRECT BOSS MATRIX ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) seeds={seedsPerCase} scale={timeScale}x ===");
        string[] spammers = {
            "Man_Sword", "Man_Knife", "Man_Bow", "Man_StoneShield",
            "Man_Spear", "Man_Crossbow", "Man_StoneHammer"
        };
        int[] bossWaves = { 10, 20, 30, 40 };
        string[] modes = { "typical", "max_farm" };

        foreach (int bw in bossWaves) {
            int wave = bw;
            foreach (string mode in modes) {
                string saveMode = mode;
                foreach (string sp in spammers) {
                    string troop = sp;
                    jobs.Enqueue(() => {
                        RunSpammerBossCase(wave, troop, saveMode, seedsPerCase, summaryLine => {
                            log.AppendLine(summaryLine);
                            NextJob();
                        });
                    });
                }
            }
        }
        NextJob();
    }

    private static void RunSpammerBossCase(int wave, string troop, string saveMode, int seeds, Action<string> onDone) {
        int wins = 0, timeouts = 0, stalemates = 0, s3 = 0, s2 = 0, s1 = 0;
        float sumDur = 0f, sumHp = 0f;
        int i = 0;

        void NextSeed() {
            if (i >= seeds) {
                float winPct = 100f * wins / Math.Max(1, seeds);
                onDone?.Invoke($"W{wave:00} [{saveMode,-8}] {troop,-16} | win={winPct,5:F1}% ({wins}/{seeds}) 3★={s3} 2★={s2} 1★={s1} avgDur={sumDur / seeds,5:F1}s avgHp={100f * sumHp / seeds,5:F1}% timeouts={timeouts} stalemates={stalemates}");
                return;
            }
            int seed = BaseSeed + wave * 131 + i * 29;
            i++;
            var d = saveMode == "max_farm" ? BuildMaxFarmedSave(wave, troop) : BuildTypicalProgressionSave(wave);
            if (!d.unlockedTroopNames.Contains(troop)) d.unlockedTroopNames.Add(troop);
            d.bossShieldTutorialSeen = true;
            if (saveMode != "max_farm") {
                int avgLv = d.troopLevels.Count > 0 ? Mathf.RoundToInt((float)d.troopLevels.Average(e => e.level)) : 1;
                if (!d.troopLevels.Exists(e => e.troopName == troop))
                    d.troopLevels.Add(new TroopUpgradeEntry { troopName = troop, level = Math.Max(1, avgLv) });
            }
            ResetSave(d);
            RunSingleWave(wave, $"spam_{troop}", $"spam_{troop}", 0.55f, seed, 0, wr => {
                if (wr.won) {
                    wins++;
                    if (wr.stars == 3) s3++;
                    else if (wr.stars == 2) s2++;
                    else s1++;
                }
                if (wr.timedOut) {
                    timeouts++;
                    if (wr.hpRatio >= 0.99f) stalemates++;
                }
                sumDur += wr.duration;
                sumHp += wr.hpRatio;
                NextSeed();
            }, jitterReaction: true, detectShieldStalemate: true);
        }
        NextSeed();
    }

    // ------------------------------------------------------------------
    // 1C. MULTI-SEED STATISTICAL EVAL (PASS 2 TARGET CHECK + PAR TIMES)
    // ------------------------------------------------------------------
    // ------------------------------------------------------------------
    // PASS 3: BASELINE / OFFICIAL 20-SEED / 20-RUN ALL-7-SPAMMERS BOSS MATRIX
    // ------------------------------------------------------------------
    public static void StartFastBenchmark(int wave = 20) {
        if (!Prepare("Logs/Lab_SpeedBench.txt", 25f)) return;
        foreach (float mode in new[] { 25f, 40f }) {
            float m = mode;
            jobs.Enqueue(() => {
                SetTimeScaleForJob(m);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var d = BuildTypicalProgressionSave(wave);
                d.bossShieldTutorialSeen = true;
                ResetSave(d);
                RunSingleWave(wave, "sensible", "sensible_smart", 0.65f, BaseSeed + wave * 97, 0, wr => {
                    log.AppendLine($"mode={m:F0} wall={sw.Elapsed.TotalSeconds:F2}s | won={wr.won} stars={wr.stars} dur={wr.duration:F2}s hp={wr.hpRatio * 100f:F1}% shields={wr.shieldBreaks}");
                    NextJob();
                }, jitterReaction: true);
            });
        }
        NextJob();
    }

    public static void StartPass3Eval(string reportPath = "Logs/Lab_Pass3_Eval.txt", int runsPerWave = 20, float timeScale = 25f, bool includeBank100W1 = true, bool quickSearch = false, int startWave = 1, int endWave = 40) {
        if (!Prepare(reportPath, timeScale)) return;
        quickSearchMode = quickSearch;
        var swAll = System.Diagnostics.Stopwatch.StartNew();
        log.AppendLine($"=== PASS 3 MULTI-SEED EVAL ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) W{startWave}-W{endWave} runs={runsPerWave} quick={quickSearch} capHz={(timeScale >= 25f ? 20 : 25)} ===");
        DumpTuningHeader();
        log.AppendLine("Wave Armor Mixes:");
        for (int w = startWave; w <= endWave; w++) {
            var wd = wm.GetWaveData(w);
            var sc = CampaignBalance.Scout(wd);
            string bossStr = (wd != null && wd.IsBossWave && CampaignBalance.TryGetBossScoutInfo(wd, out var bi))
                ? $" BOSS={bi.bossName}({bi.armorType}->{bi.counterDamage})" : "";
            log.AppendLine($"  W{w:00}: total={sc.totalEnemies,2} N={sc.unarmored,2} L={sc.light,2} H={sc.heavy,2} rec={sc.recommendedDamage}{bossStr}");
        }
        log.AppendLine();

        var optMap = new Dictionary<int, List<WaveResult>>();
        var senMap = new Dictionary<int, List<WaveResult>>();
        var casMap = new Dictionary<int, List<WaveResult>>();
        var rndMap = new Dictionary<int, List<WaveResult>>();
        var optPlans = new Dictionary<int, string>();
        var optPars = new float[40];

        if (includeBank100W1 && startWave == 1) {
            jobs.Enqueue(() => {
                RunBotSeeds(1, "bank_100", "burst_100", "counter_even", 0.50f, runsPerWave, results => {
                    int wins = results.Count(r => r.won);
                    float avgDur = results.Average(r => r.duration);
                    float avgHp = results.Average(r => r.hpRatio) * 100f;
                    log.AppendLine($"[EXPLOIT bank_100 W01] win={100f * wins / runsPerWave:F1}% ({wins}/{runsPerWave}) avgDur={avgDur:F1}s avgHp={avgHp:F1}%");
                    log.AppendLine();
                    NextJob();
                });
            });
        }

        for (int w = startWave; w <= endWave; w++) {
            int wave = w;
            jobs.Enqueue(() => {
                FindBestPlanForWave(wave, (bestPlan, bestUpg) => {
                    optPlans[wave] = $"{bestPlan}@{bestUpg}";
                    RunBotSeeds(wave, "optimal", bestPlan, bestUpg, 0.38f, runsPerWave, res => {
                        optMap[wave] = res;
                        var wonDurs = res.Where(r => r.won).Select(r => r.duration).OrderBy(x => x).ToList();
                        optPars[wave - 1] = wonDurs.Count > 0 ? wonDurs[wonDurs.Count / 2] : CampaignBalance.GetParSeconds(wave);
                        NextJob();
                    });
                });
            });
            jobs.Enqueue(() => RunBotSeeds(wave, "sensible", "sensible_smart", "counter_even", 0.65f, runsPerWave, res => { senMap[wave] = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "casual", "casual_mix", "even_all", 1.35f, runsPerWave, res => { casMap[wave] = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "random", "random", "even_all", 1.15f, runsPerWave, res => {
                rndMap[wave] = res;
                var o = optMap[wave]; var s = senMap[wave]; var c = casMap[wave];
                float oW = 100f * o.Count(x => x.won) / runsPerWave;
                float sW = 100f * s.Count(x => x.won) / runsPerWave;
                float cW = 100f * c.Count(x => x.won) / runsPerWave;
                float rW = 100f * res.Count(x => x.won) / runsPerWave;
                string flag = (sW + 0.01f < rW ? " [SEN<RND!]" : "") + (oW + 0.01f < 80f ? " [OPT<80!]" : "");
                float sHp = s.Any(x => x.won) ? 100f * s.Where(x => x.won).Average(x => x.hpRatio) : 0f;
                float oHp = o.Any(x => x.won) ? 100f * o.Where(x => x.won).Average(x => x.hpRatio) : 0f;
                log.AppendLine($"[LIVE {swAll.Elapsed.TotalSeconds,5:F0}s] W{wave:00}{(wave % 10 == 0 ? "*" : " ")} | Opt={oW,3:F0}%(3★:{o.Count(x => x.stars == 3),2} hp={oHp:F0}% med={optPars[wave - 1]:F0}s) Sen={sW,3:F0}%(3★:{s.Count(x => x.stars == 3),2} hp={sHp:F0}%) Cas={cW,3:F0}%(3★:{c.Count(x => x.stars == 3),2}) Rnd={rW,3:F0}%(3★:{res.Count(x => x.stars == 3),2}) | {optPlans[wave]}{flag}");
                NextJob();
            }));
        }

        jobs.Enqueue(() => {
            WritePass3SummaryTable(optMap, senMap, casMap, rndMap, optPlans, optPars, runsPerWave, startWave, endWave);
            log.AppendLine($"Elapsed wall time: {swAll.Elapsed.TotalSeconds:F1}s");
            NextJob();
        });
        NextJob();
    }

    private static void WritePass3SummaryTable(
        Dictionary<int, List<WaveResult>> opt,
        Dictionary<int, List<WaveResult>> sen,
        Dictionary<int, List<WaveResult>> cas,
        Dictionary<int, List<WaveResult>> rnd,
        Dictionary<int, string> optPlans,
        float[] optPars,
        int runs, int startW, int endW) {
        log.AppendLine();
        log.AppendLine("=== PASS 3 PER-WAVE RESULTS (Win% | 3★%) ===");
        log.AppendLine("Wave | Opt W%  3★%  Med  | Sen W%  3★%  | Cas W%  3★%  | Rnd W%  3★%  | Par  | Plan | Notes");

        int senWavesWith3Star = 0;
        var senBelowRnd = new List<string>();
        var optBelow80 = new List<string>();
        var senBigDrops = new List<string>();
        float maxSenDrop = 0f;
        string maxSenDropWhere = "";

        for (int w = startW; w <= endW; w++) {
            var o = opt[w]; var s = sen[w]; var c = cas[w]; var r = rnd[w];
            float oW = 100f * o.Count(x => x.won) / runs;
            float o3 = 100f * o.Count(x => x.stars == 3) / runs;
            float sW = 100f * s.Count(x => x.won) / runs;
            float s3 = 100f * s.Count(x => x.stars == 3) / runs;
            float cW = 100f * c.Count(x => x.won) / runs;
            float c3 = 100f * c.Count(x => x.stars == 3) / runs;
            float rW = 100f * r.Count(x => x.won) / runs;
            float r3 = 100f * r.Count(x => x.stars == 3) / runs;
            if (s3 > 0f) senWavesWith3Star++;

            var notes = new List<string>();
            if (sW + 0.01f < rW) { senBelowRnd.Add($"W{w:00}({sW:F0}<{rW:F0})"); notes.Add("SEN<RND"); }
            if (oW + 0.01f < 80f) { optBelow80.Add($"W{w:00}({oW:F0}%)"); notes.Add("OPT<80"); }
            if (w > startW && (w - 1) % 10 != 0 && sen.ContainsKey(w - 1)) {
                float prevSW = 100f * sen[w - 1].Count(x => x.won) / runs;
                float drop = prevSW - sW;
                if (drop > maxSenDrop) { maxSenDrop = drop; maxSenDropWhere = $"W{w - 1}->W{w}"; }
                if (drop > 30.01f) { senBigDrops.Add($"W{w - 1}->W{w}(-{drop:F0}pt)"); notes.Add($"DROP-{drop:F0}"); }
            }
            string mark = w % 10 == 0 ? "*" : " ";
            log.AppendLine($"W{w:00}{mark} | {oW,5:F0}% {o3,4:F0}% {optPars[w - 1],4:F0}s | {sW,5:F0}% {s3,4:F0}% | {cW,5:F0}% {c3,4:F0}% | {rW,5:F0}% {r3,4:F0}% | {CampaignBalance.GetParSeconds(w),3:F0}s | {optPlans[w]} | {string.Join(",", notes)}");
        }

        if (startW == 1 && endW == 40) {
            log.AppendLine();
            log.AppendLine("=== TARGET CHECKLIST ===");
            log.AppendLine($"Sen < Rnd waves ({senBelowRnd.Count}): {(senBelowRnd.Count == 0 ? "PASS" : string.Join(", ", senBelowRnd))}");
            log.AppendLine($"Opt < 80% waves ({optBelow80.Count}): {(optBelow80.Count == 0 ? "PASS" : string.Join(", ", optBelow80))}");
            log.AppendLine($"Sen >30pt drops ({senBigDrops.Count}): {(senBigDrops.Count == 0 ? "PASS" : string.Join(", ", senBigDrops))} (max={maxSenDrop:F1}pt at {maxSenDropWhere})");
            log.AppendLine($"Sen 3★ waves: {senWavesWith3Star}/40 ({100f * senWavesWith3Star / 40f:F1}%, target <=30% / <=12 waves)");
            float cas30 = 100f * cas[30].Count(x => x.won) / runs;
            float opt40 = 100f * opt[40].Count(x => x.won) / runs;
            float sen40 = 100f * sen[40].Count(x => x.won) / runs;
            float cas40 = 100f * cas[40].Count(x => x.won) / runs;
            log.AppendLine($"W30 Cas={cas30:F0}% (target >=20%)");
            log.AppendLine($"W40 Opt={opt40:F0}% (target >=80%) | Sen={sen40:F0}% (target 20-40%) | Cas={cas40:F0}% (target <=10%)");
            log.AppendLine();
            log.AppendLine("Suggested WaveParSeconds:");
            for (int row = 0; row < 4; row++) {
                var slice = Enumerable.Range(row * 10, 10).Select(i => $"{Mathf.Max(5f, Mathf.Round(optPars[i]))}f");
                log.AppendLine("    " + string.Join(", ", slice) + (row < 3 ? "," : ""));
            }
        }
    }

    public static void StartDiagnoseWave(int wave, string bot, string plan, string upgPolicy, float reactDelay, int seed) {
        if (!Prepare("Logs/Lab_Diagnose.txt", 25f)) return;
        var d = BuildTypicalProgressionSave(wave);
        d.bossShieldTutorialSeen = true;
        ResetSave(d);
        ApplyUpgradePolicy(upgPolicy, wave);
        bool stalemate = false;
        void OnSt(BossShieldStalemateDefeatEvent _) => stalemate = true;
        EventBus.Subscribe<BossShieldStalemateDefeatEvent>(OnSt);
        log.AppendLine($"=== DIAG W{wave} bot={bot} plan={plan} upg={upgPolicy} react={reactDelay:F2} seed={seed} ===");
        log.AppendLine($"Levels: {FormatLevels()} | Gold={pm.Gold}");
        jobs.Enqueue(() => {
            RunSingleWave(wave, bot, plan, reactDelay, seed, 0, wr => {
                EventBus.Unsubscribe<BossShieldStalemateDefeatEvent>(OnSt);
                string bInfo = wm.ActiveBossShield != null
                    ? $"bossShieldActive={wm.ActiveBossShield.IsShieldActive} type={wm.ActiveBossShield.CurrentShieldType} shHp={wm.ActiveBossShield.CurrentShieldHp}/{wm.ActiveBossShield.MaxShieldHp} idle={wm.ActiveBossShield.StalemateIdleSeconds:F1}s nextPhase={wm.ActiveBossShield.NextPhaseIndex} bossHp={wm.ActiveBossShield.GetComponent<UnitHealth>().CurrentHealth}/{wm.ActiveBossShield.GetComponent<UnitHealth>().MaxHealth}"
                    : "noActiveBoss";
                log.AppendLine($"RESULT: won={wr.won} stars={wr.stars} dur={wr.duration:F1}s hp={wr.hpRatio * 100f:F1}% shieldBreaks={wr.shieldBreaks} stalemateEvent={stalemate} timedOut={wr.timedOut} | {bInfo}");
                NextJob();
            }, jitterReaction: true);
        });
        NextJob();
    }

    public static void StartWaveListEval(int[] waves, string reportPath = "Logs/Lab_Pass3_Slice.txt", int runsPerWave = 10, float timeScale = 25f, bool quickSearch = true) {
        if (!Prepare(reportPath, timeScale)) return;
        quickSearchMode = quickSearch;
        var swAll = System.Diagnostics.Stopwatch.StartNew();
        log.AppendLine($"=== PASS 3 WAVE SLICE EVAL ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) waves=[{string.Join(",", waves)}] runs={runsPerWave} quick={quickSearch} ===");
        foreach (int w in waves) {
            int wave = w;
            string planName = "";
            List<WaveResult> oRes = null, sRes = null, cRes = null;
            jobs.Enqueue(() => {
                FindBestPlanForWave(wave, (bp, bu) => {
                    planName = $"{bp}@{bu}";
                    RunBotSeeds(wave, "optimal", bp, bu, 0.38f, runsPerWave, res => { oRes = res; NextJob(); });
                });
            });
            jobs.Enqueue(() => RunBotSeeds(wave, "sensible", "sensible_smart", "counter_even", 0.65f, runsPerWave, res => { sRes = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "casual", "casual_mix", "even_all", 1.35f, runsPerWave, res => { cRes = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "random", "random", "even_all", 1.15f, runsPerWave, rRes => {
                var wonDurs = oRes.Where(x => x.won).Select(x => x.duration).OrderBy(x => x).ToList();
                float med = wonDurs.Count > 0 ? wonDurs[wonDurs.Count / 2] : 0f;
                float oW = 100f * oRes.Count(x => x.won) / runsPerWave;
                float sW = 100f * sRes.Count(x => x.won) / runsPerWave;
                float cW = 100f * cRes.Count(x => x.won) / runsPerWave;
                float rW = 100f * rRes.Count(x => x.won) / runsPerWave;
                float oHp = oRes.Any(x => x.won) ? 100f * oRes.Where(x => x.won).Average(x => x.hpRatio) : 0f;
                float sHp = sRes.Any(x => x.won) ? 100f * sRes.Where(x => x.won).Average(x => x.hpRatio) : 0f;
                log.AppendLine($"[SLICE {swAll.Elapsed.TotalSeconds,4:F0}s] W{wave:00}{(wave % 10 == 0 ? "*" : " ")} | Opt={oW,3:F0}%(3★:{oRes.Count(x => x.stars == 3),2} hp={oHp:F0}% med={med:F0}s) Sen={sW,3:F0}%(3★:{sRes.Count(x => x.stars == 3),2} hp={sHp:F0}%) Cas={cW,3:F0}%(3★:{cRes.Count(x => x.stars == 3),2}) Rnd={rW,3:F0}% | {planName}");
                NextJob();
            }));
        }
        jobs.Enqueue(() => { log.AppendLine($"Elapsed: {swAll.Elapsed.TotalSeconds:F1}s"); NextJob(); });
        NextJob();
    }

    public static void StartAllSpammersBossMatrix20(string reportPath = "Logs/Lab_Pass3_Spammers20.txt", int seedsPerCase = 20, float timeScale = 25f) {
        if (!Prepare(reportPath, timeScale)) return;
        log.AppendLine($"=== PASS 3 ALL 7 SPAMMERS DIRECT BOSS MATRIX ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) seeds={seedsPerCase} scale={timeScale}x (real stalemate countdown) ===");
        string[] spammers = {
            "Man_Sword", "Man_Knife", "Man_Bow", "Man_StoneShield",
            "Man_Spear", "Man_Crossbow", "Man_StoneHammer"
        };
        int[] bossWaves = { 10, 20, 30, 40 };
        string[] modes = { "typical", "max_farm" };

        foreach (int bw in bossWaves) {
            int wave = bw;
            foreach (string mode in modes) {
                string saveMode = mode;
                foreach (string sp in spammers) {
                    string troop = sp;
                    jobs.Enqueue(() => {
                        RunSpammerBossCaseRealStalemate(wave, troop, saveMode, seedsPerCase, summaryLine => {
                            log.AppendLine(summaryLine);
                            NextJob();
                        });
                    });
                }
            }
        }
        NextJob();
    }

    private static void RunSpammerBossCaseRealStalemate(int wave, string troop, string saveMode, int seeds, Action<string> onDone) {
        int wins = 0, timeouts = 0, shieldStalemates = 0, s3 = 0, s2 = 0, s1 = 0;
        float sumDur = 0f, sumHp = 0f;
        int i = 0;
        bool sawStalemateEvent = false;
        void OnStalemate(BossShieldStalemateDefeatEvent _) => sawStalemateEvent = true;

        void NextSeed() {
            if (i >= seeds) {
                float winPct = 100f * wins / Math.Max(1, seeds);
                onDone?.Invoke($"W{wave:00} [{saveMode,-8}] {troop,-16} | win={winPct,5:F1}% ({wins}/{seeds}) 3★={s3} 2★={s2} 1★={s1} avgDur={sumDur / seeds,5:F1}s avgHp={100f * sumHp / seeds,5:F1}% shieldDefeats={shieldStalemates} timeouts={timeouts}");
                return;
            }
            int seed = BaseSeed + wave * 131 + i * 29;
            i++;
            sawStalemateEvent = false;
            var d = saveMode == "max_farm" ? BuildMaxFarmedSave(wave, troop) : BuildTypicalProgressionSave(wave);
            if (!d.unlockedTroopNames.Contains(troop)) d.unlockedTroopNames.Add(troop);
            d.bossShieldTutorialSeen = true;
            if (saveMode != "max_farm") {
                int avgLv = d.troopLevels.Count > 0 ? Mathf.RoundToInt((float)d.troopLevels.Average(e => e.level)) : 1;
                if (!d.troopLevels.Exists(e => e.troopName == troop))
                    d.troopLevels.Add(new TroopUpgradeEntry { troopName = troop, level = Math.Max(1, avgLv) });
            }
            ResetSave(d);
            EventBus.Subscribe<BossShieldStalemateDefeatEvent>(OnStalemate);
            RunSingleWave(wave, $"spam_{troop}", $"spam_{troop}", 0.55f, seed, 0, wr => {
                EventBus.Unsubscribe<BossShieldStalemateDefeatEvent>(OnStalemate);
                if (wr.won) {
                    wins++;
                    if (wr.stars == 3) s3++;
                    else if (wr.stars == 2) s2++;
                    else s1++;
                }
                if (sawStalemateEvent) shieldStalemates++;
                if (wr.timedOut) timeouts++;
                sumDur += wr.duration;
                sumHp += wr.hpRatio;
                NextSeed();
            }, jitterReaction: true, detectShieldStalemate: false);
        }
        NextSeed();
    }

    public static void StartMultiSeedEval(string reportPath = "Logs/Lab_Pass2Eval.txt", int runsPerWave = 20, float timeScale = 25f, bool includeBank100W1 = true, bool quickSearch = false) {
        if (!Prepare(reportPath, timeScale)) return;
        quickSearchMode = quickSearch;
        log.AppendLine($"=== BALANCE PASS 2 MULTI-SEED EVAL ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) runsPerWave={runsPerWave} quick={quickSearch} capHz={(timeScale >= 25f ? 25 : 30)} ===");
        DumpTuningHeader();

        var optMap = new Dictionary<int, List<WaveResult>>();
        var senMap = new Dictionary<int, List<WaveResult>>();
        var casMap = new Dictionary<int, List<WaveResult>>();
        var rndMap = new Dictionary<int, List<WaveResult>>();
        var optPlans = new Dictionary<int, string>();
        var optPars = new float[40];

        if (includeBank100W1) {
            jobs.Enqueue(() => {
                RunBotSeeds(1, "bank_100", "burst_100", "counter_even", 0.50f, runsPerWave, results => {
                    int wins = results.Count(r => r.won);
                    float avgDur = results.Average(r => r.duration);
                    float avgHp = results.Average(r => r.hpRatio) * 100f;
                    log.AppendLine($"[EXPLOIT bank_100 W01] win={100f * wins / runsPerWave:F1}% ({wins}/{runsPerWave}) avgDur={avgDur:F1}s avgHp={avgHp:F1}%");
                    log.AppendLine();
                    NextJob();
                });
            });
        }

        for (int w = 1; w <= 40; w++) {
            int wave = w;
            jobs.Enqueue(() => {
                FindBestPlanForWave(wave, (bestPlan, bestUpg) => {
                    optPlans[wave] = $"{bestPlan}@{bestUpg}";
                    RunBotSeeds(wave, "optimal", bestPlan, bestUpg, 0.38f, runsPerWave, res => {
                        optMap[wave] = res;
                        var wonDurs = res.Where(r => r.won).Select(r => r.duration).OrderBy(x => x).ToList();
                        optPars[wave - 1] = wonDurs.Count > 0 ? wonDurs[wonDurs.Count / 2] : CampaignBalance.GetParSeconds(wave);
                        NextJob();
                    });
                });
            });
            jobs.Enqueue(() => RunBotSeeds(wave, "sensible", "sensible_smart", "counter_even", 0.65f, runsPerWave, res => { senMap[wave] = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "casual", "casual_mix", "even_all", 1.35f, runsPerWave, res => { casMap[wave] = res; NextJob(); }));
            jobs.Enqueue(() => RunBotSeeds(wave, "random", "random", "even_all", 1.15f, runsPerWave, res => {
                rndMap[wave] = res;
                var o = optMap[wave]; var s = senMap[wave]; var c = casMap[wave];
                log.AppendLine($"[LIVE] W{wave:00} | Opt={100f*o.Count(x=>x.won)/runsPerWave,3:F0}%({optPars[wave-1]:F0}s) Sen={100f*s.Count(x=>x.won)/runsPerWave,3:F0}%(3★:{s.Count(x=>x.stars==3)}) Cas={100f*c.Count(x=>x.won)/runsPerWave,3:F0}% Rnd={100f*res.Count(x=>x.won)/runsPerWave,3:F0}% | {optPlans[wave]}");
                NextJob();
            }));
        }

        jobs.Enqueue(() => {
            WritePass2SummaryTable(optMap, senMap, casMap, rndMap, optPlans, optPars, runsPerWave);
            NextJob();
        });
        NextJob();
    }

    private static void FindBestPlanForWave(int wave, Action<string, string> onPicked) {
        var baseSave = BuildTypicalProgressionSave(wave);
        baseSave.bossShieldTutorialSeen = true;
        var candidates = BuildOptimalCandidates(wave, baseSave);
        float bestScore = float.MinValue;
        string bestPlan = candidates[0].plan;
        string bestUpg = candidates[0].upg;
        int ci = 0;

        void TryNext() {
            if (ci >= candidates.Count) {
                onPicked?.Invoke(bestPlan, bestUpg);
                return;
            }
            var (plan, upg) = candidates[ci++];
            ResetSave(CloneData(baseSave));
            ApplyUpgradePolicy(upg, wave);
            RunSingleWave(wave, "optimal", plan, 0.35f, BaseSeed + wave * 43, 0, wr => {
                float sc = ScoreResult(wr);
                if (sc > bestScore) {
                    bestScore = sc;
                    bestPlan = plan;
                    bestUpg = upg;
                }
                if (wr.won && wr.stars == 3 && wr.hpRatio >= 0.90f) ci = candidates.Count;
                TryNext();
            }, jitterReaction: false);
        }
        TryNext();
    }

    private static void RunBotSeeds(int wave, string bot, string plan, string upgPolicy, float baseReact, int runs, Action<List<WaveResult>> onDone) {
        var results = new List<WaveResult>(runs);
        int i = 0;
        void NextSeed() {
            if (i >= runs) { onDone?.Invoke(results); return; }
            int seed = BaseSeed + wave * 97 + i * 31;
            i++;
            var d = BuildTypicalProgressionSave(wave);
            d.bossShieldTutorialSeen = true;
            ResetSave(d);
            ApplyUpgradePolicy(upgPolicy, wave);
            RunSingleWave(wave, bot, plan, baseReact, seed, 0, wr => {
                results.Add(wr);
                NextSeed();
            }, jitterReaction: true);
        }
        NextSeed();
    }

    private static void WritePass2SummaryTable(
        Dictionary<int, List<WaveResult>> opt,
        Dictionary<int, List<WaveResult>> sen,
        Dictionary<int, List<WaveResult>> cas,
        Dictionary<int, List<WaveResult>> rnd,
        Dictionary<int, string> optPlans,
        float[] optPars,
        int runs) {
        log.AppendLine();
        log.AppendLine("=== PER-WAVE RESULTS (Win% | 3★% | 2★% | 1★% | MedDur) ===");
        log.AppendLine("Wave | Opt W%  3★%  Med  | Sen W%  3★%  | Cas W%  3★%  | Rnd W%  3★%  | Par   | BestPlan");

        int senWavesWith3Star = 0;
        float maxSenDrop = 0f;
        string maxSenDropWhere = "";

        for (int w = 1; w <= 40; w++) {
            var o = opt[w]; var s = sen[w]; var c = cas[w]; var r = rnd[w];
            float oW = 100f * o.Count(x => x.won) / runs;
            float o3 = 100f * o.Count(x => x.stars == 3) / runs;
            float sW = 100f * s.Count(x => x.won) / runs;
            float s3 = 100f * s.Count(x => x.stars == 3) / runs;
            float cW = 100f * c.Count(x => x.won) / runs;
            float c3 = 100f * c.Count(x => x.stars == 3) / runs;
            float rW = 100f * r.Count(x => x.won) / runs;
            float r3 = 100f * r.Count(x => x.stars == 3) / runs;
            if (s3 > 0f) senWavesWith3Star++;

            if (w > 1 && (w - 1) % 10 != 0) {
                float prevSW = 100f * sen[w - 1].Count(x => x.won) / runs;
                float drop = prevSW - sW;
                if (drop > maxSenDrop) { maxSenDrop = drop; maxSenDropWhere = $"W{w - 1}->W{w}"; }
            }
            string mark = w % 10 == 0 ? "*" : " ";
            log.AppendLine($"W{w:00}{mark} | {oW,5:F0}% {o3,4:F0}% {optPars[w - 1],4:F0}s | {sW,5:F0}% {s3,4:F0}% | {cW,5:F0}% {c3,4:F0}% | {rW,5:F0}% {r3,4:F0}% | {CampaignBalance.GetParSeconds(w),4:F0}s | {optPlans[w]}");
        }

        log.AppendLine();
        log.AppendLine("=== CHAPTER REGULAR-WAVE AVERAGES ===");
        for (int ch = 0; ch < 4; ch++) {
            int sW = ch * 10 + 1;
            int eW = ch * 10 + 9;
            float avgO = Enumerable.Range(sW, 9).Average(w => 100f * opt[w].Count(x => x.won) / runs);
            float avgS = Enumerable.Range(sW, 9).Average(w => 100f * sen[w].Count(x => x.won) / runs);
            float avgC = Enumerable.Range(sW, 9).Average(w => 100f * cas[w].Count(x => x.won) / runs);
            float avgR = Enumerable.Range(sW, 9).Average(w => 100f * rnd[w].Count(x => x.won) / runs);
            log.AppendLine($"Ch{ch + 1} (W{sW:00}-W{eW:00}): Opt={avgO:F1}% | Sen={avgS:F1}% | Cas={avgC:F1}% | Rnd={avgR:F1}%");
        }
        log.AppendLine($"Bosses: " + string.Join(" | ", new[] { 10, 20, 30, 40 }.Select(w =>
            $"W{w}: O={100f * opt[w].Count(x => x.won) / runs:F0}% S={100f * sen[w].Count(x => x.won) / runs:F0}% C={100f * cas[w].Count(x => x.won) / runs:F0}% R={100f * rnd[w].Count(x => x.won) / runs:F0}%")));
        log.AppendLine($"W1-W2: SenW1={100f * sen[1].Count(x => x.won) / runs:F0}% SenW2={100f * sen[2].Count(x => x.won) / runs:F0}% | CasW1={100f * cas[1].Count(x => x.won) / runs:F0}% CasW2={100f * cas[2].Count(x => x.won) / runs:F0}%");
        log.AppendLine($"Sensible 3★ waves: {senWavesWith3Star}/40 ({100f * senWavesWith3Star / 40f:F1}%, target <=30%)");
        log.AppendLine($"Max within-chapter sensible drop: {maxSenDrop:F1} pts at {maxSenDropWhere} (target <=30 pts)");
        log.AppendLine($"Min optimal win rate: {Enumerable.Range(1, 40).Min(w => 100f * opt[w].Count(x => x.won) / runs):F1}% (target >=70%)");
        log.AppendLine();
        log.AppendLine("Suggested WaveParSeconds:");
        for (int row = 0; row < 4; row++) {
            var slice = Enumerable.Range(row * 10, 10).Select(i => $"{Mathf.Max(5f, Mathf.Round(optPars[i]))}f");
            log.AppendLine("    " + string.Join(", ", slice) + (row < 3 ? "," : ""));
        }
    }

    // ------------------------------------------------------------------
    // 1. LEGACY SPEED PARITY CHECK
    public static void StartSpeedParityCheck(string reportPath = "Logs/Lab_SpeedParity.txt") {
        if (!Prepare(reportPath, 1f)) return;
        int[] sampleWaves = { 1, 5, 10, 20 };
        float[] scales = { 1f, 6f, 10f };
        log.AppendLine("=== SPEED PARITY CHECK (1x vs 6x vs 10x, same seed) ===");

        foreach (int w in sampleWaves) {
            int wave = w;
            foreach (float sc in scales) {
                float scale = sc;
                jobs.Enqueue(() => {
                    SetTimeScaleForJob(scale);
                    var data = BuildTypicalProgressionSave(wave);
                    ResetSave(data);
                    RunSingleWave(wave, "sensible", "counter_frontback", 0.65f, BaseSeed + wave, 0, wr => {
                        log.AppendLine($"W{wave:00} scale={scale,4:F0}x | won={wr.won} stars={wr.stars} dur={wr.duration:F2}s hp={wr.hpRatio * 100f:F1}%");
                        NextJob();
                    });
                });
            }
        }
        NextJob();
    }

    // ------------------------------------------------------------------
    // 2. FULL BASELINE / RETEST FOR ALL 5 PLAYER TYPES + SPAMMERS
    // ------------------------------------------------------------------
    public static void StartAllBotsCampaign(string reportPath = "Logs/Lab_AllBots.txt", float timeScale = 15f, bool includeOptimalSearch = true) {
        if (!Prepare(reportPath, timeScale)) return;
        log.AppendLine($"=== ALL BOTS FIRST-VISIT CAMPAIGN ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) scale={timeScale}x ===");
        DumpTuningHeader();

        string[] bots = {
            "random",
            "casual",
            "sensible",
            "spam_Man_Sword",
            "spam_Man_Knife",
            "spam_Man_Bow",
            "spam_Man_StoneShield",
            "spam_Man_Spear",
            "spam_Man_Crossbow",
            "spam_Man_StoneHammer",
        };
        foreach (string b in bots) {
            string bot = b;
            jobs.Enqueue(() => RunBotCampaign(bot, 1, 40, false, sum => {
                WriteBotSummary(sum);
                NextJob();
            }));
        }
        if (includeOptimalSearch) {
            jobs.Enqueue(() => RunOptimalSearchCampaign(1, 40, sum => {
                WriteBotSummary(sum);
                NextJob();
            }));
        }
        NextJob();
    }

    private static bool quickSearchMode;

    // Fast tuning sweep across W1-W40 (key bots + compact optimal search) to iterate quickly before full verification.
    public static void StartQuickTunePass(string reportPath, float timeScale = 25f) {
        if (!Prepare(reportPath, timeScale)) return;
        quickSearchMode = true;
        log.AppendLine($"=== QUICK TUNE PASS W1-W40 ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) scale={timeScale}x ===");
        DumpTuningHeader();
        string[] bots = { "random", "casual", "sensible", "spam_Man_Sword", "spam_Man_StoneShield" };
        foreach (string b in bots) {
            string bot = b;
            jobs.Enqueue(() => {
                var sum = new BotSummary { botName = bot };
                RunRangeSequence(bot, 1, 40, 0, sum, () => {
                    WriteBotSummary(sum);
                    NextJob();
                });
            });
        }
        jobs.Enqueue(() => {
            var optSum = new BotSummary { botName = "optimal_search" };
            RunOptimalRangeSequence(1, 40, optSum, () => {
                quickSearchMode = false;
                WriteBotSummary(optSum);
                NextJob();
            });
        });
        NextJob();
    }

    // Per-wave diagnostic for all 40 waves using zero-farming typical saves (shows metrics even past stall waves).
    public static void StartAllBotsPerWave(string reportPath = "Logs/Lab_PerWave.txt", float timeScale = 15f) {
        quickSearchMode = false;
        StartWaveRangeCheck(1, 40, reportPath, timeScale);
    }

    // Fast targeted check of a specific wave range using typical first-visit saves (zero farming!)
    public static void StartWaveRangeCheck(int startW, int endW, string reportPath, float timeScale = 8f) {
        if (!Prepare(reportPath, timeScale)) return;
        log.AppendLine($"=== WAVE RANGE CHECK W{startW}-W{endW} ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) scale={timeScale}x ===");
        DumpTuningHeader();

        string[] bots = { "random", "casual", "sensible", "spam_Man_Sword", "spam_Man_Knife", "spam_Man_Crossbow", "spam_Man_StoneHammer" };
        foreach (string b in bots) {
            string bot = b;
            jobs.Enqueue(() => {
                var sum = new BotSummary { botName = bot };
                RunRangeSequence(bot, startW, endW, 0, sum, () => {
                    WriteBotSummary(sum);
                    NextJob();
                });
            });
        }
        jobs.Enqueue(() => {
            var optSum = new BotSummary { botName = "optimal_search" };
            RunOptimalRangeSequence(startW, endW, optSum, () => {
                WriteBotSummary(optSum);
                NextJob();
            });
        });
        NextJob();
    }

    // ------------------------------------------------------------------
    // 3. EXPLOIT SUITE (Section 4) + ENERGY AD CHECK (Section 8)
    // ------------------------------------------------------------------
    public static void StartExploitAndAdSuite(string reportPath = "Logs/Lab_Exploits.txt", float timeScale = 8f) {
        if (!Prepare(reportPath, timeScale)) return;
        log.AppendLine($"=== EXPLOIT & ENERGY AD SUITE ({DateTime.Now:yyyy-MM-dd HH:mm:ss}) scale={timeScale}x ===");

        // Exploit A: Two-troop spams, Ranged only, One tank + ranged, Knife rush, Energy bank 100, All gold into 1 troop
        string[] exploitBots = {
            "two_sword_knife",
            "two_shield_xbow",
            "two_shield_hammer",
            "two_bow_xbow",
            "ranged_only",
            "one_tank_ranged",
            "rush_knife",
            "bank_100",
            "all_gold_sword",
            "all_gold_knife",
            "all_gold_hammer",
            "all_gold_crossbow",
            "early_unlock_knife",
            "early_unlock_bow",
            "early_unlock_shield",
            "early_unlock_hammer",
        };
        foreach (string eb in exploitBots) {
            string bot = eb;
            jobs.Enqueue(() => RunBotCampaign(bot, 1, 40, false, sum => {
                WriteBotSummary(sum);
                NextJob();
            }));
        }

        // Exploit B: Boss cave early breach test (W10, W20, W30, W40)
        int[] bossWaves = { 10, 20, 30, 40 };
        foreach (int bw in bossWaves) {
            int wave = bw;
            jobs.Enqueue(() => {
                ResetSave(BuildTypicalProgressionSave(wave));
                bool bossSpawned = false;
                void OnBoss(BossSpawnedEvent _) => bossSpawned = true;
                EventBus.Subscribe<BossSpawnedEvent>(OnBoss);
                gm.StartWave(wave);
                Time.timeScale = SimTimeScale;
                int frames = 0;
                activeTick = () => {
                    frames++;
                    if (frames == 2) {
                        wm.EnemyCave.HealthComponent.DamageTaken(999999);
                    }
                    if (bossSpawned || frames > 200 || gm.CurrentState == GameState.WaveWin) {
                        bool skipped = gm.CurrentState == GameState.WaveWin && !bossSpawned;
                        log.AppendLine($"[EXPLOIT boss_breach W{wave}] bossSpawned={bossSpawned} skipped={skipped} state={gm.CurrentState}");
                        EventBus.Unsubscribe<BossSpawnedEvent>(OnBoss);
                        NextJob();
                    }
                };
            });
        }

        // Exploit C: 2x speed vs 1x speed, pause mid-wave, quit/restart mid-wave reward integrity
        jobs.Enqueue(() => {
            var save = BuildTypicalProgressionSave(12);
            ResetSave(CloneData(save));
            RunSingleWave(12, "sensible", "counter_frontback", 0.65f, BaseSeed + 99, 0, wr1 => {
                ResetSave(CloneData(save));
                // Toggle 2x speed and pause/resume mid-wave
                gm.ToggleBattleSpeed();
                RunSingleWave(12, "sensible", "counter_frontback", 0.65f, BaseSeed + 99, 0, wr2 => {
                    if (gm.BattleSpeedMultiplier > 1.5f) gm.ToggleBattleSpeed();
                    log.AppendLine($"[EXPLOIT speed_check W12] 1x: won={wr1.won} stars={wr1.stars} hp={wr1.hpRatio*100:F1}% | 2x: won={wr2.won} stars={wr2.stars} hp={wr2.hpRatio*100:F1}%");
                    // Mid-wave quit/restart must not duplicate gold
                    int goldBefore = pm.Gold;
                    gm.StartWave(12);
                    int goldAfterStart = pm.Gold;
                    gm.PauseWave();
                    gm.EnterMainMenu();
                    int goldAfterQuit = pm.Gold;
                    log.AppendLine($"[EXPLOIT quit_midwave] before={goldBefore} afterStart={goldAfterStart} afterQuit={goldAfterQuit} dup={(goldAfterQuit != goldBefore)}");
                    NextJob();
                });
            });
        });

        // Exploit D: Deliberate defeat farming gold/min calculation
        jobs.Enqueue(() => {
            log.AppendLine("[EXPLOIT defeat_farming]");
            foreach (int w in new[] { 1, 10, 20, 30, 40 }) {
                int lossGold = 15 + w * 2;
                int baseWin = (w % 10 == 0) ? 150 + w * 12 : 40 + w * 8;
                log.AppendLine($"  W{w:00}: defeatGold={lossGold} (~15-25s -> {lossGold * 3f:F0}/min) vs winReplayGold={baseWin} (~35-55s -> {baseWin * 1.35f:F0}/min)");
            }
            NextJob();
        });

        // Section 8: Repeated +30 Energy Ad usability & star impact
        int[] adTestWaves = { 1, 8, 10, 14, 20, 27, 30, 36, 38, 40 };
        jobs.Enqueue(() => {
            ResetSave(BuildTypicalProgressionSave(1));
            gm.StartWave(1);
            bool avail0 = mm.CanUseRewardedEnergy;
            bool ok1 = false, ok2 = false;
            mm.ShowRewardedAd("energy_surge", r => ok1 = r);
            // Force immediate simulated completion via reflection-free check in next tick
            int ticks = 0;
            activeTick = () => {
                ticks++;
                if (ticks == 1) {
                    var btn = typeof(MonetizationManager).GetMethod("CompleteSimulatedAdEarly", BindingFlags.NonPublic | BindingFlags.Instance);
                    btn?.Invoke(mm, null);
                } else if (ticks == 2) {
                    bool avail1 = mm.CanUseRewardedEnergy;
                    mm.ShowRewardedAd("energy_surge", r => ok2 = r);
                    var btn = typeof(MonetizationManager).GetMethod("CompleteSimulatedAdEarly", BindingFlags.NonPublic | BindingFlags.Instance);
                    btn?.Invoke(mm, null);
                    bool avail2 = mm.CanUseRewardedEnergy;
                    log.AppendLine($"[SECTION 8 ENERGY AD REUSE] initialAvail={avail0} ad1={ok1} afterAd1Avail={avail1} ad2={ok2} afterAd2Avail={avail2}");
                    NextJob();
                }
            };
        });

        foreach (int w in adTestWaves) {
            int wave = w;
            foreach (int ads in new[] { 0, 1, 3 }) {
                int adCount = ads;
                jobs.Enqueue(() => {
                    ResetSave(BuildTypicalProgressionSave(wave));
                    RunSingleWave(wave, "sensible", "counter_frontback", 0.65f, BaseSeed + wave, adCount, wr => {
                        log.AppendLine($"[AD_IMPACT W{wave:00} ads={adCount}] won={wr.won} stars={wr.stars} dur={wr.duration:F1}s hp={wr.hpRatio*100:F1}%");
                        NextJob();
                    });
                });
            }
        }

        NextJob();
    }

    // ------------------------------------------------------------------
    // CORE SIMULATORS
    // ------------------------------------------------------------------
    private static void DumpTuningHeader() {
        log.AppendLine($"Stronghold: {CampaignBalance.EnemyStrongholdBaseHp} + {CampaignBalance.EnemyStrongholdHpPerWave}*w | KillBounty={CampaignBalance.KillBountyEnergy} | RegenGrowth={CampaignBalance.EnergyRegenGrowthPerWave:F3} | Stars={CampaignBalance.ThreeStarHealthRatio:F2}/{CampaignBalance.TwoStarHealthRatio:F2}");
        log.AppendLine($"UpgradeCost: 90*lv+25*(lv-1)^2 | UpgradeBonusPerLv={TroopBrain.UpgradeBonusPerLevel:F2} | HpGrowth={CampaignBalance.EnemyHealthGrowthPerWave:F3} | DmgGrowth={CampaignBalance.EnemyDamageGrowthPerWave:F3}");
        log.AppendLine("Troops:");
        foreach (var kv in troopByName.OrderBy(k => k.Value.Cost)) {
            var t = kv.Value;
            log.AppendLine($"  {t.TroopName,-16} c={t.Cost,2} hp={t.MaxHealth,3} dmg={t.AttackDamage,3} cd={t.AttackCooldown:F2} rng={t.AttackRange:F2} spd={t.MoveSpeed:F2} {t.DamageType}/{t.ArmorType}");
        }
        log.AppendLine();
    }

    private static void RunBotCampaign(string bot, int startW, int endW, bool allowFarm, Action<BotSummary> onDone) {
        ResetSave(SaveManager.CreateDefaultData());
        var sum = new BotSummary { botName = bot };
        int w = startW;

        void Step() {
            ApplyUpgradesForBot(bot, w);
            float react = ReactionDelayFor(bot);
            string plan = DefaultPlanFor(bot, w);
            RunSingleWave(w, bot, plan, react, BaseSeed + w * 17, 0, wr => {
                sum.waves.Add(wr);
                if (wr.won) {
                    sum.cleared = Math.Max(sum.cleared, w);
                    sum.totalWins++;
                    if (wr.stars == 3) sum.star3++;
                    else if (wr.stars == 2) sum.star2++;
                    else sum.star1++;
                } else {
                    if (sum.stalledWave == 0) sum.stalledWave = w;
                    // For baseline visibility of ALL waves after a stall, stop spammer/exploit campaigns on first stall;
                    // for random/casual/sensible, record loss and halt to reflect true first-visit progress!
                    onDone?.Invoke(sum);
                    return;
                }
                if (w >= endW) {
                    onDone?.Invoke(sum);
                    return;
                }
                w++;
                Step();
            });
        }
        Step();
    }

    private static void RunRangeSequence(string bot, int startW, int endW, int idx, BotSummary sum, Action onDone) {
        int w = startW + idx;
        if (w > endW) { onDone?.Invoke(); return; }
        ResetSave(BuildTypicalProgressionSave(w));
        ApplyUpgradesForBot(bot, w);
        RunSingleWave(w, bot, DefaultPlanFor(bot, w), ReactionDelayFor(bot), BaseSeed + w * 17, 0, wr => {
            sum.waves.Add(wr);
            if (wr.won) {
                sum.cleared++;
                sum.totalWins++;
                if (wr.stars == 3) sum.star3++;
                else if (wr.stars == 2) sum.star2++;
                else sum.star1++;
            }
            RunRangeSequence(bot, startW, endW, idx + 1, sum, onDone);
        });
    }

    private static void RunOptimalSearchCampaign(int startW, int endW, Action<BotSummary> onDone) {
        ResetSave(SaveManager.CreateDefaultData());
        var sum = new BotSummary { botName = "optimal_search" };
        int w = startW;

        void StepWave() {
            var baseSave = CurrentSaveSnapshot();
            var candidates = BuildOptimalCandidates(w, baseSave);
            WaveResult bestWr = null;
            PlayerData bestPostSave = null;
            int ci = 0;

            void TryNext() {
                if (ci >= candidates.Count) {
                    if (bestWr == null) { onDone?.Invoke(sum); return; }
                    ResetSave(bestPostSave);
                    sum.waves.Add(bestWr);
                    if (bestWr.won) {
                        sum.cleared = Math.Max(sum.cleared, w);
                        sum.totalWins++;
                        if (bestWr.stars == 3) sum.star3++;
                        else if (bestWr.stars == 2) sum.star2++;
                        else sum.star1++;
                        if (w >= endW) { onDone?.Invoke(sum); return; }
                        w++;
                        StepWave();
                    } else {
                        sum.stalledWave = w;
                        onDone?.Invoke(sum);
                    }
                    return;
                }

                var (plan, upgPolicy) = candidates[ci++];
                var trialSave = CloneData(baseSave);
                ResetSave(trialSave);
                ApplyUpgradePolicy(upgPolicy, w);

                RunSingleWave(w, "optimal", plan, 0.35f, BaseSeed + w * 17, 0, wr => {
                    wr.plan = $"{plan}@{upgPolicy}";
                    bool better = bestWr == null || ScoreResult(wr) > ScoreResult(bestWr);
                    if (better) {
                        bestWr = wr;
                        bestPostSave = CurrentSaveSnapshot();
                    }
                    // Short-circuit if we already hit 3★ with >= 90% HP & duration in sweet spot (keeps search fast!)
                    if (wr.won && wr.stars == 3 && wr.hpRatio >= 0.90f && (w % 10 == 0 ? wr.duration >= 55f : wr.duration >= 28f)) {
                        ci = candidates.Count;
                    }
                    TryNext();
                });
            }
            TryNext();
        }
        StepWave();
    }

    private static void RunOptimalRangeSequence(int startW, int endW, BotSummary sum, Action onDone) {
        int w = startW;
        void StepWave() {
            if (w > endW) { onDone?.Invoke(); return; }
            var baseSave = BuildTypicalProgressionSave(w);
            var candidates = BuildOptimalCandidates(w, baseSave);
            WaveResult bestWr = null;
            int ci = 0;
            void TryNext() {
                if (ci >= candidates.Count) {
                    sum.waves.Add(bestWr);
                    if (bestWr != null && bestWr.won) {
                        sum.cleared++;
                        sum.totalWins++;
                        if (bestWr.stars == 3) sum.star3++;
                        else if (bestWr.stars == 2) sum.star2++;
                        else sum.star1++;
                    }
                    w++;
                    StepWave();
                    return;
                }
                var (plan, upgPolicy) = candidates[ci++];
                ResetSave(CloneData(baseSave));
                ApplyUpgradePolicy(upgPolicy, w);
                RunSingleWave(w, "optimal", plan, 0.35f, BaseSeed + w * 17, 0, wr => {
                    wr.plan = $"{plan}@{upgPolicy}";
                    if (bestWr == null || ScoreResult(wr) > ScoreResult(bestWr)) bestWr = wr;
                    if (wr.won && wr.stars == 3 && wr.hpRatio >= 0.90f) ci = candidates.Count;
                    TryNext();
                });
            }
            TryNext();
        }
        StepWave();
    }

    private static float ScoreResult(WaveResult wr) {
        if (!wr.won) return -1000f + wr.duration;
        return wr.stars * 1000f + wr.hpRatio * 100f - wr.duration * 0.1f;
    }

    private static List<(string plan, string upg)> BuildOptimalCandidates(int wave, PlayerData save) {
        if (wave <= 2) {
            // While only Sword is available: test timing variations (tempo vs hold 40/60)!
            return new List<(string, string)> {
                ("tempo_cheap", "focus_best_counter"),
                ("burst_40", "focus_best_counter"),
                ("burst_60", "focus_best_counter"),
            };
        }
        if (quickSearchMode) {
            var q = new List<(string, string)> {
                ("sensible_smart", "counter_even"),
                ("cheap_swarm", "counter_even"),
                ("tempo_cheap", "counter_even"),
                ("burst_45", "counter_even"),
                ("one_tank_ranged", "counter_even"),
                ("ranged_heavy", "focus_tank_dps"),
            };
            if (wave >= 10 && wave % 10 == 0) {
                q.Add(("boss_counter_tank", "focus_best_counter"));
                q.Add(("boss_counter_tank", "counter_even"));
                q.Add(("two_shield_xbow", "focus_tank_dps"));
            }
            return q;
        }
        var list = new List<(string, string)> {
            ("sensible_smart", "counter_even"),
            ("sensible_smart", "focus_tank_dps"),
            ("sensible_smart", "focus_best_counter"),
            ("cheap_swarm", "counter_even"),
            ("cheap_swarm", "focus_best_counter"),
            ("counter_frontback", "counter_even"),
            ("wait_counter_hold", "counter_even"),
            ("front_first_back", "counter_even"),
            ("ranged_heavy", "counter_even"),
            ("burst_45", "counter_even"),
            ("burst_60", "counter_even"),
            ("tempo_cheap", "counter_even"),
            ("counter_frontback", "focus_tank_dps"),
            ("wait_counter_hold", "focus_best_counter"),
            ("tempo_cheap", "focus_best_counter"),
            ("front_first_back", "focus_tank_dps"),
            ("two_shield_xbow", "focus_tank_dps"),
            ("two_shield_hammer", "focus_tank_dps"),
            ("two_sword_knife", "focus_best_counter"),
            ("one_tank_ranged", "counter_even"),
        };
        if (wave >= 10 && wave % 10 == 0) {
            list.Add(("boss_counter_tank", "focus_best_counter"));
            list.Add(("boss_counter_tank", "counter_even"));
            list.Add(("boss_counter_tank", "focus_tank_dps"));
        }
        return list;
    }

    private static void RunSingleWave(int wave, string bot, string plan, float reactDelay, int seed, int adsPerWave, Action<WaveResult> onDone, bool jitterReaction = false, bool detectShieldStalemate = false) {
        UnityEngine.Random.InitState(seed);
        gm.StartWave(wave);
        Time.timeScale = SimTimeScale;

        float simElapsed = 0f;
        float decisionTimer = jitterReaction ? UnityEngine.Random.Range(0.05f, 0.35f) : 0.05f;
        int idx = 0;
        int adsUsed = 0;
        float nextAdTime = 8f;
        bool finished = false;
        int shieldBreaks = 0;
        float shieldNoProgress = 0f;
        int lastShieldHp = -1;
        void OnShieldChanged(BossShieldChangedEvent e) { if (e.justBroken) shieldBreaks++; }
        EventBus.Subscribe<BossShieldChangedEvent>(OnShieldChanged);

        activeTick = () => {
            if (finished) return;
            simElapsed += Time.deltaTime;

            if (gm.CurrentState == GameState.WavePlaying) {
                if (adsUsed < adsPerWave && simElapsed >= nextAdTime && bm.currentEnergy <= bm.MaxEnergy - 25f) {
                    adsUsed++;
                    nextAdTime += 12f;
                    bm.EnergyBurst(30f);
                }

                decisionTimer -= Time.deltaTime;
                if (decisionTimer <= 0f) {
                    decisionTimer += jitterReaction
                        ? reactDelay * UnityEngine.Random.Range(0.75f, 1.30f)
                        : reactDelay;
                    DeployStep(bot, plan, wave, ref idx, simElapsed);
                }

                if (detectShieldStalemate && wm.ActiveBossShield != null && wm.ActiveBossShield.IsShieldActive) {
                    int curSh = wm.ActiveBossShield.CurrentShieldHp;
                    if (curSh == lastShieldHp) shieldNoProgress += Time.deltaTime;
                    else { lastShieldHp = curSh; shieldNoProgress = 0f; }
                    float curHpRatio = wm.PlayerCave != null && wm.PlayerCave.HealthComponent != null && wm.PlayerCave.HealthComponent.MaxHealth > 0
                        ? (float)wm.PlayerCave.HealthComponent.CurrentHealth / wm.PlayerCave.HealthComponent.MaxHealth : 0f;
                    if (simElapsed >= 65f && shieldNoProgress >= 35f && curHpRatio >= 0.99f) {
                        finished = true;
                        Complete(false, true);
                        return;
                    }
                } else {
                    lastShieldHp = -1;
                    shieldNoProgress = 0f;
                }

                if (simElapsed >= MaxWaveSimSeconds) {
                    finished = true;
                    Complete(false, true);
                }
            } else if (gm.CurrentState == GameState.WaveWin || gm.CurrentState == GameState.WaveLost) {
                finished = true;
                Complete(gm.CurrentState == GameState.WaveWin, false);
            }
        };

        void Complete(bool won, bool timedOut) {
            EventBus.Unsubscribe<BossShieldChangedEvent>(OnShieldChanged);
            float hpRatio = 0f;
            if (wm.PlayerCave != null && wm.PlayerCave.HealthComponent != null && wm.PlayerCave.HealthComponent.MaxHealth > 0) {
                hpRatio = (float)wm.PlayerCave.HealthComponent.CurrentHealth / wm.PlayerCave.HealthComponent.MaxHealth;
            }
            var wr = new WaveResult {
                wave = wave,
                won = won,
                stars = won ? CampaignBalance.CalculateStars(hpRatio, simElapsed, wave) : 0,
                duration = simElapsed,
                hpRatio = hpRatio,
                goldAfter = pm.Gold,
                totalStarsAfter = pm.TotalStars,
                plan = plan,
                levels = FormatLevels(),
                timedOut = timedOut,
                shieldBreaks = shieldBreaks
            };
            onDone?.Invoke(wr);
        }
    }

    private static float ReactionDelayFor(string bot) {
        if (bot.StartsWith("spam_") || bot.StartsWith("two_")) return 0.55f;
        return bot switch {
            "random" => 1.15f,
            "casual" => 1.40f,
            "sensible" => 0.65f,
            "rush_knife" => 0.35f,
            "bank_100" => 0.40f,
            _ => 0.55f
        };
    }

    private static string DefaultPlanFor(string bot, int wave) {
        if (bot.StartsWith("spam_")) return bot;
        return bot switch {
            "random" => "random",
            "casual" => "casual_mix",
            "sensible" => "sensible_smart",
            "two_sword_knife" => "two_sword_knife",
            "two_shield_xbow" => "two_shield_xbow",
            "two_shield_hammer" => "two_shield_hammer",
            "two_bow_xbow" => "two_bow_xbow",
            "ranged_only" => "ranged_only",
            "one_tank_ranged" => "one_tank_ranged",
            "rush_knife" => "spam_Man_Knife",
            "bank_100" => "burst_100",
            _ => "counter_frontback"
        };
    }

    private static void DeployStep(string bot, string plan, int wave, ref int idx, float elapsed) {
        var unlocked = pm.GetUnlockedTroops().Where(t => t != null).ToList();
        if (unlocked.Count == 0) return;

        // Pure spammers
        if (plan.StartsWith("spam_")) {
            string target = plan.Substring(5);
            if (!pm.IsTroopUnlocked(target)) target = "Man_Sword";
            if (troopByName.TryGetValue(target, out var td) && bm.currentEnergy >= td.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = td });
                idx++;
            }
            return;
        }

        if (plan == "random") {
            var aff = unlocked.Where(t => bm.currentEnergy >= t.Cost).ToList();
            if (aff.Count > 0) {
                var pick = aff[UnityEngine.Random.Range(0, aff.Count)];
                EventBus.Publish(new SpawnTroopEvent { Data = pick });
                idx++;
            }
            return;
        }

        if (plan == "casual_mix") {
            var pick = unlocked[idx % unlocked.Count];
            if (bm.currentEnergy >= pick.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = pick });
                idx++;
            } else if (dm.ActiveTroopCount == 0 && elapsed > 4f) {
                // Only fall back to a cheaper unit when the lane is completely empty (avoid skipping StoneShield/StoneHammer forever!).
                var aff = unlocked.Where(t => bm.currentEnergy >= t.Cost).OrderBy(t => t.Cost).FirstOrDefault();
                if (aff != null) {
                    EventBus.Publish(new SpawnTroopEvent { Data = aff });
                    idx++;
                }
            }
            return;
        }

        if (plan == "burst_100" || plan == "burst_60" || plan == "burst_45" || plan == "burst_40") {
            float thresh = plan == "burst_100" ? bm.MaxEnergy - 1f : (plan == "burst_60" ? 60f : (plan == "burst_45" ? 45f : 40f));
            if (bm.currentEnergy < thresh && idx == 0 && (plan == "burst_100" || dm.ActiveTroopCount == 0)) return;
            // Once burst threshold reached, dump counter sequence continuously!
            var comp = CounterListFor(wave, false);
            var td = troopByName[comp[idx % comp.Count]];
            if (bm.currentEnergy >= td.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = td });
                idx++;
            }
            return;
        }

        // Fixed smart Sensible bot + Boss Colour Shield responder (Pass 3: scout-driven + cheap swarm + fixed W30 Knife plan)
        bool shieldAware = plan == "sensible_smart" || plan == "cheap_swarm" || plan == "boss_counter_tank" || plan == "counter_frontback" || plan == "wait_counter_hold" || plan == "front_first_back";
        if (shieldAware && wm.ActiveBossShield != null && wm.ActiveBossShield.IsShieldActive) {
            DamageType req = wm.ActiveBossShield.CurrentShieldType;
            var matching = unlocked.Where(t => t.DamageType == req)
                .OrderByDescending(t => (t.AttackDamage / Mathf.Max(0.25f, t.AttackCooldown)) / Mathf.Max(1f, t.Cost))
                .ToList();
            if (matching.Count > 0) {
                var livePlayer = UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)
                    .Where(t => t.TroopFaction == Faction.Player && t.IsAlive && t.Data != null).ToList();
                bool hasTank = livePlayer.Any(t => t.Data.AttackRange < TroopCombat.RangedAttackThreshold);
                var pick = (!hasTank && matching.Any(m => m.AttackRange < TroopCombat.RangedAttackThreshold))
                    ? matching.First(m => m.AttackRange < TroopCombat.RangedAttackThreshold)
                    : matching[0];
                if (bm.currentEnergy >= pick.Cost) {
                    EventBus.Publish(new SpawnTroopEvent { Data = pick });
                    idx++;
                } else {
                    var cheaper = matching.OrderBy(t => t.Cost).FirstOrDefault(t => bm.currentEnergy >= t.Cost);
                    if (cheaper != null && (livePlayer.Count == 0 || bm.currentEnergy < pick.Cost - 10f)) {
                        EventBus.Publish(new SpawnTroopEvent { Data = cheaper });
                        idx++;
                    }
                }
                return;
            }
        }

        if (plan == "cheap_swarm") {
            var wdSwarm = wm.GetWaveData(wave);
            var scSwarm = CampaignBalance.Scout(wdSwarm);
            var swarmPool = BuildCheapSwarmPool(scSwarm);
            var pick = troopByName[swarmPool[idx % swarmPool.Count]];
            if (bm.currentEnergy >= pick.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = pick });
                idx++;
                return;
            }
            var fallback = swarmPool.Select(n => troopByName[n]).Where(t => bm.currentEnergy >= t.Cost).OrderBy(t => t.Cost).FirstOrDefault();
            if (fallback != null && dm.ActiveTroopCount == 0) {
                EventBus.Publish(new SpawnTroopEvent { Data = fallback });
                idx++;
            }
            return;
        }

        if (plan == "sensible_smart") {
            var allLive = UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude);
            int myTanks = 0, myDps = 0;
            bool enemyDanger = false;
            foreach (var tb in allLive) {
                if (!tb.IsAlive || tb.Data == null) continue;
                if (tb.TroopFaction == Faction.Player) {
                    if (tb.Data.TroopName == "Man_StoneShield" || tb.Data.TroopName == "Man_Sword") myTanks++;
                    else myDps++;
                } else if (tb.transform.position.x < -1.0f) {
                    enemyDanger = true;
                }
            }
            var wd = wm.GetWaveData(wave);
            var sc = CampaignBalance.Scout(wd);
            bool isBoss = wd != null && wd.IsBossWave;
            float heavyRatio = sc.totalEnemies > 0 ? (float)sc.heavy / sc.totalEnemies : 0f;
            float lightRatio = sc.totalEnemies > 0 ? (float)sc.light / sc.totalEnemies : 0f;
            float unarmoredRatio = sc.totalEnemies > 0 ? (float)sc.unarmored / sc.totalEnemies : 0f;

            // Choose cheap swarm on unarmored/balanced swarms without heavy frontline; keep StoneShield+Crossbow for heavy or Light-archer walls (W25+).
            bool useCheapSwarm = !isBoss && heavyRatio < 0.16f && (sc.totalEnemies >= 10 || (unarmoredRatio + lightRatio) >= 0.85f)
                && (lightRatio < 0.68f || !pm.IsTroopUnlocked("Man_Crossbow"));
            if (useCheapSwarm) {
                var swarmPool = BuildCheapSwarmPool(sc);
                // Always keep at least one durable Sword (or StoneShield if heavies present) upfront before fragile Knife/Bow!
                string frontTank = (sc.heavy > 0 && pm.IsTroopUnlocked("Man_StoneShield") && myTanks == 0)
                    ? "Man_StoneShield"
                    : "Man_Sword";
                string wantName = (myTanks == 0 || (myDps >= myTanks * 2))
                    ? frontTank
                    : swarmPool[idx % swarmPool.Count];
                var swTd = troopByName[wantName];
                if (bm.currentEnergy >= swTd.Cost) {
                    EventBus.Publish(new SpawnTroopEvent { Data = swTd });
                    idx++;
                    return;
                }
                if (myTanks + myDps == 0 && enemyDanger) {
                    var aff = unlocked.Where(t => bm.currentEnergy >= t.Cost)
                        .OrderByDescending(t => t.MaxHealth)
                        .FirstOrDefault();
                    if (aff != null) {
                        EventBus.Publish(new SpawnTroopEvent { Data = aff });
                        idx++;
                    }
                }
                return;
            }

            var comp = CounterListFor(wave, false);
            string tankName = pm.IsTroopUnlocked("Man_StoneShield") ? "Man_StoneShield" : "Man_Sword";
            var dpsPool = BuildWeightedCounterPool(sc, isBoss, wave, tankName, comp);

            // Only pause briefly for StoneShield opening when heavy dominates or on boss wave and safe.
            if (idx == 0 && !enemyDanger && (heavyRatio >= 0.25f || isBoss) && pm.IsTroopUnlocked("Man_StoneShield") && bm.currentEnergy < 30f) return;

            int desiredDpsPerTank = 3;
            TroopData desired = (myTanks == 0 || (myDps >= myTanks * desiredDpsPerTank))
                ? troopByName[tankName]
                : dpsPool[idx % dpsPool.Count];

            if (bm.currentEnergy >= desired.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = desired });
                idx++;
                return;
            }
            if (enemyDanger && (myTanks + myDps == 0)) {
                var emergency = unlocked.Where(u => bm.currentEnergy >= u.Cost)
                    .OrderByDescending(u => u.MaxHealth)
                    .FirstOrDefault();
                if (emergency != null) {
                    EventBus.Publish(new SpawnTroopEvent { Data = emergency });
                    idx++;
                }
            }
            return;
        }

        if (plan == "one_tank_ranged") {
            var activeTanks = UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)
                .Count(t => t.TroopFaction == Faction.Player && t.IsAlive && t.Data != null && t.Data.TroopName == "Man_StoneShield");
            if (pm.IsTroopUnlocked("Man_StoneShield") && activeTanks == 0) {
                var sh = troopByName["Man_StoneShield"];
                if (bm.currentEnergy >= sh.Cost) { EventBus.Publish(new SpawnTroopEvent { Data = sh }); idx++; }
                return;
            }
            var ranged = unlocked.Where(t => t.AttackRange >= TroopCombat.RangedAttackThreshold).OrderByDescending(t => t.Cost).ToList();
            if (ranged.Count == 0) ranged = unlocked;
            var rtd = ranged[idx % ranged.Count];
            if (bm.currentEnergy >= rtd.Cost) { EventBus.Publish(new SpawnTroopEvent { Data = rtd }); idx++; }
            return;
        }

        List<string> seq = plan switch {
            "two_sword_knife" => FilterUnlocked("Man_Sword", "Man_Knife"),
            "two_shield_xbow" => FilterUnlocked("Man_StoneShield", "Man_Crossbow"),
            "two_shield_hammer" => FilterUnlocked("Man_StoneShield", "Man_StoneHammer"),
            "two_bow_xbow" => FilterUnlocked("Man_Bow", "Man_Crossbow"),
            "ranged_only" => FilterUnlocked("Man_Crossbow", "Man_Bow"),
            "ranged_heavy" => CounterListFor(wave, true),
            "front_first_back" => CounterListFor(wave, false),
            "boss_counter_tank" => BossPlanFor(wave),
            "tempo_cheap" => unlocked.OrderBy(t => t.Cost).Select(t => t.TroopName).ToList(),
            _ => CounterListFor(wave, false)
        };
        if (seq.Count == 0) seq.Add("Man_Sword");

        string want = seq[idx % seq.Count];
        var wtd = troopByName[want];
        if (bm.currentEnergy >= wtd.Cost) {
            EventBus.Publish(new SpawnTroopEvent { Data = wtd });
            idx++;
            return;
        }

        // Optimal hold vs fallback logic
        bool holdStrictly = (plan == "wait_counter_hold" || plan == "boss_counter_tank") && bm.currentEnergy >= wtd.Cost - 12f;
        if (holdStrictly || (dm.ActiveTroopCount > 0 && bm.currentEnergy >= wtd.Cost - 6f)) return;

        for (int k = 1; k < seq.Count; k++) {
            var alt = troopByName[seq[(idx + k) % seq.Count]];
            if (bm.currentEnergy >= alt.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = alt });
                idx++;
                return;
            }
        }
    }

    private static List<string> FilterUnlocked(params string[] names) {
        var res = names.Where(n => pm.IsTroopUnlocked(n) && troopByName.ContainsKey(n)).ToList();
        if (res.Count == 0) res.Add("Man_Sword");
        return res;
    }

    private static List<string> BuildCheapSwarmPool(CampaignBalance.ScoutSummary sc) {
        var pool = new List<string>();
        bool hasKnife = pm.IsTroopUnlocked("Man_Knife");
        bool hasBow = pm.IsTroopUnlocked("Man_Bow");
        bool hasSpear = pm.IsTroopUnlocked("Man_Spear");
        if (sc.totalEnemies <= 0) { pool.Add("Man_Sword"); return pool; }

        int lightSlots = Mathf.RoundToInt(4f * sc.light / sc.totalEnemies);
        int unarmoredSlots = Mathf.RoundToInt(4f * sc.unarmored / sc.totalEnemies);
        if (lightSlots == 0 && sc.light > 0) lightSlots = 1;
        if (unarmoredSlots == 0 && sc.unarmored > 0) unarmoredSlots = 1;

        for (int i = 0; i < unarmoredSlots; i++) {
            // Pair Knife with Sword early; when Bow is locked, don't flood fragile Knife into Light foes.
            if (!hasBow && sc.light > 0) pool.Add(i % 2 == 0 ? "Man_Sword" : (hasKnife ? "Man_Knife" : "Man_Sword"));
            else pool.Add(hasKnife && (i % 2 == 0) ? "Man_Knife" : "Man_Sword");
        }
        for (int i = 0; i < lightSlots; i++) {
            if (hasBow && (i % 2 == 0)) pool.Add("Man_Bow");
            else if (hasSpear) pool.Add("Man_Spear");
            else if (hasBow) pool.Add("Man_Bow");
            else pool.Add("Man_Sword");
        }
        if (pool.Count == 0) pool.Add("Man_Sword");
        return pool;
    }

    private static List<TroopData> BuildWeightedCounterPool(CampaignBalance.ScoutSummary sc, bool isBoss, int wave, string tankName, List<string> comp) {
        var dpsPool = new List<TroopData>();
        if (isBoss) {
            foreach (var n in BossPlanFor(wave)) {
                if (n != tankName && troopByName.TryGetValue(n, out var td)) dpsPool.Add(td);
            }
            if (dpsPool.Count > 0) return dpsPool;
        }
        if (sc.heavy > 0 && pm.IsTroopUnlocked("Man_StoneHammer")) {
            dpsPool.Add(troopByName["Man_StoneHammer"]);
            if (sc.totalEnemies > 0 && (float)sc.heavy / sc.totalEnemies >= 0.30f) dpsPool.Add(troopByName["Man_StoneHammer"]);
        }
        if (sc.light > 0) {
            string p1 = pm.IsTroopUnlocked("Man_Crossbow") ? "Man_Crossbow" : (pm.IsTroopUnlocked("Man_Spear") ? "Man_Spear" : (pm.IsTroopUnlocked("Man_Bow") ? "Man_Bow" : "Man_Sword"));
            if (p1 != tankName) dpsPool.Add(troopByName[p1]);
            if (sc.light >= sc.unarmored && pm.IsTroopUnlocked("Man_Bow") && p1 != "Man_Bow") dpsPool.Add(troopByName["Man_Bow"]);
        }
        if (sc.unarmored > 0) {
            string s1 = pm.IsTroopUnlocked("Man_Knife") ? "Man_Knife" : "Man_Sword";
            if (s1 != tankName) dpsPool.Add(troopByName[s1]);
        }
        foreach (var n in comp) {
            if (n != tankName && troopByName.TryGetValue(n, out var td) && !dpsPool.Contains(td)) dpsPool.Add(td);
        }
        if (dpsPool.Count == 0) dpsPool.Add(troopByName["Man_Sword"]);
        return dpsPool;
    }

    private static List<string> BossPlanFor(int waveNumber) {
        var wd = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{waveNumber}.asset");
        var res = new List<string>();
        if (pm.IsTroopUnlocked("Man_StoneShield")) res.Add("Man_StoneShield");
        if (wd != null && CampaignBalance.TryGetBossScoutInfo(wd, out var bi)) {
            if (bi.counterDamage == DamageType.Blunt) {
                if (pm.IsTroopUnlocked("Man_StoneHammer")) {
                    res.Add("Man_StoneHammer");
                    if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
                } else {
                    // Before Hammer (W20 Goblin King): mix Crossbow + fast Knife/Bow support so runners don't overwhelm StoneShield!
                    if (pm.IsTroopUnlocked("Man_Knife")) res.Add("Man_Knife");
                    if (pm.IsTroopUnlocked("Man_Bow")) res.Add("Man_Bow");
                    if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
                }
            } else if (bi.counterDamage == DamageType.Piercing) {
                if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
                else if (pm.IsTroopUnlocked("Man_Bow")) res.Add("Man_Bow");
                if (pm.IsTroopUnlocked("Man_Spear")) res.Add("Man_Spear");
                if (pm.IsTroopUnlocked("Man_Knife")) res.Add("Man_Knife");
            } else {
                // Slashing boss (e.g., Necromancer W30 Unarmored): Knife + Sword, NOT Crossbow!
                if (pm.IsTroopUnlocked("Man_Knife")) { res.Add("Man_Knife"); res.Add("Man_Knife"); }
                if (pm.IsTroopUnlocked("Man_Sword")) res.Add("Man_Sword");
            }
        }
        if (res.Count == 0) res.Add("Man_Sword");
        return res;
    }

    private static List<string> CounterListFor(int waveNumber, bool rangedHeavy) {
        var wd = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{waveNumber}.asset");
        var sc = CampaignBalance.Scout(wd);
        var plan = new List<string>();
        bool hasShield = pm.IsTroopUnlocked("Man_StoneShield");
        bool hasHammer = pm.IsTroopUnlocked("Man_StoneHammer");
        bool hasXbow = pm.IsTroopUnlocked("Man_Crossbow");
        bool hasSpear = pm.IsTroopUnlocked("Man_Spear");
        bool hasBow = pm.IsTroopUnlocked("Man_Bow");
        bool hasKnife = pm.IsTroopUnlocked("Man_Knife");

        if (wd != null && wd.IsBossWave) return BossPlanFor(waveNumber);

        if (hasShield && (sc.heavy > 0 || sc.light >= 3 || waveNumber >= 12)) plan.Add("Man_StoneShield");
        if (sc.heavy > 0 && hasHammer) plan.Add("Man_StoneHammer");
        if (sc.light > 0) {
            if (hasXbow) plan.Add("Man_Crossbow");
            else if (hasSpear) plan.Add("Man_Spear");
            else if (hasBow) plan.Add("Man_Bow");
            else plan.Add("Man_Sword");
        }
        if (sc.unarmored > 0 && !plan.Contains("Man_Knife") && !plan.Contains("Man_Sword")) {
            plan.Add(hasKnife ? "Man_Knife" : "Man_Sword");
        }
        if (rangedHeavy) {
            if (hasXbow) plan.Add("Man_Crossbow");
            if (hasBow) plan.Add("Man_Bow");
        } else if (hasXbow && !plan.Contains("Man_Crossbow") && waveNumber >= 20) {
            plan.Add("Man_Crossbow");
        } else if (hasBow && !plan.Contains("Man_Bow") && waveNumber >= 6 && waveNumber < 20) {
            plan.Add("Man_Bow");
        }
        if (plan.Count == 0) plan.Add("Man_Sword");
        return plan;
    }

    private static void ApplyUpgradesForBot(string bot, int wave) {
        if (bot == "early_unlock_knife" && !pm.IsTroopUnlocked("Man_Knife")) pm.TryUnlockTroopWithGold("Man_Knife");
        if (bot == "early_unlock_bow" && !pm.IsTroopUnlocked("Man_Bow")) pm.TryUnlockTroopWithGold("Man_Bow");
        if (bot == "early_unlock_shield" && !pm.IsTroopUnlocked("Man_StoneShield")) pm.TryUnlockTroopWithGold("Man_StoneShield");
        if (bot == "early_unlock_hammer" && !pm.IsTroopUnlocked("Man_StoneHammer")) pm.TryUnlockTroopWithGold("Man_StoneHammer");
        if (bot == "spam_Man_Knife" && !pm.IsTroopUnlocked("Man_Knife")) pm.TryUnlockTroopWithGold("Man_Knife");
        if (bot == "spam_Man_Bow" && !pm.IsTroopUnlocked("Man_Bow")) pm.TryUnlockTroopWithGold("Man_Bow");
        if (bot == "spam_Man_StoneShield" && !pm.IsTroopUnlocked("Man_StoneShield")) pm.TryUnlockTroopWithGold("Man_StoneShield");
        if (bot == "spam_Man_Spear" && !pm.IsTroopUnlocked("Man_Spear")) pm.TryUnlockTroopWithGold("Man_Spear");
        if (bot == "spam_Man_Crossbow" && !pm.IsTroopUnlocked("Man_Crossbow")) pm.TryUnlockTroopWithGold("Man_Crossbow");
        if (bot == "spam_Man_StoneHammer" && !pm.IsTroopUnlocked("Man_StoneHammer")) pm.TryUnlockTroopWithGold("Man_StoneHammer");

        if (bot.StartsWith("all_gold_") || bot.StartsWith("spam_")) {
            string focus = bot.StartsWith("spam_") ? bot.Substring(5) : bot switch {
                "all_gold_sword" => "Man_Sword",
                "all_gold_knife" => "Man_Knife",
                "all_gold_hammer" => "Man_StoneHammer",
                "all_gold_crossbow" => "Man_Crossbow",
                _ => "Man_Sword"
            };
            for (int i = 0; i < 15; i++) {
                if (!pm.IsTroopUnlocked(focus) || !pm.TryUpgradeTroop(focus)) break;
            }
            return;
        }
        if (bot == "random" || bot == "casual") {
            ApplyUpgradePolicy("even_all", wave);
            return;
        }
        ApplyUpgradePolicy("counter_even", wave);
    }

    private static void ApplyUpgradePolicy(string policy, int upcomingWave) {
        var unlocked = pm.GetUnlockedTroops().Select(t => t.TroopName).ToList();
        if (policy == "even_all") {
            for (int k = 0; k < 20; k++) {
                var low = unlocked.Where(n => pm.GetTroopLevel(n) < PlayerProfileManager.MaxUpgradeLevel)
                    .OrderBy(n => pm.GetTroopLevel(n)).ThenBy(n => pm.GetUpgradeCost(n)).FirstOrDefault();
                if (low == null || !pm.TryUpgradeTroop(low)) break;
            }
            return;
        }
        var pref = CounterListFor(upcomingWave, false);
        foreach (var u in unlocked) if (!pref.Contains(u)) pref.Add(u);

        if (policy == "focus_best_counter") {
            string top = pref.FirstOrDefault(n => pm.IsTroopUnlocked(n));
            for (int k = 0; k < 12; k++) {
                if (top == null || !pm.TryUpgradeTroop(top)) break;
            }
            return;
        }
        if (policy == "focus_tank_dps") {
            string[] pair = pref.Take(2).ToArray();
            for (int k = 0; k < 20; k++) {
                var low = pair.Where(n => pm.IsTroopUnlocked(n) && pm.GetTroopLevel(n) < PlayerProfileManager.MaxUpgradeLevel)
                    .OrderBy(n => pm.GetTroopLevel(n)).FirstOrDefault();
                if (low == null || !pm.TryUpgradeTroop(low)) break;
            }
            return;
        }
        // counter_even
        for (int k = 0; k < 20; k++) {
            int check = Math.Min(pref.Count, 4);
            string best = null;
            int bestLv = int.MaxValue;
            for (int i = 0; i < check; i++) {
                string n = pref[i];
                if (!pm.IsTroopUnlocked(n)) continue;
                int lv = pm.GetTroopLevel(n);
                if (lv < PlayerProfileManager.MaxUpgradeLevel && lv < bestLv) { bestLv = lv; best = n; }
            }
            if (best == null || !pm.TryUpgradeTroop(best)) break;
        }
    }

    private static PlayerData BuildMaxFarmedSave(int targetWave, string extraUnlockTroop) {
        var d = SaveManager.CreateDefaultData();
        int cleared = Math.Max(0, targetWave - 1);
        d.wavesCleared = cleared;
        d.selectedWave = targetWave;
        d.waveStars = Enumerable.Repeat(3, cleared).ToList();
        (string name, int req)[] sched = {
            ("Man_Sword", 0), ("Man_Knife", 2), ("Man_Bow", 5), ("Man_StoneShield", 7),
            ("Man_Spear", 14), ("Man_Crossbow", 19), ("Man_StoneHammer", 27)
        };
        d.unlockedTroopNames = sched.Where(s => s.req <= cleared).Select(s => s.name).ToList();
        if (!string.IsNullOrEmpty(extraUnlockTroop) && !d.unlockedTroopNames.Contains(extraUnlockTroop)) {
            d.unlockedTroopNames.Add(extraUnlockTroop);
        }
        d.gold = 99999;
        d.troopLevels = d.unlockedTroopNames.Select(n => new TroopUpgradeEntry {
            troopName = n,
            level = PlayerProfileManager.MaxUpgradeLevel
        }).ToList();
        d.bossShieldTutorialSeen = true;
        return d;
    }

    private static PlayerData BuildTypicalProgressionSave(int targetWave) {
        // Approximate zero-farming first-visit save right before targetWave (assuming ~2 stars/wave average)
        var d = SaveManager.CreateDefaultData();
        int cleared = Math.Max(0, targetWave - 1);
        d.wavesCleared = cleared;
        d.selectedWave = targetWave;
        d.waveStars = Enumerable.Repeat(2, cleared).ToList();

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
        // Spend gold evenly across unlocked troops so level state is realistic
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

    private static string FormatLevels() {
        return string.Join(",", pm.GetUnlockedTroops().Select(t => $"{TroopDisplay.FormatName(t.TroopName)}:{pm.GetTroopLevel(t.TroopName)}"));
    }

    private static void WriteBotSummary(BotSummary s) {
        var regs = s.waves.Where(w => w.won && w.wave % 10 != 0).ToList();
        var bosses = s.waves.Where(w => w.won && w.wave % 10 == 0).ToList();
        s.avgRegDur = regs.Count > 0 ? regs.Average(r => r.duration) : 0f;
        s.avgBossDur = bosses.Count > 0 ? bosses.Average(r => r.duration) : 0f;

        log.AppendLine($"[{s.botName}] cleared={s.cleared} wins={s.totalWins}/{s.waves.Count} stalled={(s.stalledWave > 0 ? $"W{s.stalledWave}" : "NONE")} 3★={s.star3} 2★={s.star2} 1★={s.star1} avgReg={s.avgRegDur:F1}s avgBoss={s.avgBossDur:F1}s");
        foreach (var w in s.waves) {
            log.AppendLine($"  W{w.wave:00} {(w.won ? "W" : "L")} {w.stars}★ {w.duration,5:F1}s hp={w.hpRatio * 100f,5:F1}% g={w.goldAfter,5} st={w.totalStarsAfter,3} plan={w.plan} [{w.levels}]{(w.timedOut ? " TIMEOUT" : "")}");
        }
        log.AppendLine();
    }
}
