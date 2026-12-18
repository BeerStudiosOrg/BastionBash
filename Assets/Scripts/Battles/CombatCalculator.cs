using UnityEngine;

public static class CombatCalculator {
    // 2D Array mapping DamageType against ArmorType
    // Rows = DamageType (Blunt = 0, Slashing = 1, Piercing = 2)
    // Cols = ArmorType (Unarmored = 0, Light = 1, Heavy = 2)
    private static readonly float[,] damageMatrix = new float[,] {
        // Unarmored, Light, Heavy
        { 1.0f, 0.75f, 1.5f },  // Blunt: Crushes Heavy, weak to Light (they dodge)
        { 1.5f, 1.0f,  0.5f },  // Slashing: Shreds Unarmored, stopped by Heavy
        { 0.8f, 1.25f, 1.0f }   // Piercing: Pierces Light, bad against Unarmored (overpenetration)
    };

    public static float GetMultiplier(DamageType dType, ArmorType aType) {
        return damageMatrix[(int)dType, (int)aType];
    }

    public static int CalculateDamage(int incomingDamage, DamageType dType, ArmorType aType) {
        float multiplier = damageMatrix[(int)dType, (int)aType];

        // Calculate and ensure we always do at least 1 damage on a hit
        int finalDamage = Mathf.RoundToInt(incomingDamage * multiplier);
        return Mathf.Max(1, finalDamage);
    }

    public static int CalculateDamage(int incomingDamage, DamageType dType, ArmorType aType, out float multiplier) {
        multiplier = damageMatrix[(int)dType, (int)aType];
        int finalDamage = Mathf.RoundToInt(incomingDamage * multiplier);
        return Mathf.Max(1, finalDamage);
    }
}
