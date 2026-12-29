using UnityEngine;

/// <summary>
/// Centralized design-system color and layout tokens for Siege Front's chunky cartoon-medieval UI.
/// Matches the dark-outlined chibi troop style across every menu, modal, and combat HUD element.
/// </summary>
public static class UIStyleTokens {
    // Structural outlines & surfaces
    public static readonly Color OutlineEspresso = new Color32(0x2A, 0x1C, 0x14, 0xFF);   // #2A1C14
    public static readonly Color ParchmentFill = new Color32(0xF5, 0xE8, 0xCE, 0xFF);     // #F5E8CE
    public static readonly Color ParchmentWell = new Color32(0xD8, 0xC3, 0x9E, 0xFF);     // #D8C39E
    public static readonly Color InkEspresso = new Color32(0x33, 0x21, 0x17, 0xFF);       // #332117
    public static readonly Color InkMuted = new Color32(0x5E, 0x45, 0x33, 0xFF);          // #5E4533

    // Headers & HUD slate
    public static readonly Color WoodHeader = new Color32(0x5A, 0x39, 0x25, 0xFF);        // #5A3925
    public static readonly Color WoodHeaderShadow = new Color32(0x3A, 0x23, 0x15, 0xFF);  // #3A2315
    public static readonly Color HeaderTextGold = new Color32(0xFF, 0xE6, 0xA3, 0xFF);    // #FFE6A3
    public static readonly Color CombatSlate = new Color32(0x2E, 0x3B, 0x46, 0xFF);       // #2E3B46
    public static readonly Color CombatSlateDark = new Color32(0x1C, 0x25, 0x2C, 0xFF);   // #1C252C
    public static readonly Color ScrimDark = new Color32(0x0C, 0x12, 0x19, 0x99);         // #0C1219 @ 60%

    // CTAs (high-contrast text pairings)
    public static readonly Color CtaGreen = new Color32(0x4C, 0xB8, 0x3B, 0xFF);
    public static readonly Color CtaBlue = new Color32(0x3B, 0x86, 0xCC, 0xFF);
    public static readonly Color CtaGold = new Color32(0xF7, 0xB9, 0x28, 0xFF);
    public static readonly Color CtaGoldText = new Color32(0x3A, 0x20, 0x08, 0xFF);       // #3A2008 dark brown!
    public static readonly Color CtaRed = new Color32(0xDC, 0x49, 0x3A, 0xFF);
    public static readonly Color CtaWhiteText = new Color32(0xFF, 0xFB, 0xF2, 0xFF);

    // Semantic Combat Colors
    public static readonly Color DamageSlash = new Color32(0xE0, 0x52, 0x48, 0xFF);       // #E05248
    public static readonly Color DamagePierce = new Color32(0x3B, 0x9E, 0xE3, 0xFF);      // #3B9EE3
    public static readonly Color DamageBlunt = new Color32(0xF0, 0x9B, 0x2E, 0xFF);       // #F09B2E

    // Shared Damage-Type Badge & Boss Colour Shield Exact Colors (Balance Pass 2 spec)
    public static readonly Color BadgeBlunt = new Color32(0xA8, 0x55, 0x0A, 0xFF);        // #A8550A Orange
    public static readonly Color BadgeSlash = new Color32(0xAE, 0x2A, 0x22, 0xFF);        // #AE2A22 Red
    public static readonly Color BadgePierce = new Color32(0x1D, 0x60, 0x8C, 0xFF);       // #1D608C Blue

    // Stars & Bars
    public static readonly Color StarEarned = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
    public static readonly Color StarEmpty = new Color32(0xB8, 0xA3, 0x82, 0xE8);
    public static readonly Color HealthGreen = new Color32(0x4C, 0xB8, 0x3B, 0xFF);
    public static readonly Color HealthCrimson = new Color32(0xDC, 0x49, 0x3A, 0xFF);
    public static readonly Color EnergyCyan = new Color32(0x29, 0x98, 0xE0, 0xFF);
    public static readonly Color DeltaGreen = new Color32(0x1E, 0x7A, 0x28, 0xFF);

    public const float SafeInnerMargin = 24f;
    public const float ModalScrimAlpha = 0.60f;

    public static Color DamageColor(DamageType type) => type switch {
        DamageType.Blunt => DamageBlunt,
        DamageType.Slashing => DamageSlash,
        _ => DamagePierce
    };

    public static Color BadgeColor(DamageType type) => type switch {
        DamageType.Blunt => BadgeBlunt,
        DamageType.Slashing => BadgeSlash,
        _ => BadgePierce
    };

    // High-visibility semantic Barrier / VFX colors matching the boss shield art spec
    public static readonly Color ShieldVfxPierce = new Color32(0x4A, 0xC2, 0xFF, 0xFF);   // #4AC2FF
    public static readonly Color ShieldVfxBlunt = new Color32(0xFF, 0xA4, 0x2E, 0xFF);    // #FFA42E
    public static readonly Color ShieldVfxSlash = new Color32(0xFF, 0x4D, 0x42, 0xFF);    // #FF4D42

    public static Color ShieldVfxColor(DamageType type) => type switch {
        DamageType.Blunt => ShieldVfxBlunt,
        DamageType.Slashing => ShieldVfxSlash,
        _ => ShieldVfxPierce
    };
}
