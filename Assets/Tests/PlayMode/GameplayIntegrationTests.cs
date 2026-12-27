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
    public class GameplayIntegrationTests {
        private string tempSavePath;

        [SetUp]
        public void SetUp() {
            Time.timeScale = 1f;
            SplashIntroController.SuppressForTests = true;
            tempSavePath = Path.Combine(Application.temporaryCachePath, $"siegefront_playmode_{Guid.NewGuid():N}.json");
            SaveManager.SetCustomPathForTesting(tempSavePath);
        }

        [TearDown]
        public void TearDown() {
            Time.timeScale = 1f;
            SplashIntroController.SuppressForTests = false;
            SaveManager.FlushPendingSaves();
            SaveManager.SetCustomPathForTesting(null);
            if (!string.IsNullOrEmpty(tempSavePath) && File.Exists(tempSavePath)) {
                File.Delete(tempSavePath);
            }
        }

        private IEnumerator LoadGameSceneFresh() {
            AsyncOperation op = SceneManager.LoadSceneAsync("Assets/Scenes/GameScene.unity", LoadSceneMode.Single);
            while (!op.isDone) yield return null;
            yield return null; // Allow Start() lifecycle
            yield return null;
        }

        [UnityTest]
        public IEnumerator GameScene_BootsInMainMenuWithZeroErrorsAndValidAudio() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var audio = UnityEngine.Object.FindAnyObjectByType<GameAudioController>();
            Assert.IsNotNull(gm, "GameManager missing in GameScene");
            Assert.IsNotNull(audio, "GameAudioController missing in GameScene");
            Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
            Assert.AreEqual(1f, Time.timeScale, 0.001f);

            var mainMenuPanel = FindInScene("MainMenuPanel");
            var battleHud = FindInScene("BattleHUD");
            var deployMenu = FindInScene("DeploymentMenu");
            Assert.IsNotNull(mainMenuPanel);
            Assert.IsNotNull(battleHud);
            Assert.IsNotNull(deployMenu);
            Assert.IsTrue(mainMenuPanel.activeInHierarchy, "MainMenuPanel should be visible on launch");
            Assert.IsFalse(battleHud.activeInHierarchy, "BattleHUD should be hidden on MainMenu");
            Assert.IsFalse(deployMenu.activeInHierarchy, "DeploymentMenu should be hidden on MainMenu");
        }

        [UnityTest]
        public IEnumerator Wave1_DeployPoolResetPauseSpeedAndVictory_EndToEnd() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var caves = UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include);

            CaveBase enemyCave = null;
            foreach (var c in caves) {
                if (c.CaveFaction == Faction.Enemy) enemyCave = c;
            }
            Assert.IsNotNull(enemyCave);

            gm.StartWave(1);
            yield return null;

            Assert.AreEqual(GameState.WavePlaying, gm.CurrentState);
            Assert.IsTrue(FindInScene("BattleHUD").activeInHierarchy, "BattleHUD must become active when wave starts");
            Assert.IsTrue(FindInScene("DeploymentMenu").activeInHierarchy, "DeploymentMenu must become active when wave starts");
            Assert.IsTrue(FindInScene("EnergyPanel").activeInHierarchy, "EnergyPanel must become active when wave starts");

            float initialEnergy = bm.currentEnergy;
            Assert.GreaterOrEqual(initialEnergy, 19f);
            yield return new WaitForSeconds(0.25f);
            Assert.Greater(bm.currentEnergy, initialEnergy, "Energy should regenerate during WavePlaying");

            // Deploy Man_Sword
            TroopData swordData = profile.GetUnlockedTroops()[0];
            float beforeSpend = bm.currentEnergy;
            EventBus.Publish(new SpawnTroopEvent { Data = swordData });
            yield return null;

            Assert.Less(bm.currentEnergy, beforeSpend, "Deploying troop must deduct energy");
            var activePlayer = FindActiveTroop(Faction.Player);
            Assert.IsNotNull(activePlayer, "Spawned Man_Sword should be active in scene");
            Assert.AreEqual(7, activePlayer.gameObject.layer);

            // Verify pool health reset when killed & respawned
            activePlayer.HealthComponent.DamageTaken(999999);
            Assert.IsTrue(activePlayer.HealthComponent.IsDead);
            yield return new WaitForSeconds(0.8f); // Death animation + return to pool

            bm.EnergyBurst(50f);
            EventBus.Publish(new SpawnTroopEvent { Data = swordData });
            yield return null;
            var respawned = FindActiveTroop(Faction.Player);
            Assert.IsNotNull(respawned);
            Assert.IsFalse(respawned.HealthComponent.IsDead, "Pooled UnitHealth must reset IsDead cleanly");
            Assert.AreEqual(respawned.HealthComponent.MaxHealth, respawned.HealthComponent.CurrentHealth);

            // Pause & Speed Toggle check
            gm.ToggleBattleSpeed();
            Assert.AreEqual(2f, Time.timeScale, 0.001f);
            gm.PauseWave();
            yield return null;
            Assert.AreEqual(GameState.WavePaused, gm.CurrentState);
            Assert.AreEqual(0f, Time.timeScale, 0.001f);
            Assert.IsTrue(FindInScene("PausePanel").activeInHierarchy);
            gm.ResumeWave();
            yield return null;
            Assert.AreEqual(GameState.WavePlaying, gm.CurrentState);
            Assert.AreEqual(2f, Time.timeScale, 0.001f);

            // Destroy enemy cave -> Victory!
            int goldBeforeWin = profile.Gold;
            enemyCave.HealthComponent.DamageTaken(999999);
            yield return null;

            Assert.AreEqual(GameState.WaveWin, gm.CurrentState);
            Assert.AreEqual(1, profile.WavesCleared);
            Assert.Greater(profile.Gold, goldBeforeWin);
            Assert.IsFalse(profile.IsTroopUnlocked("Man_Knife"), "Man_Knife unlocks after Wave 2 (available on Wave 3)");
            Assert.IsTrue(FindInScene("VictoryPanel").activeInHierarchy, "VictoryPanel should appear on WaveWin");
        }

        [UnityTest]
        public IEnumerator PlayerCaveDestroyed_TriggersDefeatAndConsolationGold() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            CaveBase playerCave = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                if (c.CaveFaction == Faction.Player) playerCave = c;
            }
            Assert.IsNotNull(playerCave);

            gm.StartWave(1);
            yield return null;

            int goldBeforeLoss = profile.Gold;
            playerCave.HealthComponent.DamageTaken(999999);
            yield return null;

            Assert.AreEqual(GameState.WaveLost, gm.CurrentState);
            Assert.Greater(profile.Gold, goldBeforeLoss);
            Assert.IsTrue(FindInScene("DefeatPanel").activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator Wave10_BossCaveSacrifice_SpawnsSlimeQueenAndRequiresMinionsCleared() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();

            bool bossSpawned = false;
            void OnBoss(BossSpawnedEvent _) => bossSpawned = true;
            EventBus.Subscribe<BossSpawnedEvent>(OnBoss);

            try {
                // Start Wave 10, fortify PlayerCave during test wait so wave minions don't destroy it before boss arrives
                gm.StartWave(10);
                foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                    if (c.CaveFaction == Faction.Player) c.HealthComponent.Initialize(50000);
                }
                Time.timeScale = 10f; // Accelerate through Wave 10 timed queue quickly in test

                float timeout = 12f; // real-time seconds (~120 game seconds at 10x)
                float elapsed = 0f;
                while (!bossSpawned && elapsed < timeout) {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                Time.timeScale = 1f;
                Assert.IsTrue(bossSpawned, "Wave 10 must trigger Cave Sacrifice and spawn Slime Queen");

                var queen = UnityEngine.Object.FindAnyObjectByType<SlimeQueen>();
                Assert.IsNotNull(queen, "SlimeQueen instance should exist in scene");

                // Killing Slime Queen spawns 10 small slimes; wave must NOT win yet while minions remain
                queen.HealthComponent.DamageTaken(999999);
                yield return null;
                Assert.AreEqual(GameState.WavePlaying, gm.CurrentState, "WaveWin must wait until SlimeQueen burst minions are defeated");
                Assert.IsNotNull(FindActiveTroop(Faction.Enemy), "SlimeQueen must burst into active pooled slime minions");

                // Clear remaining enemy troops -> Boss wave should complete immediately
                wm.ClearActiveEnemies();
                yield return null;
                Assert.AreEqual(GameState.WaveWin, gm.CurrentState, "Boss wave should transition to WaveWin once all enemies clear");
            } finally {
                Time.timeScale = 1f;
                EventBus.Unsubscribe<BossSpawnedEvent>(OnBoss);
            }
        }

        [UnityTest]
        public IEnumerator Monetization_EnforcesEthicalCadenceAndRemoveAds() {
            yield return LoadGameSceneFresh();

            var mm = UnityEngine.Object.FindAnyObjectByType<MonetizationManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            Assert.IsNotNull(mm);

            mm.ShowBanner();
            Assert.IsTrue(mm.IsBannerVisible);

            // Waves < 3 never show interstitial
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(1));
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(2));

            // Every 3rd wave >= 3 shows interstitial (unless right after defeat or before a boss wave)
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(3));
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(4));
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(5, 6, isAfterDefeat: true), "No interstitial right after Defeat");
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(9, 10, isAfterDefeat: false), "No interstitial before boss wave 10");
            Assert.IsTrue(mm.ShouldShowInterstitialAfterWave(5));

            // Purchase Remove Ads permanently hides banner and disables interstitials
            bool purchaseOk = false;
            mm.PurchaseRemoveAds((ok, _) => purchaseOk = ok);
            Assert.IsTrue(purchaseOk);
            Assert.IsTrue(profile.RemoveAdsPurchased);
            mm.ShowBanner();
            Assert.IsFalse(mm.IsBannerVisible);
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(6));
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(7));
            Assert.IsFalse(mm.ShouldShowInterstitialAfterWave(8));
        }

        [UnityTest]
        public IEnumerator BasesStayAnchoredAtOppositeEnds_AcrossAllAspectRatios() {
            yield return LoadGameSceneFresh();

            var respCam = UnityEngine.Object.FindAnyObjectByType<ResponsiveCamera2D>();
            Assert.IsNotNull(respCam, "ResponsiveCamera2D missing on Main Camera");
            Camera cam = respCam.GetComponent<Camera>();

            CaveBase playerCave = null;
            CaveBase enemyCave = null;
            foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                if (c.CaveFaction == Faction.Player) playerCave = c;
                else if (c.CaveFaction == Faction.Enemy) enemyCave = c;
            }
            Assert.IsNotNull(playerCave);
            Assert.IsNotNull(enemyCave);

            (int w, int h)[] resolutions = {
                (1920, 1080),
                (2400, 1080),
                (2560, 1080),
                (1600, 1200)
            };

            foreach (var (w, h) in resolutions) {
                respCam.RecalculateForResolution(w, h);
                float aspect = (float)w / h;
                float halfW = cam.orthographicSize * aspect;
                float halfH = cam.orthographicSize;

                float leftEdgeViewX = 0.5f + (playerCave.transform.position.x - cam.transform.position.x) / (2f * halfW);
                float rightEdgeViewX = 0.5f + (enemyCave.transform.position.x - cam.transform.position.x) / (2f * halfW);
                float laneViewY = 0.5f + (playerCave.transform.position.y - cam.transform.position.y) / (2f * halfH);

                Assert.Less(leftEdgeViewX, 0.14f, $"PlayerCave too close to center at {w}x{h}");
                Assert.Greater(rightEdgeViewX, 0.86f, $"EnemyCave too close to center at {w}x{h}");
                Assert.Greater(laneViewY, 0.22f, $"Battle lane too low under deck at {w}x{h}");
                Assert.Less(laneViewY, 0.55f, $"Battle lane too high into middle/top HUD at {w}x{h}");
            }
        }

        [UnityTest]
        public IEnumerator BossFight_BossEngagesTroops_AndTroopsFlankingBehindEngageBossWithoutStranding() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();

            // Start Wave 10 and jump quickly into SlimeQueen arrival
            gm.StartWave(10);
            foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                if (c.CaveFaction == Faction.Player) c.HealthComponent.Initialize(50000);
            }

            Time.timeScale = 12f;
            float waitElapsed = 0f;
            SlimeQueen queen = null;
            while (queen == null && waitElapsed < 12f) {
                queen = UnityEngine.Object.FindAnyObjectByType<SlimeQueen>();
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Assert.IsNotNull(queen, "SlimeQueen must spawn on Wave 10");
            Assert.IsTrue(FindInScene("BossHpBanner").activeInHierarchy, "Dedicated BossHpBanner must become active on boss spawn");

            // Clear ambient wave minions and boost queen HP so we cleanly observe mutual combat
            foreach (var enemy in UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)) {
                if (enemy.TroopFaction == Faction.Enemy) enemy.ForceDespawn();
            }
            queen.HealthComponent.Initialize(5000);
            queen.transform.position = new Vector3(2.0f, BattlefieldBounds.DefaultLaneCenterY, 0f);

            // Spawn Man_Sword directly in front (x = 0.6) AND a second knight stranded BEHIND her (x = 5.4)
            bm.EnergyBurst(100f);
            TroopData swordData = profile.GetUnlockedTroops()[0];
            EventBus.Publish(new SpawnTroopEvent { Data = swordData });
            yield return null;
            EventBus.Publish(new SpawnTroopEvent { Data = swordData });
            yield return null;

            var playerTroops = new System.Collections.Generic.List<TroopBrain>();
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)) {
                if (tb.TroopFaction == Faction.Player) playerTroops.Add(tb);
            }
            Assert.GreaterOrEqual(playerTroops.Count, 2);

            TroopBrain frontKnight = playerTroops[0];
            TroopBrain rearKnight = playerTroops[1];
            frontKnight.HealthComponent.Initialize(4000);
            rearKnight.HealthComponent.Initialize(4000);
            frontKnight.transform.position = new Vector3(0.55f, BattlefieldBounds.DefaultLaneCenterY, 0f);
            rearKnight.transform.position = new Vector3(5.60f, BattlefieldBounds.DefaultLaneCenterY, 0f);

            int queenHpBefore = queen.HealthComponent.CurrentHealth;
            int frontHpBefore = frontKnight.HealthComponent.CurrentHealth;
            int rearHpBefore = rearKnight.HealthComponent.CurrentHealth;

            // Let AI run 2.6 seconds of real combat
            Time.timeScale = 2f;
            yield return new WaitForSeconds(2.6f);
            Time.timeScale = 1f;

            Assert.Greater(queen.transform.position.x, -1.5f, "Boss must stop to engage blocking player troops instead of blind rushing player cave");
            Assert.Less(frontKnight.HealthComponent.CurrentHealth, frontHpBefore, "Boss must attack and damage opposing player troops in engage range");
            Assert.Less(queen.HealthComponent.CurrentHealth, queenHpBefore, "Player troops must damage Boss cleanly");
            Assert.Less(rearKnight.transform.position.x, 5.2f, "Rear player troop behind boss must turn back toward boss instead of walking right");
            Assert.Less(rearKnight.transform.position.x, 6.8f, "Rear player troop must never accumulate at the right boundary");

            Transform rearVisual = rearKnight.transform.Find("VisualRoot");
            if (rearVisual != null) {
                Assert.Less(rearVisual.localScale.x, 0f, "Rear troop pursuing/engaging boss to its left must face left");
            }
            Assert.Less(queen.HealthComponent.CurrentHealth, queenHpBefore - 50, "Both front and rear knights should engage Boss");
        }

        [UnityTest]
        public IEnumerator Bosses_GoblinKingAndBoneTitan_FaceAndAttackFlankingTroopsBehindThem() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
            var bm = UnityEngine.Object.FindAnyObjectByType<BattleManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            gm.StartWave(1);
            yield return null;

            foreach (var c in UnityEngine.Object.FindObjectsByType<CaveBase>(FindObjectsInactive.Include)) {
                c.HealthComponent.Initialize(50000);
            }

            bm.EnergyBurst(100f);
            TroopData swordData = profile.GetUnlockedTroops()[0];
            EventBus.Publish(new SpawnTroopEvent { Data = swordData });
            yield return null;

            TroopBrain flanker = FindActiveTroop(Faction.Player);
            Assert.IsNotNull(flanker);
            flanker.HealthComponent.Initialize(10000);

            // 1. Test BoneTitan (Wave 40 boss) facing and hitting flanker behind him
            GameObject titanPrefab = wm.GetWaveData(40)?.BossPrefab;
            Assert.IsNotNull(titanPrefab, "Wave 40 BossPrefab (BoneTitan) missing");
            GameObject titanGo = UnityEngine.Object.Instantiate(titanPrefab, new Vector3(0f, BattlefieldBounds.DefaultLaneCenterY, 0f), Quaternion.identity);
            var titan = titanGo.GetComponent<BoneTitan>();
            titan.InitializeBoss();
            titan.HealthComponent.Initialize(8000);

            flanker.transform.position = new Vector3(1.35f, BattlefieldBounds.DefaultLaneCenterY, 0f);
            int hpBeforeTitan = flanker.HealthComponent.CurrentHealth;

            Time.timeScale = 2f;
            yield return new WaitForSeconds(2.2f);
            Time.timeScale = 1f;

            Assert.Less(flanker.HealthComponent.CurrentHealth, hpBeforeTitan, "BoneTitan must detect, face, and hit flanking troop behind him");
            Transform titanVisual = titan.transform.Find("VisualRoot");
            if (titanVisual != null) {
                Assert.Less(titanVisual.localScale.x, 0f, "Natively left-facing BoneTitan facing troop to his right must flip VisualRoot scale.x < 0");
            }
            titan.ForceDespawn();
            yield return null;

            // 2. Test GoblinKing (Wave 20 boss) facing and hitting flanker behind him
            GameObject goblinKingPrefab = wm.GetWaveData(20)?.BossPrefab;
            Assert.IsNotNull(goblinKingPrefab, "Wave 20 BossPrefab (GoblinKing) missing");
            GameObject gkGo = UnityEngine.Object.Instantiate(goblinKingPrefab, new Vector3(0f, BattlefieldBounds.DefaultLaneCenterY, 0f), Quaternion.identity);
            var gk = gkGo.GetComponent<GoblinKing>();
            gk.InitializeBoss(null);
            gk.HealthComponent.Initialize(8000);

            flanker.transform.position = new Vector3(1.35f, BattlefieldBounds.DefaultLaneCenterY, 0f);
            int hpBeforeKing = flanker.HealthComponent.CurrentHealth;

            Time.timeScale = 2f;
            yield return new WaitForSeconds(2.2f);
            Time.timeScale = 1f;

            Assert.Less(flanker.HealthComponent.CurrentHealth, hpBeforeKing, "GoblinKing must detect, face, and hit flanking troop behind him");
            Transform gkVisual = gk.transform.Find("VisualRoot");
            if (gkVisual != null) {
                Assert.Less(gkVisual.localScale.x, 0f, "Natively left-facing GoblinKing facing troop to his right must flip VisualRoot scale.x < 0");
            }
            gk.ForceDespawn();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ArmoryShop_UnlocksOrUpgradesAndUpdatesGoldCleanly() {
            yield return LoadGameSceneFresh();

            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var shopUI = UnityEngine.Object.FindAnyObjectByType<UpgradeShopUI>();
            Assert.IsNotNull(profile);
            Assert.IsNotNull(shopUI);

            int startGold = profile.Gold;
            int swordStartLevel = profile.GetTroopLevel("Man_Sword");

            shopUI.OpenShop();
            yield return null;
            GameObject shopPanel = FindInScene("UpgradeShopPanel");
            Assert.IsNotNull(shopPanel);
            Assert.IsTrue(shopPanel.activeInHierarchy, "UpgradeShopPanel should open when Armory is clicked");

            Assert.IsFalse(profile.TryUpgradeTroop("Man_Sword"), "60 starting gold cannot afford Lv.1->2 (90g)");
            profile.AddGold(40);
            Assert.IsTrue(profile.TryUpgradeTroop("Man_Sword"));
            Assert.AreEqual(swordStartLevel + 1, profile.GetTroopLevel("Man_Sword"));
            Assert.AreEqual(startGold + 40 - 90, profile.Gold);

            shopUI.CloseShop();
            yield return null;
            Assert.IsFalse(shopPanel.activeInHierarchy, "UpgradeShopPanel should close cleanly");
        }

        [UnityTest]
        public IEnumerator QuitScreen_OpensFromMainMenuAndPause_CancelsCleanly_AndConfirmFlushesSaves() {
            yield return LoadGameSceneFresh();

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var profile = UnityEngine.Object.FindAnyObjectByType<PlayerProfileManager>();
            var shopUI = UnityEngine.Object.FindAnyObjectByType<UpgradeShopUI>();
            var quitUI = UnityEngine.Object.FindAnyObjectByType<QuitUI>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(profile);
            Assert.IsNotNull(shopUI);
            Assert.IsNotNull(quitUI);

            quitUI.SuppressRuntimeQuitForTests = true;
            Assert.IsFalse(quitUI.IsOpen, "Quit confirmation overlay must be closed at boot");

            var pauseQuitBtn = FindInScene("PauseQuitBtn")?.GetComponent<Button>();
            var cancelQuitBtn = FindInScene("CancelQuitBtn")?.GetComponent<Button>();
            var confirmQuitBtn = FindInScene("ConfirmQuitBtn")?.GetComponent<Button>();
            Assert.IsNull(FindInScene("MenuQuitBtn"), "Blueprint removes desktop QUIT button from Main Menu (Android Back handles exit)");
            Assert.IsNotNull(pauseQuitBtn, "PauseQuitBtn missing in GameScene");
            Assert.IsNotNull(cancelQuitBtn, "CancelQuitBtn missing in GameScene");
            Assert.IsNotNull(confirmQuitBtn, "ConfirmQuitBtn missing in GameScene");

            // 1. First launch opens Field Manual: first Back closes it, second Back opens EXIT GAME? modal
            var howTo = UnityEngine.Object.FindAnyObjectByType<HowToPlayUI>();
            if (howTo != null && howTo.IsOpen) {
                quitUI.HandleBackNavigation();
                yield return null;
                Assert.IsFalse(howTo.IsOpen, "First Back press must dismiss auto-opened Field Manual");
                Assert.IsFalse(quitUI.IsOpen, "Dismissing Field Manual must not open Quit dialog immediately");
            }
            quitUI.HandleBackNavigation();
            yield return null;
            Assert.IsTrue(quitUI.IsOpen, "Hardware Back at Main Menu should open Quit dialog");
            Assert.IsTrue(FindInScene("QuitPanel").activeInHierarchy);
            var quitTitle = FindInScene("QuitTitle")?.GetComponent<TMPro.TextMeshProUGUI>();
            Assert.IsNotNull(quitTitle);
            Assert.AreEqual("EXIT GAME?", quitTitle.text, "Main Menu quit copy must say EXIT GAME?");

            cancelQuitBtn.onClick.Invoke();
            yield return null;
            Assert.IsFalse(quitUI.IsOpen, "Clicking Cancel/STAY should close Quit dialog");
            Assert.IsFalse(quitUI.HasQuitRequested);
            Assert.AreEqual(GameState.MainMenu, gm.CurrentState);
            Assert.IsTrue(FindInScene("MainMenuPanel").activeInHierarchy);

            // 2. Hardware Back/Esc closes Armory Shop first before toggling Quit dialog
            FindInScene("ArmoryShopBtn").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(shopUI.IsOpen);
            quitUI.HandleBackNavigation();
            yield return null;
            Assert.IsFalse(shopUI.IsOpen, "First Back/Esc press should close Armory Shop");
            Assert.IsFalse(quitUI.IsOpen, "Closing Shop via Back/Esc must not immediately open Quit dialog");

            quitUI.HandleBackNavigation();
            yield return null;
            Assert.IsTrue(quitUI.IsOpen, "Back/Esc at top-level Main Menu should open Quit dialog");
            quitUI.HandleBackNavigation();
            yield return null;
            Assert.IsFalse(quitUI.IsOpen, "Second Back/Esc press should dismiss Quit dialog");

            // 3. Open Quit from Pause menu and confirm quit flushes async saves to disk
            gm.StartWave(1);
            yield return null;
            gm.PauseWave();
            yield return null;
            Assert.AreEqual(GameState.WavePaused, gm.CurrentState);

            pauseQuitBtn.onClick.Invoke();
            yield return null;
            Assert.IsTrue(quitUI.IsOpen, "Clicking PauseQuitBtn should open Quit dialog above Pause menu");
            Assert.AreEqual("LEAVE BATTLEFIELD?", quitTitle.text, "Mid-wave quit copy must say LEAVE BATTLEFIELD?");

            int expectedGold = profile.Gold + 123;
            profile.AddGold(123); // Queues SaveManager.SaveAsync(...)
            confirmQuitBtn.onClick.Invoke();
            yield return null;

            Assert.IsTrue(quitUI.HasQuitRequested, "Confirming Quit must mark HasQuitRequested");
            Assert.IsFalse(quitUI.IsOpen, "Confirming Quit must close Quit modal");
            Assert.IsTrue(File.Exists(tempSavePath), "Save file must exist on disk after quit flush");
            string savedJson = File.ReadAllText(tempSavePath);
            StringAssert.Contains($"\"gold\": {expectedGold}", savedJson, "Pending async saves must flush before quitting");
        }

        [UnityTest]
        public IEnumerator SafeAreaFitter_ReanchorsHudAndModals_AcrossLandscapeLeftAndRightNotches() {
            yield return LoadGameSceneFresh();

            var fitters = UnityEngine.Object.FindObjectsByType<SafeAreaFitter>(FindObjectsInactive.Include);
            Assert.GreaterOrEqual(fitters.Length, 4, "Expected SafeAreaFitter on Static_Canvas, Dynamic_Canvas, QuitConfirmOverlay, and SimulatedAdOverlay");

            var gm = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var quitUI = UnityEngine.Object.FindAnyObjectByType<QuitUI>();
            var deployPanel = FindInScene("DeploymentMenu")?.GetComponent<RectTransform>();
            var hlg = deployPanel != null ? deployPanel.GetComponent<HorizontalLayoutGroup>() : null;
            var troopBtnPrefab = FindInScene("MainMenuPanel") != null ? UnityEngine.Object.FindAnyObjectByType<DeploymentUI>() : null;
            Assert.IsNotNull(deployPanel);
            Assert.IsNotNull(hlg);
            Assert.IsNotNull(troopBtnPrefab);

            try {
                // Ensure battle HUD and Quit modal are active so Update + layout rebuild apply
                gm.StartWave(1);
                yield return null;
                quitUI.OpenQuitDialog();
                yield return null;

                // Simulate Landscape Left device (2400x1080) with left cutout x=132 and bottom home bar y=64
                Rect leftCutoutSafe = new Rect(132f, 64f, 2268f, 1016f);
                foreach (var f in fitters) {
                    f.SetSafeAreaOverrideForTesting(leftCutoutSafe, 2400, 1080, ScreenOrientation.LandscapeLeft);
                }
                Canvas.ForceUpdateCanvases();
                yield return null;

                foreach (var f in fitters) {
                    if (!f.gameObject.activeInHierarchy) continue;
                    var rt = f.GetComponent<RectTransform>();
                    Assert.AreEqual(132f / 2400f, rt.anchorMin.x, 0.001f, $"Left notch failed on {f.transform.parent.name}/{f.name}");
                    Assert.AreEqual(64f / 1080f, rt.anchorMin.y, 0.001f, $"Bottom bar inset failed on {f.transform.parent.name}/{f.name}");
                    Assert.AreEqual(1f, rt.anchorMax.x, 0.001f);
                    Assert.AreEqual(1f, rt.anchorMax.y, 0.001f);
                    Assert.AreEqual(ScreenOrientation.LandscapeLeft, f.LastOrientation);
                }

                // Flip orientation to Landscape Right (2400x1080 unchanged width/height, notch swapped to RIGHT edge)
                Rect rightCutoutSafe = new Rect(0f, 64f, 2268f, 1016f);
                foreach (var f in fitters) {
                    f.SetSafeAreaOverrideForTesting(rightCutoutSafe, 2400, 1080, ScreenOrientation.LandscapeRight);
                }
                Canvas.ForceUpdateCanvases();
                yield return null;

                foreach (var f in fitters) {
                    if (!f.gameObject.activeInHierarchy) continue;
                    var rt = f.GetComponent<RectTransform>();
                    Assert.AreEqual(0f, rt.anchorMin.x, 0.001f, $"Right notch flip anchorMin.x failed on {f.transform.parent.name}/{f.name}");
                    Assert.AreEqual(64f / 1080f, rt.anchorMin.y, 0.001f);
                    Assert.AreEqual(2268f / 2400f, rt.anchorMax.x, 0.001f, $"Right notch anchorMax.x failed on {f.transform.parent.name}/{f.name}");
                    Assert.AreEqual(1f, rt.anchorMax.y, 0.001f);
                    Assert.AreEqual(ScreenOrientation.LandscapeRight, f.LastOrientation);
                }

                // Verify DeploymentMenu card row width comfortably fits all 7 unlocked cards even on notched 4:3 (1600x1200)
                float cardWidth = FindAnyChildCardWidth(deployPanel.transform);
                Assert.Greater(cardWidth, 0f, "Expected at least one spawned TroopButton to verify card dimensions");
                float neededWidthFor7Cards = 7f * cardWidth + 6f * hlg.spacing + hlg.padding.left + hlg.padding.right;
                float scale4x3 = Mathf.Sqrt((1600f / 1920f) * (1200f / 1080f));
                float canvas4x3RefWidth = 1600f / scale4x3;
                float safe4x3Fraction = 1480f / 1600f; // 120px notch
                float deployWidth4x3Notched = canvas4x3RefWidth * safe4x3Fraction - 426f;
                Assert.LessOrEqual(neededWidthFor7Cards, deployWidth4x3Notched,
                    $"7 TroopButtons ({neededWidthFor7Cards}px) must fit inside notched 4:3 DeploymentMenu ({deployWidth4x3Notched}px)");
            } finally {
                foreach (var f in fitters) {
                    if (f != null) f.ClearSafeAreaOverrideForTesting();
                }
            }
        }

        private static float FindAnyChildCardWidth(Transform deployMenuTransform) {
            for (int i = 0; i < deployMenuTransform.childCount; i++) {
                var tb = deployMenuTransform.GetChild(i).GetComponent<RectTransform>();
                if (tb != null) return tb.rect.width > 0f ? tb.rect.width : tb.sizeDelta.x;
            }
            return 0f;
        }

        private static GameObject FindInScene(string objectName) {
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) {
                if (tr.name == objectName) return tr.gameObject;
            }
            return null;
        }

        private static TroopBrain FindActiveTroop(Faction faction) {
            foreach (var tb in UnityEngine.Object.FindObjectsByType<TroopBrain>(FindObjectsInactive.Exclude)) {
                if (tb.TroopFaction == faction) return tb;
            }
            return null;
        }
    }
}
