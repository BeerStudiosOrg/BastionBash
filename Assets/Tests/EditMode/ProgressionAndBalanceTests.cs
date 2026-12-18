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
        public void EnemyScaling_StartsAtOne_GrowsMonotonically_AndStaysBelowMaxedPlayerTroops() {
            Assert.AreEqual(1f, CampaignBalance.GetEnemyHealthMultiplier(1), 0.0001f);
            Assert.AreEqual(1f, CampaignBalance.GetEnemyDamageMultiplier(1), 0.0001f);

            float prevHp = 0f, prevDmg = 0f;
            for (int wave = 1; wave <= PlayerProfileManager.TotalCampaignWaves; wave++) {
                float hp = CampaignBalance.GetEnemyHealthMultiplier(wave);
                float dmg = CampaignBalance.GetEnemyDamageMultiplier(wave);
                Assert.Greater(hp, prevHp);
                Assert.Greater(dmg, prevDmg);
                prevHp = hp;
                prevDmg = dmg;
            }

            // Wave 40 enemies must remain weaker than fully upgraded (Lv.10) player troops to keep mastery rewarding.
            float maxedPlayer = TroopBrain.GetUpgradeMultiplier(PlayerProfileManager.MaxUpgradeLevel);
            Assert.Less(prevHp, maxedPlayer);
            Assert.Less(prevDmg, maxedPlayer);
            Assert.AreEqual(2.08f, maxedPlayer, 0.001f);
        }

        [Test]
        public void StarRating_ThresholdsAndBonusGold_AreExact() {
            Assert.AreEqual(3, CampaignBalance.CalculateStars(1f));
            Assert.AreEqual(3, CampaignBalance.CalculateStars(0.70f));
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.69f));
            Assert.AreEqual(2, CampaignBalance.CalculateStars(0.35f));
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.34f));
            Assert.AreEqual(1, CampaignBalance.CalculateStars(0.01f));

            Assert.AreEqual(0, CampaignBalance.GetStarBonusGold(5, 0));
            Assert.AreEqual(20, CampaignBalance.GetStarBonusGold(5, 1));
            Assert.AreEqual(3 * (10 + 40 * 2), CampaignBalance.GetStarBonusGold(40, 3));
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
