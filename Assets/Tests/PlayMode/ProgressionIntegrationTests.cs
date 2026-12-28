using System;
using System.Collections;
using System.IO;
using MyLib.Events;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SiegeFront.Tests.PlayMode {
    public class ProgressionIntegrationTests {
        private string tempSavePath;

        [SetUp]
        public void SetUp() {
            Time.timeScale = 1f;
            SplashIntroController.SuppressForTests = true;
            tempSavePath = Path.Combine(Application.temporaryCachePath, $"siegefront_progression_{Guid.NewGuid():N}.json");
            SaveManager.SetCustomPathForTesting(tempSavePath);
        }

        [TearDown]
        public void TearDown() {
            Time.timeScale = 1f;
            SplashIntroController.SuppressForTests = false;
            SaveManager.FlushPendingSaves();
            SaveManager.SetCustomPathForTesting(null);
            if (!string.IsNullOrEmpty(tempSavePath) && File.Exists(tempSavePath)) File.Delete(tempSavePath);
        }

        private static IEnumerator LoadGameSceneFresh() {
            AsyncOperation op = SceneManager.LoadSceneAsync("Assets/Scenes/GameScene.unity", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FirstLaunch_OpensFieldManual_AndClosingMarksTutorialSeen() {
            yield return LoadGameSceneFresh();

            var howTo = UnityEngine.Object.FindAnyObjectByType<HowToPlayUI>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            Assert.IsNotNull(howTo);
            Assert.IsTrue(howTo.IsOpen, "Field Manual must auto-open on a brand new save");

            var quit = UnityEngine.Object.FindAnyObjectByType<QuitUI>();
            quit.HandleBackNavigation();
            Assert.IsFalse(howTo.IsOpen, "Back/Escape must close the Field Manual first");
            Assert.IsFalse(quit.IsOpen, "Closing the manual must not also open the quit dialog");
            Assert.IsTrue(profile.TutorialSeen);
        }

        [UnityTest]
        public IEnumerator MainMenu_ShowsScoutReportAndStars() {
            yield return LoadGameSceneFresh();

            var scout = FindInScene("ScoutReport")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(scout);
            StringAssert.Contains("ARMOR:", scout.text);
            Assert.IsFalse(scout.text.Contains("???"), "Counters are always visible per fix brief A3.2");

            var totalStars = FindInScene("TotalStars")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(totalStars);
            StringAssert.Contains("/ 120", totalStars.text);

            // Counters must ALWAYS be visible on a brand-new save (no ??? lock gate).
            Assert.IsTrue(FindInScene("CounterDmgBadge").activeInHierarchy, "Shared counter damage badge must always be visible");
            Assert.IsFalse(FindInScene("CounterLockedBadge").activeInHierarchy, "Locked counter badge must stay hidden");

            // Next wave arrow on MainMenu WaveSelectorCard must be greyed out / disabled on Wave 1 before clearing Wave 1
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var nextBtn = FindInScene("WaveSelectorCard").transform.Find("NextWaveBtn").GetComponent<Button>();
            Assert.IsFalse(nextBtn.interactable, "NextWaveBtn must be disabled when next wave is locked");
            profile.RecordWaveVictory(1, false, 3);
            yield return null;
            Assert.IsTrue(nextBtn.interactable, "NextWaveBtn must enable after clearing Wave 1");
        }

        [UnityTest]
        public IEnumerator BossWave_RazingCaveEarly_SummonsBossInsteadOfSkippingIt() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            bool bossSpawned = false;
            void OnBoss(BossSpawnedEvent _) => bossSpawned = true;
            EventBus.Subscribe<BossSpawnedEvent>(OnBoss);

            try {
                gm.StartWave(10);
                yield return null;
                Assert.Greater(wm.PendingSpawnCount, 0, "Boss wave should still have queued minions at start");

                wm.EnemyCave.HealthComponent.DamageTaken(999999);
                yield return null;
                Assert.AreEqual(GameState.WavePlaying, gm.CurrentState, "Razing the stronghold on a boss wave must NOT skip the boss");

                float timeout = 5f;
                while (!bossSpawned && timeout > 0f) {
                    timeout -= Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(bossSpawned, "Breaching the stronghold must summon the boss early");
                Assert.AreEqual(0, wm.PendingSpawnCount);
            } finally {
                EventBus.Unsubscribe<BossSpawnedEvent>(OnBoss);
            }
        }

        [UnityTest]
        public IEnumerator Victory_RoutsSurvivingEnemies_AndAwardsStars() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();

            gm.StartWave(1);
            Time.timeScale = 4f;
            float timeout = 4f;
            while (wm.ActiveEnemyCount == 0 && timeout > 0f) {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.Greater(wm.ActiveEnemyCount, 0, "Wave 1 should have spawned at least one enemy");

            wm.EnemyCave.HealthComponent.DamageTaken(999999);
            yield return null;
            Assert.AreEqual(GameState.WaveWin, gm.CurrentState);
            Assert.AreEqual(3, gm.LastWaveReward.stars, "Untouched citadel should earn 3 stars");
            Assert.AreEqual(3, profile.GetWaveStars(1));
            Assert.Greater(gm.LastWaveReward.starBonusGold, 0);

            yield return new WaitForSeconds(1.5f);
            Assert.IsNull(FindActiveLivingTroop(Faction.Enemy), "Surviving enemies must be routed after victory");
            Assert.IsTrue(FindInScene("VictoryStats").GetComponent<TMPro.TextMeshProUGUI>().text.Contains("SLAIN"));
        }

        [UnityTest]
        public IEnumerator EnemyKill_RefundsBountyEnergy_AndEnemiesScaleWithWave() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();

            gm.StartWave(20);
            Assert.AreEqual(CampaignBalance.GetEnemyHealthMultiplier(20), wm.EnemyHealthMultiplier, 0.0001f);

            foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                if (c.CaveFaction == Faction.Player) c.HealthComponent.Initialize(50000);
            }

            Time.timeScale = 4f;
            TroopBrain enemy = null;
            float timeout = 5f;
            while (enemy == null && timeout > 0f) {
                timeout -= Time.unscaledDeltaTime;
                enemy = FindActiveLivingTroop(Faction.Enemy);
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsNotNull(enemy, "Wave 20 should spawn an enemy");

            int expectedHp = Mathf.RoundToInt(enemy.Data.MaxHealth * CampaignBalance.GetEnemyHealthMultiplier(20));
            Assert.AreEqual(expectedHp, enemy.HealthComponent.MaxHealth, "Enemy HP must scale with wave number");

            bm.ResetEnergy();
            float before = bm.currentEnergy;
            enemy.Kill();
            Assert.AreEqual(before + bm.KillBountyEnergy, bm.currentEnergy, 0.2f, "Killing an enemy must refund bounty energy");
        }

        [UnityTest]
        public IEnumerator SpecFeatures_StarTicksPerksPopupTeaserNearMissAndNecromancerCap_Work() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var mainMenu = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>();
            var quitUI = UnityEngine.Object.FindAnyObjectByType<QuitUI>();

            // 1. Next-unlock teaser pill & Star Milestones popup on Main Menu
            var menuTeaser = FindInScene("NextUnlockTeaser")?.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            Assert.IsNotNull(menuTeaser, "Main Menu must show NextUnlockTeaser");
            StringAssert.Contains("Knife", menuTeaser.text);

            var starPillBtn = FindInScene("StarCollectionPill")?.GetComponent<Button>();
            Assert.IsNotNull(starPillBtn, "StarCollectionPill must be clickable");
            starPillBtn.onClick.Invoke();
            yield return null;
            Assert.IsTrue(mainMenu.IsStarMilestonesPopupOpen, "Clicking StarCollectionPill must open Star Milestones popup");
            quitUI.HandleBackNavigation();
            yield return null;
            Assert.IsFalse(mainMenu.IsStarMilestonesPopupOpen, "Back must close Star Milestones popup first");

            // 2. Grant 105+ stars (35 waves x 3 stars) and verify Star Perks apply to BattleManager & Citadel HP
            for (int w = 1; w <= 35; w++) profile.RecordWaveVictory(w, w % 10 == 0, 3);
            Assert.AreEqual(105, profile.TotalStars);
            Assert.AreEqual(1.10f, profile.GoldMultiplier, 0.001f);

            gm.StartWave(1);
            yield return null;
            Assert.AreEqual(120, bm.MaxEnergy, "60-Star perk must raise Max Energy to 120");
            Assert.AreEqual(34f, bm.currentEnergy, 0.5f, "105-Star perk must grant +15 starting energy (19 -> 34)");
            Assert.AreEqual(2.75f, bm.energyRegenRate, 0.01f, "35-Star perk must boost regen +10% (2.5 -> 2.75)");
            Assert.AreEqual(Mathf.RoundToInt((460 + 20) * 1.15f), wm.PlayerCave.HealthComponent.MaxHealth, "85-Star perk must boost Citadel HP +15%");

            // 3. Star threshold ticks on PlayerHpPanel at 50% and 80%
            var tick50 = FindInScene("TwoStarTick_50")?.GetComponent<RectTransform>();
            var tick80 = FindInScene("ThreeStarTick_80")?.GetComponent<RectTransform>();
            Assert.IsNotNull(tick50);
            Assert.IsNotNull(tick80);
            Assert.AreEqual(0.50f, tick50.anchorMin.x, 0.001f);
            Assert.AreEqual(0.80f, tick80.anchorMin.x, 0.001f);

            // 4. Near-miss HP readout on Defeat (before boss spawns on regular wave)
            wm.EnemyCave.HealthComponent.DamageTaken(Mathf.RoundToInt(wm.EnemyCave.HealthComponent.MaxHealth * 0.6f));
            wm.PlayerCave.HealthComponent.DamageTaken(999999);
            yield return null;
            Assert.AreEqual(GameState.WaveLost, gm.CurrentState);
            var nearMiss = FindInScene("NearMissReadout")?.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            Assert.IsNotNull(nearMiss, "Defeat modal must show NearMissReadout");
            StringAssert.Contains("Enemy Stronghold", nearMiss.text);
            StringAssert.Contains("40% HP left", nearMiss.text);

            // 5. Necromancer living summoned skeleton cap = 8
            gm.StartWave(30);
            yield return null;
            wm.PlayerCave.HealthComponent.Initialize(999999);
            wm.EnemyCave.HealthComponent.DamageTaken(999999);
            float wait = 4f;
            Necromancer necro = null;
            Time.timeScale = 6f;
            while (necro == null && wait > 0f) {
                necro = UnityEngine.Object.FindAnyObjectByType<Necromancer>();
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsNotNull(necro, "Necromancer must spawn on Wave 30");
            necro.HealthComponent.Initialize(99999);
            necro.ExecuteSummon();
            necro.ExecuteSummon();
            necro.ExecuteSummon();
            Assert.AreEqual(8, necro.LivingSummonCount, "Necromancer must never exceed 8 living summoned skeletons");

            // Kill 3 skeletons and verify summon refills back to 8
            int killed = 0;
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)) {
                if (tb.TroopFaction == Faction.Enemy && killed < 3) {
                    tb.Kill();
                    killed++;
                }
            }
            yield return null;
            Assert.LessOrEqual(necro.LivingSummonCount, 8);
            necro.ExecuteSummon();
            Assert.AreEqual(8, necro.LivingSummonCount, "Dead skeletons must free room under the cap of 8");
        }

        [UnityTest]
        public IEnumerator FirstBossShield_PausesWithWoodenCardOnce_ShowsPulse_AndDefeatShieldMessage() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var hud = UnityEngine.Object.FindAnyObjectByType<BattleHUDUI>();
            Assert.IsNotNull(hud);
            Assert.IsFalse(profile.BossShieldTutorialSeen);

            gm.StartWave(10);
            yield return null;
            wm.PlayerCave.HealthComponent.Initialize(999999);
            wm.EnemyCave.HealthComponent.DamageTaken(999999);

            float wait = 4f;
            Time.timeScale = 6f;
            while (wm.ActiveBossShield == null && wait > 0f) {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsNotNull(wm.ActiveBossShield, "Slime Queen must attach BossColorShield on Wave 10");

            // Trigger 66% Blue (Piercing) shield
            var bossHp = wm.ActiveBossShield.GetComponent<UnitHealth>();
            bossHp.DamageTakenTyped(999, 999, DamageType.Slashing, out _, out _);
            yield return null;

            Assert.IsTrue(wm.ActiveBossShield.IsShieldActive);
            Assert.AreEqual(DamageType.Piercing, wm.ActiveBossShield.CurrentShieldType);
            Assert.IsTrue(hud.IsShieldTutorialOpen, "First shield ever must open the wooden tutorial card");
            Assert.AreEqual(0f, Time.timeScale, 0.001f, "First shield card must pause battle");

            hud.DismissShieldTutorial();
            yield return null;
            Assert.IsFalse(hud.IsShieldTutorialOpen);
            Assert.Greater(Time.timeScale, 0f, "Got it must resume battle");
            Assert.IsTrue(profile.BossShieldTutorialSeen, "Dismissing card must persist flag once per save");

            // Defeat while shield is active must report exact shield-held message
            wm.PlayerCave.HealthComponent.DamageTaken(9999999);
            yield return null;
            Assert.AreEqual(GameState.WaveLost, gm.CurrentState);
            var tip = FindInScene("DefeatTipText")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(tip);
            StringAssert.Contains("The shield held. Bring a", tip.text);
            StringAssert.Contains("Piercing", tip.text);
        }

        [UnityTest]
        public IEnumerator BossColorShield_Stalemate_FreezesDuringPauseAndAd_AndTriggersShieldHeldDefeat() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var mm = UnityEngine.Object.FindAnyObjectByType<MonetizationManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var hud = UnityEngine.Object.FindAnyObjectByType<BattleHUDUI>();
            profile.MarkBossShieldTutorialSeen();

            gm.StartWave(10);
            yield return null;
            wm.PlayerCave.HealthComponent.Initialize(999999);
            wm.EnemyCave.HealthComponent.DamageTaken(999999);

            float wait = 4f;
            Time.timeScale = 6f;
            while (wm.ActiveBossShield == null && wait > 0f) {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsNotNull(wm.ActiveBossShield);

            var sh = wm.ActiveBossShield;
            var bossHp = sh.GetComponent<UnitHealth>();
            bossHp.DamageTakenTyped(999, 999, DamageType.Slashing, out _, out _);
            yield return null;
            if (hud != null && hud.IsShieldTutorialOpen) hud.DismissShieldTutorial();

            // Advance into countdown window (>20s)
            sh.SimulateTick(22f);
            yield return null;
            Assert.IsTrue(sh.IsCountdownActive);
            var cdCanvas = sh.transform.Find("ShieldCountdownCanvas");
            Assert.IsNotNull(cdCanvas);
            Assert.IsTrue(cdCanvas.gameObject.activeSelf, "Countdown banner must show above boss after 20s idle");

            // Pause freezes countdown
            gm.PauseWave();
            float atPause = sh.StalemateIdleSeconds;
            yield return null;
            yield return null;
            Assert.AreEqual(atPause, sh.StalemateIdleSeconds, 0.001f, "PauseWave must freeze stalemate timer");
            gm.ResumeWave();

            // Ad freezes countdown
            mm.ShowRewardedAd("energy_surge", _ => { });
            yield return null;
            Assert.IsTrue(mm.IsFullscreenAdActive, "Simulated rewarded ad must mark fullscreen ad active");
            float atAd = sh.StalemateIdleSeconds;
            sh.SimulateTick(15f);
            Assert.AreEqual(atAd, sh.StalemateIdleSeconds, 0.001f, "Active ad must freeze stalemate timer");
            var completeAd = typeof(MonetizationManager).GetMethod("CompleteSimulatedAdEarly",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            completeAd?.Invoke(mm, null);
            yield return null;

            // Matching Piercing damage resets timer and hides countdown
            bossHp.DamageTakenTyped(10, 10, DamageType.Piercing, out _, out _);
            yield return null;
            Assert.IsFalse(sh.IsCountdownActive);
            Assert.IsFalse(cdCanvas.gameObject.activeSelf, "Matching hit must hide countdown banner");
            Assert.IsNull(sh.transform.Find("ShieldOverheadBar"), "Overhead bar and square damage icon must be removed");
            Assert.IsNull(sh.transform.Find("ShieldVisualRoot/ShieldOutline"), "Thick black outer ring must be removed");

            // Deploy bar must be sorted by energy cost ascending (Bow 20 before Spear 21)
            for (int w = 1; w <= 30; w++) profile.RecordWaveVictory(w, w % 10 == 0, 2);
            var deployUI = UnityEngine.Object.FindAnyObjectByType<DeploymentUI>();
            Assert.IsNotNull(deployUI);
            deployUI.GenerateButtons();
            yield return null;
            var buttons = deployUI.GetComponentsInChildren<TroopButton>(true);
            int prevCost = -1;
            int bowIdx = -1, spearIdx = -1;
            var myDataField = typeof(TroopButton).GetField("myData",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (int i = 0; i < buttons.Length; i++) {
                var td = myDataField?.GetValue(buttons[i]) as TroopData;
                if (td == null) continue;
                Assert.GreaterOrEqual(td.Cost, prevCost, $"Deploy bar must be sorted by energy cost: {td.TroopName} ({td.Cost}) came after {prevCost}");
                prevCost = td.Cost;
                if (td.TroopName == "Man_Bow") bowIdx = i;
                if (td.TroopName == "Man_Spear") spearIdx = i;
            }
            Assert.GreaterOrEqual(bowIdx, 0);
            Assert.GreaterOrEqual(spearIdx, 0);
            Assert.Less(bowIdx, spearIdx, "Bow (20) must come before Spear (21) in deploy bar");

            // Full 30s idle expires shield stalemate -> Defeat with "The shield held" message
            sh.SimulateTick(30.5f);
            yield return null;
            Assert.AreEqual(GameState.WaveLost, gm.CurrentState);
            var tip = FindInScene("DefeatTipText")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(tip);
            StringAssert.Contains("The shield held. Bring a", tip.text);
            StringAssert.Contains("Piercing", tip.text);
        }

        private static GameObject FindInScene(string objectName) {
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) {
                if (tr.name == objectName) return tr.gameObject;
            }
            return null;
        }

        private static TroopBrain FindActiveLivingTroop(Faction faction) {
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)) {
                if (tb.TroopFaction == faction && tb.IsAlive) return tb;
            }
            return null;
        }
    }
}
