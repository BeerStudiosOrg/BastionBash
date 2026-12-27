using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SiegeFront.Tests.EditMode {
    public class CoreAndAssetValidationTests {
        private string tempSavePath;

        [SetUp]
        public void SetUp() {
            tempSavePath = Path.Combine(Path.GetTempPath(), $"siegefront_editmode_save_{Guid.NewGuid():N}.json");
            SaveManager.SetCustomPathForTesting(tempSavePath);
        }

        [TearDown]
        public void TearDown() {
            SaveManager.FlushPendingSaves();
            SaveManager.SetCustomPathForTesting(null);
            if (!string.IsNullOrEmpty(tempSavePath) && File.Exists(tempSavePath)) {
                File.Delete(tempSavePath);
            }
        }

        [Test]
        public void CombatCalculator_MatrixAndMinDamage_AreExact() {
            Assert.AreEqual(100, CombatCalculator.CalculateDamage(100, DamageType.Blunt, ArmorType.Unarmored, out float m00));
            Assert.AreEqual(1.0f, m00, 0.001f);

            Assert.AreEqual(75, CombatCalculator.CalculateDamage(100, DamageType.Blunt, ArmorType.Light, out float m01));
            Assert.AreEqual(0.75f, m01, 0.001f);

            Assert.AreEqual(150, CombatCalculator.CalculateDamage(100, DamageType.Blunt, ArmorType.Heavy, out float m02));
            Assert.AreEqual(1.5f, m02, 0.001f);

            Assert.AreEqual(150, CombatCalculator.CalculateDamage(100, DamageType.Slashing, ArmorType.Unarmored, out float m10));
            Assert.AreEqual(1.5f, m10, 0.001f);

            Assert.AreEqual(100, CombatCalculator.CalculateDamage(100, DamageType.Slashing, ArmorType.Light, out float m11));
            Assert.AreEqual(1.0f, m11, 0.001f);

            Assert.AreEqual(50, CombatCalculator.CalculateDamage(100, DamageType.Slashing, ArmorType.Heavy, out float m12));
            Assert.AreEqual(0.5f, m12, 0.001f);

            Assert.AreEqual(80, CombatCalculator.CalculateDamage(100, DamageType.Piercing, ArmorType.Unarmored, out float m20));
            Assert.AreEqual(0.8f, m20, 0.001f);

            Assert.AreEqual(125, CombatCalculator.CalculateDamage(100, DamageType.Piercing, ArmorType.Light, out float m21));
            Assert.AreEqual(1.25f, m21, 0.001f);

            Assert.AreEqual(100, CombatCalculator.CalculateDamage(100, DamageType.Piercing, ArmorType.Heavy, out float m22));
            Assert.AreEqual(1.0f, m22, 0.001f);

            // Minimum damage clamp to 1
            Assert.AreEqual(1, CombatCalculator.CalculateDamage(1, DamageType.Slashing, ArmorType.Heavy));
        }

        [Test]
        public void StatSystem_AddRemoveModifiersAndFloorAtZero_Works() {
            var atk = new IntStat(100);
            var flat = new StatModifier(25f, ModifierType.FlatAddition);
            var pct = new StatModifier(30f, ModifierType.PercentageMultiplier);
            atk.AddModifier(flat);
            atk.AddModifier(pct);
            Assert.AreEqual(155, atk.Value);

            atk.RemoveModifier(flat);
            Assert.AreEqual(130, atk.Value);

            var debuff = new StatModifier(-500f, ModifierType.FlatAddition);
            atk.AddModifier(debuff);
            Assert.AreEqual(0, atk.Value);

            var spd = new FloatStat(2.0f);
            var haste = new StatModifier(50f, ModifierType.PercentageMultiplier);
            spd.AddModifier(haste);
            Assert.AreEqual(3.0f, spd.Value, 0.001f);
            spd.RemoveModifier(haste);
            Assert.AreEqual(2.0f, spd.Value, 0.001f);
        }

        [Test]
        public void SaveManager_RoundTripAndCorruptRecovery_WorksSafely() {
            PlayerData def = SaveManager.Load();
            Assert.IsNotNull(def);
            Assert.AreEqual(60, def.gold);
            Assert.AreEqual(0, def.wavesCleared);
            Assert.IsTrue(def.unlockedTroopNames.Contains("Man_Sword"));

            def.gold = 420;
            def.wavesCleared = 5;
            def.removeAdsPurchased = true;
            SaveManager.Save(def);

            PlayerData reloaded = SaveManager.Load();
            Assert.AreEqual(420, reloaded.gold);
            Assert.AreEqual(5, reloaded.wavesCleared);
            Assert.IsTrue(reloaded.removeAdsPurchased);

            // Simulate corrupt JSON recovery
            File.WriteAllText(tempSavePath, "{ this is not valid json !!!");
            PlayerData recovered = SaveManager.Load();
            Assert.AreEqual(60, recovered.gold);
            Assert.IsTrue(recovered.unlockedTroopNames.Contains("Man_Sword"));

            // Legacy save without music/sfx volume fields defaults cleanly to 1.0f, then persists explicit values (including 0f)
            File.WriteAllText(tempSavePath, "{\"gold\":100,\"wavesCleared\":2,\"unlockedTroopNames\":[\"Man_Sword\"]}");
            PlayerData legacy = SaveManager.Load();
            Assert.IsTrue(legacy.hasAudioMixSettings);
            Assert.AreEqual(1f, legacy.musicVolume, 0.001f);
            Assert.AreEqual(1f, legacy.sfxVolume, 0.001f);

            legacy.musicVolume = 0f;
            legacy.sfxVolume = 0.42f;
            SaveManager.Save(legacy);
            PlayerData mixReloaded = SaveManager.Load();
            Assert.AreEqual(0f, mixReloaded.musicVolume, 0.001f);
            Assert.AreEqual(0.42f, mixReloaded.sfxVolume, 0.001f);
        }

        [Test]
        public void GameAudioController_ImpactSoundPriority_MatchesAudioBriefRule61() {
            // Priority: overpen (piercing 0.78-0.85) > resist (<0.9) > crit (>1.1) > normal damage type
            Assert.AreEqual(ImpactSoundKind.Overpen, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 0.80f));
            Assert.AreEqual(ImpactSoundKind.Overpen, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 0.78f));
            Assert.AreEqual(ImpactSoundKind.Overpen, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 0.85f));
            Assert.AreEqual(ImpactSoundKind.Resist, GameAudioController.ClassifyImpactSound(DamageType.Slashing, 0.50f));
            Assert.AreEqual(ImpactSoundKind.Resist, GameAudioController.ClassifyImpactSound(DamageType.Blunt, 0.75f));
            Assert.AreEqual(ImpactSoundKind.Resist, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 0.70f));
            Assert.AreEqual(ImpactSoundKind.Crit, GameAudioController.ClassifyImpactSound(DamageType.Blunt, 1.50f));
            Assert.AreEqual(ImpactSoundKind.Crit, GameAudioController.ClassifyImpactSound(DamageType.Slashing, 1.50f));
            Assert.AreEqual(ImpactSoundKind.Crit, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 1.25f));
            Assert.AreEqual(ImpactSoundKind.NormalSlash, GameAudioController.ClassifyImpactSound(DamageType.Slashing, 1.0f));
            Assert.AreEqual(ImpactSoundKind.NormalBlunt, GameAudioController.ClassifyImpactSound(DamageType.Blunt, 1.0f));
            Assert.AreEqual(ImpactSoundKind.NormalPierce, GameAudioController.ClassifyImpactSound(DamageType.Piercing, 1.0f));
        }

        [Test]
        public void PlayerProfileManager_RewardsUnlocksAndUpgrades_EnforceEconomyRules() {
            var go = new GameObject("TestProfile");
            try {
                var profile = go.AddComponent<PlayerProfileManager>();
                var troops = new List<TroopData>();
                foreach (string guid in AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/PlayerTroops" })) {
                    var td = AssetDatabase.LoadAssetAtPath<TroopData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (td != null) troops.Add(td);
                }
                profile.SetDatabase(troops);

                // Invoke Load explicitly cleanly via starting state
                int startGold = profile.Gold;
                Assert.IsTrue(profile.IsTroopUnlocked("Man_Sword"));
                Assert.AreEqual(1, profile.GetTroopLevel("Man_Sword"));
                Assert.AreEqual(90, profile.GetUpgradeCost("Man_Sword"));

                Assert.IsFalse(profile.TryUpgradeTroop("Man_Sword"), "60 starting gold cannot afford Lv.1->2 upgrade (90g)");
                profile.AddGold(40);
                Assert.IsTrue(profile.TryUpgradeTroop("Man_Sword"));
                Assert.AreEqual(2, profile.GetTroopLevel("Man_Sword"));
                Assert.AreEqual(startGold + 40 - 90, profile.Gold);

                // First-clear Wave 1 gives 1.5x gold; Man_Knife unlocks after Wave 2 (available on Wave 3)
                WaveRewardResult w1First = profile.RecordWaveVictory(1, false);
                Assert.IsTrue(w1First.isFirstClear);
                Assert.AreEqual(72, w1First.goldEarned);
                Assert.AreEqual(string.Empty, w1First.newlyUnlockedTroopName);
                Assert.AreEqual(1, profile.WavesCleared);
                Assert.IsFalse(profile.IsTroopUnlocked("Man_Knife"));

                WaveRewardResult w2First = profile.RecordWaveVictory(2, false);
                Assert.IsTrue(w2First.isFirstClear);
                Assert.AreEqual("Man_Knife", w2First.newlyUnlockedTroopName);
                Assert.IsTrue(profile.IsTroopUnlocked("Man_Knife"));

                // Replaying Wave 1 does not trigger first-clear bonus or advance wavesCleared
                WaveRewardResult w1Replay = profile.RecordWaveVictory(1, false);
                Assert.IsFalse(w1Replay.isFirstClear);
                Assert.AreEqual(48, w1Replay.goldEarned);
                Assert.AreEqual(2, profile.WavesCleared);
            } finally {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void All40Waves_ExistAndHaveValidSpawnsAndBosses() {
            for (int w = 1; w <= 40; w++) {
                string path = $"Assets/ScriptableObjects/WaveData/Wave{w}.asset";
                var wave = AssetDatabase.LoadAssetAtPath<WaveData>(path);
                Assert.IsNotNull(wave, $"Missing WaveData at {path}");
                Assert.AreEqual(w, wave.WaveNumber);
                Assert.IsNotNull(wave.SpawnList, $"Wave {w} SpawnList is null");
                Assert.Greater(wave.SpawnList.Count, 0, $"Wave {w} has zero spawns");

                foreach (var entry in wave.SpawnList) {
                    Assert.IsNotNull(entry.Data, $"Wave {w} has null TroopData entry");
                    Assert.IsNotNull(entry.Data.Prefab, $"Wave {w} troop {entry.Data.TroopName} missing Prefab");
                }

                bool expectedBoss = (w % 10 == 0);
                Assert.AreEqual(expectedBoss, wave.IsBossWave, $"Wave {w} IsBossWave mismatch");
                if (expectedBoss) {
                    Assert.IsNotNull(wave.BossPrefab, $"Boss Wave {w} missing BossPrefab");
                    Assert.IsNotNull(wave.BossPrefab.GetComponent<UnitHealth>(), $"Wave {w} boss missing UnitHealth");
                    Assert.IsNotNull(wave.BossPrefab.GetComponent<IBossController>(), $"Wave {w} boss missing IBossController");
                }
            }
        }

        [Test]
        public void AllTroopPrefabsAndIcons_AndAll4Bosses_AndAudioClips_AreComplete() {
            var playerGuids = AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/PlayerTroops" });
            Assert.AreEqual(7, playerGuids.Length, "Expected 7 player TroopData assets");

            var enemyGuids = AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/EnemyTroops" });
            Assert.GreaterOrEqual(enemyGuids.Length, 9, "Expected 9 enemy TroopData assets");

            void ValidateTroopSet(string[] guids, bool requireIcon, int expectedLayer) {
                foreach (string g in guids) {
                    string p = AssetDatabase.GUIDToAssetPath(g);
                    if (p.Contains("/Boss/")) continue;
                    var td = AssetDatabase.LoadAssetAtPath<TroopData>(p);
                    Assert.IsNotNull(td);
                    if (requireIcon) Assert.IsNotNull(td.TroopIcon, $"Missing TroopIcon on {td.TroopName}");
                    Assert.IsNotNull(td.Prefab, $"Missing Prefab on {td.TroopName}");
                    Assert.AreEqual(expectedLayer, td.Prefab.layer, $"Wrong layer on {td.TroopName}");
                    Assert.IsNotNull(td.Prefab.GetComponent<UnitHealth>(), $"{td.TroopName} missing UnitHealth");
                    Assert.IsNotNull(td.Prefab.GetComponent<TroopBrain>(), $"{td.TroopName} missing TroopBrain");
                    Assert.IsNotNull(td.Prefab.GetComponent<TroopMovement>(), $"{td.TroopName} missing TroopMovement");
                    Assert.IsNotNull(td.Prefab.GetComponent<TroopCombat>(), $"{td.TroopName} missing TroopCombat");
                    Assert.IsNotNull(td.Prefab.GetComponent<SpriteHitFlash>(), $"{td.TroopName} missing SpriteHitFlash");
                    Assert.IsNotNull(td.Prefab.GetComponent<WorldHealthBar>(), $"{td.TroopName} missing WorldHealthBar");
                    var anim = td.Prefab.GetComponent<Animator>();
                    Assert.IsNotNull(anim, $"{td.TroopName} missing Animator");
                    Assert.IsNotNull(anim.runtimeAnimatorController, $"{td.TroopName} missing AnimatorController");
                }
            }

            ValidateTroopSet(playerGuids, true, 7);
            ValidateTroopSet(enemyGuids, false, 8);

            string[] bossNames = { "SlimeQueen", "GoblinKing", "Necromancer", "BoneTitan" };
            foreach (string b in bossNames) {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Enemy/Boss/{b}.prefab");
                Assert.IsNotNull(prefab, $"Missing Boss prefab {b}");
                Assert.AreEqual(8, prefab.layer, $"Boss {b} must be on Enemy layer 8");
                Assert.IsNotNull(prefab.GetComponent<UnitHealth>());
                Assert.IsNotNull(prefab.GetComponent<Collider2D>());
                Assert.IsNotNull(prefab.GetComponent<IBossController>());
                Assert.IsNotNull(prefab.GetComponent<WorldHealthBar>());
            }

            string[] audioFiles = {
                "bgm_battle_loop.wav", "sfx_ui_click.wav", "sfx_spawn_unit.wav",
                "sfx_hit_slash.wav", "sfx_hit_blunt.wav", "sfx_hit_pierce.wav",
                "sfx_unit_death.wav", "sfx_boss_slam.wav", "sfx_boss_horn.wav",
                "sfx_boss_summon.wav", "sfx_cave_explosion.wav", "sfx_victory.wav", "sfx_defeat.wav"
            };
            foreach (string f in audioFiles) {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Assets/Audio/Placeholders/{f}");
                Assert.IsNotNull(clip, $"Missing placeholder AudioClip {f}");
            }
        }

        [Test]
        public void GameScene_SerializedWaveListAndMappings_HaveZeroNullReferences() {
            Scene gameScene = SceneManager.GetSceneByPath("Assets/Scenes/GameScene.unity");
            bool openedTemp = false;
            if (!gameScene.isLoaded) {
                gameScene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
                openedTemp = true;
            }

            try {
                WaveManager wm = null;
                DeploymentManager dm = null;
                PlayerProfileManager pm = null;

                foreach (GameObject root in gameScene.GetRootGameObjects()) {
                    wm ??= root.GetComponentInChildren<WaveManager>(true);
                    dm ??= root.GetComponentInChildren<DeploymentManager>(true);
                    pm ??= root.GetComponentInChildren<PlayerProfileManager>(true);
                }

                Assert.IsNotNull(wm, "WaveManager missing in GameScene");
                Assert.IsNotNull(dm, "DeploymentManager missing in GameScene");
                Assert.IsNotNull(pm, "PlayerProfileManager missing in GameScene");

                var wmSo = new SerializedObject(wm);
                SerializedProperty wavesProp = wmSo.FindProperty("wavesList");
                Assert.AreEqual(40, wavesProp.arraySize, "WaveManager.wavesList must reference all 40 waves");
                for (int i = 0; i < 40; i++) {
                    var w = wavesProp.GetArrayElementAtIndex(i).objectReferenceValue as WaveData;
                    Assert.IsNotNull(w, $"WaveManager.wavesList[{i}] is null");
                    Assert.AreEqual(i + 1, w.WaveNumber);
                }

                SerializedProperty wmPools = wmSo.FindProperty("poolMappings");
                Assert.GreaterOrEqual(wmPools.arraySize, 9);
                for (int i = 0; i < wmPools.arraySize; i++) {
                    var elem = wmPools.GetArrayElementAtIndex(i);
                    Assert.IsNotNull(elem.FindPropertyRelative("data").objectReferenceValue, $"WaveManager.poolMappings[{i}].data is null");
                    Assert.IsNotNull(elem.FindPropertyRelative("pool").objectReferenceValue, $"WaveManager.poolMappings[{i}].pool is null");
                }

                var dmSo = new SerializedObject(dm);
                SerializedProperty dmPools = dmSo.FindProperty("poolMappings");
                Assert.AreEqual(7, dmPools.arraySize);
                for (int i = 0; i < dmPools.arraySize; i++) {
                    var elem = dmPools.GetArrayElementAtIndex(i);
                    Assert.IsNotNull(elem.FindPropertyRelative("data").objectReferenceValue, $"DeploymentManager.poolMappings[{i}].data is null");
                    Assert.IsNotNull(elem.FindPropertyRelative("pool").objectReferenceValue, $"DeploymentManager.poolMappings[{i}].pool is null");
                }

                var pmSo = new SerializedObject(pm);
                SerializedProperty troopsProp = pmSo.FindProperty("allAvailableTroops");
                Assert.AreEqual(7, troopsProp.arraySize);
                for (int i = 0; i < troopsProp.arraySize; i++) {
                    Assert.IsNotNull(troopsProp.GetArrayElementAtIndex(i).objectReferenceValue, $"PlayerProfileManager.allAvailableTroops[{i}] is null");
                }
            } finally {
                if (openedTemp && gameScene.isLoaded && SceneManager.sceneCount > 1) {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        [Test]
        public void UiArtKit_AndPortraitTextures_ArePresentAndConfigured() {
            string[] slicedPaths = {
                SiegeFrontUIArtBuilder.PanelObsidianPath,
                SiegeFrontUIArtBuilder.PanelHudPath,
                SiegeFrontUIArtBuilder.PanelCrimsonPath,
                SiegeFrontUIArtBuilder.HeaderRibbonPath,
                SiegeFrontUIArtBuilder.CardFramePath,
                SiegeFrontUIArtBuilder.CardFrameGoldPath,
                SiegeFrontUIArtBuilder.PortraitWellPath,
                SiegeFrontUIArtBuilder.BtnEmeraldPath,
                SiegeFrontUIArtBuilder.BtnCobaltPath,
                SiegeFrontUIArtBuilder.BtnGoldPath,
                SiegeFrontUIArtBuilder.BtnCrimsonPath,
                SiegeFrontUIArtBuilder.BtnSlatePath,
                SiegeFrontUIArtBuilder.BarFramePath,
                SiegeFrontUIArtBuilder.PillBadgePath
            };

            foreach (string path in slicedPaths) {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(s, $"Missing UI Sprite at {path}");
                Assert.AreNotEqual(Vector4.zero, s.border, $"Expected 9-slice border on {path}");
            }

            string[] iconPaths = {
                SiegeFrontUIArtBuilder.IconGoldCoinPath,
                SiegeFrontUIArtBuilder.IconEnergyBoltPath,
                SiegeFrontUIArtBuilder.IconSwordCrestPath,
                SiegeFrontUIArtBuilder.IconSkullBossPath,
                SiegeFrontUIArtBuilder.IconCrownVictoryPath,
                SiegeFrontUIArtBuilder.IconShieldCitadelPath,
                SiegeFrontUIArtBuilder.BarFillGlossPath
            };
            foreach (string path in iconPaths) {
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Assert.IsNotNull(s, $"Missing UI Icon at {path}");
            }

            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontUIArtBuilder.HeadingMatPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontUIArtBuilder.LabelMatPath));

            string[] playerPortraits = {
                "Man_Sword", "Man_Knife", "Man_Spear", "Man_Bow",
                "Man_StoneShield", "Man_Crossbow", "Man_StoneHammer"
            };
            foreach (string pName in playerPortraits) {
                string portraitPath = $"Assets/_Assets/UI_Portraits/{pName}.png";
                var ti = AssetImporter.GetAtPath(portraitPath) as TextureImporter;
                Assert.IsNotNull(ti, $"Missing TextureImporter at {portraitPath}");
                Assert.AreEqual(TextureImporterType.Sprite, ti.textureType, $"{portraitPath} must be Sprite textureType");
                Assert.AreEqual(SpriteImportMode.Single, ti.spriteImportMode, $"{portraitPath} must use Single Sprite mode");

                Sprite portrait = AssetDatabase.LoadAssetAtPath<Sprite>(portraitPath);
                Assert.IsNotNull(portrait, $"Portrait Sprite failed to generate at {portraitPath}");
                Assert.AreEqual(256, portrait.texture.width, $"Portrait {pName} should be tightly cropped to 256px width");
                Assert.AreEqual(256, portrait.texture.height, $"Portrait {pName} should be tightly cropped to 256px height");
            }
        }

        [Test]
        public void GameScene_BasePlacement_ResponsiveCamera_AndZeroNullSerializedFields() {
            Scene gameScene = SceneManager.GetSceneByPath("Assets/Scenes/GameScene.unity");
            bool openedTemp = false;
            if (!gameScene.isLoaded) {
                gameScene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
                openedTemp = true;
            }

            try {
                CaveBase playerCave = null;
                CaveBase enemyCave = null;
                ResponsiveCamera2D respCam = null;
                int nullIssues = 0;

                foreach (GameObject root in gameScene.GetRootGameObjects()) {
                    foreach (var c in root.GetComponentsInChildren<CaveBase>(true)) {
                        if (c.CaveFaction == Faction.Player) playerCave = c;
                        else if (c.CaveFaction == Faction.Enemy) enemyCave = c;
                    }
                    respCam ??= root.GetComponentInChildren<ResponsiveCamera2D>(true);

                    foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true)) {
                        Assert.IsNotNull(mb, $"Missing script on object under {root.name}");
                        string typeNs = mb.GetType().Namespace ?? string.Empty;
                        if (typeNs.StartsWith("UnityEngine") || typeNs.StartsWith("TMPro") || typeNs.StartsWith("Unity.")) continue;

                        foreach (var f in mb.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) {
                            bool isSerialized = f.IsPublic || f.GetCustomAttribute<SerializeField>() != null;
                            if (!isSerialized) continue;
                            if (typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType)) {
                                object val = f.GetValue(mb);
                                if (val == null || val.Equals(null)) {
                                    Debug.LogError($"Null serialized field {mb.GetType().Name}.{f.Name} on {mb.gameObject.name}");
                                    nullIssues++;
                                }
                            }
                        }
                    }
                }

                Assert.AreEqual(0, nullIssues, "GameScene must have zero null serialized fields");
                Assert.IsNotNull(playerCave);
                Assert.IsNotNull(enemyCave);
                Assert.IsNotNull(respCam);

                Assert.Less(playerCave.transform.position.x, -7.5f, "PlayerCave must be anchored near left edge");
                Assert.Greater(enemyCave.transform.position.x, 7.5f, "EnemyCave must be anchored near right edge");
                Assert.AreEqual(-playerCave.transform.position.x, enemyCave.transform.position.x, 0.05f);
                Assert.AreEqual(BattlefieldBounds.DefaultLaneCenterY, playerCave.transform.position.y, 0.1f);
                Assert.AreEqual(BattlefieldBounds.DefaultLaneCenterY, enemyCave.transform.position.y, 0.1f);

                Camera cam = respCam.GetComponent<Camera>();
                (int w, int h)[] resolutions = {
                    (1920, 1080),
                    (2400, 1080),
                    (2560, 1080),
                    (1600, 1200)
                };

                foreach (var (w, h) in resolutions) {
                    respCam.RecalculateForResolution(w, h);
                    float aspect = (float)w / h;
                    float visibleHalfW = cam.orthographicSize * aspect;
                    float pViewX = 0.5f + (playerCave.transform.position.x - cam.transform.position.x) / (2f * visibleHalfW);
                    float eViewX = 0.5f + (enemyCave.transform.position.x - cam.transform.position.x) / (2f * visibleHalfW);

                    Assert.Less(pViewX, 0.14f, $"At {w}x{h} PlayerCave drifted inward to viewportX={pViewX:F2}");
                    Assert.Greater(pViewX, 0.01f, $"At {w}x{h} PlayerCave clipped off left edge");
                    Assert.Greater(eViewX, 0.86f, $"At {w}x{h} EnemyCave drifted inward to viewportX={eViewX:F2}");
                    Assert.Less(eViewX, 0.99f, $"At {w}x{h} EnemyCave clipped off right edge");
                }
            } finally {
                if (openedTemp && gameScene.isLoaded && SceneManager.sceneCount > 1) {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }

        [Test]
        public void GameScene_CanvasesUseScaleWithScreenSize_SafeAreaFitterHandlesOrientationFlips_AndRepoClean() {
            Assert.IsFalse(Directory.Exists("Assets/Prefabs/Old"), "Legacy Assets/Prefabs/Old folder should be removed");
            Assert.IsFalse(Directory.Exists("Assets/ScriptableObjects/Old"), "Legacy Assets/ScriptableObjects/Old folder should be removed");
            Assert.IsFalse(File.Exists("Assets/Scenes/TestingScene.unity"), "Obsolete TestingScene.unity should be removed");
            Assert.IsFalse(File.Exists("Assets/Scenes/PhotoBooth.unity"), "Obsolete PhotoBooth.unity should be removed");
            Assert.IsFalse(File.Exists("Assets/Scripts/UI/UIClickSoundTrigger.cs"), "Unused UIClickSoundTrigger.cs should be removed");

            // Check no prefab under Prefabs/ or MinimalCharacters/Prefabs has missing scripts or rogue unit Canvases
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] {
                "Assets/Prefabs",
                "Assets/Layer Lab/2D Characters-MinimalCharacters/Prefabs"
            });
            foreach (string guid in prefabGuids) {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Failed loading prefab {path}");
                foreach (var mb in prefab.GetComponentsInChildren<MonoBehaviour>(true)) {
                    Assert.IsNotNull(mb, $"Missing script detected on prefab {path}");
                }
                if (!path.Contains("/UI/")) {
                    Assert.AreEqual(0, prefab.GetComponentsInChildren<Canvas>(true).Length,
                        $"Non-UI prefab {path} should not embed a Canvas");
                }
            }

            // Unit-test SafeAreaFitter notch + LandscapeLeft <-> LandscapeRight orientation flip calculation
            var go = new GameObject("TestSafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            try {
                var rt = go.GetComponent<RectTransform>();
                var fitter = go.GetComponent<SafeAreaFitter>();

                // Landscape Left: hardware notch on LEFT edge (x = 132), home indicator bottom (y = 64)
                fitter.ApplySafeArea(new Rect(132f, 64f, 2268f, 1016f), 2400, 1080, ScreenOrientation.LandscapeLeft);
                Assert.AreEqual(132f / 2400f, rt.anchorMin.x, 0.0001f);
                Assert.AreEqual(64f / 1080f, rt.anchorMin.y, 0.0001f);
                Assert.AreEqual(1f, rt.anchorMax.x, 0.0001f);
                Assert.AreEqual(1f, rt.anchorMax.y, 0.0001f);
                Assert.AreEqual(Vector2.zero, rt.offsetMin);
                Assert.AreEqual(Vector2.zero, rt.offsetMax);
                Assert.AreEqual(ScreenOrientation.LandscapeLeft, fitter.LastOrientation);

                // Flip to Landscape Right (identical 2400x1080 dimensions, notch now on RIGHT edge)
                fitter.ApplySafeArea(new Rect(0f, 64f, 2268f, 1016f), 2400, 1080, ScreenOrientation.LandscapeRight);
                Assert.AreEqual(0f, rt.anchorMin.x, 0.0001f);
                Assert.AreEqual(64f / 1080f, rt.anchorMin.y, 0.0001f);
                Assert.AreEqual(2268f / 2400f, rt.anchorMax.x, 0.0001f);
                Assert.AreEqual(1f, rt.anchorMax.y, 0.0001f);
                Assert.AreEqual(Vector2.zero, rt.offsetMin);
                Assert.AreEqual(Vector2.zero, rt.offsetMax);
                Assert.AreEqual(ScreenOrientation.LandscapeRight, fitter.LastOrientation);
            } finally {
                UnityEngine.Object.DestroyImmediate(go);
            }

            Scene gameScene = SceneManager.GetSceneByPath("Assets/Scenes/GameScene.unity");
            bool openedTemp = false;
            if (!gameScene.isLoaded) {
                gameScene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Additive);
                openedTemp = true;
            }

            try {
                var canvases = new List<Canvas>();
                var uiByName = new Dictionary<string, Transform>();
                QuitUI quitUI = null;

                foreach (GameObject root in gameScene.GetRootGameObjects()) {
                    canvases.AddRange(root.GetComponentsInChildren<Canvas>(true));
                    quitUI ??= root.GetComponentInChildren<QuitUI>(true);
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) {
                        uiByName[t.name] = t;
                    }
                }

                Assert.GreaterOrEqual(canvases.Count, 2, "Expected Static_Canvas and Dynamic_Canvas");
                foreach (Canvas canvas in canvases) {
                    var scaler = canvas.GetComponent<CanvasScaler>();
                    Assert.IsNotNull(scaler, $"Canvas {canvas.name} missing CanvasScaler");
                    Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode,
                        $"Canvas {canvas.name} must use ScaleWithScreenSize");
                    Assert.AreEqual(new Vector2(1920f, 1080f), scaler.referenceResolution,
                        $"Canvas {canvas.name} referenceResolution mismatch");
                    Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 0.001f);
                }

                Assert.IsNotNull(quitUI, "QuitUI controller must exist in GameScene");
                string[] safeProtectedUi = {
                    "MainMenuPanel", "UpgradeShopPanel", "BattleHUD", "DeploymentMenu",
                    "PausePanel", "VictoryPanel", "DefeatPanel", "EnergyPanel",
                    "AdBannerBar", "QuitPanel", "SimulatedAdCard"
                };
                foreach (string panelName in safeProtectedUi) {
                    Assert.IsTrue(uiByName.TryGetValue(panelName, out Transform panelTr), $"Missing UI panel '{panelName}'");
                    Assert.IsNotNull(panelTr.GetComponentInParent<SafeAreaFitter>(true),
                        $"UI panel '{panelName}' must reside inside a SafeAreaFitter container");
                }
            } finally {
                if (openedTemp && gameScene.isLoaded && SceneManager.sceneCount > 1) {
                    EditorSceneManager.CloseScene(gameScene, true);
                }
            }
        }
    }
}

