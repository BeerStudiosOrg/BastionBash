using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Pure, unit-testable campaign balance rules: enemy stat scaling per wave, star ratings,
/// star bonus gold and the pre-battle "scout report" counter recommendation.
/// Keeping these out of MonoBehaviours lets designers tune the curve in one place.
/// </summary>
public static class CampaignBalance {
    // Enemy units gain HP/damage as the campaign progresses so that upgraded troops stay challenged.
    // Wave 1 = 1.00x base, Wave 40 = ~1.55x HP / ~1.31x damage before localWavePressure.
    public const float EnemyHealthGrowthPerWave = 0.017f;
    public const float EnemyDamageGrowthPerWave = 0.010f;

    // 10-wave sawtooth pressure applied per chapter (index = localWave - 1).
    // Health takes full pressure; damage and spawn rate take softened half-swing.
    public static readonly float[] LocalWavePressure = {
        0.82f, // 1: Breather / Showcase
        0.88f, // 2: Steady Climb
        0.94f, // 3: Tactical Twist
        1.00f, // 4: Mid-Chapter Spike
        0.84f, // 5: Power Fantasy (Rest)
        0.96f, // 6: Re-Escalation
        1.00f, // 7: Endurance Push
        1.06f, // 8: Mini-Climax (Wall)
        0.90f, // 9: Calm Before the Storm
        1.08f  // 10: Boss Climax
    };

    public const float MinEffectiveSpawnInterval = 1.9f;
    public const float MaxEffectiveSpawnInterval = 6.0f;

    // Energy granted to the player for every enemy unit slain while the wave is active.
    public const float KillBountyEnergy = 2f;

    // Enemy Stronghold HP scaling: 700 + 100w (starting value per Fix Brief C2).
    public const int EnemyStrongholdBaseHp = 700;
    public const int EnemyStrongholdHpPerWave = 100;

    public static int GetEnemyStrongholdHp(int waveNumber) {
        return EnemyStrongholdBaseHp + Mathf.Max(1, waveNumber) * EnemyStrongholdHpPerWave;
    }

    // Gentle per-wave energy regen scaling so Chapters 2-4 support mixed-army deployment against dense combined-arms waves.
    // W1 = 1.00x (2.5/s), W10 = 1.38x, W20 = 1.80x, W30 = 2.22x, W40 = 2.64x (~6.60/s before star perk).
    public const float EnergyRegenGrowthPerWave = 0.036f;

    public static float GetWaveEnergyRegenMultiplier(int waveNumber) {
        return 1f + Mathf.Max(0, waveNumber - 1) * EnergyRegenGrowthPerWave;
    }

    // Star thresholds measured on remaining citadel HP + clear time vs per-wave par (Balance Pass 2).
    public const float ThreeStarHealthRatio = 0.80f;
    public const float TwoStarHealthRatio = 0.50f;
    public const float ThreeStarParMultiplier = 1.25f;
    public const float TwoStarParMultiplier = 1.60f;
    public const int MaxStars = 3;

    // Per-wave par seconds (index = waveNumber - 1), updated from Pass 3 Optimal bot median clear times.
    public static float[] WaveParSeconds = {
        30f, 32f, 36f, 61f, 30f, 36f, 58f, 55f, 58f, 54f,
        33f, 41f, 46f, 47f, 50f, 73f, 74f, 77f, 38f, 61f,
        49f, 37f, 46f, 39f, 46f, 54f, 72f, 84f, 45f, 65f,
        101f, 52f, 49f, 44f, 57f, 45f, 45f, 65f, 56f, 106f
    };

    public static float GetParSeconds(int waveNumber) {
        if (WaveParSeconds == null || WaveParSeconds.Length == 0) return 45f;
        int idx = Mathf.Clamp(waveNumber - 1, 0, WaveParSeconds.Length - 1);
        return Mathf.Max(5f, WaveParSeconds[idx]);
    }

    public static void SetParSeconds(int waveNumber, float seconds) {
        if (WaveParSeconds == null || waveNumber < 1 || waveNumber > WaveParSeconds.Length) return;
        WaveParSeconds[waveNumber - 1] = Mathf.Max(5f, seconds);
    }

    public static string FormatTime(float seconds) {
        int total = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return $"{total / 60}:{total % 60:00}";
    }

    public readonly struct BossShieldPhase {
        public readonly float thresholdRatio;
        public readonly DamageType breakType;
        public BossShieldPhase(float thresholdRatio, DamageType breakType) {
            this.thresholdRatio = thresholdRatio;
            this.breakType = breakType;
        }
    }

