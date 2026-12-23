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
            StringAssert.Contains("SCOUTS", scout.text);
            StringAssert.Contains("COUNTER", scout.text);

            var totalStars = FindInScene("TotalStars")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(totalStars);
            StringAssert.Contains("/ 120", totalStars.text);

            // Brand-new save: counter icons must stay hidden until wave is lost once or cleared!
            Assert.IsFalse(FindInScene("CounterDmgIcon").activeInHierarchy, "Counter icon must be hidden before losing or clearing Wave 1");
            Assert.IsTrue(FindInScene("CounterLockedBadge").activeInHierarchy, "Locked counter badge must be shown before losing or clearing Wave 1");
            StringAssert.Contains("???", scout.text);

            // Lose Wave 1 once -> counter unlocks permanently for Wave 1 (but Wave 2 remains locked)
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            profile.RecordWaveDefeat(1);
            yield return null;
            Assert.IsTrue(profile.IsCounterUnlockedForWave(1), "Losing Wave 1 once must unlock its counter hint");
            Assert.IsFalse(profile.IsCounterUnlockedForWave(2), "Wave 2 counter must remain locked");
            Assert.IsTrue(FindInScene("CounterDmgIcon").activeInHierarchy, "Counter icon must reveal after losing Wave 1 once");
            Assert.IsFalse(FindInScene("CounterLockedBadge").activeInHierarchy, "Locked badge must hide after losing Wave 1 once");
            Assert.IsFalse(scout.text.Contains("???"), "Scout report must reveal counter text after losing Wave 1 once");

            // Next wave arrow on MainMenu WaveSelectorCard must be greyed out / disabled on Wave 1 before clearing Wave 1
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
