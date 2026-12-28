using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SiegeFront.Tests.EditMode {
    public class ProgressionAndBalanceTests {
        private string tempSavePath;
        private readonly List<UnityEngine.Object> cleanup = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp() {
            tempSavePath = Path.Combine(Path.GetTempPath(), $"siegefront_progression_{Guid.NewGuid():N}.json");
            SaveManager.SetCustomPathForTesting(tempSavePath);
        }

        [TearDown]
        public void TearDown() {
            foreach (var o in cleanup) {
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            }
            cleanup.Clear();
            SaveManager.FlushPendingSaves();
            SaveManager.SetCustomPathForTesting(null);
            if (!string.IsNullOrEmpty(tempSavePath) && File.Exists(tempSavePath)) File.Delete(tempSavePath);
        }

        [Test]
        public void EnemyScaling_SawtoothLocalWavePressure_MatchesSpec() {
            // Wave 1: H=1.0, p=0.82 -> 0.82 HP; D=1.0, p_half=0.91 -> 0.91 DMG
            Assert.AreEqual(0.82f, CampaignBalance.GetEnemyHealthMultiplier(1), 0.001f);
            Assert.AreEqual(0.91f, CampaignBalance.GetEnemyDamageMultiplier(1), 0.001f);

            // Wave 8 sawtooth peak (p=1.06, p_half=1.03) with EnemyHealthGrowthPerWave=0.017, EnemyDamageGrowthPerWave=0.010
            Assert.AreEqual(1.06f, CampaignBalance.GetLocalWavePressure(8), 0.001f);
            Assert.AreEqual(1.03f, CampaignBalance.GetSoftenedPressure(8), 0.001f);
            Assert.AreEqual((1f + 7f * CampaignBalance.EnemyHealthGrowthPerWave) * 1.06f, CampaignBalance.GetEnemyHealthMultiplier(8), 0.005f);
            Assert.AreEqual((1f + 7f * CampaignBalance.EnemyDamageGrowthPerWave) * 1.03f, CampaignBalance.GetEnemyDamageMultiplier(8), 0.005f);

            // Sawtooth dips: Wave 5 (0.84) < Wave 4 (1.00); Wave 11 (0.82) < Wave 10 (1.08)
            Assert.Less(CampaignBalance.GetEnemyHealthMultiplier(5), CampaignBalance.GetEnemyHealthMultiplier(4));
            Assert.Less(CampaignBalance.GetEnemyHealthMultiplier(11), CampaignBalance.GetEnemyHealthMultiplier(10));

            // Effective spawn interval stays clamped in [1.9s, 6.0s]
            for (int wave = 1; wave <= PlayerProfileManager.TotalCampaignWaves; wave++) {
                float interval = CampaignBalance.GetEffectiveSpawnInterval(wave);
                Assert.GreaterOrEqual(interval, 1.9f);
                Assert.LessOrEqual(interval, 6.0f);
            }

            float maxedPlayer = TroopBrain.GetUpgradeMultiplier(PlayerProfileManager.MaxUpgradeLevel);
            Assert.AreEqual(1.81f, maxedPlayer, 0.001f);
            Assert.Less(CampaignBalance.GetEnemyDamageMultiplier(40), maxedPlayer);
        }

        [Test]
        public void StarRating_ThresholdsAndBonusGold_AreExact() {
            Assert.AreEqual(3, CampaignBalance.CalculateStars(1f));
            Assert.AreEqual(3, CampaignBalance.CalculateStars(0.80f));
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.79f));
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.50f));
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.49f));
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.01f));

            Assert.AreEqual(0, CampaignBalance.GetStarBonusGold(5, 0));
            Assert.AreEqual(20, CampaignBalance.GetStarBonusGold(5, 1));
            Assert.AreEqual(3 * (10 + 40 * 2), CampaignBalance.GetStarBonusGold(40, 3));
        }

        [Test]
        public void StarMilestonePerks_UnlockAtExactThresholds_AndBoostVictoryNotDefeat() {
            Assert.AreEqual(1f, StarMilestoneManager.GetGoldMultiplier(14), 0.001f);
            Assert.AreEqual(1.10f, StarMilestoneManager.GetGoldMultiplier(15), 0.001f);
            Assert.AreEqual(1f, StarMilestoneManager.GetEnergyRegenMultiplier(34), 0.001f);
            Assert.AreEqual(1.10f, StarMilestoneManager.GetEnergyRegenMultiplier(35), 0.001f);
            Assert.AreEqual(0, StarMilestoneManager.GetMaxEnergyBonus(59));
            Assert.AreEqual(20, StarMilestoneManager.GetMaxEnergyBonus(60));
            Assert.AreEqual(1f, StarMilestoneManager.GetCitadelHpMultiplier(84), 0.001f);
            Assert.AreEqual(1.15f, StarMilestoneManager.GetCitadelHpMultiplier(85), 0.001f);
            Assert.AreEqual(0f, StarMilestoneManager.GetStartingEnergyBonus(104), 0.001f);
            Assert.AreEqual(15f, StarMilestoneManager.GetStartingEnergyBonus(105), 0.001f);

            var go = new GameObject("PerkProfile");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());

            // Earn 3 stars on waves 1..4 (12 stars)
            for (int w = 1; w <= 4; w++) profile.RecordWaveVictory(w, false, 3);
            Assert.AreEqual(12, profile.TotalStars);
            Assert.AreEqual(1f, profile.GoldMultiplier, 0.001f);

            // Earn 3 stars on wave 5 -> hits 15 stars and gets +10% on victory payout!
            WaveRewardResult w5 = profile.RecordWaveVictory(5, false, 3);
            Assert.AreEqual(15, profile.TotalStars);
            StringAssert.Contains("+10% Wave Gold", w5.newlyUnlockedPerkLabel);
            int expectedPrePerk = Mathf.RoundToInt((40 + 5 * 8) * 1.5f) + CampaignBalance.GetStarBonusGold(5, 3);
            Assert.AreEqual(Mathf.RoundToInt(expectedPrePerk * 1.10f), w5.goldEarned);

            // Defeat consolation gold must NOT receive the +10% perk
            WaveRewardResult loss = profile.RecordWaveDefeat(6);
            Assert.AreEqual(15 + 6 * 2, loss.goldEarned);
        }

        [Test]
        public void SpecRoster_UnlocksBossHpAndKeyWaves_MatchSpec() {
            var go = new GameObject("RosterProfile");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());

            Assert.AreEqual(0, profile.GetUnlockWaveRequirement("Man_Sword"));
            Assert.AreEqual(2, profile.GetUnlockWaveRequirement("Man_Knife"));
            Assert.AreEqual(5, profile.GetUnlockWaveRequirement("Man_Bow"));
            Assert.AreEqual(7, profile.GetUnlockWaveRequirement("Man_StoneShield"));
            Assert.AreEqual(14, profile.GetUnlockWaveRequirement("Man_Spear"));
            Assert.AreEqual(19, profile.GetUnlockWaveRequirement("Man_Crossbow"));
            Assert.AreEqual(27, profile.GetUnlockWaveRequirement("Man_StoneHammer"));

            Assert.AreEqual(140, profile.GetUnlockGoldCost("Man_Knife"));
            Assert.AreEqual(300, profile.GetUnlockGoldCost("Man_Bow"));
            Assert.AreEqual(550, profile.GetUnlockGoldCost("Man_StoneShield"));
            Assert.AreEqual(1100, profile.GetUnlockGoldCost("Man_Spear"));
            Assert.AreEqual(1900, profile.GetUnlockGoldCost("Man_Crossbow"));
            Assert.AreEqual(3200, profile.GetUnlockGoldCost("Man_StoneHammer"));

            var bow = AssetDatabase.LoadAssetAtPath<TroopData>("Assets/ScriptableObjects/PlayerTroops/Man_Bow.asset");
            var shield = AssetDatabase.LoadAssetAtPath<TroopData>("Assets/ScriptableObjects/PlayerTroops/Man_StoneShield.asset");
            var spear = AssetDatabase.LoadAssetAtPath<TroopData>("Assets/ScriptableObjects/PlayerTroops/Man_Spear.asset");
            var xbow = AssetDatabase.LoadAssetAtPath<TroopData>("Assets/ScriptableObjects/PlayerTroops/Man_Crossbow.asset");
            Assert.AreEqual(ArmorType.Unarmored, bow.ArmorType);
            Assert.AreEqual(ArmorType.Light, shield.ArmorType);
            Assert.AreEqual(ArmorType.Light, spear.ArmorType);
            Assert.Less(spear.Cost, xbow.Cost);

            Assert.AreEqual(1150, AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/SlimeQueen.asset").MaxHealth);
            Assert.AreEqual(2200, AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/GoblinKing.asset").MaxHealth);
            Assert.AreEqual(2800, AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/Necromancer.asset").MaxHealth);
            Assert.AreEqual(7000, AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/BoneTitan.asset").MaxHealth);
            Assert.Greater(AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/GoblinKing.asset").AbilityCooldown, 4f);

            var w10 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave10.asset");
            StringAssert.Contains(CampaignBalance.Wave10SacrificeScoutNote, CampaignBalance.BuildScoutReport(w10, true, true));
            StringAssert.Contains("Slime Queen", CampaignBalance.BuildScoutReport(w10, true, true));

            var w15 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave15.asset");
            bool w15HasGw = w15.SpawnList.Exists(s => s.Data != null && s.Data.TroopName == "goblin_warrior");
            Assert.IsTrue(w15HasGw, "Wave 15 must include goblin_warrior");

            var w28 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave28.asset");
            int w28StoneSlimes = w28.SpawnList.FindAll(s => s.Data != null && s.Data.TroopName == "stone_slime").Count;
            Assert.AreEqual(2, w28StoneSlimes, "Wave 28 must include 2 stone_slime crypt guards");

            // Old save keeps its unlocked troops even if ahead of new schedule
            File.WriteAllText(tempSavePath, "{\"wavesCleared\":1,\"selectedWave\":2,\"gold\":100,\"unlockedTroopNames\":[\"Man_Sword\",\"Man_Knife\"],\"troopLevels\":[{\"troopName\":\"Man_Sword\",\"level\":3}]}");
            var oldGo = new GameObject("OldSaveProfile");
            cleanup.Add(oldGo);
            var oldProfile = oldGo.AddComponent<PlayerProfileManager>();
            oldProfile.SetDatabase(LoadPlayerTroops());
            Assert.IsTrue(oldProfile.IsTroopUnlocked("Man_Knife"));
            Assert.AreEqual(3, oldProfile.GetTroopLevel("Man_Sword"));
            Assert.AreEqual(370, oldProfile.GetUpgradeCost("Man_Sword"));
        }

        [Test]
        public void PartC_StrongholdScalingAndChapter4WaveConstraints_Hold() {
            Assert.AreEqual(800, CampaignBalance.GetEnemyStrongholdHp(1));
            Assert.AreEqual(4700, CampaignBalance.GetEnemyStrongholdHp(40));
            Assert.AreEqual(1.00f, CampaignBalance.GetWaveEnergyRegenMultiplier(1), 0.001f);
            Assert.AreEqual(1f + 39f * CampaignBalance.EnergyRegenGrowthPerWave, CampaignBalance.GetWaveEnergyRegenMultiplier(40), 0.001f);

            // C3: No Heavy enemy spawns before t = 10s in any Chapter 4 non-boss wave (W31-39).
            for (int w = 31; w <= 39; w++) {
                var wave = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{w}.asset");
                Assert.IsNotNull(wave);
                foreach (var s in wave.SpawnList) {
                    if (s.Data != null && s.Data.ArmorType == ArmorType.Heavy) {
                        Assert.GreaterOrEqual(s.spawnTime, 10f, $"Wave {w} spawned Heavy {s.Data.TroopName} before 10s at {s.spawnTime}s");
                    }
                }
            }

            // C3: Wave 36 Balance Pass 2 tuned base HP = 2352 and Slime King after 40% of schedule.
            var w36 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave36.asset");
            int w36Hp = 0;
            float w36MaxT = 0f, w36KingT = -1f;
            foreach (var s in w36.SpawnList) {
                w36Hp += s.Data.MaxHealth;
                if (s.spawnTime > w36MaxT) w36MaxT = s.spawnTime;
                if (s.Data.TroopName == "slime_king") w36KingT = s.spawnTime;
            }
            Assert.AreEqual(2352, w36Hp);
            Assert.Greater(w36KingT, w36MaxT * 0.40f);

            // C3: Wave 38 Balance Pass 2 tuned base HP = 3498 and 2 Slime Kings spaced >= 15s apart.
            var w38 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave38.asset");
            int w38Hp = 0;
            var kingTimes = new List<float>();
            foreach (var s in w38.SpawnList) {
                w38Hp += s.Data.MaxHealth;
                if (s.Data.TroopName == "slime_king") kingTimes.Add(s.spawnTime);
            }
            Assert.AreEqual(3498, w38Hp);
            Assert.AreEqual(2, kingTimes.Count);
            Assert.GreaterOrEqual(Mathf.Abs(kingTimes[1] - kingTimes[0]), 15f);
        }

        [Test]
        public void NextUnlockTeaser_ShowsNextLockedTroopAtWave11_ThenPerkWhenAllUnlocked() {
            var go = new GameObject("TeaserProfile");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());

            // Clear Waves 1..10 -> Sword, Knife, Bow, StoneShield unlocked; Spear still locked!
            for (int w = 1; w <= 10; w++) profile.RecordWaveVictory(w, w % 10 == 0, 3);
            NextUnlockTeaserInfo t11 = profile.GetNextUnlockTeaser(11);
            Assert.IsTrue(t11.isTroop, "At Wave 11 with Spear locked, teaser must show next locked troop, not perk");
            Assert.AreEqual("Man_Spear", t11.troopName);
            Assert.IsFalse(t11.label.Contains("Man_"), "Teaser must use display name, never Man_*");
            StringAssert.Contains("4 Waves to Spear", t11.label);

            // Unlock remaining troops -> switches to next Star Milestone Perk
            for (int w = 11; w <= 28; w++) profile.RecordWaveVictory(w, w % 10 == 0, 3);
            NextUnlockTeaserInfo tPerk = profile.GetNextUnlockTeaser(29);
            Assert.IsFalse(tPerk.isTroop);
            StringAssert.Contains("Next Perk:", tPerk.label);
        }

        [Test]
        public void PlayerProfile_StarsOnlyPayForImprovement_AndPersistAcrossReload() {
            var go = new GameObject("StarProfile");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());

            WaveRewardResult first = profile.RecordWaveVictory(1, false, 2);
            Assert.AreEqual(2, first.stars);
            Assert.AreEqual(0, first.previousBestStars);
            Assert.AreEqual(CampaignBalance.GetStarBonusGold(1, 2), first.starBonusGold);
            Assert.AreEqual(Mathf.RoundToInt((40 + 8) * 1.5f) + first.starBonusGold, first.goldEarned);
            Assert.AreEqual(2, profile.GetWaveStars(1));

            WaveRewardResult worse = profile.RecordWaveVictory(1, false, 1);
            Assert.AreEqual(0, worse.starBonusGold, "Lower star replays must not pay star bonus");
            Assert.AreEqual(2, profile.GetWaveStars(1), "Best star rating must be preserved");

            WaveRewardResult better = profile.RecordWaveVictory(1, false, 3);
            Assert.AreEqual(2, better.previousBestStars);
            Assert.AreEqual(CampaignBalance.GetStarBonusGold(1, 1), better.starBonusGold, "Only the newly earned star pays out");
            Assert.AreEqual(3, profile.GetWaveStars(1));
            Assert.AreEqual(3, profile.TotalStars);
            Assert.AreEqual(120, profile.MaxPossibleStars);

            // Legacy overload must not touch stars.
            profile.RecordWaveVictory(2, false);
            Assert.AreEqual(0, profile.GetWaveStars(2));

            Assert.IsFalse(profile.TutorialSeen);
            profile.MarkTutorialSeen();
            SaveManager.FlushPendingSaves();

            PlayerData reloaded = SaveManager.Load();
            Assert.IsTrue(reloaded.tutorialSeen);
            Assert.AreEqual(3, reloaded.waveStars[0]);
        }

        [Test]
        public void SaveManager_LegacySaveWithoutStars_LoadsWithEmptyStarList() {
            File.WriteAllText(tempSavePath, "{\"wavesCleared\":4,\"selectedWave\":5,\"gold\":120,\"unlockedTroopNames\":[\"Man_Sword\"]}");
            PlayerData data = SaveManager.Load();
            Assert.IsNotNull(data.waveStars);
            Assert.AreEqual(4, data.wavesCleared);
            Assert.IsFalse(data.tutorialSeen);
        }

        [Test]
        public void ScoutReport_RecommendsCorrectCounter_ForArmorCompositions() {
            TroopData heavy = MakeTroop("heavy_test", ArmorType.Heavy);
            TroopData light = MakeTroop("light_test", ArmorType.Light);
            TroopData cloth = MakeTroop("cloth_test", ArmorType.Unarmored);

            Assert.AreEqual(DamageType.Blunt, CampaignBalance.Scout(MakeWave(heavy, heavy, heavy, cloth)).recommendedDamage);
            Assert.AreEqual(DamageType.Piercing, CampaignBalance.Scout(MakeWave(light, light, light, heavy)).recommendedDamage);
            Assert.AreEqual(DamageType.Slashing, CampaignBalance.Scout(MakeWave(cloth, cloth, cloth, light)).recommendedDamage);

            CampaignBalance.ScoutSummary s = CampaignBalance.Scout(MakeWave(heavy, light, cloth, cloth));
            Assert.AreEqual(4, s.totalEnemies);
            Assert.AreEqual(2, s.unarmored);
            Assert.AreEqual(1, s.light);
            Assert.AreEqual(1, s.heavy);

            string report = CampaignBalance.BuildScoutReport(MakeWave(heavy, heavy), true);
            StringAssert.Contains("2 foes", report);
            StringAssert.Contains("BOSS", report);
            StringAssert.Contains("BLUNT", report);
        }

        [Test]
        public void All40Waves_ProduceScoutReports_AndBossWavesAreFlagged() {
            for (int w = 1; w <= 40; w++) {
                var wave = AssetDatabase.LoadAssetAtPath<WaveData>($"Assets/ScriptableObjects/WaveData/Wave{w}.asset");
                Assert.IsNotNull(wave, $"Wave{w} missing");
                CampaignBalance.ScoutSummary s = CampaignBalance.Scout(wave);
                Assert.Greater(s.totalEnemies, 0, $"Wave{w} has no scoutable enemies");
                Assert.IsFalse(string.IsNullOrEmpty(CampaignBalance.BuildScoutReport(wave, wave.IsBossWave)));
            }
        }

        [Test]
        public void TroopDisplay_FormatsNamesAndTypeTags() {
            Assert.AreEqual("Stone Shield", TroopDisplay.FormatName("Man_StoneShield"));
            Assert.AreEqual("Stone Hammer", TroopDisplay.FormatName("Man_StoneHammer"));
            Assert.AreEqual("Sword", TroopDisplay.FormatName("Man_Sword"));
            Assert.AreEqual("Goblin Archer", TroopDisplay.FormatName("goblin_archer"));
            Assert.AreEqual("Troop", TroopDisplay.FormatName(null));

            TroopData spear = AssetDatabase.LoadAssetAtPath<TroopData>("Assets/ScriptableObjects/PlayerTroops/Man_Spear.asset");
            if (spear != null) {
                string tag = TroopDisplay.FormatTypeTag(spear);
                StringAssert.Contains("PIERCE", tag);
                StringAssert.Contains("LIGHT", tag);
            }
        }

        [Test]
        public void HowToPlay_MatrixText_MatchesCombatCalculator() {
            string matrix = HowToPlayUI.BuildMatrixText();
            StringAssert.Contains("BLUNT", matrix);
            StringAssert.Contains("SLASH", matrix);
            StringAssert.Contains("PIERCE", matrix);
            StringAssert.Contains("1.5x", matrix);
            StringAssert.Contains("0.75x", matrix);
            StringAssert.Contains("1.25x", matrix);
            StringAssert.Contains("energy", HowToPlayUI.BuildBodyText());
        }

        [Test]
        public void RewardedEnergy_RemainsReusableWithinSingleWave() {
            var go = new GameObject("MonetizationReuseTest");
            cleanup.Add(go);
            var mm = go.AddComponent<MonetizationManager>();
            Assert.IsTrue(mm.CanUseRewardedEnergy);
            bool firstOk = false, secondOk = false;
            // Inactive GameObject takes the synchronous editor path and marks placement used.
            go.SetActive(false);
            mm.ShowRewardedAd("energy_surge", r => firstOk = r);
            Assert.IsTrue(firstOk);
            Assert.IsTrue(mm.CanUseRewardedEnergy, "energy_surge must stay reusable within the same wave");
            mm.ShowRewardedAd("energy_surge", r => secondOk = r);
            Assert.IsTrue(secondOk);
            Assert.IsTrue(mm.CanUseRewardedEnergy);

            // double_gold stays capped once per victory
            mm.ShowRewardedAd("double_gold", _ => { });
            Assert.IsFalse(mm.CanUseRewardedDoubleGold);
        }

        [Test]
        public void BattlefieldTheme_HasDistinctPalettePerChapter() {
            var seen = new HashSet<Color>();
            for (int c = 0; c < 4; c++) {
                Assert.IsTrue(seen.Add(BattlefieldThemeController.GetPalette(c).skyTop), $"Chapter {c} sky must be unique");
            }
            Assert.AreEqual(BattlefieldThemeController.GetPalette(3).skyTop, BattlefieldThemeController.GetPalette(99).skyTop);
        }

        private sealed class FakeBossController : MonoBehaviour, IBossController {
            public bool IsActionBusy { get; set; }
            public float MoveSpeed => 1.5f;
            public float AbilityCooldown => 10f;
            public float StopPositionX => -3f;
            public float EngageRange => 2f;
            public BossColorShield ColorShield => GetComponent<BossColorShield>();
            public void SetMovingAnimation(bool isMoving) { }
            public bool HasTroopTargetInRange() => false;
            public void FaceLeftOrCombatTarget() { }
            public void TickCombatAttack(float deltaTime) { }
            public void TickSiegeAttack(float deltaTime) { }
            public IState GetSpecialAbilityState() => null;
            public void ChangeState(IState newState) { }
            public void ForceDespawn() { }
        }

        [Test]
        public void BossColorShield_ThresholdsClampWrongTypeRawDmgSlowdownStunAndReminders_Work() {
            var go = new GameObject("TestShieldBoss");
            cleanup.Add(go);
            var fake = go.AddComponent<FakeBossController>();
            var hp = go.AddComponent<UnitHealth>();
            var sh = go.AddComponent<BossColorShield>();
            hp.Initialize(1000);
            sh.ConfigurePhasesForTesting(CampaignBalance.SlimeQueenShields, 1000, 10, "Slime Queen");

            // Exact boss shield tables from spec
            Assert.AreEqual(DamageType.Piercing, CampaignBalance.GetBossShieldPhases(10)[0].breakType);
            Assert.AreEqual(DamageType.Slashing, CampaignBalance.GetBossShieldPhases(10)[1].breakType);
            Assert.AreEqual(DamageType.Blunt, CampaignBalance.GetBossShieldPhases(20)[0].breakType);
            Assert.AreEqual(DamageType.Slashing, CampaignBalance.GetBossShieldPhases(20)[1].breakType);
            Assert.AreEqual(DamageType.Slashing, CampaignBalance.GetBossShieldPhases(30)[0].breakType);
            Assert.AreEqual(DamageType.Blunt, CampaignBalance.GetBossShieldPhases(30)[1].breakType);
            Assert.AreEqual(DamageType.Piercing, CampaignBalance.GetBossShieldPhases(40)[0].breakType);
            Assert.AreEqual(DamageType.Blunt, CampaignBalance.GetBossShieldPhases(40)[1].breakType);

            int blockedEvents = 0, reminders = 0;
            void OnBlocked(BossShieldHitBlockedEvent _) => blockedEvents++;
            void OnReminder(BossShieldReminderEvent _) => reminders++;
            MyLib.Events.EventBus.Subscribe<BossShieldHitBlockedEvent>(OnBlocked);
            MyLib.Events.EventBus.Subscribe<BossShieldReminderEvent>(OnReminder);

            try {
                // Excess damage cannot skip 66% threshold!
                hp.DamageTakenTyped(999, 999, DamageType.Slashing, out bool blocked, out _);
                Assert.IsFalse(blocked);
                Assert.AreEqual(660, hp.CurrentHealth, "Boss HP must clamp exactly at 66% when phase 1 triggers");
                Assert.IsTrue(sh.IsShieldActive);
                Assert.AreEqual(DamageType.Piercing, sh.CurrentShieldType);
                Assert.AreEqual(80, sh.MaxShieldHp, "Shield HP must be 8% of max HP");

                // Slowdown rules while shielded
                Assert.AreEqual(0.50f, sh.MoveSpeedMultiplier, 0.001f);
                Assert.AreEqual(1.50f, sh.AttackCooldownMultiplier, 0.001f);
                Assert.IsTrue(sh.ShouldPauseAbilities);

                // Wrong-type hits deal 0 dmg & blocked event throttled <= 1/sec
                hp.DamageTakenTyped(50, 75, DamageType.Slashing, out blocked, out _);
                Assert.IsTrue(blocked);
                hp.DamageTakenTyped(50, 75, DamageType.Blunt, out blocked, out _);
                Assert.IsTrue(blocked);
                Assert.AreEqual(660, hp.CurrentHealth);
                Assert.AreEqual(80, sh.CurrentShieldHp);
                Assert.AreEqual(1, blockedEvents, "Blocked feedback event must throttle to <= 1/s");

                // No-progress reminder fires at 6s then repeats at 10s
                sh.SimulateTick(6.1f);
                Assert.AreEqual(1, reminders);
                sh.SimulateTick(10.1f);
                Assert.AreEqual(2, reminders);

                // Matching type uses RAW damage (40 raw, even if armor-adjusted were 10!)
                hp.DamageTakenTyped(40, 10, DamageType.Piercing, out blocked, out bool broke);
                Assert.IsFalse(blocked);
                Assert.IsFalse(broke);
                Assert.AreEqual(40, sh.CurrentShieldHp);
                Assert.AreEqual(660, hp.CurrentHealth);

                hp.DamageTakenTyped(45, 10, DamageType.Piercing, out blocked, out broke);
                Assert.IsTrue(broke);
                Assert.IsFalse(sh.IsShieldActive);
                Assert.AreEqual(660, hp.CurrentHealth, "Shield-break hit must not drop boss HP");
                Assert.IsTrue(sh.IsStunned);
                Assert.AreEqual(0f, sh.MoveSpeedMultiplier, 0.001f);
                Assert.IsTrue(sh.ShouldPauseAbilities);

                // After 1.5s stun, boss returns to normal
                sh.SimulateTick(1.6f);
                Assert.IsFalse(sh.IsStunned);
                Assert.AreEqual(1f, sh.MoveSpeedMultiplier, 0.001f);
                Assert.IsFalse(sh.ShouldPauseAbilities);

                // Deferred activation when boss is mid-ability / airborne
                fake.IsActionBusy = true;
                hp.DamageTakenTyped(500, 500, DamageType.Slashing, out _, out _);
                Assert.AreEqual(330, hp.CurrentHealth);
                Assert.IsFalse(sh.IsShieldActive, "Shield must wait while boss action is busy");
                Assert.IsTrue(sh.IsPendingActivation);
                fake.IsActionBusy = false;
                sh.SimulateTick(0.1f);
                Assert.IsTrue(sh.IsShieldActive);
                Assert.AreEqual(DamageType.Slashing, sh.CurrentShieldType);
            } finally {
                MyLib.Events.EventBus.Unsubscribe<BossShieldHitBlockedEvent>(OnBlocked);
                MyLib.Events.EventBus.Unsubscribe<BossShieldReminderEvent>(OnReminder);
            }
        }

        [Test]
        public void RequiredShieldBreakerTroops_AreUnlockedBeforeEveryBoss_AndArmoryOrderMatchesSchedule() {
            var go = new GameObject("BossUnlockCheck");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());

            var sorted = profile.GetTroopsSortedByUnlockOrder();
            for (int i = 1; i < sorted.Count; i++) {
                Assert.LessOrEqual(
                    profile.GetUnlockWaveRequirement(sorted[i - 1].TroopName),
                    profile.GetUnlockWaveRequirement(sorted[i].TroopName),
                    "Armory list must be sorted by ascending unlock wave");
            }
            Assert.AreEqual("Man_Sword", sorted[0].TroopName);

            foreach (int bossWave in new[] { 10, 20, 30, 40 }) {
                int cleared = bossWave - 1;
                foreach (var phase in CampaignBalance.GetBossShieldPhases(bossWave)) {
                    bool hasUnlocked = sorted.Exists(td =>
                        profile.GetUnlockWaveRequirement(td.TroopName) <= cleared &&
                        td.DamageType == phase.breakType);
                    Assert.IsTrue(hasUnlocked, $"Boss Wave {bossWave} requires {phase.breakType}, which must be unlocked by clearing Wave {cleared}");
                }
            }
        }

        [Test]
        public void BossColorShield_StalemateCountdown_ResetsOnMatchingHit_FreezesOnPauseAndAd_AndDefeatsAt30s() {
            var go = new GameObject("TestStalemateBoss");
            cleanup.Add(go);
            go.AddComponent<FakeBossController>();
            var hp = go.AddComponent<UnitHealth>();
            var sh = go.AddComponent<BossColorShield>();
            hp.Initialize(1000);
            sh.ConfigurePhasesForTesting(CampaignBalance.SlimeQueenShields, 1000, 10, "Slime Queen");

            var mmGo = new GameObject("FakeMonetization");
            cleanup.Add(mmGo);
            var mm = mmGo.AddComponent<MonetizationManager>();
            var isAdProp = typeof(MonetizationManager).GetProperty("IsFullscreenAdActive");
            var isAdBacking = typeof(MonetizationManager).GetField("<IsFullscreenAdActive>k__BackingField",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

            int lastCountdown = -1;
            int countdownStarts = 0;
            int countdownClears = 0;
            int defeats = 0;
            DamageType defeatType = DamageType.Blunt;
            void OnCd(BossShieldCountdownEvent e) {
                if (e.active) { lastCountdown = e.secondsRemaining; countdownStarts++; }
                else countdownClears++;
            }
            void OnDefeat(BossShieldStalemateDefeatEvent e) {
                defeats++;
                defeatType = e.requiredType;
            }
            MyLib.Events.EventBus.Subscribe<BossShieldCountdownEvent>(OnCd);
            MyLib.Events.EventBus.Subscribe<BossShieldStalemateDefeatEvent>(OnDefeat);
            try {
                // Trigger 66% Piercing shield
                hp.DamageTakenTyped(999, 999, DamageType.Slashing, out _, out _);
                Assert.IsTrue(sh.IsShieldActive);

                // Under 20s grace -> no countdown yet
                sh.SimulateTick(19.9f);
                Assert.IsFalse(sh.IsCountdownActive);
                Assert.AreEqual(0, countdownStarts);
                Assert.AreEqual(0, defeats);

                // Cross 20s -> countdown starts at 10
                sh.SimulateTick(0.2f);
                Assert.IsTrue(sh.IsCountdownActive);
                Assert.AreEqual(10, lastCountdown);

                // Wrong-type hit does NOT reset stalemate timer!
                sh.SimulateTick(5.0f);
                Assert.AreEqual(5, lastCountdown);
                hp.DamageTakenTyped(50, 50, DamageType.Slashing, out bool blocked, out _);
                Assert.IsTrue(blocked);
                Assert.Greater(sh.StalemateIdleSeconds, 25f);

                // Reset: matching Piercing hit resets timer to 0 and clears countdown
                hp.DamageTakenTyped(10, 10, DamageType.Piercing, out blocked, out _);
                Assert.IsFalse(blocked);
                Assert.AreEqual(0f, sh.StalemateIdleSeconds, 0.001f);
                Assert.IsFalse(sh.IsCountdownActive);
                Assert.AreEqual(1, countdownClears);

                // Advance back into countdown (21.1s)
                sh.SimulateTick(21.1f);
                Assert.IsTrue(sh.IsCountdownActive);
                float frozenIdle = sh.StalemateIdleSeconds;

                // Pause freeze via Time.timeScale = 0
                Time.timeScale = 0f;
                sh.SimulateTick(15f);
                Assert.AreEqual(frozenIdle, sh.StalemateIdleSeconds, 0.001f, "Time.timeScale=0 must freeze stalemate timer");
                Time.timeScale = 1f;

                // Pause freeze via battlePlaying = false
                sh.SetBattlePlayingForTesting(false);
                sh.SimulateTick(15f);
                Assert.AreEqual(frozenIdle, sh.StalemateIdleSeconds, 0.001f, "Paused battle state must freeze stalemate timer");
                sh.SetBattlePlayingForTesting(true);

                // Ad freeze via IsFullscreenAdActive
                Assert.IsNotNull(isAdProp);
                isAdBacking?.SetValue(mm, true);
                sh.SimulateTick(15f);
                Assert.AreEqual(frozenIdle, sh.StalemateIdleSeconds, 0.001f, "Active fullscreen ad must freeze stalemate timer");
                isAdBacking?.SetValue(mm, false);

                // Defeat at 30s total
                sh.SimulateTick(9.1f);
                Assert.IsTrue(sh.IsStalemateExpired);
                Assert.AreEqual(1, defeats);
                Assert.AreEqual(DamageType.Piercing, defeatType);
            } finally {
                Time.timeScale = 1f;
                isAdBacking?.SetValue(mm, false);
                MyLib.Events.EventBus.Unsubscribe<BossShieldCountdownEvent>(OnCd);
                MyLib.Events.EventBus.Unsubscribe<BossShieldStalemateDefeatEvent>(OnDefeat);
            }
        }

        [Test]
        public void TestWaveSaveMenu_BuildsValidTypicalSaves_WithoutTouchingRealSave() {
            string beforePath = tempSavePath;
            foreach (int w in new[] { 1, 10, 17, 24, 30, 34, 40 }) {
                PlayerData d = BastionBashTestMenu.BuildTypicalSave(w);
                Assert.AreEqual(w - 1, d.wavesCleared);
                Assert.AreEqual(w, d.selectedWave);
                Assert.GreaterOrEqual(d.unlockedTroopNames.Count, 1);
                Assert.AreEqual(d.unlockedTroopNames.Count, d.troopLevels.Count);
            }
            Assert.IsFalse(File.Exists(beforePath), "Building typical saves must never write to disk");
        }

        [Test]
        public void ClearTimeStarRule_AndBossShieldTutorialPersistence_Work() {
            float par = CampaignBalance.GetParSeconds(1);
            Assert.AreEqual(3, CampaignBalance.CalculateStars(0.85f, par * 1.25f, 1));
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.85f, par * 1.26f, 1), "Over 1.25x par must cap at 2 stars");
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.55f, par * 1.60f, 1));
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.55f, par * 1.61f, 1), "Over 1.60x par must cap at 1 star");
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.30f, par * 0.50f, 1));

            // Legacy save defaults bossShieldTutorialSeen = false
            File.WriteAllText(tempSavePath, "{\"wavesCleared\":9,\"selectedWave\":10,\"gold\":200,\"unlockedTroopNames\":[\"Man_Sword\"]}");
            var go = new GameObject("LegacyShieldFlag");
            cleanup.Add(go);
            var profile = go.AddComponent<PlayerProfileManager>();
            profile.SetDatabase(LoadPlayerTroops());
            Assert.IsFalse(profile.BossShieldTutorialSeen);
            profile.MarkBossShieldTutorialSeen();
            SaveManager.FlushPendingSaves();
            Assert.IsTrue(SaveManager.Load().bossShieldTutorialSeen);
        }

        private List<TroopData> LoadPlayerTroops() {
            var troops = new List<TroopData>();
            foreach (string guid in AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/PlayerTroops" })) {
                var td = AssetDatabase.LoadAssetAtPath<TroopData>(AssetDatabase.GUIDToAssetPath(guid));
                if (td != null) troops.Add(td);
            }
            return troops;
        }

        private TroopData MakeTroop(string name, ArmorType armor) {
            var td = ScriptableObject.CreateInstance<TroopData>();
            cleanup.Add(td);
            var so = new SerializedObject(td);
            so.FindProperty("troopName").stringValue = name;
            so.FindProperty("armorType").enumValueIndex = (int)armor;
            so.FindProperty("maxHealth").intValue = 10;
            so.ApplyModifiedPropertiesWithoutUndo();
            return td;
        }

        private WaveData MakeWave(params TroopData[] troops) {
            var wave = ScriptableObject.CreateInstance<WaveData>();
            cleanup.Add(wave);
            var so = new SerializedObject(wave);
            var list = so.FindProperty("spawnList");
            list.arraySize = troops.Length;
            for (int i = 0; i < troops.Length; i++) {
                var elem = list.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("Data").objectReferenceValue = troops[i];
                elem.FindPropertyRelative("spawnTime").floatValue = i;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return wave;
        }
    }
}