    public const float BossShieldHpFraction = 0.08f;
    public const float BossShieldSpeedMultiplier = 0.50f;
    public const float BossShieldAttackCooldownMultiplier = 1.50f;
    public const float BossShieldBreakStunSeconds = 1.50f;
    public const float BossShieldReminderInitialSeconds = 6.0f;
    public const float BossShieldReminderRepeatSeconds = 10.0f;
    public const float BossShieldBlockedFeedbackCooldown = 1.0f;
    public const float BossShieldStalemateGraceSeconds = 20.0f;
    public const float BossShieldStalemateCountdownSeconds = 10.0f;

    public static readonly BossShieldPhase[] SlimeQueenShields = {
        new BossShieldPhase(0.66f, DamageType.Piercing), // Blue
        new BossShieldPhase(0.33f, DamageType.Slashing)  // Red
    };
    public static readonly BossShieldPhase[] GoblinKingShields = {
        new BossShieldPhase(0.66f, DamageType.Blunt),    // Orange
        new BossShieldPhase(0.33f, DamageType.Slashing)  // Red
    };
    public static readonly BossShieldPhase[] NecromancerShields = {
        new BossShieldPhase(0.66f, DamageType.Slashing), // Red
        new BossShieldPhase(0.33f, DamageType.Blunt)     // Orange
    };
    public static readonly BossShieldPhase[] BoneTitanShields = {
        new BossShieldPhase(0.66f, DamageType.Piercing), // Blue
        new BossShieldPhase(0.33f, DamageType.Blunt)     // Orange
    };

    public static BossShieldPhase[] GetBossShieldPhases(int waveNumber) => waveNumber switch {
        10 => SlimeQueenShields,
        20 => GoblinKingShields,
        30 => NecromancerShields,
        40 => BoneTitanShields,
        _ => System.Array.Empty<BossShieldPhase>()
    };

    public static BossShieldPhase[] GetBossShieldPhasesForName(string bossName) {
        if (string.IsNullOrEmpty(bossName)) return System.Array.Empty<BossShieldPhase>();
        string lower = bossName.ToLowerInvariant();
        if (lower.Contains("slime")) return SlimeQueenShields;
        if (lower.Contains("goblin")) return GoblinKingShields;
        if (lower.Contains("necro")) return NecromancerShields;
        if (lower.Contains("titan") || lower.Contains("bone")) return BoneTitanShields;
        return System.Array.Empty<BossShieldPhase>();
    }

    public static string ShieldColorName(DamageType type) => type switch {
        DamageType.Blunt => "Orange",
        DamageType.Slashing => "Red",
        _ => "Blue"
    };

    public static string ShieldTypeFullName(DamageType type) => type switch {
        DamageType.Blunt => "Blunt",
        DamageType.Slashing => "Slash",
        _ => "Pierce"
    };

    public static string ShieldTypeArticle(DamageType type) => "a";

    public static string ShieldBadgeHexColor(DamageType type) => type switch {
        DamageType.Blunt => "#8A4100",
        DamageType.Slashing => "#8F1D17",
        _ => "#13486E"
    };

    public const string Wave10SacrificeScoutNote =
        "Destroy the enemy cave early to cancel remaining minions and summon the Boss immediately—or hold back to build your army first.";

    public static float GetLocalWavePressure(int waveNumber) {
        int clampedWave = Mathf.Max(1, waveNumber);
        int localIndex = (clampedWave - 1) % LocalWavePressure.Length;
        return LocalWavePressure[localIndex];
    }

    public static float GetSoftenedPressure(int waveNumber) {
        float p = GetLocalWavePressure(waveNumber);
        return 1f + 0.5f * (p - 1f);
    }

    public static float GetBaseSpawnInterval(int waveNumber) {
        return Mathf.Max(2.2f, 5.2f - Mathf.Max(1, waveNumber) * 0.065f);
    }

    public static float GetEffectiveSpawnInterval(int waveNumber) {
        float baseInterval = GetBaseSpawnInterval(waveNumber);
        if (waveNumber <= 1) return baseInterval;
        return Mathf.Clamp(baseInterval / GetSoftenedPressure(waveNumber), MinEffectiveSpawnInterval, MaxEffectiveSpawnInterval);
    }

    public static float GetEnemyHealthMultiplier(int waveNumber) {
        float baseGrowth = 1f + Mathf.Max(0, waveNumber - 1) * EnemyHealthGrowthPerWave;
        return baseGrowth * GetLocalWavePressure(waveNumber);
    }

    public static float GetEnemyDamageMultiplier(int waveNumber) {
        float baseGrowth = 1f + Mathf.Max(0, waveNumber - 1) * EnemyDamageGrowthPerWave;
        return baseGrowth * GetSoftenedPressure(waveNumber);
    }

