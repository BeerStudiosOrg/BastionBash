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
    private static StringBuilder log;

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
        Application.targetFrameRate = prevTargetFrameRate;
        SaveManager.SetCustomPathForTesting(null);
        Application.runInBackground = prevRunInBackground;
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
        var splash = UnityEngine.Object.FindAnyObjectByType<SplashIntroController>(FindObjectsInactive.Include);
        if (splash != null) splash.gameObject.SetActive(false);

        troopByName = new Dictionary<string, TroopData>(StringComparer.OrdinalIgnoreCase);
        foreach (var td in pm.AllAvailableTroops) {
            if (td != null) troopByName[td.TroopName] = td;
        }

        prevRunInBackground = Application.runInBackground;
        prevTimeScale = 1f;
        prevTargetFrameRate = Application.targetFrameRate;
        Application.runInBackground = true;
        Application.targetFrameRate = -1;
        SimTimeScale = timeScale;
        Time.timeScale = timeScale;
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
        // GameManager.StartWave/ResumeWave resets Time.timeScale to battleSpeedMultiplier (1x/2x);
        // keep boosted lab speed active whenever a wave is actively playing and no ad overlay is pausing.
        if (gm != null && gm.CurrentState == GameState.WavePlaying && (mm == null || !mm.IsFullscreenAdActive)) {
            if (!Mathf.Approximately(Time.timeScale, SimTimeScale)) {
                Time.timeScale = SimTimeScale;
            }
        }
        if (activeTick == null) return;
        activeTick.Invoke();
    }

    private static void NextJob() {
        activeTick = null;
        if (jobs == null || jobs.Count == 0) {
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
        SimTimeScale = scale;
        Time.timeScale = scale;
    }

    // ------------------------------------------------------------------
    // 1. REAL-TIME VS ACCELERATED PARITY CHECK
    // ------------------------------------------------------------------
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
                ("counter_frontback", "counter_even"),
                ("burst_45", "counter_even"),
                ("burst_60", "counter_even"),
                ("wait_counter_hold", "counter_even"),
                ("one_tank_ranged", "counter_even"),
                ("ranged_heavy", "focus_tank_dps"),
            };
            if (wave >= 10 && wave % 10 == 0) q.Add(("boss_counter_tank", "counter_even"));
            return q;
        }
        var list = new List<(string, string)> {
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

    private static void RunSingleWave(int wave, string bot, string plan, float reactDelay, int seed, int adsPerWave, Action<WaveResult> onDone) {
        UnityEngine.Random.InitState(seed);
        gm.StartWave(wave);
        Time.timeScale = SimTimeScale;

        float simElapsed = 0f;
        float decisionTimer = 0.05f;
        int idx = 0;
        int adsUsed = 0;
        float nextAdTime = 8f;
        bool finished = false;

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
                    decisionTimer = reactDelay;
                    DeployStep(bot, plan, wave, ref idx, simElapsed);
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
            float hpRatio = 0f;
            if (wm.PlayerCave != null && wm.PlayerCave.HealthComponent != null && wm.PlayerCave.HealthComponent.MaxHealth > 0) {
                hpRatio = (float)wm.PlayerCave.HealthComponent.CurrentHealth / wm.PlayerCave.HealthComponent.MaxHealth;
            }
            var wr = new WaveResult {
                wave = wave,
                won = won,
                stars = won ? CampaignBalance.CalculateStars(hpRatio) : 0,
                duration = simElapsed,
                hpRatio = hpRatio,
                goldAfter = pm.Gold,
                totalStarsAfter = pm.TotalStars,
                plan = plan,
                levels = FormatLevels(),
                timedOut = timedOut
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
            "sensible" => "counter_frontback",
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
            } else {
                var aff = unlocked.Where(t => bm.currentEnergy >= t.Cost).OrderBy(t => t.Cost).FirstOrDefault();
                if (aff != null && elapsed > 3f) {
                    EventBus.Publish(new SpawnTroopEvent { Data = aff });
                    idx++;
                }
            }
            return;
        }

        if (plan == "burst_100" || plan == "burst_60" || plan == "burst_45" || plan == "burst_40") {
            float thresh = plan == "burst_100" ? bm.MaxEnergy - 1f : (plan == "burst_60" ? 60f : (plan == "burst_45" ? 45f : 40f));
            if (bm.currentEnergy < thresh && dm.ActiveTroopCount == 0 && idx == 0) return;
            if (bm.currentEnergy < thresh && plan == "burst_100") return;
            // Once burst threshold reached (or holding units alive), dump counter sequence
            var comp = CounterListFor(wave, false);
            var td = troopByName[comp[idx % comp.Count]];
            if (bm.currentEnergy >= td.Cost) {
                EventBus.Publish(new SpawnTroopEvent { Data = td });
                idx++;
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

    private static List<string> BossPlanFor(int waveNumber) {
        var wd = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{waveNumber}.asset");
        var res = new List<string>();
        if (pm.IsTroopUnlocked("Man_StoneShield")) res.Add("Man_StoneShield");
        if (wd != null && CampaignBalance.TryGetBossScoutInfo(wd, out var bi)) {
            if (bi.counterDamage == DamageType.Blunt) {
                if (pm.IsTroopUnlocked("Man_StoneHammer")) res.Add("Man_StoneHammer");
                if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
            } else if (bi.counterDamage == DamageType.Piercing) {
                if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
                else if (pm.IsTroopUnlocked("Man_Bow")) res.Add("Man_Bow");
                if (pm.IsTroopUnlocked("Man_Spear")) res.Add("Man_Spear");
            } else {
                if (pm.IsTroopUnlocked("Man_Knife")) res.Add("Man_Knife");
                if (pm.IsTroopUnlocked("Man_Crossbow")) res.Add("Man_Crossbow");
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
