using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public static class SaveManager {
    private const string FILE_NAME = "save.json";
    private static readonly object QueueLock = new object();
    private static readonly SemaphoreSlim WriteSemaphore = new SemaphoreSlim(1, 1);
    private static Task lastWriteTask = Task.CompletedTask;
    private static string customFilePathOverride;

    public static string FilePath => !string.IsNullOrEmpty(customFilePathOverride)
        ? customFilePathOverride
        : Path.Combine(Application.persistentDataPath, FILE_NAME);

    public static void SetCustomPathForTesting(string path) {
        FlushPendingSaves();
        customFilePathOverride = path;
    }

    public static void FlushPendingSaves() {
        Task pending;
        lock (QueueLock) {
            pending = lastWriteTask;
        }
        try {
            pending?.GetAwaiter().GetResult();
        } catch (Exception ex) {
            Debug.LogWarning($"[SaveManager] Flush warning: {ex.Message}");
        }
    }

    public static PlayerData CreateDefaultData() {
        return new PlayerData {
            wavesCleared = 0,
            selectedWave = 1,
            gold = 60,
            removeAdsPurchased = false,
            isAudioMuted = false,
            hasAudioMixSettings = true,
            musicVolume = 1f,
            sfxVolume = 1f,
            unlockedTroopNames = new List<string> { "Man_Sword" },
            troopLevels = new List<TroopUpgradeEntry> {
                new TroopUpgradeEntry { troopName = "Man_Sword", level = 1 }
            },
            waveStars = new List<int>(),
            lostWaves = new List<int>()
        };
    }

    public static void Save(PlayerData data) {
        if (data == null) return;
        FlushPendingSaves();
        string targetPath = FilePath;
        string jsonData = JsonUtility.ToJson(data, true);
        WriteFileSerialized(targetPath, jsonData);
    }

    public static void SaveAsync(PlayerData data) {
        if (data == null) return;
        string targetPath = FilePath;
        string jsonData = JsonUtility.ToJson(data, true);

        lock (QueueLock) {
            lastWriteTask = lastWriteTask.ContinueWith(
                _ => WriteFileSerialized(targetPath, jsonData),
                TaskScheduler.Default
            );
        }
    }

    private static void WriteFileSerialized(string targetPath, string jsonData) {
        WriteSemaphore.Wait();
        try {
            string directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) {
                Directory.CreateDirectory(directory);
            }
            File.WriteAllText(targetPath, jsonData);
        } catch (Exception ex) {
            Debug.LogWarning($"[SaveManager] Failed to save profile: {ex.Message}");
        } finally {
            WriteSemaphore.Release();
        }
    }

    public static PlayerData Load() {
        FlushPendingSaves();
        try {
            if (File.Exists(FilePath)) {
                string loadedData = File.ReadAllText(FilePath);
                if (!string.IsNullOrWhiteSpace(loadedData)) {
                    PlayerData playerData = JsonUtility.FromJson<PlayerData>(loadedData);
                    if (playerData != null) {
                        EnsureDataIntegrity(playerData);
                        return playerData;
                    }
                }
            }
        } catch (Exception ex) {
            Debug.LogWarning($"[SaveManager] Corrupt or unreadable save file, restoring defaults: {ex.Message}");
        }

        PlayerData data = CreateDefaultData();
        Save(data);
        return data;
    }

    private static void EnsureDataIntegrity(PlayerData data) {
        if (data.unlockedTroopNames == null) {
            data.unlockedTroopNames = new List<string>();
        }
        if (!data.unlockedTroopNames.Contains("Man_Sword")) {
            data.unlockedTroopNames.Insert(0, "Man_Sword");
        }
        if (data.troopLevels == null) {
            data.troopLevels = new List<TroopUpgradeEntry>();
        }
        if (data.waveStars == null) {
            data.waveStars = new List<int>();
        }
        if (data.lostWaves == null) {
            data.lostWaves = new List<int>();
        }
        for (int i = 0; i < data.waveStars.Count; i++) {
            data.waveStars[i] = Mathf.Clamp(data.waveStars[i], 0, 3);
        }
        if (data.selectedWave < 1) {
            data.selectedWave = Mathf.Clamp(data.wavesCleared + 1, 1, 40);
        }
        if (!data.hasAudioMixSettings) {
            data.hasAudioMixSettings = true;
            data.musicVolume = 1f;
            data.sfxVolume = 1f;
        } else {
            data.musicVolume = Mathf.Clamp01(data.musicVolume);
            data.sfxVolume = Mathf.Clamp01(data.sfxVolume);
        }
        if (data.gold < 0) data.gold = 0;
    }
}