    public static int CalculateStars(float citadelHealthRatio) {
        if (citadelHealthRatio >= ThreeStarHealthRatio) return 3;
        if (citadelHealthRatio >= TwoStarHealthRatio) return 2;
        return 1;
    }

    /// <summary>Balance Pass 2 star rule: HP AND clear time vs per-wave par.</summary>
    public static int CalculateStars(float citadelHealthRatio, float clearSeconds, int waveNumber) {
        float par = GetParSeconds(waveNumber);
        if (citadelHealthRatio >= ThreeStarHealthRatio && clearSeconds <= par * ThreeStarParMultiplier + 0.001f) return 3;
        if (citadelHealthRatio >= TwoStarHealthRatio && clearSeconds <= par * TwoStarParMultiplier + 0.001f) return 2;
        return 1;
    }

    /// <summary>Gold paid once for every star earned above the previous best on that wave.</summary>
    public static int GetStarBonusGold(int waveNumber, int newStarsEarned) {
        if (newStarsEarned <= 0) return 0;
        return newStarsEarned * (10 + waveNumber * 2);
    }

    public struct ScoutSummary {
        public int totalEnemies;
        public int unarmored;
        public int light;
        public int heavy;
        public DamageType recommendedDamage;
        public float recommendedMultiplier;
    }

    public static ScoutSummary Scout(WaveData wave) {
        var summary = new ScoutSummary { recommendedDamage = DamageType.Slashing, recommendedMultiplier = 1f };
        if (wave == null || wave.SpawnList == null) return summary;

        foreach (TroopSpawnData spawn in wave.SpawnList) {
            if (spawn.Data == null) continue;
            summary.totalEnemies++;
            switch (spawn.Data.ArmorType) {
                case ArmorType.Light: summary.light++; break;
                case ArmorType.Heavy: summary.heavy++; break;
                default: summary.unarmored++; break;
            }
        }

        if (summary.totalEnemies == 0) return summary;

        float best = float.MinValue;
        foreach (DamageType dt in new[] { DamageType.Blunt, DamageType.Slashing, DamageType.Piercing }) {
            float avg = (summary.unarmored * CombatCalculator.GetMultiplier(dt, ArmorType.Unarmored) +
                         summary.light * CombatCalculator.GetMultiplier(dt, ArmorType.Light) +
                         summary.heavy * CombatCalculator.GetMultiplier(dt, ArmorType.Heavy)) / summary.totalEnemies;
            if (avg > best + 0.0001f) {
                best = avg;
                summary.recommendedDamage = dt;
            }
        }
        summary.recommendedMultiplier = best;
        return summary;
    }

    public static string BuildScoutReport(WaveData wave, bool isBossWave) {
        return BuildScoutReport(wave, isBossWave, true);
    }

    public struct BossScoutInfo {
        public string bossName;
        public ArmorType armorType;
        public DamageType counterDamage;
    }

    public static bool TryGetBossScoutInfo(WaveData wave, out BossScoutInfo info) {
        info = default;
        if (wave == null || !wave.IsBossWave) return false;

        if (wave.BossPrefab != null && wave.BossPrefab.TryGetComponent(out IArmored armored)) {
            string name = wave.WaveNumber switch {
                10 => "Slime Queen",
                20 => "Goblin King",
                30 => "Necromancer",
                40 => "Bone Titan",
                _ => wave.BossPrefab.name
            };
            ArmorType armor = armored.Armor;
            info = new BossScoutInfo {
                bossName = name,
                armorType = armor,
                counterDamage = BestCounterForArmor(armor)
            };
            return true;
        }

        switch (wave.WaveNumber) {
            case 10:
                info = new BossScoutInfo { bossName = "Slime Queen", armorType = ArmorType.Light, counterDamage = DamageType.Piercing };
                return true;
            case 20:
                info = new BossScoutInfo { bossName = "Goblin King", armorType = ArmorType.Heavy, counterDamage = DamageType.Blunt };
                return true;
            case 30:
                info = new BossScoutInfo { bossName = "Necromancer", armorType = ArmorType.Unarmored, counterDamage = DamageType.Slashing };
                return true;
            case 40:
                info = new BossScoutInfo { bossName = "Bone Titan", armorType = ArmorType.Heavy, counterDamage = DamageType.Blunt };
                return true;
            default:
                return false;
        }
    }

    public static DamageType BestCounterForArmor(ArmorType armor) => armor switch {
        ArmorType.Heavy => DamageType.Blunt,
        ArmorType.Light => DamageType.Piercing,
        _ => DamageType.Slashing
    };

