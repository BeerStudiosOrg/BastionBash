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
    // Wave 1 = 1.00x, Wave 40 = ~1.70x HP / ~1.43x damage (player Lv.8 troops are 1.84x).
    public const float EnemyHealthGrowthPerWave = 0.018f;
    public const float EnemyDamageGrowthPerWave = 0.011f;

    // Energy granted to the player for every enemy unit slain while the wave is active.
    public const float KillBountyEnergy = 2f;

    // Star thresholds measured on remaining citadel HP when the wave is won.
    public const float ThreeStarHealthRatio = 0.70f;
    public const float TwoStarHealthRatio = 0.35f;
    public const int MaxStars = 3;

    public static float GetEnemyHealthMultiplier(int waveNumber) {
        return 1f + Mathf.Max(0, waveNumber - 1) * EnemyHealthGrowthPerWave;
    }

    public static float GetEnemyDamageMultiplier(int waveNumber) {
        return 1f + Mathf.Max(0, waveNumber - 1) * EnemyDamageGrowthPerWave;
    }

    public static int CalculateStars(float citadelHealthRatio) {
        if (citadelHealthRatio >= ThreeStarHealthRatio) return 3;
        if (citadelHealthRatio >= TwoStarHealthRatio) return 2;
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

    public static string BuildScoutReport(WaveData wave, bool isBossWave, bool showCounter) {
        ScoutSummary s = Scout(wave);
        if (s.totalEnemies == 0) return "Scouts report: no enemy units sighted.";

        var parts = new List<string>(3);
        if (s.unarmored > 0) parts.Add($"{s.unarmored} No Armor");
        if (s.light > 0) parts.Add($"{s.light} Light Armor");
        if (s.heavy > 0) parts.Add($"{s.heavy} Heavy Armor");

        var sb = new StringBuilder(160);
        sb.Append("<color=#5E4533>SCOUTS:</color> <color=#332117>");
        sb.Append(s.totalEnemies).Append(" foes (").Append(string.Join(", ", parts)).Append(")</color>");
        if (isBossWave) sb.Append(" <color=#A42820>+ BOSS</color>");
        sb.Append("  •  <color=#5E4533>COUNTER:</color> ");
        if (showCounter) {
            sb.Append("<color=")
              .Append(DamageTypeHexColorOnLight(s.recommendedDamage)).Append(">")
              .Append(DamageTypeLabel(s.recommendedDamage).ToUpperInvariant())
              .Append("</color> <color=#332117>(")
              .Append(RecommendedTroopsFor(s.recommendedDamage))
              .Append(")</color>");
        } else {
            sb.Append("<color=#7A6654>??? (Lose or clear once)</color>");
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

    /// <summary>High-contrast ink colors for warm parchment cards.</summary>
    public static string DamageTypeHexColorOnLight(DamageType type) => type switch {
        DamageType.Blunt => "#A8550A",
        DamageType.Slashing => "#AE2A22",
        _ => "#1D608C"
    };

    private static string RecommendedTroopsFor(DamageType type) => type switch {
        DamageType.Blunt => "Stone Shield, Stone Hammer",
        DamageType.Slashing => "Sword, Knife",
        _ => "Spear, Bow, Crossbow"
    };
}
