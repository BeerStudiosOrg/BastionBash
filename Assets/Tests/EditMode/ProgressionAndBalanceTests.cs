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

            // Wave 8 sawtooth peak (p=1.06, p_half=1.03)
            Assert.AreEqual(1.06f, CampaignBalance.GetLocalWavePressure(8), 0.001f);
            Assert.AreEqual(1.03f, CampaignBalance.GetSoftenedPressure(8), 0.001f);
            Assert.AreEqual(1.1639f, CampaignBalance.GetEnemyHealthMultiplier(8), 0.005f);
            Assert.AreEqual(1.0877f, CampaignBalance.GetEnemyDamageMultiplier(8), 0.005f);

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
            Assert.AreEqual(2.638f, CampaignBalance.GetWaveEnergyRegenMultiplier(40), 0.001f);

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

            // C3: Wave 36 exact base HP = 2340 and Slime King after 40% of schedule.
            var w36 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave36.asset");
            int w36Hp = 0;
            float w36MaxT = 0f, w36KingT = -1f;
            foreach (var s in w36.SpawnList) {
                w36Hp += s.Data.MaxHealth;
                if (s.spawnTime > w36MaxT) w36MaxT = s.spawnTime;
                if (s.Data.TroopName == "slime_king") w36KingT = s.spawnTime;
            }
            Assert.AreEqual(2340, w36Hp);
            Assert.Greater(w36KingT, w36MaxT * 0.40f);

            // C3: Wave 38 exact base HP = 3040 and 2 Slime Kings spaced >= 15s apart.
            var w38 = AssetDatabase.LoadAssetAtPath<WaveData>("Assets/ScriptableObjects/WaveData/Wave38.asset");
            int w38Hp = 0;
            var kingTimes = new List<float>();
            foreach (var s in w38.SpawnList) {
                w38Hp += s.Data.MaxHealth;
                if (s.Data.TroopName == "slime_king") kingTimes.Add(s.spawnTime);
            }
            Assert.AreEqual(3040, w38Hp);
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
