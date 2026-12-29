using MyLib.Events;
using UnityEngine;

[System.Serializable]
public struct TroopPoolMapping {
    public TroopData data;
    public TroopPool pool;
}

public struct SpawnTroopEvent : IEvent {
    public TroopData Data;
}

public struct UnitSpawnedEvent : IEvent {
    public Faction faction;
    public Vector3 worldPosition;
    public bool isBoss;
    public TroopBrain troop;
}

public struct UnitDiedEvent : IEvent {
    public Faction faction;
    public Vector3 worldPosition;
    public bool isBoss;
    public string unitName;
}

public struct UnitAttackedEvent : IEvent {
    public Faction attackerFaction;
    public DamageType damageType;
    public Vector3 worldPosition;
    public Vector3 targetPosition;
    public bool isRanged;
    public bool isBoss;
    public string unitName;
}

public struct UnitDamagedEvent : IEvent {
    public Faction targetFaction;
    public Vector3 worldPosition;
    public int damage;
    public float multiplier;
    public DamageType damageType;
    public bool isCave;
    public bool isStrongholdTarget => isCave;
    public bool isBlockedByShield;
    public SpriteHitFlash targetHitFlash;
}

public struct BossShieldChangedEvent : IEvent {
    public bool active;
    public DamageType requiredType;
    public int currentHp;
    public int maxHp;
    public bool justActivated;
    public bool justBroken;
    public int waveNumber;
    public string bossName;
    public Vector3 worldPosition;
}

public struct BossShieldReminderEvent : IEvent {
    public DamageType requiredType;
}

public struct BossShieldHitBlockedEvent : IEvent {
    public Vector3 worldPosition;
    public DamageType requiredType;
}

public struct BossShieldCountdownEvent : IEvent {
    public bool active;
    public int secondsRemaining;
    public DamageType requiredType;
}

public struct BossShieldStalemateDefeatEvent : IEvent {
    public DamageType requiredType;
    public string bossName;
}

public struct SpecialAbilityTriggeredEvent : IEvent {
    public string abilityKey;
    public Vector3 worldPosition;
    public float radius;
    public bool shakeCamera;
    public float duration;
    public bool audioOnly;
}

public struct CitadelHealthThresholdEvent : IEvent {
    public int thresholdPercent; // 50 or 20
}

public struct EnergyDeniedEvent : IEvent { }

public struct StarAwardedEvent : IEvent {
    public int starIndex; // 0, 1, 2
}

public struct UnlockFanfareEvent : IEvent { }

public struct UpgradePurchasedEvent : IEvent { }

public struct GoldAwardedEvent : IEvent {
    public int amount;
}

public struct WaveStartedEvent : IEvent {
    public int waveNumber;
    public bool isBossWave;
    public int chapterIndex;
    public string waveTitle;
}

public struct BossSpawnedEvent : IEvent {
    public string bossName;
    public UnitHealth health;
}

public struct CampaignUpdatedEvent : IEvent {
    public int gold;
    public int wavesCleared;
    public string unlockedTroopName;
}

public struct EnergyWholeChangedEvent : IEvent {
    public int currentWholeEnergy;
    public int maxEnergy;
}

public struct UIClickEvent : IEvent { }

public struct WaveObjectiveClearedEvent : IEvent {
    public int waveNumber;
}

/// <summary>Raised when the enemy cave is reduced to 0 HP during a boss wave: the boss is summoned early instead of the wave ending.</summary>
public struct EnemyCaveBreachedEvent : IEvent {
    public CaveBase cave;
}

/// <summary>Raised when a wave starts so the battlefield backdrop can re-tint for the current chapter.</summary>
public struct ChapterThemeChangedEvent : IEvent {
    public int chapterIndex;
}
