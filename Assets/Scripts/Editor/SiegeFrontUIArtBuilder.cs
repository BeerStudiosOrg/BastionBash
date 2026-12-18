using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class SiegeFrontUIArtBuilder {
    public const string UIFolder = "Assets/_Assets/Sprites/UI";
    public const string PanelObsidianPath = UIFolder + "/ui_panel_obsidian.png";
    public const string PanelHudPath = UIFolder + "/ui_panel_hud.png";
    public const string PanelCrimsonPath = UIFolder + "/ui_panel_crimson.png";
    public const string HeaderRibbonPath = UIFolder + "/ui_header_ribbon.png";
    public const string CardFramePath = UIFolder + "/ui_card_frame.png";
    public const string CardFrameGoldPath = UIFolder + "/ui_card_frame_gold.png";
    public const string PortraitWellPath = UIFolder + "/ui_portrait_well.png";

    public const string BtnEmeraldPath = UIFolder + "/ui_btn_emerald.png";
    public const string BtnCobaltPath = UIFolder + "/ui_btn_cobalt.png";
    public const string BtnGoldPath = UIFolder + "/ui_btn_gold.png";
    public const string BtnCrimsonPath = UIFolder + "/ui_btn_crimson.png";
    public const string BtnSlatePath = UIFolder + "/ui_btn_slate.png";

    public const string BarFramePath = UIFolder + "/ui_bar_frame.png";
    public const string BarFillGlossPath = UIFolder + "/ui_bar_fill_gloss.png";
    public const string PillBadgePath = UIFolder + "/ui_pill_badge.png";
    public const string DividerGoldPath = UIFolder + "/ui_divider_gold.png";

    public const string IconGoldCoinPath = UIFolder + "/icon_gold_coin.png";
    public const string IconEnergyBoltPath = UIFolder + "/icon_energy_bolt.png";
    public const string IconSwordCrestPath = UIFolder + "/icon_sword_crest.png";
    public const string IconSkullBossPath = UIFolder + "/icon_skull_boss.png";
    public const string IconCrownVictoryPath = UIFolder + "/icon_crown_victory.png";
    public const string IconShieldCitadelPath = UIFolder + "/icon_shield_citadel.png";

    public const string HeadingMatPath = "Assets/_Assets/Sprites/UI/SiegeFront_Heading_Mat.mat";
    public const string LabelMatPath = "Assets/_Assets/Sprites/UI/SiegeFront_Label_Mat.mat";

    public static void BuildAllUIArtAndPortraits() {
        Directory.CreateDirectory(UIFolder);

        // 1. Beveled Medieval Panels (9-sliced 128x128)
        GenerateBeveledPanelPng(PanelObsidianPath, 128, 128, 18f, 3.2f, 4.5f,
            new Color32(10, 13, 20, 255),
            new Color32(238, 186, 78, 255),
            new Color32(138, 92, 26, 255),
            new Color32(27, 37, 56, 248),
            new Color32(13, 18, 29, 250),
            true);

        GenerateBeveledPanelPng(PanelHudPath, 128, 128, 14f, 2.5f, 3.0f,
            new Color32(8, 10, 16, 255),
            new Color32(108, 132, 168, 255),
            new Color32(58, 72, 96, 255),
            new Color32(22, 30, 46, 240),
            new Color32(12, 17, 27, 245),
            false);

        GenerateBeveledPanelPng(PanelCrimsonPath, 128, 128, 16f, 3.0f, 4.0f,
            new Color32(14, 6, 9, 255),
            new Color32(226, 84, 88, 255),
            new Color32(118, 28, 34, 255),
            new Color32(42, 16, 22, 248),
            new Color32(22, 9, 13, 250),
            true);

        GenerateBeveledPanelPng(HeaderRibbonPath, 128, 84, 14f, 2.5f, 3.5f,
            new Color32(12, 15, 22, 255),
            new Color32(252, 206, 92, 255),
            new Color32(168, 114, 28, 255),
            new Color32(42, 56, 82, 255),
            new Color32(24, 33, 52, 255),
            true);

        GenerateBeveledPanelPng(CardFramePath, 128, 128, 14f, 2.5f, 3.0f,
            new Color32(8, 11, 17, 255),
            new Color32(132, 156, 194, 255),
            new Color32(62, 76, 102, 255),
            new Color32(28, 37, 56, 252),
            new Color32(16, 22, 35, 255),
            false);

        GenerateBeveledPanelPng(CardFrameGoldPath, 128, 128, 14f, 2.8f, 3.5f,
            new Color32(12, 10, 6, 255),
            new Color32(255, 212, 88, 255),
            new Color32(178, 116, 24, 255),
            new Color32(36, 44, 64, 252),
            new Color32(20, 26, 40, 255),
            true);

        GenerateRecessedSlotPng(PortraitWellPath, 96, 96, 12f,
            new Color32(8, 10, 16, 255),
            new Color32(58, 72, 96, 255),
            new Color32(16, 21, 33, 255),
            new Color32(25, 34, 52, 255));

        // 2. Tactile 3D Beveled Buttons (9-sliced 96x96)
        GenerateButton3DPng(BtnEmeraldPath, 96, 96, 14f,
            new Color32(138, 244, 170, 255),
            new Color32(46, 186, 92, 255),
            new Color32(24, 134, 62, 255),
            new Color32(13, 78, 36, 255));

        GenerateButton3DPng(BtnCobaltPath, 96, 96, 14f,
            new Color32(136, 198, 255, 255),
            new Color32(50, 126, 228, 255),
            new Color32(26, 82, 172, 255),
            new Color32(14, 46, 104, 255));

        GenerateButton3DPng(BtnGoldPath, 96, 96, 14f,
            new Color32(255, 232, 130, 255),
            new Color32(246, 168, 42, 255),
            new Color32(202, 112, 18, 255),
            new Color32(118, 58, 6, 255));

        GenerateButton3DPng(BtnCrimsonPath, 96, 96, 14f,
            new Color32(255, 152, 156, 255),
            new Color32(222, 64, 72, 255),
            new Color32(158, 32, 40, 255),
            new Color32(88, 14, 20, 255));

        GenerateButton3DPng(BtnSlatePath, 96, 96, 14f,
            new Color32(142, 164, 196, 255),
            new Color32(66, 82, 110, 255),
            new Color32(40, 52, 74, 255),
            new Color32(18, 24, 36, 255));

        // 3. Progress Bars & Pill Badges
        GenerateRecessedSlotPng(BarFramePath, 96, 48, 10f,
            new Color32(7, 9, 14, 255),
            new Color32(84, 102, 132, 255),
            new Color32(10, 13, 21, 255),
            new Color32(17, 22, 34, 255));
        GenerateGlossBarFillPng(BarFillGlossPath, 64, 32);
        GeneratePillBadgePng(PillBadgePath, 72, 40, 10f);
        GenerateDividerPng(DividerGoldPath, 256, 12);

        // 4. Medieval UI Vector Icons (96x96)
        GenerateGoldCoinIcon(IconGoldCoinPath, 96);
        GenerateEnergyBoltIcon(IconEnergyBoltPath, 96);
        GenerateSwordCrestIcon(IconSwordCrestPath, 96);
        GenerateSkullBossIcon(IconSkullBossPath, 96);
        GenerateCrownVictoryIcon(IconCrownVictoryPath, 96);
        GenerateShieldCitadelIcon(IconShieldCitadelPath, 96);

        // 5. Tighten Troop Portrait Framing (idempotent)
        AutoCropTroopPortraits();

        AssetDatabase.Refresh();

        // Configure 9-slice & sprite importers
        ConfigureSprite(PanelObsidianPath, new Vector4(34f, 34f, 34f, 34f));
        ConfigureSprite(PanelHudPath, new Vector4(28f, 28f, 28f, 28f));
        ConfigureSprite(PanelCrimsonPath, new Vector4(32f, 32f, 32f, 32f));
        ConfigureSprite(HeaderRibbonPath, new Vector4(32f, 24f, 32f, 24f));
        ConfigureSprite(CardFramePath, new Vector4(28f, 28f, 28f, 28f));
        ConfigureSprite(CardFrameGoldPath, new Vector4(28f, 28f, 28f, 28f));
        ConfigureSprite(PortraitWellPath, new Vector4(22f, 22f, 22f, 22f));

        Vector4 btnBorder = new Vector4(22f, 24f, 22f, 22f);
        ConfigureSprite(BtnEmeraldPath, btnBorder);
        ConfigureSprite(BtnCobaltPath, btnBorder);
        ConfigureSprite(BtnGoldPath, btnBorder);
        ConfigureSprite(BtnCrimsonPath, btnBorder);
        ConfigureSprite(BtnSlatePath, btnBorder);

        ConfigureSprite(BarFramePath, new Vector4(16f, 14f, 16f, 14f));
        ConfigureSprite(BarFillGlossPath, Vector4.zero);
        ConfigureSprite(PillBadgePath, new Vector4(16f, 12f, 16f, 12f));
        ConfigureSprite(DividerGoldPath, new Vector4(36f, 0f, 36f, 0f));

        ConfigureSprite(IconGoldCoinPath, Vector4.zero);
        ConfigureSprite(IconEnergyBoltPath, Vector4.zero);
        ConfigureSprite(IconSwordCrestPath, Vector4.zero);
        ConfigureSprite(IconSkullBossPath, Vector4.zero);
        ConfigureSprite(IconCrownVictoryPath, Vector4.zero);
        ConfigureSprite(IconShieldCitadelPath, Vector4.zero);
    }

    public static (Material headingMat, Material labelMat) EnsureTMPMaterials(TMP_FontAsset font) {
        if (font == null || font.material == null) return (null, null);

        Material heading = AssetDatabase.LoadAssetAtPath<Material>(HeadingMatPath);
        if (heading == null) {
            heading = new Material(font.material) { name = "SiegeFront_Heading_Mat" };
            AssetDatabase.CreateAsset(heading, HeadingMatPath);
        }
        ConfigureTMPOutlineMaterial(heading, font, 0.22f, 0.08f, new Color32(7, 10, 18, 255), new Color32(0, 0, 0, 210), 0.3f, -0.7f, 0.25f);

        Material label = AssetDatabase.LoadAssetAtPath<Material>(LabelMatPath);
        if (label == null) {
            label = new Material(font.material) { name = "SiegeFront_Label_Mat" };
            AssetDatabase.CreateAsset(label, LabelMatPath);
        }
        ConfigureTMPOutlineMaterial(label, font, 0.14f, 0.03f, new Color32(8, 11, 18, 255), new Color32(0, 0, 0, 195), 0.18f, -0.45f, 0.15f);

        AssetDatabase.SaveAssets();
        return (heading, label);
    }

    private static void ConfigureTMPOutlineMaterial(
        Material mat,
        TMP_FontAsset font,
        float outlineWidth,
        float faceDilate,
        Color outlineColor,
        Color underlayColor,
        float underlayOffsetX,
        float underlayOffsetY,
        float underlaySoftness) {

        mat.shader = font.material.shader;
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", font.material.GetTexture("_MainTex"));
        mat.EnableKeyword("OUTLINE_ON");
        mat.EnableKeyword("UNDERLAY_ON");
        if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", outlineWidth);
        if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", outlineColor);
        if (mat.HasProperty("_FaceDilate")) mat.SetFloat("_FaceDilate", faceDilate);
        if (mat.HasProperty("_UnderlayColor")) mat.SetColor("_UnderlayColor", underlayColor);
        if (mat.HasProperty("_UnderlayOffsetX")) mat.SetFloat("_UnderlayOffsetX", underlayOffsetX);
        if (mat.HasProperty("_UnderlayOffsetY")) mat.SetFloat("_UnderlayOffsetY", underlayOffsetY);
        if (mat.HasProperty("_UnderlayDilate")) mat.SetFloat("_UnderlayDilate", 0.15f);
        if (mat.HasProperty("_UnderlaySoftness")) mat.SetFloat("_UnderlaySoftness", underlaySoftness);
        EditorUtility.SetDirty(mat);
    }

    private static void ConfigureSprite(string path, Vector4 border) {
        if (AssetImporter.GetAtPath(path) is TextureImporter ti) {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = border;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
        }
    }

    private static float SignedRoundedBox(float x, float y, float halfW, float halfH, float radius) {
        float dx = Mathf.Abs(x) - (halfW - radius);
        float dy = Mathf.Abs(y) - (halfH - radius);
        float outDist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
        float inDist = Mathf.Min(Mathf.Max(dx, dy), 0f);
        return outDist + inDist - radius;
    }

    private static void GenerateBeveledPanelPng(
        string path, int w, int h, float radius, float strokePx, float borderPx,
        Color32 strokeCol, Color32 rimTopCol, Color32 rimBotCol, Color32 bodyTopCol, Color32 bodyBotCol, bool addRivets) {

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float halfW = cx - 2f;
        float halfH = cy - 2f;

        for (int y = 0; y < h; y++) {
            float vy = (float)y / (h - 1);
            for (int x = 0; x < w; x++) {
                float d = SignedRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                float alpha = Mathf.Clamp01(0.6f - d);
                if (alpha <= 0.001f) {
                    px[y * w + x] = Color.clear;
                    continue;
                }

                // Soft outer drop shadow halo beyond radius
                Color c;
                if (d > -strokePx) {
                    c = strokeCol;
                } else if (d > -(strokePx + borderPx)) {
                    Color bevel = Color.Lerp(rimBotCol, rimTopCol, vy);
                    // Crisp inner highlight line at top rim transition
                    float innerBand = Mathf.Abs(d + strokePx + 1.2f);
                    if (innerBand < 0.9f && vy > 0.3f) {
                        bevel = Color.Lerp(bevel, Color.white, 0.25f * vy);
                    }
                    c = bevel;
                } else if (d > -(strokePx + borderPx + 2.0f)) {
                    // Deep inner groove between rim & slate core
                    c = Color.Lerp(bodyBotCol, strokeCol, 0.72f);
                } else {
                    c = Color.Lerp(bodyBotCol, bodyTopCol, vy);
                    // Subtle radial highlight near top center
                    float centerGlow = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(cx, h * 0.85f)) / (w * 0.75f));
                    c = Color.Lerp(c, new Color(c.r * 1.28f, c.g * 1.28f, c.b * 1.32f, c.a), centerGlow * 0.22f);
                }

                // Optional corner rivets
                if (addRivets) {
                    float inset = strokePx + borderPx + 7f;
                    float rx = x < cx ? inset : (w - 1 - inset);
                    float ry = y < cy ? inset : (h - 1 - inset);
                    float rd = Vector2.Distance(new Vector2(x, y), new Vector2(rx, ry));
                    if (rd < 4.0f) {
                        float tRivet = 1f - rd / 4.0f;
                        c = Color.Lerp(strokeCol, rimTopCol, tRivet);
                    }
                }

                c.a *= alpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateButton3DPng(
        string path, int w, int h, float radius,
        Color32 topHighlightCol, Color32 bodyTopCol, Color32 bodyBotCol, Color32 lipBottomCol) {

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float halfW = cx - 2f;
        float halfH = cy - 2f;
        Color strokeCol = new Color(0.03f, 0.04f, 0.07f, 1f);

        for (int y = 0; y < h; y++) {
            float vy = (float)y / (h - 1);
            for (int x = 0; x < w; x++) {
                float d = SignedRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                float alpha = Mathf.Clamp01(0.6f - d);
                if (alpha <= 0.001f) {
                    px[y * w + x] = Color.clear;
                    continue;
                }

                Color c;
                if (d > -2.8f) {
                    c = strokeCol;
                } else if (y < 11f) {
                    // Deep chunky 3D bottom lip
                    float lipBlend = Mathf.Clamp01((y - 3f) / 8f);
                    c = Color.Lerp(lipBottomCol, bodyBotCol, lipBlend * 0.45f);
                } else {
                    float faceV = Mathf.InverseLerp(11f, h - 4f, y);
                    c = Color.Lerp(bodyBotCol, bodyTopCol, faceV);
                    // Crisp glossy upper bevel sheen
                    if (faceV > 0.72f) {
                        float gloss = Mathf.InverseLerp(0.72f, 0.96f, faceV);
                        c = Color.Lerp(c, topHighlightCol, gloss * 0.62f);
                    }
                    // Inner horizontal rim highlight along top edge
                    if (d > -5.5f && y > h * 0.65f) {
                        c = Color.Lerp(c, topHighlightCol, 0.55f);
                    }
                }

                c.a *= alpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateRecessedSlotPng(
        string path, int w, int h, float radius,
        Color32 strokeCol, Color32 rimCol, Color32 innerTopCol, Color32 innerBotCol) {

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float halfW = cx - 1f;
        float halfH = cy - 1f;

        for (int y = 0; y < h; y++) {
            float vy = (float)y / (h - 1);
            for (int x = 0; x < w; x++) {
                float d = SignedRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                float alpha = Mathf.Clamp01(0.6f - d);
                if (alpha <= 0.001f) {
                    px[y * w + x] = Color.clear;
                    continue;
                }

                Color c;
                if (d > -2.2f) {
                    c = strokeCol;
                } else if (d > -4.5f) {
                    c = Color.Lerp(rimCol, strokeCol, vy * 0.35f);
                } else {
                    c = Color.Lerp(innerBotCol, innerTopCol, vy);
                }
                c.a *= alpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateGlossBarFillPng(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) {
            float vy = (float)y / (h - 1);
            // Bright specular strip in top 35%, rich neutral middle, slight darker lower rim
            float shade = vy > 0.62f
                ? Mathf.Lerp(1.0f, 1.32f, Mathf.InverseLerp(0.62f, 0.92f, vy))
                : Mathf.Lerp(0.76f, 1.0f, vy / 0.62f);
            Color c = new Color(Mathf.Min(1f, shade), Mathf.Min(1f, shade), Mathf.Min(1f, shade), 1f);
            for (int x = 0; x < w; x++) {
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GeneratePillBadgePng(string path, int w, int h, float radius) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float halfW = cx - 1f;
        float halfH = cy - 1f;

        for (int y = 0; y < h; y++) {
            float vy = (float)y / (h - 1);
            for (int x = 0; x < w; x++) {
                float d = SignedRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                float alpha = Mathf.Clamp01(0.6f - d);
                if (alpha <= 0.001f) {
                    px[y * w + x] = Color.clear;
                    continue;
                }
                Color c = d > -2.0f
                    ? new Color(0.05f, 0.07f, 0.12f, 1f)
                    : Color.Lerp(new Color(0.76f, 0.78f, 0.84f, 1f), Color.white, vy);
                c.a *= alpha;
                px[y * w + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateDividerPng(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                float nx = Mathf.Abs(x - cx) / cx;
                float ny = Mathf.Abs(y - cy) / (h * 0.5f);
                // Center diamond ornament + tapered golden filigree line
                float diamond = (Mathf.Abs(x - cx) + Mathf.Abs(y - cy) * 1.6f) / 8f;
                float lineAlpha = Mathf.Clamp01(1f - ny * 1.4f) * Mathf.Clamp01(1f - nx * nx);
                float alpha = Mathf.Max(lineAlpha, Mathf.Clamp01(1f - diamond));
                Color c = Color.Lerp(new Color(0.65f, 0.44f, 0.14f, 1f), new Color(1f, 0.86f, 0.42f, 1f), (float)y / (h - 1));
                c.a = alpha;
                px[y * w + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateGoldCoinIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float c = (size - 1) * 0.5f;
        float rOuter = size * 0.42f;
        float rInner = size * 0.31f;

        for (int y = 0; y < size; y++) {
            float vy = (float)y / (size - 1);
            for (int x = 0; x < size; x++) {
                float dx = x - c;
                float dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(rOuter - d + 0.7f);
                if (alpha <= 0.001f) {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                Color col;
                if (d > rOuter - 3f) {
                    col = new Color(0.18f, 0.09f, 0.02f, 1f);
                } else if (d > rInner) {
                    col = Color.Lerp(new Color(0.82f, 0.50f, 0.08f, 1f), new Color(1f, 0.88f, 0.36f, 1f), vy);
                } else {
                    // Inner stamped diamond/crown detail
                    bool emblem = Mathf.Abs(dx) < size * 0.06f && Mathf.Abs(dy) < size * 0.16f;
                    col = emblem
                        ? Color.Lerp(new Color(1f, 0.88f, 0.40f, 1f), new Color(1f, 0.97f, 0.78f, 1f), vy)
                        : Color.Lerp(new Color(0.92f, 0.62f, 0.10f, 1f), new Color(1f, 0.82f, 0.24f, 1f), vy);
                }
                col.a *= alpha;
                px[y * size + x] = col;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateEnergyBoltIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float inv = 1f / (size - 1);
        for (int y = 0; y < size; y++) {
            float ny = y * inv;
            for (int x = 0; x < size; x++) {
                float nx = x * inv;
                // Crisp faceted arcane mana crystal / lightning bolt silhouette
                bool upperBolt = ny >= 0.45f && Mathf.Abs((nx - 0.52f) + (ny - 0.45f) * 0.28f) < Mathf.Lerp(0.19f, 0.04f, (ny - 0.45f) / 0.46f) && ny <= 0.91f;
                bool lowerBolt = ny < 0.56f && Mathf.Abs((nx - 0.46f) + (ny - 0.56f) * 0.28f) < Mathf.Lerp(0.18f, 0.03f, (0.56f - ny) / 0.47f) && ny >= 0.09f;
                if (!upperBolt && !lowerBolt) {
                    px[y * size + x] = Color.clear;
                    continue;
                }
                Color c = Color.Lerp(new Color(0.14f, 0.72f, 1f, 1f), new Color(0.76f, 0.96f, 1f, 1f), ny);
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateSwordCrestIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float inv = 1f / (size - 1);
        for (int y = 0; y < size; y++) {
            float ny = y * inv;
            for (int x = 0; x < size; x++) {
                float nx = x * inv;
                // Kite shield silhouette centered
                float dx = Mathf.Abs(nx - 0.5f);
                float maxHalfW = ny > 0.48f ? 0.31f : Mathf.Lerp(0.02f, 0.31f, (ny - 0.10f) / 0.38f);
                bool inShield = ny >= 0.10f && ny <= 0.86f && dx <= maxHalfW;

                // Diagonal sword blade crossing
                float rotA = Mathf.Abs((nx - 0.5f) - (ny - 0.5f));
                float rotB = Mathf.Abs((nx - 0.5f) + (ny - 0.5f));
                bool swordCross = ((rotA < 0.055f || rotB < 0.055f) && nx > 0.14f && nx < 0.86f && ny > 0.14f && ny < 0.86f);

                if (!inShield && !swordCross) {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                Color c;
                if (inShield) {
                    bool rim = dx > maxHalfW - 0.055f || ny > 0.80f || ny < 0.15f;
                    c = rim
                        ? new Color(0.95f, 0.76f, 0.24f, 1f)
                        : (nx < 0.5f ? new Color(0.24f, 0.56f, 0.92f, 1f) : new Color(0.16f, 0.42f, 0.76f, 1f));
                } else {
                    c = new Color(0.88f, 0.92f, 0.98f, 1f);
                }
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateSkullBossIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float inv = 1f / (size - 1);
        for (int y = 0; y < size; y++) {
            float ny = y * inv;
            for (int x = 0; x < size; x++) {
                float nx = x * inv;
                float cx = nx - 0.5f;
                float cy = ny - 0.54f;
                bool cranium = (cx * cx) / (0.28f * 0.28f) + (cy * cy) / (0.26f * 0.26f) <= 1f;
                bool jaw = ny >= 0.16f && ny <= 0.42f && Mathf.Abs(cx) <= 0.17f;
                // Curved horns top-left & top-right
                float hL = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.22f, 0.78f));
                float hR = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.78f, 0.78f));
                bool horns = (hL < 0.13f && ny > 0.68f) || (hR < 0.13f && ny > 0.68f);

                if (!cranium && !jaw && !horns) {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                float eyeL = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.39f, 0.52f));
                float eyeR = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.61f, 0.52f));
                bool teethSplit = ny < 0.28f && (Mathf.Abs(cx) < 0.015f || Mathf.Abs(Mathf.Abs(cx) - 0.085f) < 0.015f);
                if (eyeL < 0.068f || eyeR < 0.068f || teethSplit) {
                    px[y * size + x] = new Color(0.95f, 0.22f, 0.25f, 1f);
                } else {
                    px[y * size + x] = Color.Lerp(new Color(0.84f, 0.80f, 0.74f, 1f), Color.white, ny);
                }
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateCrownVictoryIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float inv = 1f / (size - 1);
        for (int y = 0; y < size; y++) {
            float ny = y * inv;
            for (int x = 0; x < size; x++) {
                float nx = x * inv;
                if (nx < 0.12f || nx > 0.88f || ny < 0.20f) {
                    px[y * size + x] = Color.clear;
                    continue;
                }
                // Three-peak royal crown
                float centerPeak = 0.84f - Mathf.Abs(nx - 0.5f) * 1.4f;
                float leftPeak = 0.76f - Mathf.Abs(nx - 0.22f) * 1.4f;
                float rightPeak = 0.76f - Mathf.Abs(nx - 0.78f) * 1.4f;
                float crownTop = Mathf.Max(0.42f, Mathf.Max(centerPeak, Mathf.Max(leftPeak, rightPeak)));
                if (ny > crownTop) {
                    px[y * size + x] = Color.clear;
                    continue;
                }

                bool band = ny < 0.34f;
                bool ruby = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.27f)) < 0.045f;
                Color c = ruby
                    ? new Color(0.96f, 0.22f, 0.28f, 1f)
                    : (band
                        ? new Color(0.76f, 0.50f, 0.10f, 1f)
                        : Color.Lerp(new Color(0.92f, 0.64f, 0.12f, 1f), new Color(1f, 0.92f, 0.45f, 1f), ny));
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static void GenerateShieldCitadelIcon(string path, int size) {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var px = new Color[size * size];
        float inv = 1f / (size - 1);
        for (int y = 0; y < size; y++) {
            float ny = y * inv;
            for (int x = 0; x < size; x++) {
                float nx = x * inv;
                float dx = Mathf.Abs(nx - 0.5f);
                float maxHalfW = ny > 0.46f ? 0.34f : Mathf.Lerp(0.02f, 0.34f, (ny - 0.10f) / 0.36f);
                if (ny < 0.10f || ny > 0.88f || dx > maxHalfW) {
                    px[y * size + x] = Color.clear;
                    continue;
                }
                bool border = dx > maxHalfW - 0.06f || ny > 0.82f || ny < 0.15f;
                Color c = border
                    ? new Color(0.88f, 0.94f, 1f, 1f)
                    : Color.Lerp(new Color(0.14f, 0.46f, 0.88f, 1f), new Color(0.32f, 0.72f, 1f, 1f), ny);
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    public static void AutoCropTroopPortraits() {
        const string portraitDir = "Assets/_Assets/UI_Portraits";
        if (!Directory.Exists(portraitDir)) return;

        string[] pngFiles = Directory.GetFiles(portraitDir, "Man_*.png", SearchOption.TopDirectoryOnly);
        foreach (string file in pngFiles) {
            string assetPath = file.Replace('\\', '/');

            // Ensure portrait importer is Sprite (Single) BEFORE modifying dimensions so legacy Multiple rects never go out of bounds.
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter preTi &&
                (preTi.spriteImportMode != SpriteImportMode.Single ||
                 preTi.textureType != TextureImporterType.Sprite ||
                 !preTi.alphaIsTransparency ||
                 preTi.mipmapEnabled)) {
                ConfigureSprite(assetPath, Vector4.zero);
            }

            byte[] rawBytes = File.ReadAllBytes(file);
            var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!srcTex.LoadImage(rawBytes)) {
                Object.DestroyImmediate(srcTex);
                continue;
            }

            int w = srcTex.width;
            int h = srcTex.height;
            Color32[] pixels = srcTex.GetPixels32();

            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++) {
                for (int x = 0; x < w; x++) {
                    if (pixels[y * w + x].a > 16) {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX <= minX || maxY <= minY) {
                Object.DestroyImmediate(srcTex);
                continue;
            }

            int contentW = maxX - minX + 1;
            int contentH = maxY - minY + 1;
            float fillRatioW = (float)contentW / w;
            float fillRatioH = (float)contentH / h;

            // Only crop if the character occupies < 62% of frame (idempotent once tightly framed!)
            if (fillRatioW >= 0.62f || fillRatioH >= 0.62f) {
                Object.DestroyImmediate(srcTex);
                continue;
            }

            int span = Mathf.Max(contentW, contentH);
            int pad = Mathf.Max(6, Mathf.RoundToInt(span * 0.10f));
            int sqSize = Mathf.Min(Mathf.Min(w, h), span + pad * 2);
            float centerX = (minX + maxX) * 0.5f;
            float centerY = (minY + maxY) * 0.5f;
            int startX = Mathf.Clamp(Mathf.RoundToInt(centerX - sqSize * 0.5f), 0, w - sqSize);
            int startY = Mathf.Clamp(Mathf.RoundToInt(centerY - sqSize * 0.5f), 0, h - sqSize);

            const int outSize = 256;
            var dstTex = new Texture2D(outSize, outSize, TextureFormat.RGBA32, false);
            var dstPixels = new Color[outSize * outSize];
            for (int oy = 0; oy < outSize; oy++) {
                float uY = (startY + ((oy + 0.5f) / outSize) * sqSize) / h;
                for (int ox = 0; ox < outSize; ox++) {
                    float uX = (startX + ((ox + 0.5f) / outSize) * sqSize) / w;
                    dstPixels[oy * outSize + ox] = srcTex.GetPixelBilinear(uX, uY);
                }
            }
            dstTex.SetPixels(dstPixels);
            dstTex.Apply();
            File.WriteAllBytes(file, dstTex.EncodeToPNG());
            Object.DestroyImmediate(dstTex);
            Object.DestroyImmediate(srcTex);
            Debug.Log($"[SiegeFrontUIArtBuilder] Tightly framed portrait '{assetPath}' ({contentW}x{contentH} in {w}x{h} -> 256x256).");
        }
    }
}

