using System.Collections.Generic;
using UnityEngine;

public readonly struct StarMilestonePerk {
    public readonly int requiredStars;
    public readonly string shortLabel;
    public readonly string description;

    public StarMilestonePerk(int requiredStars, string shortLabel, string description) {
        this.requiredStars = requiredStars;
        this.shortLabel = shortLabel;
        this.description = description;
    }
}

/// <summary>
/// Pure, unit-testable definitions and passive modifier calculations for the 5 Star Milestone Perks.
/// Perks derive directly from total earned Stars so existing saves automatically receive every perk they qualify for.
/// </summary>
public static class StarMilestoneManager {
    public const int GoldPerkStars = 15;
    public const int EnergyRegenPerkStars = 35;
    public const int MaxEnergyPerkStars = 60;
    public const int CitadelHpPerkStars = 85;
    public const int StartingEnergyPerkStars = 105;

    public const float GoldPerkMultiplier = 1.10f;
    public const float EnergyRegenPerkMultiplier = 1.10f;
    public const int MaxEnergyPerkBonus = 20;
    public const float CitadelHpPerkMultiplier = 1.15f;
    public const float StartingEnergyPerkBonus = 15f;

    public static readonly StarMilestonePerk[] Perks = {
        new StarMilestonePerk(GoldPerkStars, "+10% Wave Gold", "Boosts Victory gold payout (base, first-clear & star bonus)"),
        new StarMilestonePerk(EnergyRegenPerkStars, "+10% Energy Recharge", "Faster Energy recharge rate during combat"),
        new StarMilestonePerk(MaxEnergyPerkStars, "+20 Max Energy", "Raises Energy cap from 100 to 120"),
        new StarMilestonePerk(CitadelHpPerkStars, "+15% Citadel Max HP", "Strengthens Your Citadel in every wave"),
        new StarMilestonePerk(StartingEnergyPerkStars, "+15 Starting Energy", "Extra Energy ready at the start of every wave")
    };

    public static float GetGoldMultiplier(int totalStars) =>
        totalStars >= GoldPerkStars ? GoldPerkMultiplier : 1f;

    public static float GetEnergyRegenMultiplier(int totalStars) =>
        totalStars >= EnergyRegenPerkStars ? EnergyRegenPerkMultiplier : 1f;

    public static int GetMaxEnergyBonus(int totalStars) =>
        totalStars >= MaxEnergyPerkStars ? MaxEnergyPerkBonus : 0;

    public static float GetCitadelHpMultiplier(int totalStars) =>
        totalStars >= CitadelHpPerkStars ? CitadelHpPerkMultiplier : 1f;

    public static float GetStartingEnergyBonus(int totalStars) =>
        totalStars >= StartingEnergyPerkStars ? StartingEnergyPerkBonus : 0f;

    public static bool TryGetNextPerk(int totalStars, out StarMilestonePerk nextPerk) {
        for (int i = 0; i < Perks.Length; i++) {
            if (totalStars < Perks[i].requiredStars) {
                nextPerk = Perks[i];
                return true;
            }
        }
        nextPerk = default;
        return false;
    }

    public static List<StarMilestonePerk> GetNewlyUnlockedPerks(int previousTotalStars, int newTotalStars) {
        var unlocked = new List<StarMilestonePerk>();
        if (newTotalStars <= previousTotalStars) return unlocked;

        for (int i = 0; i < Perks.Length; i++) {
            int threshold = Perks[i].requiredStars;
            if (previousTotalStars < threshold && newTotalStars >= threshold) {
                unlocked.Add(Perks[i]);
            }
        }
        return unlocked;
    }
}
