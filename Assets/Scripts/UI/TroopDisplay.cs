using System.Text;

/// <summary>Shared presentation helpers so every screen names and describes troops consistently.</summary>
public static class TroopDisplay {
    /// <summary>"Man_StoneShield" -> "Stone Shield", "goblin_archer" -> "Goblin Archer".</summary>
    public static string FormatName(string rawName) {
        if (string.IsNullOrEmpty(rawName)) return "Troop";
        string trimmed = rawName.StartsWith("Man_") ? rawName.Substring(4) : rawName;
        var sb = new StringBuilder(trimmed.Length + 4);
        bool capitalizeNext = true;
        for (int i = 0; i < trimmed.Length; i++) {
            char c = trimmed[i];
            if (c == '_') {
                if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
                capitalizeNext = true;
                continue;
            }
            if (i > 0 && char.IsUpper(c) && char.IsLower(trimmed[i - 1]) && sb[sb.Length - 1] != ' ') {
                sb.Append(' ');
            }
            sb.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
            capitalizeNext = false;
        }
        return sb.ToString();
    }

    /// <summary>Compact colored tag for deploy cards, e.g. "SLASH · NO ARMOR".</summary>
    public static string FormatTypeTag(TroopData data) {
        if (data == null) return string.Empty;
        string dmgColor = CampaignBalance.DamageTypeHexColorOnLight(data.DamageType);
        string armor = data.ArmorType switch {
            ArmorType.Light => "LIGHT ARMOR",
            ArmorType.Heavy => "HEAVY ARMOR",
            _ => "NO ARMOR"
        };
        return $"<color={dmgColor}>{CampaignBalance.DamageTypeLabel(data.DamageType).ToUpperInvariant()}</color><color=#5B4430> · {armor}</color>";
    }

    /// <summary>Which armor class this damage type is strongest against (for tooltips/cards).</summary>
    public static string StrongAgainst(DamageType type) => type switch {
        DamageType.Blunt => "Heavy Armor",
        DamageType.Slashing => "No Armor",
        _ => "Light Armor"
    };

    public static ArmorType StrongAgainstArmorType(DamageType type) => type switch {
        DamageType.Blunt => ArmorType.Heavy,
        DamageType.Slashing => ArmorType.Unarmored,
        _ => ArmorType.Light
    };

    public static ArmorType WeakAgainstArmorType(DamageType type) => type switch {
        DamageType.Blunt => ArmorType.Light,
        DamageType.Slashing => ArmorType.Heavy,
        _ => ArmorType.Unarmored
    };

    public static string WeakAgainst(DamageType type) => type switch {
        DamageType.Blunt => "Light Armor",
        DamageType.Slashing => "Heavy Armor",
        _ => "No Armor"
    };

    public static string StrongBonusPercent(DamageType type) => type switch {
        DamageType.Piercing => "+25%",
        _ => "+50%"
    };
}