    public static string BuildScoutWellCaption(WaveData wave, bool isBossWave) {
        ScoutSummary s = Scout(wave);
        if (s.totalEnemies == 0) return "No enemy units sighted.";

        var parts = new List<string>(3);
        if (s.unarmored > 0) parts.Add($"{s.unarmored} No Armor");
        if (s.light > 0) parts.Add($"{s.light} Light Armor");
        if (s.heavy > 0) parts.Add($"{s.heavy} Heavy Armor");

        var sb = new StringBuilder(160);
        sb.Append("<color=#5E4533>ARMOR:</color> <color=#332117>")
          .Append(string.Join(" · ", parts))
          .Append("</color>");

        if (isBossWave && TryGetBossScoutInfo(wave, out BossScoutInfo bossInfo)) {
            sb.Append("\n<color=#A42820>BOSS:</color> <color=#332117>")
              .Append(bossInfo.bossName)
              .Append(" (</color><color=#5E4533>")
              .Append(ArmorTypeLabel(bossInfo.armorType))
              .Append(" → </color><color=")
              .Append(DamageTypeHexColorOnLight(bossInfo.counterDamage)).Append(">")
              .Append(DamageTypeLabel(bossInfo.counterDamage).ToUpperInvariant())
              .Append("</color><color=#332117>)</color>");
        }
        return sb.ToString();
    }

    public static string BuildScoutReport(WaveData wave, bool isBossWave, bool showCounter) {
        ScoutSummary s = Scout(wave);
        if (s.totalEnemies == 0) return "Scouts report: no enemy units sighted.";

        var parts = new List<string>(3);
        if (s.unarmored > 0) parts.Add($"{s.unarmored} No Armor");
        if (s.light > 0) parts.Add($"{s.light} Light Armor");
        if (s.heavy > 0) parts.Add($"{s.heavy} Heavy Armor");

        var sb = new StringBuilder(240);
        sb.Append("<color=#5E4533>SCOUTS:</color> <color=#332117>");
        sb.Append(s.totalEnemies).Append(" foes (").Append(string.Join(", ", parts)).Append(")</color>");
        if (isBossWave) sb.Append(" <color=#A42820>+ BOSS</color>");
        sb.Append("  •  <color=#5E4533>COUNTER:</color> ");
        sb.Append("<color=")
          .Append(DamageTypeHexColorOnLight(s.recommendedDamage)).Append(">")
          .Append(DamageTypeLabel(s.recommendedDamage).ToUpperInvariant())
          .Append("</color> <color=#332117>(")
          .Append(RecommendedTroopsFor(s.recommendedDamage))
          .Append(")</color>");

        if (isBossWave && TryGetBossScoutInfo(wave, out BossScoutInfo bossInfo)) {
            sb.Append("  •  <color=#A42820>")
              .Append(bossInfo.bossName)
              .Append("</color> <color=#5E4533>(")
              .Append(ArmorTypeLabel(bossInfo.armorType))
              .Append(" → </color><color=")
              .Append(DamageTypeHexColorOnLight(bossInfo.counterDamage)).Append(">")
              .Append(DamageTypeLabel(bossInfo.counterDamage).ToUpperInvariant())
              .Append("</color><color=#5E4533>)</color>");
        }

        if (isBossWave && wave != null && wave.WaveNumber == 10) {
            sb.Append("\n<color=#5E4533>").Append(Wave10SacrificeScoutNote).Append("</color>");
        }
        return sb.ToString();
    }

    public static string DamageTypeLabel(DamageType type) => type switch {
        DamageType.Blunt => "Blunt",
        DamageType.Slashing => "Slash",
        _ => "Pierce"
    };

    public static string ArmorTypeLabel(ArmorType type) => type switch {
        ArmorType.Light => "Light Armor",
        ArmorType.Heavy => "Heavy Armor",
        _ => "No Armor"
    };

    public static string DamageTypeHexColor(DamageType type) => type switch {
        DamageType.Blunt => "#FFB066",
        DamageType.Slashing => "#FF7A7A",
        _ => "#7FD8FF"
    };

    /// <summary>High-contrast ink colors for warm parchment cards (>=4.5:1).</summary>
    public static string DamageTypeHexColorOnLight(DamageType type) => type switch {
        DamageType.Blunt => "#8A4100",
        DamageType.Slashing => "#8F1D17",
        _ => "#13486E"
    };

    private static string RecommendedTroopsFor(DamageType type) => type switch {
        DamageType.Blunt => "Stone Shield, Stone Hammer",
        DamageType.Slashing => "Sword, Knife",
        _ => "Spear, Bow, Crossbow"
    };
}
