using System.Collections.Generic;

[System.Serializable]
public struct TroopUpgradeEntry {
    public string troopName;
    public int level;
}

[System.Serializable]
public class PlayerData {
    public int wavesCleared;
    public int selectedWave = 1;
    public int gold = 60;
    public bool removeAdsPurchased;
    public bool isAudioMuted;
    public bool hasAudioMixSettings;
    public float musicVolume = 1f;
    public float sfxVolume = 1f;
    public bool tutorialSeen;
    public bool bossShieldTutorialSeen;
    public List<string> unlockedTroopNames = new List<string>();
    public List<TroopUpgradeEntry> troopLevels = new List<TroopUpgradeEntry>();
    // Best star rating (0-3) per wave; index = waveNumber - 1.
    public List<int> waveStars = new List<int>();
    // Waves the player has lost at least once (unlocks counter hints on Wave Select).
    public List<int> lostWaves = new List<int>();
}
