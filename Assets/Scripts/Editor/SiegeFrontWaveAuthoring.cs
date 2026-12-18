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
        float baseInterval = Mathf.Max(2.2f, 5.2f - wave * 0.065f);
        float t = 1.5f;

        for (int i = 0; i < squadCount; i++) {
            string unitKey = PickChapterUnitKey(chapter, localWave, i, isBoss);
            list.Add(Entry(enemies, unitKey, t));

            // Add paired escort every few beats in later chapters for tactical composition checks
            if (wave >= 6 && i % 3 == 1 && !isBoss) {
                string supportKey = PickSupportUnitKey(chapter, localWave, i);
                if (!string.IsNullOrEmpty(supportKey)) {
                    list.Add(Entry(enemies, supportKey, t + 0.85f));
                }
            }

            t += baseInterval * (i % 2 == 0 ? 0.9f : 1.1f);
        }

        // Mini climax wave right before boss transition or fortress push
        if (!isBoss && localWave >= 5) {
            string anchorKey = chapter switch {
                0 => wave >= 8 ? "slime_king" : "stone_slime",
                1 => wave >= 17 ? "stone_slime" : "goblin_warrior",
                2 => wave >= 27 ? "slime_king" : "skull_warrior",
                _ => "slime_king"
            };
            list.Add(Entry(enemies, anchorKey, t + 1.0f));
        }

        return list;
    }

    private static string PickChapterUnitKey(int chapter, int localWave, int step, bool isBossWave) {
        switch (chapter) {
            case 0: // Ch.1 Slime Mire (Waves 1-10)
                if (isBossWave) return (step % 2 == 0) ? "slime" : "stone_slime";
                if (localWave <= 3) return (step % 3 == 2) ? "slime" : "goblin";
                if (localWave <= 6) return (step % 3) switch { 0 => "goblin", 1 => "slime", _ => "goblin_warrior" };
                return (step % 4) switch { 0 => "slime", 1 => "goblin_warrior", 2 => "stone_slime", _ => "goblin_archer" };

            case 1: // Ch.2 Goblin Stronghold (Waves 11-20)
                if (isBossWave) return (step % 3) switch { 0 => "goblin", 1 => "goblin_warrior", _ => "goblin_archer" };
                return (step % 4) switch {
                    0 => "goblin",
                    1 => localWave >= 4 ? "goblin_warrior" : "goblin",
                    2 => "goblin_archer",
                    _ => localWave >= 6 ? "stone_slime" : "goblin_warrior"
                };

            case 2: // Ch.3 Necropolis Crypt (Waves 21-30)
                if (isBossWave) return (step % 3) switch { 0 => "skull", 1 => "skull_warrior", _ => "skull_archer" };
                return (step % 5) switch {
                    0 => "skull",
                    1 => "skull_warrior",
                    2 => "skull_archer",
                    3 => localWave >= 4 ? "slime" : "skull",
                    _ => localWave >= 7 ? "slime_king" : "skull_warrior"
                };

            default: // Ch.4 Obsidian Citadel (Waves 31-40)
                if (isBossWave) {
                    return (step % 4) switch { 0 => "stone_slime", 1 => "skull_warrior", 2 => "goblin_archer", _ => "slime_king" };
                }
                return (step % 6) switch {
                    0 => "skull",
                    1 => "goblin_warrior",
                    2 => "skull_archer",
                    3 => "stone_slime",
                    4 => "skull_warrior",
                    _ => localWave >= 5 ? "slime_king" : "goblin_archer"
                };
        }
    }

    private static string PickSupportUnitKey(int chapter, int localWave, int step) {
        return chapter switch {
            0 => localWave >= 8 ? "goblin_archer" : "goblin",
            1 => step % 2 == 0 ? "goblin_archer" : "goblin",
            2 => step % 2 == 0 ? "skull_archer" : "skull",
            _ => step % 2 == 0 ? "goblin_archer" : "skull_archer"
        };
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

