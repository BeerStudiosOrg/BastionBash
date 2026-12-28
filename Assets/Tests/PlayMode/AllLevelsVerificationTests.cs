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
    public class AllLevelsVerificationTests {
        private string tempSavePath;

        [SetUp]
        public void SetUp() {
            Time.timeScale = 1f;
            SplashIntroController.SuppressForTests = true;
            tempSavePath = Path.Combine(Application.temporaryCachePath, $"siegefront_all40_{Guid.NewGuid():N}.json");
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
        public IEnumerator All40Waves_StartSpawnThemeProgressAndCleanup_WithoutErrors() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var theme = UnityEngine.Object.FindAnyObjectByType<BattlefieldThemeController>();
            var vfx = UnityEngine.Object.FindAnyObjectByType<CombatVFXManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(wm);
            Assert.IsNotNull(bm);
            Assert.IsNotNull(profile);
            Assert.IsNotNull(vfx);

            // Unlock all troops for deployment coverage across chapters
            profile.AddGold(5000);
            foreach (var td in profile.AllAvailableTroops) {
                if (td != null && !profile.IsTroopUnlocked(td.TroopName)) {
                    profile.TryUnlockTroopWithGold(td.TroopName);
                }
            }

            int initialParticleSystems = vfx.TotalCreatedParticleSystems;
            int attackEventsSeen = 0;
            int attacksWithUnitName = 0;
            void OnAttack(UnitAttackedEvent e) {
                attackEventsSeen++;
                if (!string.IsNullOrEmpty(e.unitName)) attacksWithUnitName++;
            }
            EventBus.Subscribe<UnitAttackedEvent>(OnAttack);

            try {
                for (int wave = 1; wave <= 40; wave++) {
                    gm.StartWave(wave);
                    yield return null;

                    Assert.AreEqual(GameState.WavePlaying, gm.CurrentState, $"Wave {wave} failed to enter WavePlaying");
                    Assert.AreEqual(wave, gm.CurrentWaveNumber, $"Wave {wave} number mismatch");
                    Assert.Greater(wm.TotalScheduledSpawns, 0, $"Wave {wave} has 0 scheduled spawns");
                    Assert.AreEqual(wave % 10 == 0, wm.IsCurrentWaveBoss, $"Wave {wave} boss flag mismatch");

                    int expectedChapter = (wave - 1) / 10;
                    if (theme != null) {
                        Assert.AreEqual(expectedChapter, theme.CurrentChapter, $"Wave {wave} wrong chapter theme");
                    }

                    // Keep PlayerCave invincible while verifying spawns
                    if (wm.PlayerCave != null) wm.PlayerCave.HealthComponent.Initialize(100000);

                    // Advance fast enough so at least one wave enemy spawns
                    Time.timeScale = 10f;
                    float waited = 0f;
                    while (wm.ActiveEnemyCount == 0 && waited < 1.5f) {
                        waited += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    Time.timeScale = 1f;
                    Assert.Greater(wm.ActiveEnemyCount, 0, $"Wave {wave} spawned 0 active enemies");

                    // Deploy one cycling player troop to verify combat + VFX triggering on every chapter
                    if (wave % 4 == 1) {
                        bm.EnergyBurst(100f);
                        var unlocked = profile.GetUnlockedTroops();
                        var troop = unlocked[(wave / 4) % unlocked.Count];
                        EventBus.Publish(new SpawnTroopEvent { Data = troop });
                        Time.timeScale = 6f;
                        yield return new WaitForSecondsRealtime(0.45f);
                        Time.timeScale = 1f;
                    }

                    // Cleanly finish non-boss waves via cave breach; boss waves verified in dedicated test below
                    if (!wm.IsCurrentWaveBoss) {
                        wm.EnemyCave.HealthComponent.DamageTaken(999999);
                        yield return null;
                        Assert.AreEqual(GameState.WaveWin, gm.CurrentState, $"Wave {wave} did not transition to WaveWin");
                    }
                }

                Assert.Greater(attackEventsSeen, 0, "Expected UnitAttackedEvent combat triggers across 40-wave sweep");
                Assert.AreEqual(attackEventsSeen, attacksWithUnitName, "Every UnitAttackedEvent must carry unitName for VFX dispatch");
                Assert.LessOrEqual(vfx.TotalCreatedParticleSystems, initialParticleSystems + 6, "CombatVFXManager particle pool must not leak unboundedly");
            } finally {
                Time.timeScale = 1f;
                EventBus.Unsubscribe<UnitAttackedEvent>(OnAttack);
            }
        }

        [UnityTest]
        public IEnumerator All4Bosses_SpawnAttackSpecialAndDefeat_WithVFXEvents() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();

            int bossWavesCleared = 0;
            int bossAttacksSeen = 0;
            int specialEventsSeen = 0;
            void OnAttack(UnitAttackedEvent e) {
                if (e.isBoss) {
                    bossAttacksSeen++;
                    Assert.IsFalse(string.IsNullOrEmpty(e.unitName), "Boss attack must populate unitName");
                }
            }
            void OnSpecial(SpecialAbilityTriggeredEvent _) => specialEventsSeen++;

            EventBus.Subscribe<UnitAttackedEvent>(OnAttack);
            EventBus.Subscribe<SpecialAbilityTriggeredEvent>(OnSpecial);

            try {
                int[] bossWaves = { 10, 20, 30, 40 };
                foreach (int bw in bossWaves) {
                    bool bossSpawned = false;
                    void OnBoss(BossSpawnedEvent _) => bossSpawned = true;
                    EventBus.Subscribe<BossSpawnedEvent>(OnBoss);

                    gm.StartWave(bw);
                    yield return null;
                    if (wm.PlayerCave != null) wm.PlayerCave.HealthComponent.Initialize(100000);

                    // Breach stronghold to trigger boss sacrifice immediately
                    wm.EnemyCave.HealthComponent.DamageTaken(999999);
                    float elapsed = 0f;
                    Time.timeScale = 6f;
                    while (!bossSpawned && elapsed < 3f) {
                        elapsed += Time.unscaledDeltaTime;
                        yield return null;
                    }
                    Time.timeScale = 1f;
                    EventBus.Unsubscribe<BossSpawnedEvent>(OnBoss);

                    Assert.IsTrue(bossSpawned, $"Boss Wave {bw} failed to spawn boss after cave breach");
                    Assert.IsTrue(FindInScene("BossHpBanner").activeInHierarchy, $"BossHpBanner must show on Wave {bw}");

                    // Deploy a tank to force mutual combat so boss executes attack & VFX
                    bm.EnergyBurst(100f);
                    EventBus.Publish(new SpawnTroopEvent { Data = profile.GetUnlockedTroops()[0] });
                    Time.timeScale = 8f;
                    yield return new WaitForSecondsRealtime(1.6f);
                    Time.timeScale = 1f;

                    // Clear wave by defeating boss & any summoned minions
                    wm.ClearActiveEnemies();
                    yield return null;
                    bossWavesCleared++;
                }

                Assert.AreEqual(4, bossWavesCleared);
                Assert.Greater(specialEventsSeen, 0, "Expected boss special-ability VFX events across all 4 bosses");
            } finally {
                Time.timeScale = 1f;
                EventBus.Unsubscribe<UnitAttackedEvent>(OnAttack);
                EventBus.Unsubscribe<SpecialAbilityTriggeredEvent>(OnSpecial);
            }
        }

        [UnityTest]
        public IEnumerator BlueprintUI_MasterDetailArmory_TutorialSwipe_AndModalScrim_Work() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var shop = UnityEngine.Object.FindAnyObjectByType<UpgradeShopUI>();
            var howTo = UnityEngine.Object.FindAnyObjectByType<HowToPlayUI>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var scrim = UnityEngine.Object.FindAnyObjectByType<ModalScrim>();
            Assert.IsNotNull(shop);
            Assert.IsNotNull(howTo);
            Assert.IsNotNull(scrim);

            // 1. Tutorial opens first launch over scrim, navigates 1..5 cleanly (includes Boss Shields slide)
            Assert.IsTrue(howTo.IsOpen);
            Assert.IsTrue(scrim.AnyPanelOpen, "ModalScrim must detect HowToPlayPanel");
            howTo.NextOrFinish();
            Assert.AreEqual(1, howTo.CurrentSlide);
            howTo.NextOrFinish();
            Assert.AreEqual(2, howTo.CurrentSlide);
            howTo.NextOrFinish();
            Assert.AreEqual(3, howTo.CurrentSlide);
            howTo.NextOrFinish();
            Assert.AreEqual(4, howTo.CurrentSlide);
            howTo.NextOrFinish();
            Assert.IsFalse(howTo.IsOpen);

            // 2. Master-Detail Armory opens, selects second troop, inspects & unlocks/upgrades
            profile.AddGold(1100);
            shop.OpenShop();
            yield return null;
            Assert.IsTrue(shop.IsOpen);
            Assert.IsTrue(scrim.AnyPanelOpen, "ModalScrim must detect UpgradeShopPanel");

            TroopData spear = null;
            foreach (var td in profile.AllAvailableTroops) {
                if (td != null && td.TroopName == "Man_Spear") { spear = td; break; }
            }
            Assert.IsNotNull(spear);
            shop.SelectTroop(spear);
            yield return null;
            Assert.AreEqual("Man_Spear", shop.SelectedTroopName);

            var actionBtn = FindInScene("InspectorActionBtn")?.GetComponent<Button>();
            Assert.IsNotNull(actionBtn);
            Assert.IsTrue(actionBtn.interactable, "Player with 1100g+ should be able to unlock Man_Spear early");
            actionBtn.onClick.Invoke();
            yield return null;
            Assert.IsTrue(profile.IsTroopUnlocked("Man_Spear"));
            shop.CloseShop();
            yield return null;

            // 3. Battle HUD check: Audio & Gold removed from top bar; EnergyBoostAdBtn relocated under PlayerHpPanel
            gm.StartWave(1);
            yield return null;
            Assert.IsNull(FindInScene("MuteBtn"), "Blueprint moved audio toggle out of BattleHUD into Pause menu");
            var boost = FindInScene("EnergyBoostAdBtn")?.GetComponent<RectTransform>();
            Assert.IsNotNull(boost);
            Assert.IsNotNull(boost.transform.parent.Find("PlayerHpPanel"), "EnergyBoostAdBtn must live in BattleHUD near PlayerHpPanel");
            Assert.Greater(boost.anchorMin.y, 0.5f, "EnergyBoostAdBtn must be anchored in upper-left, away from bottom deck");

            // 4. Pause holds Audio toggle
            gm.PauseWave();
            yield return null;
            Assert.IsNotNull(FindInScene("PauseSoundBtn"), "Pause menu must contain audio toggle");
        }

        private static GameObject FindInScene(string objectName) {
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) {
                if (tr.name == objectName) return tr.gameObject;
            }
            return null;
        }
    }
}
