using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SiegeFrontWaveAuthoring {
    public const string WaveFolder = "Assets/ScriptableObjects/WaveData";

    [MenuItem("Tools/SiegeFront/3. Generate All 40 Campaign Waves")]
    public static List<WaveData> GenerateAll40Waves() {
        Directory.CreateDirectory(WaveFolder);

        var enemyLookup = LoadEnemyTroopLookup();
        var bossLookup = new Dictionary<int, GameObject> {
            { 10, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab") },
            { 20, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Boss/GoblinKing.prefab") },
            { 30, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Boss/Necromancer.prefab") },
            { 40, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Boss/BoneTitan.prefab") }
        };

        var result = new List<WaveData>(40);

        for (int waveNum = 1; waveNum <= 40; waveNum++) {
            string assetPath = $"{WaveFolder}/Wave{waveNum}.asset";
            WaveData asset = AssetDatabase.LoadAssetAtPath<WaveData>(assetPath);
            bool isNew = asset == null;
            if (isNew) {
                asset = ScriptableObject.CreateInstance<WaveData>();
            }

            List<TroopSpawnData> spawns = waveNum == 1
                ? BuildWave1IntroSpawns(enemyLookup)
                : waveNum == 27
                    ? BuildWave27Spawns(enemyLookup)
                    : waveNum == 36
                        ? BuildWave36Spawns(enemyLookup)
                        : waveNum == 38
                            ? BuildWave38Spawns(enemyLookup)
                            : BuildTacticalWaveSpawns(waveNum, enemyLookup);

            bool isBossWave = waveNum % 10 == 0;
            bossLookup.TryGetValue(waveNum, out GameObject bossPrefab);

            var so = new SerializedObject(asset);
            so.FindProperty("waveNumber").intValue = waveNum;
            so.FindProperty("isBossWave").boolValue = isBossWave;
            so.FindProperty("bossPrefab").objectReferenceValue = isBossWave ? bossPrefab : null;

            SerializedProperty listProp = so.FindProperty("spawnList");
            listProp.ClearArray();
            for (int i = 0; i < spawns.Count; i++) {
                listProp.InsertArrayElementAtIndex(i);
                SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("Data").objectReferenceValue = spawns[i].Data;
                elem.FindPropertyRelative("spawnTime").floatValue = spawns[i].spawnTime;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);

            if (isNew) {
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            result.Add(asset);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        for (int i = 0; i < result.Count; i++) {
            string assetPath = $"{WaveFolder}/Wave{i + 1}.asset";
            result[i] = AssetDatabase.LoadAssetAtPath<WaveData>(assetPath);
        }

        Debug.Log($"[SiegeFrontWaveAuthoring] Generated/Updated all {result.Count} WaveData assets in {WaveFolder}");
        return result;
    }

    private static List<TroopSpawnData> BuildWave1IntroSpawns(Dictionary<string, TroopData> enemies) {
        // Gentle tutorial pacing playable immediately with Man_Sword starter
        return new List<TroopSpawnData> {
            Entry(enemies, "goblin", 1.5f),
            Entry(enemies, "goblin", 6.5f),
            Entry(enemies, "goblin", 11.5f),
            Entry(enemies, "slime", 16.0f),
            Entry(enemies, "goblin", 22.0f)
        };
    }

    private static List<TroopSpawnData> BuildTacticalWaveSpawns(int wave, Dictionary<string, TroopData> enemies) {
        var list = new List<TroopSpawnData>();
        int chapter = (wave - 1) / 10; // 0: Slime, 1: Goblin, 2: Undead, 3: Citadel
        int localWave = ((wave - 1) % 10) + 1;
        bool isBoss = (wave % 10 == 0);

        int squadCount = isBoss ? 5 + chapter : Mathf.Clamp(3 + (wave / 4), 4, 14);
        float baseInterval = CampaignBalance.GetBaseSpawnInterval(wave);
        bool isCombinedArms = IsCombinedArmsWave(wave);
        float t = 1.5f;

        for (int i = 0; i < squadCount; i++) {
            string unitKey = PickLeadUnitKey(wave, chapter, localWave, i, squadCount, isBoss);
            // Fix Brief C3: In all Chapter 4 non-boss waves, no Heavy unit spawns before t = 10s.
            if (wave >= 31 && wave <= 39 && t < 10f && IsHeavyEnemyKey(unitKey)) {
                unitKey = PickCh4LightOpener(wave, i);
            }
            list.Add(Entry(enemies, unitKey, t));

            // Starting at Wave 6, every third squad (and ALL squads in Combined Arms waves) spawns a paired escort 0.85s later.
            if (!isBoss && wave >= 6 && (isCombinedArms || i % 3 == 1)) {
                string supportKey = PickSupportUnitKey(wave, chapter, localWave, i);
                if (wave >= 31 && wave <= 39 && (t + 0.85f) < 10f && IsHeavyEnemyKey(supportKey)) {
                    supportKey = "goblin_archer";
                }
                if (!string.IsNullOrEmpty(supportKey)) {
                    list.Add(Entry(enemies, supportKey, t + 0.85f));
                }
            }

            t += baseInterval * (i % 2 == 0 ? 0.9f : 1.1f);
        }

        return list;
    }

    private static bool IsHeavyEnemyKey(string unitKey) {
        return unitKey == "stone_slime" || unitKey == "slime_king";
    }

    private static string PickCh4LightOpener(int wave, int step) {
        return wave switch {
            34 => step % 2 == 0 ? "goblin_archer" : "skull_archer",
            39 => step % 2 == 0 ? "skull_warrior" : "goblin_archer",
            _ => step % 2 == 0 ? "skull_warrior" : "goblin_warrior"
        };
    }

    private static List<TroopSpawnData> BuildWave27Spawns(Dictionary<string, TroopData> enemies) {
        // Balanced Combined Arms (7 Skull Warriors + 6 Skull Archers = 13 units over 32s; avoids the old 18-unit DPS wall before W28 StoneHammer).
        return new List<TroopSpawnData> {
            Entry(enemies, "skull_warrior", 1.50f),
            Entry(enemies, "skull_archer",  2.60f),
            Entry(enemies, "skull_warrior", 6.20f),
            Entry(enemies, "skull_archer",  7.30f),
            Entry(enemies, "skull_warrior", 10.90f),
            Entry(enemies, "skull_archer",  12.00f),
            Entry(enemies, "skull_warrior", 15.80f),
            Entry(enemies, "skull_archer",  17.00f),
            Entry(enemies, "skull_warrior", 20.80f),
            Entry(enemies, "skull_archer",  22.00f),
            Entry(enemies, "skull_warrior", 26.00f),
            Entry(enemies, "skull_archer",  27.20f),
            Entry(enemies, "skull_warrior", 31.20f)
        };
    }

    private static List<TroopSpawnData> BuildWave36Spawns(Dictionary<string, TroopData> enemies) {
        // Fix Brief C3: 1 Slime King, 2 Stone Slimes, 6 Goblin Warriors, 6 Goblin Archers, 6 Skull Archers (base HP = 2,340).
        // No Heavy unit before t = 10s; Slime King spawns after 40% of the schedule; paced over 44s to prevent an unbreakable 12-archer stack.
        return new List<TroopSpawnData> {
            Entry(enemies, "goblin_warrior", 1.50f),
            Entry(enemies, "goblin_archer",  2.80f),
            Entry(enemies, "goblin_warrior", 5.20f),
            Entry(enemies, "skull_archer",   6.50f),
            Entry(enemies, "goblin_warrior", 8.80f),
            Entry(enemies, "goblin_archer",  10.10f),
            Entry(enemies, "goblin_warrior", 12.20f),
            Entry(enemies, "stone_slime",    13.80f),
            Entry(enemies, "skull_archer",   15.20f),
            Entry(enemies, "goblin_archer",  17.40f),
            Entry(enemies, "goblin_warrior", 19.60f),
            Entry(enemies, "skull_archer",   21.00f),
            Entry(enemies, "slime_king",     23.00f), // ~52% of 44s schedule (> 40%)
            Entry(enemies, "goblin_archer",  24.80f),
            Entry(enemies, "skull_archer",   26.80f),
            Entry(enemies, "goblin_warrior", 29.20f),
            Entry(enemies, "goblin_archer",  31.20f),
            Entry(enemies, "stone_slime",    33.60f),
            Entry(enemies, "skull_archer",   35.80f),
            Entry(enemies, "goblin_archer",  39.60f),
            Entry(enemies, "skull_archer",   43.80f)
        };
    }

    private static List<TroopSpawnData> BuildWave38Spawns(Dictionary<string, TroopData> enemies) {
        // Fix Brief C3: 2 Slime Kings, 3 Stone Slimes, 8 Skull Warriors, 6 Goblin Archers (base HP = 3,040).
        // No Heavy unit before t = 10s; Slime Kings spaced >= 15s apart (t=13.5s and t=29.5s -> 16.0s gap).
        return new List<TroopSpawnData> {
            Entry(enemies, "skull_warrior",  1.50f),
            Entry(enemies, "goblin_archer",  2.35f),
            Entry(enemies, "skull_warrior",  4.20f),
            Entry(enemies, "goblin_archer",  5.05f),
            Entry(enemies, "skull_warrior",  7.00f),
            Entry(enemies, "skull_warrior",  9.20f),
            Entry(enemies, "stone_slime",    11.00f),
            Entry(enemies, "goblin_archer",  11.85f),
            Entry(enemies, "slime_king",     13.50f), // King #1 (>= 10s)
            Entry(enemies, "skull_warrior",  16.20f),
            Entry(enemies, "goblin_archer",  17.05f),
            Entry(enemies, "stone_slime",    19.80f),
            Entry(enemies, "skull_warrior",  22.40f),
            Entry(enemies, "goblin_archer",  23.25f),
            Entry(enemies, "stone_slime",    26.00f),
            Entry(enemies, "skull_warrior",  28.10f),
            Entry(enemies, "slime_king",     29.50f), // King #2 (16.0s after King #1)
            Entry(enemies, "goblin_archer",  30.35f),
            Entry(enemies, "skull_warrior",  33.20f)
        };
    }

    private static bool IsCombinedArmsWave(int wave) {
        return wave == 6 || wave == 14 || wave == 17 || wave == 27 || wave == 32 || wave == 36 || wave == 37;
    }

    private static string PickLeadUnitKey(int wave, int chapter, int localWave, int step, int squadCount, bool isBossWave) {
        switch (wave) {
            // Chapter 1: Slime Mire (Waves 1-10)
            case 2: return step % 2 == 0 ? "goblin" : "slime";                               // Balanced: basic Slimes & Goblins
            case 3: return step == squadCount - 2 ? "slime" : "goblin";                      // Swarm Rush: mostly Goblins, few Slimes
            case 4: return step % 2 == 0 ? "goblin" : "slime";                               // Balanced Spike: faster Goblin + Slime
            case 5: return "goblin";                                                         // Swarm Rush Rest: soft Goblin pack
            case 6: return "goblin";                                                         // Combined Arms: Goblins + Goblin Archers
            case 7: return step % 2 == 0 ? "slime" : "goblin_archer";                        // Ranged Line: Slime screens + Goblin Archers
            case 8:                                                                          // Anchor Push: Stone Slime + Slime King anchor
                if (step == squadCount - 1) return "slime_king";
                return step % 2 == 1 ? "stone_slime" : "slime";
            case 9: return (step % 2 == 1) ? "stone_slime" : "slime";                        // Calm: Slime & Stone Slime preview
            case 10: return (step % 2 == 0) ? "slime" : "stone_slime";                       // Boss Siege: Slimes + Stone Slime

            // Chapter 2: Goblin Stronghold (Waves 11-20)
            case 11: return "goblin";                                                        // Breather: basic Goblins
            case 12: return (step % 3 == 2) ? "goblin_archer" : "goblin";                    // Climb: Goblins + Goblin Archers
            case 13: return (step % 3 == 0) ? "goblin" : "goblin_archer";                    // Ranged Line: heavy Goblin Archer volleys
            case 14: return "goblin_warrior";                                                // Combined Arms: Warriors + Archer escorts
            case 15: return (step % 3 == 2) ? "goblin" : "goblin_warrior";                   // Rest (Spear showcase): Warriors + Goblin packs
            case 16: return "goblin_warrior";                                                // Armored Phalanx: Goblin Warriors leading
            case 17: return "goblin_warrior";                                                // Combined Arms: rapid Warrior + Archer trains
            case 18: return (step % 3 == 2) ? "goblin_archer" : "goblin_warrior";            // Anchor Push: Warrior walls + dual Archers
            case 19: return (step % 3) switch { 0 => "goblin", 1 => "goblin_warrior", _ => "goblin_archer" }; // Calm rehearsal
            case 20: return (step % 3) switch { 0 => "goblin", 1 => "goblin_warrior", _ => "goblin_archer" }; // Boss Siege

            // Chapter 3: Necropolis Crypt (Waves 21-30)
            case 21: return "skull";                                                         // Breather: basic Skulls
            case 22: return (step % 3 == 2) ? "skull_archer" : "skull";                      // Climb: Skulls + Skull Archers
            case 23: return "skull";                                                         // Swarm Rush: relentless basic Skull tide
            case 24: return (step % 3 == 0) ? "skull" : "skull_archer";                      // Ranged Line: Skull screens + Skull Archers
            case 25: return (step % 2 == 0) ? "skull_warrior" : "skull_archer";              // Rest (Crossbow showcase): Archers + Warriors
            case 26: return "skull_warrior";                                                 // Armored Phalanx: Skull Warriors pushing
            case 27: return "skull_warrior";                                                 // Combined Arms: Skull Warrior + Archer escorts
            case 28:                                                                         // Anchor Push: Skull Warriors + 2 Stone Slimes
                if (step == 3 || step == 8) return "stone_slime";
                return "skull_warrior";
            case 29: return (step % 3) switch { 0 => "skull", 1 => "skull_warrior", _ => "skull_archer" }; // Calm rehearsal
            case 30: return (step % 3) switch { 0 => "skull", 1 => "skull_warrior", _ => "skull_archer" }; // Boss Siege

            // Chapter 4: Obsidian Citadel (Waves 31-40)
            case 31: return (step % 3) switch { 0 => "slime", 1 => "goblin", _ => "skull" }; // Breather: mixed basic Slime/Goblin/Skull
            case 32: return "goblin_warrior";                                                // Combined Arms: Goblin Warriors + Skull Archers
            case 33: return (step % 2 == 0) ? "stone_slime" : "skull_warrior";               // Armored Phalanx: Stone Slime + Skull Warrior wall
            case 34: return (step % 3) switch { 0 => "stone_slime", 1 => "goblin_archer", _ => "skull_archer" }; // Ranged Line
            case 35: return (step % 2 == 0) ? "goblin" : "skull";                            // Swarm Rush Rest: Goblin + Skull swarm
            case 36: return (step % 3) switch { 0 => "slime_king", 1 => "stone_slime", _ => "skull_warrior" }; // Combined Arms
            case 37: return (step % 4) switch { 0 => "skull", 1 => "goblin_warrior", 2 => "stone_slime", _ => "skull_warrior" }; // Combined Arms
            case 38: return (step % 3) switch { 0 => "slime_king", 1 => "stone_slime", _ => "skull_warrior" }; // Anchor Push gauntlet
            case 39: return (step % 4) switch { 0 => "stone_slime", 1 => "skull_warrior", 2 => "goblin_archer", _ => "slime_king" }; // Calm rehearsal
            case 40: return (step % 4) switch { 0 => "stone_slime", 1 => "skull_warrior", 2 => "goblin_archer", _ => "slime_king" }; // Final Boss Siege
            default:
                return "goblin";
        }
    }

    private static string PickSupportUnitKey(int wave, int chapter, int localWave, int step) {
        switch (wave) {
            case 6:
            case 7:
            case 12:
            case 13:
            case 14:
            case 16:
            case 17:
            case 18:
            case 19:
                return "goblin_archer";
            case 8:
                return "stone_slime";
            case 9:
                return "slime";
            case 11:
                return "goblin";
            case 15:
                return "goblin_warrior";
            case 21:
            case 23:
                return "skull";
            case 22:
            case 24:
            case 25:
            case 26:
            case 27:
            case 28:
            case 29:
                return "skull_archer";
            case 31:
                return "skull";
            case 32:
                return "skull_archer";
            case 33:
                return step % 2 == 0 ? "stone_slime" : "skull_warrior";
            case 34:
                return step % 2 == 0 ? "goblin_archer" : "skull_archer";
            case 35:
                return step % 2 == 0 ? "skull" : "goblin";
            default:
                return step % 2 == 0 ? "goblin_archer" : "skull_archer";
        }
    }

    private static TroopSpawnData Entry(Dictionary<string, TroopData> lookup, string name, float spawnTime) {
        if (!lookup.TryGetValue(name, out TroopData data) || data == null) {
            Debug.LogWarning($"[SiegeFrontWaveAuthoring] Missing TroopData '{name}'");
        }
        return new TroopSpawnData {
            Data = data,
            spawnTime = Mathf.Round(spawnTime * 100f) / 100f
        };
    }

    private static Dictionary<string, TroopData> LoadEnemyTroopLookup() {
        var dict = new Dictionary<string, TroopData>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/EnemyTroops" });
        foreach (string g in guids) {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("/Boss/")) continue;
            TroopData td = AssetDatabase.LoadAssetAtPath<TroopData>(p);
            if (td != null) {
                dict[Path.GetFileNameWithoutExtension(p)] = td;
                dict[td.TroopName] = td;
            }
        }
        return dict;
    }
}

