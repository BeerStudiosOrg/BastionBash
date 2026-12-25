using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Complete, idempotent implementation of Siege Front's Mobile UI/UX Redesign Blueprint.
/// Configures all custom 9-slice cartoon-medieval sprites, builds Nunito TMP SDF assets,
/// upgrades TroopButton & UpgradeShopCard prefabs, rebuilds all modals/HUDs in GameScene.unity,
/// wires every serialized field (zero null references), and adds non-intrusive battlefield polish.
/// Never modifies any troop sprites, portraits, or Android keystore settings.
/// </summary>
public static class SiegeFrontBlueprintOverhaul {
    private const string UI = "Assets/_Assets/Sprites/UI/";
    private const string ENV = "Assets/_Assets/Sprites/Environment/";
    private const string FontDir = "Assets/Fonts/";
    private const string TmpFontDir = "Assets/TextMesh Pro/Resources/Fonts & Materials/";

    private const string LilitaSdfPath = TmpFontDir + "LilitaOne-Regular SDF.asset";
    private const string NunitoBoldSdfPath = TmpFontDir + "Nunito-Bold SDF.asset";
    private const string NunitoExtraBoldSdfPath = TmpFontDir + "Nunito-ExtraBold SDF.asset";

    public const string HeadingMatPath = UI + "SiegeFront_Heading_Mat.mat";
    public const string LabelMatPath = UI + "SiegeFront_Label_Mat.mat";
    public const string ParchmentMatPath = UI + "SiegeFront_Parchment_Mat.mat";
    public const string GoldBtnMatPath = UI + "SiegeFront_GoldBtn_Mat.mat";
    public const string NunitoBodyMatPath = UI + "SiegeFront_NunitoBody_Mat.mat";

    private static readonly Color InkEspresso = new Color32(0x33, 0x21, 0x17, 0xFF);
    private static readonly Color InkMuted = new Color32(0x5E, 0x45, 0x33, 0xFF);
    private static readonly Color InkGoldDark = new Color32(0x3A, 0x20, 0x08, 0xFF);
    private static readonly Color HeaderGold = new Color32(0xFF, 0xE6, 0xA3, 0xFF);
    private static readonly Color CreamWhite = new Color32(0xFF, 0xFB, 0xF2, 0xFF);
    private static readonly Color OutlineEspresso = new Color32(0x2A, 0x1C, 0x14, 0xFF);
    private static readonly Color OutlineShadow = new Color32(0x1A, 0x11, 0x0B, 0xD0);

    private class SpriteCache {
        public Sprite panelParchment, panelHud, panelCrimson, headerWood, headerCrimson, headerGold;
        public Sprite cardFrame, cardFrameGold, portraitWell, cardGlow, scrollFade, sunburst;
        public Sprite btnEmerald, btnCobalt, btnGold, btnCrimson, btnSlate, btnSquareSlate, btnSquareGold;
        public Sprite barFrame, barFill, pillParchment, pillSlate, dividerGold, logoCrest;
        public Sprite iconCoin, iconBolt, iconHeart, iconShield, iconDefeatShield, iconSkull, iconCrown;
        public Sprite iconCrossedSwords, iconSlash, iconPierce, iconBlunt;
        public Sprite iconArmorNone, iconArmorLight, iconArmorHeavy;
        public Sprite iconPlayVideo, iconNoAds, iconLock, iconUpgradeArrow, iconPause, iconHelp;
        public Sprite iconSoundOn, iconSoundOff, iconCloseX, iconHourglass, iconArrowRight;
        public Sprite starFilled, starEmpty;
        public Sprite midHillsPines, laneTracks, lanePebbles, laneTuft, fortCracks, dropShadow;
    }

    [MenuItem("Tools/SiegeFront/Apply Blueprint UI/UX Redesign")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureAllSpriteImporters();
        SpriteCache sp = LoadSprites();

        TMP_FontAsset lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LilitaSdfPath);
        TMP_FontAsset nunitoBold = EnsureTmpFontAsset(FontDir + "Nunito-Bold.ttf", NunitoBoldSdfPath);
        TMP_FontAsset nunitoExtra = EnsureTmpFontAsset(FontDir + "Nunito-ExtraBold.ttf", NunitoExtraBoldSdfPath);
        if (nunitoBold == null) nunitoBold = lilita;
        if (nunitoExtra == null) nunitoExtra = nunitoBold;

        Material headingMat = TuneMaterial(HeadingMatPath, lilita, OutlineEspresso, 0.22f, OutlineShadow, 0.14f, -0.58f, 0.18f, true);
        Material labelMat = TuneMaterial(LabelMatPath, lilita, OutlineEspresso, 0.15f, OutlineShadow, 0.10f, -0.45f, 0.15f, true);
        Material parchmentMat = TuneMaterial(ParchmentMatPath, nunitoExtra, new Color(1, 1, 1, 0), 0f, new Color(1, 0.98f, 0.92f, 0.25f), 0f, -0.18f, 0.1f, false);
        Material nunitoBodyMat = TuneMaterial(NunitoBodyMatPath, nunitoBold, new Color(1, 1, 1, 0), 0f, new Color(1, 0.98f, 0.92f, 0.20f), 0f, -0.15f, 0.1f, false);
        Material goldBtnMat = TuneMaterial(GoldBtnMatPath, lilita, new Color32(0xFF, 0xEC, 0xA8, 0x55), 0.04f, new Color32(0xF7, 0xC8, 0x4E, 0x44), 0f, -0.22f, 0.15f, false);

        RebuildTroopButtonPrefab(sp, lilita, headingMat, labelMat);
        RebuildUpgradeShopCardPrefab(sp, lilita, nunitoExtra, headingMat, parchmentMat);

        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);

        RebuildModalScrim(scene);
        RebuildMainMenu(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat, nunitoBodyMat, goldBtnMat);
        RebuildArmoryMasterDetail(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat, nunitoBodyMat, goldBtnMat);
        RebuildBattleHud(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat, goldBtnMat);
        RebuildVictoryAndDefeat(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat, goldBtnMat);
        RebuildHowToPlay(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat);
        RebuildPauseAndQuit(scene, sp, lilita, nunitoExtra, headingMat, labelMat, parchmentMat);
        RebuildSimulatedAdCard(scene, sp, lilita, nunitoExtra, headingMat, parchmentMat);
        RebuildSplashIntroOverlay(scene);
        ApplyBattlefieldPolish(scene, sp);
        ApplyUnitDropShadows(sp.dropShadow);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[SiegeFrontBlueprintOverhaul] UI/UX Blueprint applied cleanly!");
    }

    public static void ApplyBatchmode() {
        Apply();
    }

    private static void ConfigureAllSpriteImporters() {
        // 9-slice panels & frames (border = L,B,R,T)
        SetSprite(UI + "ui_panel_obsidian.png", 100, new Vector4(44, 44, 44, 44));
        SetSprite(UI + "ui_panel_hud.png", 100, new Vector4(44, 44, 44, 44));
        SetSprite(UI + "ui_panel_crimson.png", 100, new Vector4(44, 44, 44, 44));
        SetSprite(UI + "ui_card_frame.png", 100, new Vector4(40, 40, 40, 40));
        SetSprite(UI + "ui_card_frame_gold.png", 100, new Vector4(44, 44, 44, 44));
        SetSprite(UI + "ui_portrait_well.png", 100, new Vector4(32, 32, 32, 32));
        SetSprite(UI + "ui_header_ribbon.png", 100, new Vector4(76, 20, 76, 20));
        SetSprite(UI + "ui_header_ribbon_crimson.png", 100, new Vector4(76, 20, 76, 20));
        SetSprite(UI + "ui_header_ribbon_gold.png", 100, new Vector4(76, 20, 76, 20));
        SetSprite(UI + "ui_btn_emerald.png", 100, new Vector4(36, 36, 36, 32));
        SetSprite(UI + "ui_btn_cobalt.png", 100, new Vector4(36, 36, 36, 32));
        SetSprite(UI + "ui_btn_gold.png", 100, new Vector4(36, 36, 36, 32));
        SetSprite(UI + "ui_btn_crimson.png", 100, new Vector4(36, 36, 36, 32));
        SetSprite(UI + "ui_btn_slate.png", 100, new Vector4(36, 36, 36, 32));
        SetSprite(UI + "ui_bar_frame.png", 100, new Vector4(30, 14, 30, 14));
        SetSprite(UI + "ui_bar_fill_gloss.png", 100, Vector4.zero);
        SetSprite(UI + "ui_pill_badge.png", 100, new Vector4(36, 16, 36, 16));
        SetSprite(UI + "ui_pill_obsidian_gold.png", 100, new Vector4(36, 16, 36, 16));
        SetSprite(UI + "ui_divider_gold.png", 100, new Vector4(30, 0, 30, 0));
        SetSprite(UI + "ui_circle_btn_obsidian.png", 100, new Vector4(32, 32, 32, 32));
        SetSprite(UI + "ui_btn_gold_square.png", 100, new Vector4(32, 32, 32, 32));
        SetSprite(UI + "ui_card_glow.png", 100, new Vector4(48, 48, 48, 48));
        SetSprite(UI + "ui_scroll_fade.png", 100, Vector4.zero);
        SetSprite(UI + "fx_sunburst_rays.png", 100, Vector4.zero);
        SetSprite(UI + "ui_logo_crest.png", 100, Vector4.zero);

        string[] icons = {
            "icon_gold_coin.png", "icon_energy_bolt.png", "icon_heart.png", "icon_shield_citadel.png",
            "icon_defeat_shield.png", "icon_skull_boss.png", "icon_crown_victory.png",
            "icon_crossed_swords.png", "icon_sword_crest.png", "icon_dmg_slash.png",
            "icon_dmg_pierce.png", "icon_dmg_blunt.png", "icon_armor_none.png",
            "icon_armor_light.png", "icon_armor_heavy.png", "icon_play_video.png",
            "icon_no_ads.png", "icon_lock.png", "icon_upgrade_arrow.png", "icon_pause.png",
            "icon_help.png", "icon_sound_on.png", "icon_sound_off.png", "icon_close_x.png",
            "icon_hourglass.png", "icon_arrow_right.png", "icon_star.png", "icon_star_filled.png",
            "icon_star_empty.png"
        };
        foreach (string ic in icons) SetSprite(UI + ic, 100, Vector4.zero);

        SetSprite(ENV + "env_mid_hills_pines.png", 100, Vector4.zero);
        SetSprite(ENV + "env_lane_decal_tracks.png", 100, Vector4.zero);
        SetSprite(ENV + "env_lane_decal_pebbles.png", 100, Vector4.zero);
        SetSprite(ENV + "env_lane_decal_tuft.png", 100, Vector4.zero);
        SetSprite(ENV + "fx_fort_cracks.png", 100, Vector4.zero);
        SetSprite(ENV + "env_drop_shadow.png", 100, Vector4.zero);
    }

    private static void SetSprite(string path, float ppu, Vector4 border) {
        if (!File.Exists(path)) return;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        bool dirty = false;
        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
        if (Mathf.Abs(ti.spritePixelsPerUnit - ppu) > 0.01f) { ti.spritePixelsPerUnit = ppu; dirty = true; }
        if (ti.spriteBorder != border) { ti.spriteBorder = border; dirty = true; }
        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (dirty) ti.SaveAndReimport();
    }

    private static SpriteCache LoadSprites() {
        Sprite L(string p) => AssetDatabase.LoadAssetAtPath<Sprite>(p);
        return new SpriteCache {
            panelParchment = L(UI + "ui_panel_obsidian.png"),
            panelHud = L(UI + "ui_panel_hud.png"),
            panelCrimson = L(UI + "ui_panel_crimson.png"),
            headerWood = L(UI + "ui_header_ribbon.png"),
            headerCrimson = L(UI + "ui_header_ribbon_crimson.png"),
            headerGold = L(UI + "ui_header_ribbon_gold.png"),
            cardFrame = L(UI + "ui_card_frame.png"),
            cardFrameGold = L(UI + "ui_card_frame_gold.png"),
            portraitWell = L(UI + "ui_portrait_well.png"),
            cardGlow = L(UI + "ui_card_glow.png"),
            scrollFade = L(UI + "ui_scroll_fade.png"),
            sunburst = L(UI + "fx_sunburst_rays.png"),
            btnEmerald = L(UI + "ui_btn_emerald.png"),
            btnCobalt = L(UI + "ui_btn_cobalt.png"),
            btnGold = L(UI + "ui_btn_gold.png"),
            btnCrimson = L(UI + "ui_btn_crimson.png"),
            btnSlate = L(UI + "ui_btn_slate.png"),
            btnSquareSlate = L(UI + "ui_circle_btn_obsidian.png"),
            btnSquareGold = L(UI + "ui_btn_gold_square.png"),
            barFrame = L(UI + "ui_bar_frame.png"),
            barFill = L(UI + "ui_bar_fill_gloss.png"),
            pillParchment = L(UI + "ui_pill_badge.png"),
            pillSlate = L(UI + "ui_pill_obsidian_gold.png"),
            dividerGold = L(UI + "ui_divider_gold.png"),
            logoCrest = L(UI + "ui_logo_crest.png"),
            iconCoin = L(UI + "icon_gold_coin.png"),
            iconBolt = L(UI + "icon_energy_bolt.png"),
            iconHeart = L(UI + "icon_heart.png"),
            iconShield = L(UI + "icon_shield_citadel.png"),
            iconDefeatShield = L(UI + "icon_defeat_shield.png"),
            iconSkull = L(UI + "icon_skull_boss.png"),
            iconCrown = L(UI + "icon_crown_victory.png"),
            iconCrossedSwords = L(UI + "icon_crossed_swords.png"),
            iconSlash = L(UI + "icon_dmg_slash.png"),
            iconPierce = L(UI + "icon_dmg_pierce.png"),
            iconBlunt = L(UI + "icon_dmg_blunt.png"),
            iconArmorNone = L(UI + "icon_armor_none.png"),
            iconArmorLight = L(UI + "icon_armor_light.png"),
            iconArmorHeavy = L(UI + "icon_armor_heavy.png"),
            iconPlayVideo = L(UI + "icon_play_video.png"),
            iconNoAds = L(UI + "icon_no_ads.png"),
            iconLock = L(UI + "icon_lock.png"),
            iconUpgradeArrow = L(UI + "icon_upgrade_arrow.png"),
            iconPause = L(UI + "icon_pause.png"),
            iconHelp = L(UI + "icon_help.png"),
            iconSoundOn = L(UI + "icon_sound_on.png"),
            iconSoundOff = L(UI + "icon_sound_off.png"),
            iconCloseX = L(UI + "icon_close_x.png"),
            iconHourglass = L(UI + "icon_hourglass.png"),
            iconArrowRight = L(UI + "icon_arrow_right.png"),
            starFilled = L(UI + "icon_star_filled.png"),
            starEmpty = L(UI + "icon_star_empty.png"),
            midHillsPines = L(ENV + "env_mid_hills_pines.png"),
            laneTracks = L(ENV + "env_lane_decal_tracks.png"),
            lanePebbles = L(ENV + "env_lane_decal_pebbles.png"),
            laneTuft = L(ENV + "env_lane_decal_tuft.png"),
            fortCracks = L(ENV + "fx_fort_cracks.png"),
            dropShadow = L(ENV + "env_drop_shadow.png"),
        };
    }

    private static TMP_FontAsset EnsureTmpFontAsset(string ttfPath, string assetPath) {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
        if (existing != null) return existing;
        var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
        if (font == null) return null;

        TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(font, 56, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
        if (fa == null) return null;
        fa.name = Path.GetFileNameWithoutExtension(assetPath);
        AssetDatabase.CreateAsset(fa, assetPath);

        if (fa.atlasTexture != null) {
            fa.atlasTexture.name = fa.name + " Atlas";
            AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        }
        if (fa.material != null) {
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
        }
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        return fa;
    }

    private static Material TuneMaterial(string path, TMP_FontAsset font, Color outlineColor, float outlineWidth,
        Color underlayColor, float underlayX, float underlayY, float underlaySoftness, bool enableOutline) {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null && font != null && font.material != null) {
            mat = new Material(font.material);
            mat.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat == null) return null;
        if (font != null && font.atlasTexture != null) {
            mat.SetTexture("_MainTex", font.atlasTexture);
        }
        mat.SetColor("_OutlineColor", outlineColor);
        mat.SetFloat("_OutlineWidth", outlineWidth);
        if (enableOutline) mat.EnableKeyword("OUTLINE_ON");
        else mat.DisableKeyword("OUTLINE_ON");

        mat.SetColor("_UnderlayColor", underlayColor);
        mat.SetFloat("_UnderlayOffsetX", underlayX);
        mat.SetFloat("_UnderlayOffsetY", underlayY);
        mat.SetFloat("_UnderlaySoftness", underlaySoftness);
        if (underlayColor.a > 0.01f) mat.EnableKeyword("UNDERLAY_ON");
        else mat.DisableKeyword("UNDERLAY_ON");

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // -----------------------------------------------------------------------
    // 1. TroopButton Prefab (Enlarged Icon-First Combat Card: 144x192)
    // -----------------------------------------------------------------------
    private static void RebuildTroopButtonPrefab(SpriteCache sp, TMP_FontAsset lilita, Material headingMat, Material labelMat) {
        const string path = "Assets/Prefabs/UI/TroopButton.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            // Clear children cleanly and rebuild fresh card layout keeping root components intact!
            for (int i = root.transform.childCount - 1; i >= 0; i--) {
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            }

            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(144f, 192f);

            var rootImg = root.GetComponent<Image>();
            rootImg.sprite = sp.cardFrameGold;
            rootImg.type = Image.Type.Sliced;
            rootImg.color = Color.white;
            rootImg.raycastTarget = true;

            var le = root.GetComponent<LayoutElement>() ?? root.AddComponent<LayoutElement>();
            le.preferredWidth = 144f;
            le.preferredHeight = 192f;
            le.minWidth = 144f;

            // Additive golden afford flash border (behind inner well, edges peek out!)
            var glow = MakeImage("AffordGlow", root.transform, sp.cardGlow, new Color(1f, 0.88f, 0.4f, 0f), false, true);
            Stretch(glow.rectTransform, -10f, -10f, -10f, -10f);

            // Recessed portrait well filling most of card
            var well = MakeImage("PortraitWell", root.transform, sp.portraitWell, Color.white, false, true);
            SetAnchorPos(well.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -2f), new Vector2(122f, 134f));

            // Large unobstructed chibi troop portrait
            var portrait = MakeImage("Portrait", well.transform, null, Color.white, false, false);
            Stretch(portrait.rectTransform, 6f, 16f, 6f, 8f);
            portrait.preserveAspect = true;

            // Energy-charge rising wipe overlay (recovers bottom->top as energy builds)
            var wipe = MakeImage("EnergyChargeWipe", root.transform, AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_solid_white.png"),
                new Color(0.10f, 0.14f, 0.18f, 0.50f), false, false);
            Stretch(wipe.rectTransform, 8f, 8f, 8f, 8f);
            wipe.type = Image.Type.Filled;
            wipe.fillMethod = Image.FillMethod.Vertical;
            wipe.fillOrigin = (int)Image.OriginVertical.Top;
            wipe.fillAmount = 0f;
            wipe.enabled = false;

            // Keep NameText ABOVE the charge wipe so even charging cards remain readable and clear of DamageSocket!
            var nameTmp = MakeTMP("NameText", root.transform, "Sword", 16f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
            SetAnchorPos(nameTmp.rectTransform, 0.5f, 0f, 0.5f, 0.5f, new Vector2(-17f, 22f), new Vector2(88f, 24f));
            nameTmp.enableAutoSizing = true;
            nameTmp.fontSizeMin = 9.5f;
            nameTmp.fontSizeMax = 16f;
            nameTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Top-Left compact dark-wood Level tag
            var lvlTag = MakeImage("LevelBadge", root.transform, sp.headerWood, Color.white, false, true);
            SetAnchorPos(lvlTag.rectTransform, 0f, 1f, 0f, 1f, new Vector2(36f, -15f), new Vector2(60f, 28f));
            var lvlTmp = MakeTMP("LevelText", lvlTag.transform, "Lv.1", 15f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
            Stretch(lvlTmp.rectTransform, 4f, 0f, 4f, 0f);

            // Top-Right bold cyan Energy cost badge
            var costBadge = MakeImage("CostBadge", root.transform, sp.pillParchment, new Color32(0x29, 0x98, 0xE0, 0xFF), false, true);
            SetAnchorPos(costBadge.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-34f, -15f), new Vector2(64f, 32f));
            var bolt = MakeImage("BoltIcon", costBadge.transform, sp.iconBolt, Color.white, false, false);
            SetAnchorPos(bolt.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(15f, 0f), new Vector2(18f, 20f));
            bolt.preserveAspect = true;
            var costTmp = MakeTMP("CostText", costBadge.transform, "10", 19f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
            SetAnchorPos(costTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(10f, 0f), new Vector2(38f, 26f));

            // Bottom-Right circular recessed Damage-Type icon socket
            var dmgSocket = MakeImage("DamageSocket", root.transform, sp.btnSquareSlate, Color.white, false, true);
            SetAnchorPos(dmgSocket.rectTransform, 1f, 0f, 1f, 0f, new Vector2(-21f, 21f), new Vector2(40f, 40f));
            var dmgIcon = MakeImage("DamageTypeIcon", dmgSocket.transform, sp.iconSlash, Color.white, false, false);
            Stretch(dmgIcon.rectTransform, 5f, 5f, 5f, 5f);
            dmgIcon.preserveAspect = true;

            var tb = root.GetComponent<TroopButton>();
            var so = new SerializedObject(tb);
            so.FindProperty("myButton").objectReferenceValue = root.GetComponent<Button>();
            so.FindProperty("cardFrameImage").objectReferenceValue = rootImg;
            so.FindProperty("costBadgeImage").objectReferenceValue = costBadge;
            so.FindProperty("buttonJuice").objectReferenceValue = root.GetComponent<UIButtonJuice>();
            so.FindProperty("costText").objectReferenceValue = costTmp;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.FindProperty("levelText").objectReferenceValue = lvlTmp;
            so.FindProperty("iconImage").objectReferenceValue = portrait;
            so.FindProperty("canvasGroup").objectReferenceValue = root.GetComponent<CanvasGroup>();
            so.FindProperty("damageTypeIcon").objectReferenceValue = dmgIcon;
            so.FindProperty("slashIconSprite").objectReferenceValue = sp.iconSlash;
            so.FindProperty("pierceIconSprite").objectReferenceValue = sp.iconPierce;
            so.FindProperty("bluntIconSprite").objectReferenceValue = sp.iconBlunt;
            so.FindProperty("energyChargeWipe").objectReferenceValue = wipe;
            so.FindProperty("affordGlowImage").objectReferenceValue = glow;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // -----------------------------------------------------------------------
    // 2. UpgradeShopCard Prefab (Compact 2-Column Roster Tile: 268x196)
    // -----------------------------------------------------------------------
    private static void RebuildUpgradeShopCardPrefab(SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra, Material headingMat, Material parchmentMat) {
        const string path = "Assets/Prefabs/UI/UpgradeShopCard.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            for (int i = root.transform.childCount - 1; i >= 0; i--) {
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            }
            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(268f, 196f);

            var rootImg = root.GetComponent<Image>();
            rootImg.sprite = sp.cardFrame;
            rootImg.type = Image.Type.Sliced;
            rootImg.color = Color.white;
            rootImg.raycastTarget = true;

            var btn = root.GetComponent<Button>() ?? root.AddComponent<Button>();
            btn.targetGraphic = rootImg;
            btn.transition = Selectable.Transition.None;

            var juice = root.GetComponent<UIButtonJuice>() ?? root.AddComponent<UIButtonJuice>();

            var le = root.GetComponent<LayoutElement>() ?? root.AddComponent<LayoutElement>();
            le.preferredWidth = 268f;
            le.preferredHeight = 196f;

            // Portrait well center-top
            var well = MakeImage("PortraitWell", root.transform, sp.portraitWell, Color.white, false, true);
            SetAnchorPos(well.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 14f), new Vector2(124f, 118f));
            var portrait = MakeImage("Portrait", well.transform, null, Color.white, false, false);
            Stretch(portrait.rectTransform, 8f, 8f, 8f, 8f);
            portrait.preserveAspect = true;

            // Energy cost pill top-right
            var costPill = MakeImage("CostBadge", root.transform, sp.pillSlate, Color.white, false, true);
            SetAnchorPos(costPill.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-42f, -22f), new Vector2(68f, 34f));
            var bolt = MakeImage("Bolt", costPill.transform, sp.iconBolt, Color.white, false, false);
            SetAnchorPos(bolt.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(16f, 0f), new Vector2(20f, 22f));
            bolt.preserveAspect = true;
            var costTmp = MakeTMP("CostText", costPill.transform, "10", 20f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
            SetAnchorPos(costTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(11f, 0f), new Vector2(40f, 28f));

            // Green pulsing upgrade arrow badge top-left
            var upBadge = MakeImage("UpgradeBadge", root.transform, sp.iconUpgradeArrow, Color.white, false, false);
            SetAnchorPos(upBadge.rectTransform, 0f, 1f, 0f, 1f, new Vector2(26f, -26f), new Vector2(42f, 42f));
            upBadge.preserveAspect = true;
            var upPulse = upBadge.gameObject.AddComponent<UIBreathingPulse>();
            var upSo = new SerializedObject(upPulse);
            upSo.FindProperty("amplitude").floatValue = 0.14f;
            upSo.FindProperty("frequency").floatValue = 4.5f;
            upSo.ApplyModifiedPropertiesWithoutUndo();

            // Lock overlay icon when locked
            var lockObj = MakeImage("LockOverlay", root.transform, sp.iconLock, Color.white, false, false);
            SetAnchorPos(lockObj.rectTransform, 0f, 0f, 0f, 0f, new Vector2(30f, 28f), new Vector2(38f, 38f));
            lockObj.preserveAspect = true;

            // Name & Level bottom row
            var nameTmp = MakeTMP("NameText", root.transform, "Sword", 21f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
            SetAnchorPos(nameTmp.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 42f), new Vector2(240f, 28f));

            var lvlTmp = MakeTMP("LevelText", root.transform, "Lv.1", 18f, nunitoExtra, parchmentMat, InkMuted, TextAlignmentOptions.Center);
            SetAnchorPos(lvlTmp.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 18f), new Vector2(200f, 24f));

            var cardUI = root.GetComponent<UpgradeShopCardUI>();
            var so = new SerializedObject(cardUI);
            so.FindProperty("selectButton").objectReferenceValue = btn;
            so.FindProperty("cardFrameImage").objectReferenceValue = rootImg;
            so.FindProperty("normalFrameSprite").objectReferenceValue = sp.cardFrame;
            so.FindProperty("selectedFrameSprite").objectReferenceValue = sp.cardFrameGold;
            so.FindProperty("portraitImage").objectReferenceValue = portrait;
            so.FindProperty("nameText").objectReferenceValue = nameTmp;
            so.FindProperty("costText").objectReferenceValue = costTmp;
            so.FindProperty("levelText").objectReferenceValue = lvlTmp;
            so.FindProperty("lockOverlay").objectReferenceValue = lockObj.gameObject;
            so.FindProperty("upgradeBadge").objectReferenceValue = upBadge.gameObject;
            so.FindProperty("cardJuice").objectReferenceValue = juice;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // -----------------------------------------------------------------------
    // 3. Universal Modal Scrim (#0C1219 @ 60%)
    // -----------------------------------------------------------------------
    private static void RebuildModalScrim(Scene scene) {
        var scrim = FindFirst<ModalScrim>(scene);
        if (scrim == null) return;
        var img = scrim.GetComponent<Image>();
        img.color = new Color(0.047f, 0.071f, 0.098f, 0.60f);

        // Keep ModalScrim inside SafeArea right AFTER MainMenuPanel & BattleHUD (before all modal dialogs)
        // so opening HowToPlayPanel, Armory, Victory, Defeat, or Pause dims MainMenu crest and HUD cleanly!
        var menu = FindGO(scene, "MainMenuPanel");
        var safeArea = menu != null ? menu.transform.parent : null;
        if (safeArea != null) {
            scrim.transform.SetParent(safeArea, false);
            Stretch(scrim.GetComponent<RectTransform>(), -500f, -200f, -500f, -200f);
            int minModalIdx = safeArea.childCount;
            foreach (string modalName in new[] { "UpgradeShopPanel", "HowToPlayPanel", "VictoryPanel", "DefeatPanel", "PausePanel", "RemoveAdsPopup" }) {
                var mGo = safeArea.Find(modalName);
                if (mGo != null) minModalIdx = Mathf.Min(minModalIdx, mGo.GetSiblingIndex());
            }
            scrim.transform.SetSiblingIndex(Mathf.Max(0, minModalIdx));
        }

        var watched = new List<GameObject>();
        foreach (string n in new[] { "UpgradeShopPanel", "HowToPlayPanel", "VictoryPanel", "DefeatPanel", "PausePanel", "QuitConfirmOverlay", "RemoveAdsPopup" }) {
            var go = FindGO(scene, n);
            if (go != null) watched.Add(go);
        }
        var so = new SerializedObject(scrim);
        var arr = so.FindProperty("watchedPanels");
        arr.arraySize = watched.Count;
        for (int i = 0; i < watched.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = watched[i];
        so.FindProperty("targetAlpha").floatValue = 0.60f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // -----------------------------------------------------------------------
    // 4. Main Menu & Wave Select
    // -----------------------------------------------------------------------
    private static void RebuildMainMenu(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat, Material nunitoBodyMat, Material goldBtnMat) {
        var menu = FindGO(scene, "MainMenuPanel");
        var mm = FindFirst<MainMenuUI>(scene);
        if (menu == null || mm == null) return;

        // Clear all visual children inside MainMenuPanel, rebuild cleanly per Blueprint §3.1!
        for (int i = menu.transform.childCount - 1; i >= 0; i--) {
            Object.DestroyImmediate(menu.transform.GetChild(i).gameObject);
        }
        var mmBg = menu.GetComponent<Image>();
        if (mmBg != null) { mmBg.color = Color.clear; mmBg.raycastTarget = false; }

        // --- TOP-LEFT: Gold Coin Pill + Stars Pill (inside 24px safe inner margin!) ---
        var goldPill = MakeImage("MenuGoldPill", menu.transform, sp.pillParchment, Color.white, false, true);
        SetAnchorPos(goldPill.rectTransform, 0f, 1f, 0f, 1f, new Vector2(124f, -54f), new Vector2(200f, 64f));
        var coinIc = MakeImage("MenuGoldCoin", goldPill.transform, sp.iconCoin, Color.white, false, false);
        SetAnchorPos(coinIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(36f, 0f), new Vector2(44f, 44f));
        coinIc.preserveAspect = true;
        var goldTmp = MakeTMP("MenuGoldText", goldPill.transform, "60", 30f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
        SetAnchorPos(goldTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(20f, 0f), new Vector2(130f, 46f));
        var goldCounter = goldTmp.gameObject.AddComponent<AnimatedCounterTMP>();
        goldCounter.ConfigureFormat("{0}");

        var starsPill = MakeImage("StarCollectionPill", menu.transform, sp.pillParchment, Color.white, false, true);
        SetAnchorPos(starsPill.rectTransform, 0f, 1f, 0f, 1f, new Vector2(342f, -54f), new Vector2(206f, 64f));
        var starIc = MakeImage("MenuStarIcon", starsPill.transform, sp.starFilled, Color.white, false, false);
        SetAnchorPos(starIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(36f, 0f), new Vector2(42f, 42f));
        starIc.preserveAspect = true;
        var starsTmp = MakeTMP("TotalStars", starsPill.transform, "0 / 120", 28f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
        SetAnchorPos(starsTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(20f, 0f), new Vector2(138f, 46f));

        // --- TOP-RIGHT: Evenly sized tactile square icon buttons (?, Audio, Remove Ads — no $0.99 price pill underneath!) ---
        var noAdsBtn = MakeIconSquareBtn("RemoveAdsBtn", menu.transform, sp.btnSquareGold, sp.iconNoAds, new Vector2(-64f, -56f), 78f);
        var noAdsIcon = noAdsBtn.transform.Find("Icon").GetComponent<Image>();

        var soundBtn = MakeIconSquareBtn("MenuSoundBtn", menu.transform, sp.btnSquareSlate, sp.iconSoundOn, new Vector2(-156f, -56f), 78f);
        var soundIcon = soundBtn.transform.Find("Icon").GetComponent<Image>();

        var helpBtn = MakeIconSquareBtn("HowToPlayBtn", menu.transform, sp.btnSquareSlate, sp.iconHelp, new Vector2(-248f, -56f), 78f);

        // --- SCULPTED HERO LOGO CREST (sized comfortably for 16:9, 20:9, and 21:9!) ---
        var logo = MakeImage("GameTitleBanner", menu.transform, sp.logoCrest, Color.white, false, false);
        SetAnchorPos(logo.rectTransform, 0.5f, 1f, 0.5f, 0.5f, new Vector2(0f, -124f), new Vector2(620f, 242f));
        logo.preserveAspect = true;

        // --- CENTER VISUAL WAVE CARD ---
        var card = MakeImage("WaveSelectorCard", menu.transform, sp.panelParchment, Color.white, false, true);
        SetAnchorPos(card.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 8f), new Vector2(720f, 366f));

        // Floating Chapter Ribbon overlapping the top border of the Wave Card!
        var chapterRibbon = MakeImage("ChapterRibbon", card.transform, sp.headerGold, Color.white, false, true);
        SetAnchorPos(chapterRibbon.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 16f), new Vector2(460f, 62f));
        var chapterTmp = MakeTMP("ChapterLabel", chapterRibbon.transform, "CHAPTER I • SLIME MIRE", 24f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(chapterTmp.rectTransform, 32f, 0f, 32f, 2f);

        // 10-node Chapter Trail showing progress to Chapter Boss!
        var nodeImages = new Image[10];
        var nodeLabels = new TextMeshProUGUI[10];
        var trailBg = MakeImage("NodeTrailLine", card.transform, AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_bar_frame.png"),
            new Color(0.45f, 0.34f, 0.24f, 0.45f), false, true);
        SetAnchorPos(trailBg.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -56f), new Vector2(540f, 10f));
        for (int i = 0; i < 10; i++) {
            float x = -270f + i * 60f;
            var nd = MakeImage($"WaveNode_{i}", card.transform, sp.pillParchment, new Color32(0xC9, 0xB4, 0x90, 0xFF), false, true);
            SetAnchorPos(nd.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(x, -56f), i == 9 ? new Vector2(44f, 44f) : new Vector2(36f, 36f));
            var nLbl = MakeTMP("Num", nd.transform, (i + 1).ToString(), i == 9 ? 17f : 16f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
            Stretch(nLbl.rectTransform, 0f, 0f, 0f, 0f);
            nodeImages[i] = nd;
            nodeLabels[i] = nLbl;
        }

        // Big Wave Number + Boss Badge side-by-side in centered HorizontalLayoutGroup (zero overlap ever!)
        var prevBtn = Make3DButton("PrevWaveBtn", card.transform, sp.btnCobalt, "<", 44f, lilita, headingMat, CreamWhite, new Vector2(-286f, 44f), new Vector2(84f, 84f));
        var nextBtn = Make3DButton("NextWaveBtn", card.transform, sp.btnCobalt, ">", 44f, lilita, headingMat, CreamWhite, new Vector2(286f, 44f), new Vector2(84f, 84f));

        var titleRowGo = new GameObject("WaveTitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        titleRowGo.layer = 5;
        titleRowGo.transform.SetParent(card.transform, false);
        SetAnchorPos(titleRowGo.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 64f), new Vector2(460f, 60f));
        var titleHlg = titleRowGo.GetComponent<HorizontalLayoutGroup>();
        titleHlg.spacing = 14f;
        titleHlg.childAlignment = TextAnchor.MiddleCenter;
        titleHlg.childControlWidth = false;
        titleHlg.childControlHeight = false;
        titleHlg.childForceExpandWidth = false;
        titleHlg.childForceExpandHeight = false;

        var waveTmp = MakeTMP("SelectedWaveText", titleRowGo.transform, "WAVE 1", 48f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
        waveTmp.textWrappingMode = TextWrappingModes.NoWrap;
        waveTmp.rectTransform.sizeDelta = new Vector2(190f, 58f);
        var waveCsf = waveTmp.gameObject.AddComponent<ContentSizeFitter>();
        waveCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        waveCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Boss badge chip sits cleanly inline next to "WAVE 10" when Wave % 10 == 0
        var bossBadge = MakeImage("BossWaveBadge", titleRowGo.transform, sp.headerCrimson, Color.white, false, true);
        bossBadge.rectTransform.sizeDelta = new Vector2(126f, 44f);
        var bossLe = bossBadge.gameObject.AddComponent<LayoutElement>();
        bossLe.preferredWidth = 126f;
        bossLe.preferredHeight = 44f;
        var bossSkull = MakeImage("BossIcon", bossBadge.transform, sp.iconSkull, Color.white, false, false);
        SetAnchorPos(bossSkull.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(28f, 1f), new Vector2(28f, 28f));
        bossSkull.preserveAspect = true;
        var bossBadgeTxt = MakeTMP("BossBadgeTxt", bossBadge.transform, "BOSS", 22f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        SetAnchorPos(bossBadgeTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(15f, 1f), new Vector2(74f, 34f));
        bossBadge.gameObject.SetActive(false);

        // 3 Larger Arced Stars
        var waveStars = new Image[3];
        float[] starX = { -66f, 0f, 66f };
        float[] starY = { 4f, 14f, 4f };
        float[] starSz = { 54f, 64f, 54f };
        for (int i = 0; i < 3; i++) {
            var st = MakeImage($"WaveStar_{i}", card.transform, sp.starEmpty, Color.white, false, false);
            SetAnchorPos(st.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(starX[i], starY[i]), new Vector2(starSz[i], starSz[i]));
            st.preserveAspect = true;
            waveStars[i] = st;
        }

        // Visual Scout Well (FOES thumbnails + BEST COUNTER damage icon & troop thumbnails + 2-line armor/boss note!)
        var scoutWell = MakeImage("ScoutWell", card.transform, sp.cardFrame, new Color(0.94f, 0.89f, 0.78f, 1f), false, true);
        SetAnchorPos(scoutWell.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -66f), new Vector2(640f, 114f));

        // Row 1 Left: FOES
        var foesLbl = MakeTMP("FoesLbl", scoutWell.transform, "FOES:", 20f, lilita, parchmentMat, InkMuted, TextAlignmentOptions.Left);
        SetAnchorPos(foesLbl.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(54f, 12f), new Vector2(72f, 28f));
        var foeThumbs = new Image[3];
        var foeCounts = new TextMeshProUGUI[3];
        // Default preview portraits so Wave Card never shows empty white squares before runtime RefreshUI()
        var slimePort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/green_slime/slime.png");
        var stoneSlimePort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/green_slime/stone_slime.png");
        var swordPort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/Man_Sword.png");
        var knifePort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/Man_Knife.png");

        for (int i = 0; i < 3; i++) {
            var ft = MakeImage($"FoeThumb_{i}", scoutWell.transform, i == 0 ? slimePort : (i == 1 ? stoneSlimePort : null), Color.white, false, false);
            SetAnchorPos(ft.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(124f + i * 74f, 12f), new Vector2(52f, 52f));
            ft.preserveAspect = true;
            var fc = MakeTMP($"FoeCount_{i}", ft.transform, i == 0 ? "×3" : "×2", 18f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Right);
            SetAnchorPos(fc.rectTransform, 1f, 0f, 0.5f, 0.5f, new Vector2(-12f, 8f), new Vector2(44f, 22f));
            if (i == 2) { ft.gameObject.SetActive(false); fc.gameObject.SetActive(false); }
            foeThumbs[i] = ft;
            foeCounts[i] = fc;
        }

        // Row 1 Right: COUNTER icon + recommended player troop thumbnails
        var ctrLbl = MakeTMP("CounterLbl", scoutWell.transform, "COUNTER:", 20f, lilita, parchmentMat, InkMuted, TextAlignmentOptions.Left);
        SetAnchorPos(ctrLbl.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(72f, 12f), new Vector2(114f, 28f));
        var ctrDmgIcon = MakeImage("CounterDmgIcon", scoutWell.transform, sp.iconSlash, Color.white, false, false);
        SetAnchorPos(ctrDmgIcon.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(146f, 12f), new Vector2(46f, 46f));
        ctrDmgIcon.preserveAspect = true;
        var ctrTroops = new Image[2];
        for (int i = 0; i < 2; i++) {
            var ct = MakeImage($"CounterTroop_{i}", scoutWell.transform, i == 0 ? swordPort : knifePort, Color.white, false, false);
            SetAnchorPos(ct.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(208f + i * 56f, 12f), new Vector2(48f, 48f));
            ct.preserveAspect = true;
            ctrTroops[i] = ct;
        }

        // Shown when Counter options are still locked (until the player loses this wave once or clears it)
        var ctrLocked = MakeImage("CounterLockedBadge", scoutWell.transform, sp.pillParchment, new Color(0.84f, 0.78f, 0.67f, 1f), false, true);
        SetAnchorPos(ctrLocked.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(198f, 12f), new Vector2(138f, 38f));
        var ctrLockIcon = MakeImage("LockIcon", ctrLocked.transform, sp.iconLock, new Color(0.45f, 0.36f, 0.28f, 0.9f), false, false);
        SetAnchorPos(ctrLockIcon.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(24f, 0f), new Vector2(24f, 24f));
        ctrLockIcon.preserveAspect = true;
        var ctrLockTxt = MakeTMP("LockedTxt", ctrLocked.transform, "???", 20f, lilita, parchmentMat, InkMuted, TextAlignmentOptions.Center);
        SetAnchorPos(ctrLockTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(12f, 0f), new Vector2(82f, 28f));
        ctrLocked.gameObject.SetActive(false);

        // Compact 2-line ScoutReport caption along bottom of well (non-redundant armor mix & boss counter)
        var scoutReportTmp = MakeTMP("ScoutReport", scoutWell.transform, "ARMOR: 3 None · 2 Heavy", 14.5f, nunitoExtra, parchmentMat, InkMuted, TextAlignmentOptions.Center);
        SetAnchorPos(scoutReportTmp.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 26f), new Vector2(604f, 44f));
        scoutReportTmp.richText = true;
        scoutReportTmp.enableAutoSizing = true;
        scoutReportTmp.fontSizeMin = 11.5f;
        scoutReportTmp.fontSizeMax = 14.5f;
        scoutReportTmp.overflowMode = TextOverflowModes.Overflow;
        scoutReportTmp.textWrappingMode = TextWrappingModes.Normal;

        // Thicker rounded golden-green Campaign Progress Bar with Crown left & "2 / 40" centered inside!
        var campBg = MakeImage("CampBarBg", card.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(campBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(10f, 34f), new Vector2(560f, 36f));
        var campFill = MakeImage("CampBarFill", campBg.transform, sp.barFill, new Color32(0x4C, 0xB8, 0x3B, 0xFF), false, false);
        Stretch(campFill.rectTransform, 6f, 6f, 6f, 6f);
        campFill.type = Image.Type.Filled;
        campFill.fillMethod = Image.FillMethod.Horizontal;
        campFill.fillAmount = 0f;
        var campCrown = MakeImage("MenuCrown", campBg.transform, sp.iconCrown, Color.white, false, false);
        SetAnchorPos(campCrown.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(0f, 2f), new Vector2(54f, 54f));
        campCrown.preserveAspect = true;
        var progTmp = MakeTMP("ProgressText", campBg.transform, "0 / 40", 22f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Center);
        Stretch(progTmp.rectTransform, 0f, 0f, 0f, 0f);

        // --- PRIMARY CTA: BIG GREEN BATTLE BUTTON (comfortably above banner dock even on 20:9 & 21:9!) ---
        var battleBtn = Make3DButton("BattleBtn", menu.transform, sp.btnEmerald, "BATTLE  WAVE 1", 36f, lilita, headingMat, CreamWhite, new Vector2(0f, -228f), new Vector2(452f, 88f));
        var swIcon = MakeImage("SwordsIcon", battleBtn.transform, sp.iconCrossedSwords, Color.white, false, false);
        SetAnchorPos(swIcon.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(54f, 4f), new Vector2(50f, 50f));
        swIcon.preserveAspect = true;
        var battleTxt = battleBtn.GetComponentInChildren<TextMeshProUGUI>();
        SetAnchorPos(battleTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(22f, 4f), new Vector2(352f, 60f));
        var bPulse = battleBtn.gameObject.AddComponent<UIBreathingPulse>();
        var bpSo = new SerializedObject(bPulse);
        bpSo.FindProperty("amplitude").floatValue = 0.03f;
        bpSo.FindProperty("frequency").floatValue = 2.6f;
        bpSo.ApplyModifiedPropertiesWithoutUndo();

        // --- SECONDARY CTA: BLUE ARMORY BUTTON WITH PULSING BADGE ---
        var shopBtn = Make3DButton("ArmoryShopBtn", menu.transform, sp.btnCobalt, "ARMORY & UPGRADES", 26f, lilita, headingMat, CreamWhite, new Vector2(0f, -318f), new Vector2(376f, 70f));
        var shopBadge = MakeImage("ArmoryUpgradeBadge", shopBtn.transform, sp.iconUpgradeArrow, Color.white, false, false);
        SetAnchorPos(shopBadge.rectTransform, 1f, 1f, 0.5f, 0.5f, new Vector2(-2f, -2f), new Vector2(46f, 46f));
        shopBadge.preserveAspect = true;
        var sbPulse = shopBadge.gameObject.AddComponent<UIBreathingPulse>();
        var sbpSo = new SerializedObject(sbPulse);
        sbpSo.FindProperty("amplitude").floatValue = 0.14f;
        sbpSo.FindProperty("frequency").floatValue = 4.5f;
        sbpSo.ApplyModifiedPropertiesWithoutUndo();

        // Subtle status notice text above bottom safe area
        var noticeTmp = MakeTMP("StatusNotice", menu.transform, "", 20f, nunitoExtra, labelMat, HeaderGold, TextAlignmentOptions.Center);
        SetAnchorPos(noticeTmp.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 92f), new Vector2(640f, 30f));

        // --- Transparent Remove Ads Info Popup ---
        Transform existingRm = menu.transform.parent.Find("RemoveAdsPopup");
        if (existingRm != null) Object.DestroyImmediate(existingRm.gameObject);
        var rmPopup = MakeImage("RemoveAdsPopup", menu.transform.parent, sp.panelParchment, Color.white, false, true);
        SetAnchorPos(rmPopup.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, Vector2.zero, new Vector2(640f, 380f));
        rmPopup.gameObject.AddComponent<UIPanelAnimator>();
        var rmHdr = MakeImage("Header", rmPopup.transform, sp.headerGold, Color.white, false, true);
        SetAnchorPos(rmHdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 10f), new Vector2(440f, 70f));
        var rmTitle = MakeTMP("Title", rmHdr.transform, "REMOVE ADS", 30f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(rmTitle.rectTransform, 20f, 0f, 20f, 2f);
        var rmMsg = MakeTMP("Message", rmPopup.transform,
            "Removes bottom banner ads forever!\n\nOptional rewarded ads for 2x Gold & Bonus Energy remain available if you want them.",
            24f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
        SetAnchorPos(rmMsg.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 26f), new Vector2(540f, 160f));
        var rmConfirm = Make3DButton("RemoveAdsConfirmBtn", rmPopup.transform, sp.btnGold, "REMOVE BANNERS ($0.99)", 24f, lilita, goldBtnMat, InkGoldDark, new Vector2(-112f, -110f), new Vector2(290f, 74f));
        var rmCancel = Make3DButton("RemoveAdsCancelBtn", rmPopup.transform, sp.btnSlate, "LATER", 24f, lilita, headingMat, CreamWhite, new Vector2(166f, -110f), new Vector2(196f, 74f));
        rmPopup.gameObject.SetActive(false);

        // Wire MainMenuUI serialized fields cleanly!
        var so = new SerializedObject(mm);
        so.FindProperty("menuPanel").objectReferenceValue = menu;
        so.FindProperty("goldText").objectReferenceValue = goldTmp;
        so.FindProperty("goldCounter").objectReferenceValue = goldCounter;
        so.FindProperty("progressText").objectReferenceValue = progTmp;
        so.FindProperty("campaignProgressFill").objectReferenceValue = campFill;
        so.FindProperty("selectedWaveText").objectReferenceValue = waveTmp;
        so.FindProperty("chapterLabelText").objectReferenceValue = chapterTmp;
        so.FindProperty("bossWaveBadgeObject").objectReferenceValue = bossBadge.gameObject;
        so.FindProperty("statusNoticeText").objectReferenceValue = noticeTmp;
        so.FindProperty("scoutReportText").objectReferenceValue = scoutReportTmp;
        so.FindProperty("starFilledSprite").objectReferenceValue = sp.starFilled;
        so.FindProperty("starEmptySprite").objectReferenceValue = sp.starEmpty;
        so.FindProperty("totalStarsText").objectReferenceValue = starsTmp;
        SetObjectArray(so, "waveStarImages", waveStars);
        SetObjectArray(so, "chapterNodeImages", nodeImages);
        SetObjectArray(so, "chapterNodeLabels", nodeLabels);
        SetObjectArray(so, "foeThumbImages", foeThumbs);
        SetObjectArray(so, "foeCountTexts", foeCounts);
        so.FindProperty("counterDamageIcon").objectReferenceValue = ctrDmgIcon;
        SetObjectArray(so, "counterTroopImages", ctrTroops);
        so.FindProperty("counterLockedBadge").objectReferenceValue = ctrLocked.gameObject;
        so.FindProperty("slashIconSprite").objectReferenceValue = sp.iconSlash;
        so.FindProperty("pierceIconSprite").objectReferenceValue = sp.iconPierce;
        so.FindProperty("bluntIconSprite").objectReferenceValue = sp.iconBlunt;
        so.FindProperty("battleButton").objectReferenceValue = battleBtn;
        so.FindProperty("battleButtonBg").objectReferenceValue = battleBtn.GetComponent<Image>();
        so.FindProperty("normalBattleSprite").objectReferenceValue = sp.btnEmerald;
        so.FindProperty("bossBattleSprite").objectReferenceValue = sp.btnCrimson;
        so.FindProperty("battleButtonText").objectReferenceValue = battleTxt;
        so.FindProperty("prevWaveButton").objectReferenceValue = prevBtn;
        so.FindProperty("prevWaveButtonBg").objectReferenceValue = prevBtn.GetComponent<Image>();
        so.FindProperty("prevWaveButtonLabel").objectReferenceValue = prevBtn.GetComponentInChildren<TextMeshProUGUI>();
        so.FindProperty("nextWaveButton").objectReferenceValue = nextBtn;
        so.FindProperty("nextWaveButtonBg").objectReferenceValue = nextBtn.GetComponent<Image>();
        so.FindProperty("nextWaveButtonLabel").objectReferenceValue = nextBtn.GetComponentInChildren<TextMeshProUGUI>();
        so.FindProperty("arrowEnabledSprite").objectReferenceValue = sp.btnCobalt;
        so.FindProperty("arrowDisabledSprite").objectReferenceValue = sp.btnSlate;
        so.FindProperty("shopButton").objectReferenceValue = shopBtn;
        so.FindProperty("armoryUpgradeBadge").objectReferenceValue = shopBadge.gameObject;
        so.FindProperty("soundButton").objectReferenceValue = soundBtn;
        so.FindProperty("soundButtonIcon").objectReferenceValue = soundIcon;
        so.FindProperty("soundOnSprite").objectReferenceValue = sp.iconSoundOn;
        so.FindProperty("soundOffSprite").objectReferenceValue = sp.iconSoundOff;
        so.FindProperty("removeAdsButton").objectReferenceValue = noAdsBtn;
        so.FindProperty("removeAdsButtonIcon").objectReferenceValue = noAdsIcon;
        so.FindProperty("howToPlayButton").objectReferenceValue = helpBtn;
        so.FindProperty("removeAdsPopup").objectReferenceValue = rmPopup.gameObject;
        so.FindProperty("removeAdsPopupPriceText").objectReferenceValue = rmConfirm.GetComponentInChildren<TextMeshProUGUI>();
        so.FindProperty("removeAdsConfirmBtn").objectReferenceValue = rmConfirm;
        so.FindProperty("removeAdsCancelBtn").objectReferenceValue = rmCancel;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Update ModalScrim to include RemoveAdsPopup!
        var scrim = FindFirst<ModalScrim>(scene);
        if (scrim != null) {
            var sSo = new SerializedObject(scrim);
            var arr = sSo.FindProperty("watchedPanels");
            var list = new List<GameObject>();
            foreach (string n in new[] { "UpgradeShopPanel", "HowToPlayPanel", "VictoryPanel", "DefeatPanel", "PausePanel", "QuitConfirmOverlay", "RemoveAdsPopup" }) {
                var go = FindGO(scene, n);
                if (go != null) list.Add(go);
            }
            arr.arraySize = list.Count;
            for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
            sSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // -----------------------------------------------------------------------
    // 5. Armory Master-Detail 2-Column Redesign
    // -----------------------------------------------------------------------
    private static void RebuildArmoryMasterDetail(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat, Material nunitoBodyMat, Material goldBtnMat) {
        var panel = FindGO(scene, "UpgradeShopPanel");
        var shop = FindFirst<UpgradeShopUI>(scene);
        if (panel == null || shop == null) return;

        for (int i = panel.transform.childCount - 1; i >= 0; i--) {
            Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
        }

        var pRt = panel.GetComponent<RectTransform>();
        SetAnchorPos(pRt, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 18f), new Vector2(1580f, 820f));
        var pImg = panel.GetComponent<Image>();
        pImg.sprite = sp.panelParchment;
        pImg.type = Image.Type.Sliced;
        pImg.color = Color.white;

        // Header Bar
        var hdr = MakeImage("ShopHeader", panel.transform, sp.headerWood, Color.white, false, true);
        SetAnchorPos(hdr.rectTransform, 0f, 1f, 0f, 1f, new Vector2(280f, -12f), new Vector2(490f, 78f));
        var title = MakeTMP("ShopTitle", hdr.transform, "ARMORY & UPGRADES", 34f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(title.rectTransform, 28f, 0f, 28f, 2f);

        var goldPill = MakeImage("ShopGoldPill", panel.transform, sp.pillParchment, Color.white, false, true);
        SetAnchorPos(goldPill.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-216f, -54f), new Vector2(190f, 60f));
        var coinIc = MakeImage("Coin", goldPill.transform, sp.iconCoin, Color.white, false, false);
        SetAnchorPos(coinIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(34f, 0f), new Vector2(42f, 42f));
        coinIc.preserveAspect = true;
        var goldTmp = MakeTMP("ShopGoldText", goldPill.transform, "60", 28f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
        SetAnchorPos(goldTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(18f, 0f), new Vector2(120f, 44f));
        var goldCounter = goldTmp.gameObject.AddComponent<AnimatedCounterTMP>();
        goldCounter.ConfigureFormat("{0}");

        var closeBtn = MakeIconSquareBtn("CloseShopBtn", panel.transform, sp.btnCrimson, sp.iconCloseX, new Vector2(-58f, -54f), 74f);
        closeBtn.GetComponent<RectTransform>().anchorMin = new Vector2(1f, 1f);
        closeBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 1f);

        // --- LEFT COLUMN: 2-Column Scrollable Troop Roster Grid ---
        var leftWell = MakeImage("RosterWell", panel.transform, sp.cardFrame, new Color(0.92f, 0.86f, 0.74f, 1f), false, true);
        SetAnchorPos(leftWell.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(328f, -38f), new Vector2(604f, 668f));

        var scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
        scrollGo.layer = 5;
        scrollGo.transform.SetParent(leftWell.transform, false);
        Stretch(scrollGo.GetComponent<RectTransform>(), 14f, 16f, 26f, 16f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentGo.layer = 5;
        contentGo.transform.SetParent(scrollGo.transform, false);
        var cRt = contentGo.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0f, 1f);
        cRt.anchorMax = new Vector2(1f, 1f);
        cRt.pivot = new Vector2(0.5f, 1f);
        cRt.anchoredPosition = Vector2.zero;
        cRt.sizeDelta = new Vector2(0f, 0f);
        var glg = contentGo.GetComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(268f, 196f);
        glg.spacing = new Vector2(16f, 16f);
        glg.padding = new RectOffset(6, 6, 8, 28);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        var csf = contentGo.GetComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scrollRect = scrollGo.GetComponent<ScrollRect>();
        scrollRect.content = cRt;
        scrollRect.viewport = scrollGo.GetComponent<RectTransform>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;

        // Vertical scrollbar thumb
        var sbGo = MakeImage("Scrollbar", leftWell.transform, sp.barFrame, new Color(0.6f, 0.5f, 0.4f, 0.5f), false, true);
        SetAnchorPos(sbGo.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-14f, 0f), new Vector2(12f, 620f));
        var sb = sbGo.gameObject.AddComponent<Scrollbar>();
        sb.direction = Scrollbar.Direction.BottomToTop;
        var handle = MakeImage("Handle", sbGo.transform, sp.btnGold, Color.white, false, true);
        Stretch(handle.rectTransform, 0f, 0f, 0f, 0f);
        sb.handleRect = handle.rectTransform;
        sb.targetGraphic = handle;
        scrollRect.verticalScrollbar = sb;

        // Soft bottom scroll fade hint
        var fade = MakeImage("ScrollFade", leftWell.transform, sp.scrollFade, Color.white, false, false);
        SetAnchorPos(fade.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 34f), new Vector2(588f, 52f));

        // --- RIGHT COLUMN: Selected Unit Inspector ---
        var insp = MakeImage("UnitInspector", panel.transform, sp.cardFrame, Color.white, false, true);
        SetAnchorPos(insp.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-468f, -38f), new Vector2(880f, 668f));

        var bigWell = MakeImage("InspectorPortraitWell", insp.transform, sp.portraitWell, Color.white, false, true);
        SetAnchorPos(bigWell.rectTransform, 0f, 1f, 0.5f, 0.5f, new Vector2(150f, -152f), new Vector2(228f, 228f));
        var defaultSword = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/Man_Sword.png");
        var bigPortrait = MakeImage("InspectorPortrait", bigWell.transform, defaultSword, Color.white, false, false);
        Stretch(bigPortrait.rectTransform, 16f, 16f, 16f, 16f);
        bigPortrait.preserveAspect = true;

        var inspName = MakeTMP("InspectorName", insp.transform, "SWORD", 48f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(inspName.rectTransform, 0f, 1f, 0f, 1f, new Vector2(490f, -72f), new Vector2(410f, 60f));
        var lvlBadge = MakeImage("LevelBadge", insp.transform, sp.headerWood, Color.white, false, true);
        SetAnchorPos(lvlBadge.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-92f, -72f), new Vector2(130f, 54f));
        var inspLvlBadgeTxt = MakeTMP("LevelBadgeTxt", lvlBadge.transform, "LV 1", 26f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(inspLvlBadgeTxt.rectTransform, 8f, 0f, 8f, 0f);

        // Tag Row: [Melee/Ranged]  [DmgIcon + Slash]  [ArmorIcon + No Armor]
        var rangePill = MakeImage("RangePill", insp.transform, sp.pillSlate, Color.white, false, true);
        SetAnchorPos(rangePill.rectTransform, 0f, 1f, 0f, 1f, new Vector2(342f, -138f), new Vector2(118f, 44f));
        var inspRangeTxt = MakeTMP("RangeTxt", rangePill.transform, "MELEE", 20f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
        Stretch(inspRangeTxt.rectTransform, 6f, 0f, 6f, 0f);

        var dmgTag = MakeImage("DmgTag", insp.transform, sp.cardFrame, new Color(0.95f, 0.90f, 0.80f, 1f), false, true);
        SetAnchorPos(dmgTag.rectTransform, 0f, 1f, 0f, 1f, new Vector2(496f, -138f), new Vector2(160f, 46f));
        var inspDmgIc = MakeImage("DmgIcon", dmgTag.transform, sp.iconSlash, Color.white, false, false);
        SetAnchorPos(inspDmgIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(26f, 0f), new Vector2(34f, 34f));
        inspDmgIc.preserveAspect = true;
        var inspDmgLbl = MakeTMP("DmgLabel", dmgTag.transform, "SLASH", 21f, lilita, parchmentMat, UIStyleTokens.DamageSlash, TextAlignmentOptions.Left);
        SetAnchorPos(inspDmgLbl.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(18f, 0f), new Vector2(96f, 32f));

        var armTag = MakeImage("ArmorTag", insp.transform, sp.cardFrame, new Color(0.95f, 0.90f, 0.80f, 1f), false, true);
        SetAnchorPos(armTag.rectTransform, 0f, 1f, 0f, 1f, new Vector2(692f, -138f), new Vector2(204f, 46f));
        var inspArmIc = MakeImage("ArmorIcon", armTag.transform, sp.iconArmorNone, Color.white, false, false);
        SetAnchorPos(inspArmIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(26f, 0f), new Vector2(34f, 34f));
        inspArmIc.preserveAspect = true;
        var inspArmLbl = MakeTMP("ArmorLabel", armTag.transform, "No Armor", 20f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(inspArmLbl.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(18f, 0f), new Vector2(140f, 32f));

        // Strong vs Row
        var strongBg = MakeImage("StrongVsBox", insp.transform, sp.pillParchment, new Color(0.94f, 0.87f, 0.72f, 1f), false, true);
        SetAnchorPos(strongBg.rectTransform, 0f, 1f, 0f, 1f, new Vector2(546f, -206f), new Vector2(520f, 52f));
        var strongIc = MakeImage("StrongIcon", strongBg.transform, sp.iconArmorNone, Color.white, false, false);
        SetAnchorPos(strongIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(34f, 0f), new Vector2(36f, 36f));
        strongIc.preserveAspect = true;
        var strongTxt = MakeTMP("StrongTxt", strongBg.transform, "Strong vs: No Armor (+50%)", 23f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(strongTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(18f, 0f), new Vector2(430f, 36f));

        // Divider
        var div = MakeImage("Divider", insp.transform, sp.dividerGold, Color.white, false, true);
        SetAnchorPos(div.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -284f), new Vector2(790f, 14f));

        // Stat Rows (icon + huge legible Nunito ExtraBold deltas!)
        var hpIcon = MakeImage("HpIcon", insp.transform, sp.iconHeart, Color.white, false, false);
        SetAnchorPos(hpIcon.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(82f, 0f), new Vector2(42f, 42f));
        hpIcon.preserveAspect = true;
        var hpTxt = MakeTMP("HpStat", insp.transform, "HP:  120  →  134 (+14)", 30f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(hpTxt.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(420f, 0f), new Vector2(580f, 44f));

        var dmIcon = MakeImage("DmgStatIcon", insp.transform, sp.iconCrossedSwords, Color.white, false, false);
        SetAnchorPos(dmIcon.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(82f, -58f), new Vector2(42f, 42f));
        dmIcon.preserveAspect = true;
        var dmTxt = MakeTMP("DmgStat", insp.transform, "DMG:  20  →  22 (+2)", 30f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(dmTxt.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(420f, -58f), new Vector2(580f, 44f));

        var ctIcon = MakeImage("CostStatIcon", insp.transform, sp.iconBolt, Color.white, false, false);
        SetAnchorPos(ctIcon.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(82f, -116f), new Vector2(40f, 44f));
        ctIcon.preserveAspect = true;
        var ctTxt = MakeTMP("CostStat", insp.transform, "COST:  10 Energy", 30f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
        SetAnchorPos(ctTxt.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(420f, -116f), new Vector2(580f, 44f));

        // Level Progress Bar
        var lvlBarBg = MakeImage("LevelBarBg", insp.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(lvlBarBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 174f), new Vector2(760f, 38f));
        var lvlBarFill = MakeImage("LevelBarFill", lvlBarBg.transform, sp.barFill, UIStyleTokens.EnergyCyan, false, false);
        Stretch(lvlBarFill.rectTransform, 6f, 6f, 6f, 6f);
        lvlBarFill.type = Image.Type.Filled;
        lvlBarFill.fillMethod = Image.FillMethod.Horizontal;
        lvlBarFill.fillAmount = 0.1f;
        var lvlProgTxt = MakeTMP("LevelProgressTxt", lvlBarBg.transform, "LV 1 / 10", 21f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Center);
        Stretch(lvlProgTxt.rectTransform, 0f, 0f, 0f, 0f);

        // Lock copy ("Free after Wave X" — empty by default since Sword starts unlocked)
        var lockNote = MakeTMP("LockNote", insp.transform, "", 22f, nunitoExtra, parchmentMat, new Color32(0x8C, 0x4A, 0x18, 0xFF), TextAlignmentOptions.Center);
        SetAnchorPos(lockNote.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 134f), new Vector2(600f, 30f));

        // Giant Action CTA Button (Upgrade Green / Unlock Gold!)
        var actBtn = Make3DButton("InspectorActionBtn", insp.transform, sp.btnEmerald, "UPGRADE  50", 34f, lilita, headingMat, CreamWhite, new Vector2(0f, -254f), new Vector2(540f, 92f));
        var actCoin = MakeImage("ActionCoinIcon", actBtn.transform, sp.iconCoin, Color.white, false, false);
        SetAnchorPos(actCoin.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-88f, 4f), new Vector2(44f, 44f));
        actCoin.preserveAspect = true;
        var actTxt = actBtn.GetComponentInChildren<TextMeshProUGUI>();
        SetAnchorPos(actTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-18f, 4f), new Vector2(420f, 64f));

        var cardPrefab = AssetDatabase.LoadAssetAtPath<UpgradeShopCardUI>("Assets/Prefabs/UI/UpgradeShopCard.prefab");
        var so = new SerializedObject(shop);
        so.FindProperty("shopPanel").objectReferenceValue = panel;
        so.FindProperty("cardsContainer").objectReferenceValue = contentGo.transform;
        so.FindProperty("cardPrefab").objectReferenceValue = cardPrefab;
        so.FindProperty("goldText").objectReferenceValue = goldTmp;
        so.FindProperty("goldCounter").objectReferenceValue = goldCounter;
        so.FindProperty("closeButton").objectReferenceValue = closeBtn;
        so.FindProperty("inspectorPortrait").objectReferenceValue = bigPortrait;
        so.FindProperty("inspectorNameText").objectReferenceValue = inspName;
        so.FindProperty("inspectorLevelBadgeText").objectReferenceValue = inspLvlBadgeTxt;
        so.FindProperty("inspectorRangeTagText").objectReferenceValue = inspRangeTxt;
        so.FindProperty("inspectorDamageIcon").objectReferenceValue = inspDmgIc;
        so.FindProperty("inspectorDamageLabel").objectReferenceValue = inspDmgLbl;
        so.FindProperty("inspectorArmorIcon").objectReferenceValue = inspArmIc;
        so.FindProperty("inspectorArmorLabel").objectReferenceValue = inspArmLbl;
        so.FindProperty("inspectorStrongVsIcon").objectReferenceValue = strongIc;
        so.FindProperty("inspectorStrongVsText").objectReferenceValue = strongTxt;
        so.FindProperty("inspectorHpText").objectReferenceValue = hpTxt;
        so.FindProperty("inspectorDmgText").objectReferenceValue = dmTxt;
        so.FindProperty("inspectorCostText").objectReferenceValue = ctTxt;
        so.FindProperty("inspectorLevelBarFill").objectReferenceValue = lvlBarFill;
        so.FindProperty("inspectorLevelProgressText").objectReferenceValue = lvlProgTxt;
        so.FindProperty("inspectorLockNoteText").objectReferenceValue = lockNote;
        so.FindProperty("actionButton").objectReferenceValue = actBtn;
        so.FindProperty("actionButtonImage").objectReferenceValue = actBtn.GetComponent<Image>();
        so.FindProperty("actionCoinIcon").objectReferenceValue = actCoin;
        so.FindProperty("actionButtonText").objectReferenceValue = actTxt;
        so.FindProperty("actionJuice").objectReferenceValue = actBtn.GetComponent<UIButtonJuice>();
        so.FindProperty("upgradeBtnSprite").objectReferenceValue = sp.btnEmerald;
        so.FindProperty("unlockBtnSprite").objectReferenceValue = sp.btnGold;
        so.FindProperty("disabledBtnSprite").objectReferenceValue = sp.btnSlate;
        so.FindProperty("slashIconSprite").objectReferenceValue = sp.iconSlash;
        so.FindProperty("pierceIconSprite").objectReferenceValue = sp.iconPierce;
        so.FindProperty("bluntIconSprite").objectReferenceValue = sp.iconBlunt;
        so.FindProperty("armorNoneSprite").objectReferenceValue = sp.iconArmorNone;
        so.FindProperty("armorLightSprite").objectReferenceValue = sp.iconArmorLight;
        so.FindProperty("armorHeavySprite").objectReferenceValue = sp.iconArmorHeavy;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // -----------------------------------------------------------------------
    // 6. In-Game Combat HUD (Symmetric Top Bars + Dynamic Card Dock + Relocated Ad Boost)
    // -----------------------------------------------------------------------
    private static void RebuildBattleHud(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat, Material goldBtnMat) {
        var hudGo = FindGO(scene, "BattleHUD");
        var hud = FindFirst<BattleHUDUI>(scene);
        if (hudGo == null || hud == null) return;

        for (int i = hudGo.transform.childCount - 1; i >= 0; i--) {
            Object.DestroyImmediate(hudGo.transform.GetChild(i).gameObject);
        }

        // --- LEFT: Player Citadel Slate Frame ---
        var pPanel = MakeImage("PlayerHpPanel", hudGo.transform, sp.panelHud, Color.white, false, true);
        SetAnchorPos(pPanel.rectTransform, 0f, 1f, 0f, 1f, new Vector2(236f, -66f), new Vector2(424f, 88f));
        var pShield = MakeImage("ShieldIcon", pPanel.transform, sp.iconShield, Color.white, false, false);
        SetAnchorPos(pShield.rectTransform, 0f, 1f, 0f, 1f, new Vector2(30f, -24f), new Vector2(36f, 36f));
        pShield.preserveAspect = true;
        var pLabel = MakeTMP("PlayerLabel", pPanel.transform, "YOUR CITADEL", 19f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Left);
        SetAnchorPos(pLabel.rectTransform, 0f, 1f, 0f, 1f, new Vector2(150f, -24f), new Vector2(194f, 26f));
        var pHpTxt = MakeTMP("PlayerHpText", pPanel.transform, "900 / 900", 20f, lilita, labelMat, HeaderGold, TextAlignmentOptions.Right);
        SetAnchorPos(pHpTxt.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-88f, -24f), new Vector2(142f, 26f));
        var pBarBg = MakeImage("HpBarBg", pPanel.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(pBarBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 26f), new Vector2(388f, 30f));
        var pTrail = MakeImage("TrailFill", pBarBg.transform, sp.barFill, new Color32(0xFF, 0xE6, 0xA3, 0xDD), false, false);
        Stretch(pTrail.rectTransform, 5f, 5f, 5f, 5f);
        pTrail.type = Image.Type.Filled; pTrail.fillMethod = Image.FillMethod.Horizontal; pTrail.fillAmount = 1f;
        var pFill = MakeImage("Fill", pBarBg.transform, sp.barFill, UIStyleTokens.HealthGreen, false, false);
        Stretch(pFill.rectTransform, 5f, 5f, 5f, 5f);
        pFill.type = Image.Type.Filled; pFill.fillMethod = Image.FillMethod.Horizontal; pFill.fillAmount = 1f;
        var pSmooth = pBarBg.gameObject.AddComponent<SmoothHealthBar>();
        var psSo = new SerializedObject(pSmooth);
        psSo.FindProperty("primaryFill").objectReferenceValue = pFill;
        psSo.FindProperty("damageTrailFill").objectReferenceValue = pTrail;
        psSo.FindProperty("shakeTarget").objectReferenceValue = pPanel.rectTransform;
        psSo.ApplyModifiedPropertiesWithoutUndo();

        // --- RIGHT: Matching Symmetric Enemy Stronghold Slate Frame ---
        var ePanel = MakeImage("EnemyHpPanel", hudGo.transform, sp.panelHud, Color.white, false, true);
        SetAnchorPos(ePanel.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-236f, -66f), new Vector2(424f, 88f));
        var eSkull = MakeImage("SkullIcon", ePanel.transform, sp.iconSkull, Color.white, false, false);
        SetAnchorPos(eSkull.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-30f, -24f), new Vector2(36f, 36f));
        eSkull.preserveAspect = true;
        var eLabel = MakeTMP("EnemyLabel", ePanel.transform, "ENEMY STRONGHOLD", 18f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Right);
        SetAnchorPos(eLabel.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-170f, -24f), new Vector2(236f, 26f));
        eLabel.enableAutoSizing = true;
        eLabel.fontSizeMin = 13f;
        eLabel.fontSizeMax = 18f;
        eLabel.textWrappingMode = TextWrappingModes.NoWrap;
        var eHpTxt = MakeTMP("EnemyHpText", ePanel.transform, "500 / 500", 20f, lilita, labelMat, HeaderGold, TextAlignmentOptions.Left);
        SetAnchorPos(eHpTxt.rectTransform, 0f, 1f, 0f, 1f, new Vector2(88f, -24f), new Vector2(142f, 26f));
        var eBarBg = MakeImage("HpBarBg", ePanel.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(eBarBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 26f), new Vector2(388f, 30f));
        var eTrail = MakeImage("TrailFill", eBarBg.transform, sp.barFill, new Color32(0xFF, 0xE6, 0xA3, 0xDD), false, false);
        Stretch(eTrail.rectTransform, 5f, 5f, 5f, 5f);
        eTrail.type = Image.Type.Filled; eTrail.fillMethod = Image.FillMethod.Horizontal; eTrail.fillAmount = 1f;
        var eFill = MakeImage("Fill", eBarBg.transform, sp.barFill, UIStyleTokens.HealthCrimson, false, false);
        Stretch(eFill.rectTransform, 5f, 5f, 5f, 5f);
        eFill.type = Image.Type.Filled; eFill.fillMethod = Image.FillMethod.Horizontal; eFill.fillAmount = 1f;
        var eSmooth = eBarBg.gameObject.AddComponent<SmoothHealthBar>();
        var esSo = new SerializedObject(eSmooth);
        esSo.FindProperty("primaryFill").objectReferenceValue = eFill;
        esSo.FindProperty("damageTrailFill").objectReferenceValue = eTrail;
        esSo.FindProperty("shakeTarget").objectReferenceValue = ePanel.rectTransform;
        esSo.ApplyModifiedPropertiesWithoutUndo();

        // --- DEDICATED BOSS HP BANNER (replaces top-right stronghold panel during boss fight) ---
        var bPanel = MakeImage("BossHpBanner", hudGo.transform, sp.panelCrimson, Color.white, false, true);
        SetAnchorPos(bPanel.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-246f, -68f), new Vector2(448f, 92f));
        var bSkull = MakeImage("BossSkull", bPanel.transform, sp.iconSkull, Color.white, false, false);
        SetAnchorPos(bSkull.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-32f, -25f), new Vector2(38f, 38f));
        bSkull.preserveAspect = true;
        var bName = MakeTMP("BossNameText", bPanel.transform, "BOSS • SLIME QUEEN", 20f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Right);
        SetAnchorPos(bName.rectTransform, 1f, 1f, 1f, 1f, new Vector2(-176f, -25f), new Vector2(246f, 28f));
        var bHpTxt = MakeTMP("BossHpText", bPanel.transform, "1500 / 1500", 20f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Left);
        SetAnchorPos(bHpTxt.rectTransform, 0f, 1f, 0f, 1f, new Vector2(96f, -25f), new Vector2(150f, 28f));
        var bBarBg = MakeImage("BossBarBg", bPanel.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(bBarBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 27f), new Vector2(410f, 30f));
        var bTrail = MakeImage("TrailFill", bBarBg.transform, sp.barFill, new Color32(0xFF, 0xE6, 0xA3, 0xDD), false, false);
        Stretch(bTrail.rectTransform, 5f, 5f, 5f, 5f);
        bTrail.type = Image.Type.Filled; bTrail.fillMethod = Image.FillMethod.Horizontal; bTrail.fillAmount = 1f;
        var bFill = MakeImage("Fill", bBarBg.transform, sp.barFill, new Color32(0xFF, 0x5A, 0x36, 0xFF), false, false);
        Stretch(bFill.rectTransform, 5f, 5f, 5f, 5f);
        bFill.type = Image.Type.Filled; bFill.fillMethod = Image.FillMethod.Horizontal; bFill.fillAmount = 1f;
        var bSmooth = bBarBg.gameObject.AddComponent<SmoothHealthBar>();
        var bsSo = new SerializedObject(bSmooth);
        bsSo.FindProperty("primaryFill").objectReferenceValue = bFill;
        bsSo.FindProperty("damageTrailFill").objectReferenceValue = bTrail;
        bsSo.FindProperty("shakeTarget").objectReferenceValue = bPanel.rectTransform;
        bsSo.ApplyModifiedPropertiesWithoutUndo();
        bPanel.gameObject.SetActive(false);

        // --- STREAMLINED CENTER PILL: WAVE X/40, FOES bar, 1x/2x, Pause || (NO Gold, NO Audio!) ---
        var cPill = MakeImage("WaveControlsPanel", hudGo.transform, sp.panelHud, Color.white, false, true);
        SetAnchorPos(cPill.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -66f), new Vector2(468f, 92f));
        var waveTitle = MakeTMP("WaveTitle", cPill.transform, "WAVE 1 / 40", 26f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Left);
        SetAnchorPos(waveTitle.rectTransform, 0f, 1f, 0f, 1f, new Vector2(126f, -26f), new Vector2(210f, 34f));

        var speedBtn = Make3DButton("SpeedBtn", cPill.transform, sp.btnSlate, "1x", 24f, lilita, headingMat, CreamWhite, new Vector2(88f, 16f), new Vector2(76f, 56f));
        var speedTxt = speedBtn.GetComponentInChildren<TextMeshProUGUI>();
        var pauseBtn = MakeIconSquareBtn("PauseBtn", cPill.transform, sp.btnCrimson, sp.iconPause, new Vector2(178f, 16f), 62f);
        var pBrt = pauseBtn.GetComponent<RectTransform>();
        pBrt.anchorMin = pBrt.anchorMax = pBrt.pivot = new Vector2(0.5f, 0.5f);
        pBrt.anchoredPosition = new Vector2(178f, 16f);

        var foesBarBg = MakeImage("WaveProgressStrip", cPill.transform, sp.barFrame, Color.white, false, true);
        SetAnchorPos(foesBarBg.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 22f), new Vector2(432f, 26f));
        var foesFill = MakeImage("WaveProgressFill", foesBarBg.transform, sp.barFill, new Color32(0xF7, 0xB9, 0x28, 0xFF), false, false);
        Stretch(foesFill.rectTransform, 4f, 4f, 4f, 4f);
        foesFill.type = Image.Type.Filled;
        foesFill.fillMethod = Image.FillMethod.Horizontal;
        foesFill.fillAmount = 0f;
        var foesTxt = MakeTMP("EnemiesLeftText", foesBarBg.transform, "FOES: 5", 16f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Center);
        Stretch(foesTxt.rectTransform, 0f, 0f, 0f, 0f);

        // --- TOAST & BOSS INTRO BANNERS ---
        var alertBanner = MakeImage("AlertBanner", hudGo.transform, sp.headerGold, Color.white, false, true);
        SetAnchorPos(alertBanner.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -158f), new Vector2(520f, 58f));
        var alertTxt = MakeTMP("AlertBannerText", alertBanner.transform, "WAVE 1", 26f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(alertTxt.rectTransform, 24f, 0f, 24f, 0f);
        alertBanner.gameObject.SetActive(false);

        var bossIntro = MakeImage("BossIntroBanner", hudGo.transform, sp.headerCrimson, Color.white, false, true);
        SetAnchorPos(bossIntro.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 120f), new Vector2(720f, 92f));
        var bossIntroTxt = MakeTMP("BossIntroName", bossIntro.transform, "SLIME QUEEN APPROACHES!", 38f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
        Stretch(bossIntroTxt.rectTransform, 32f, 0f, 32f, 0f);
        bossIntro.gameObject.SetActive(false);

        var hudSo = new SerializedObject(hud);
        hudSo.FindProperty("hudContainer").objectReferenceValue = hudGo;
        hudSo.FindProperty("waveProgressFill").objectReferenceValue = foesFill;
        hudSo.FindProperty("enemiesLeftText").objectReferenceValue = foesTxt;
        hudSo.FindProperty("playerCaveFill").objectReferenceValue = pFill;
        hudSo.FindProperty("playerCaveSmoothBar").objectReferenceValue = pSmooth;
        hudSo.FindProperty("playerCaveHpText").objectReferenceValue = pHpTxt;
        hudSo.FindProperty("enemyTargetPanel").objectReferenceValue = ePanel.gameObject;
        hudSo.FindProperty("enemyTargetFill").objectReferenceValue = eFill;
        hudSo.FindProperty("enemyTargetSmoothBar").objectReferenceValue = eSmooth;
        hudSo.FindProperty("enemyTargetLabel").objectReferenceValue = eLabel;
        hudSo.FindProperty("enemyTargetHpText").objectReferenceValue = eHpTxt;
        hudSo.FindProperty("bossHpBannerObject").objectReferenceValue = bPanel.gameObject;
        hudSo.FindProperty("bossHpSmoothBar").objectReferenceValue = bSmooth;
        hudSo.FindProperty("bossNameText").objectReferenceValue = bName;
        hudSo.FindProperty("bossHpText").objectReferenceValue = bHpTxt;
        hudSo.FindProperty("bossIntroBannerObject").objectReferenceValue = bossIntro.gameObject;
        hudSo.FindProperty("bossIntroNameText").objectReferenceValue = bossIntroTxt;
        hudSo.FindProperty("waveTitleText").objectReferenceValue = waveTitle;
        hudSo.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
        hudSo.FindProperty("speedButton").objectReferenceValue = speedBtn;
        hudSo.FindProperty("speedButtonBg").objectReferenceValue = speedBtn.GetComponent<Image>();
        hudSo.FindProperty("speedNormalSprite").objectReferenceValue = sp.btnSlate;
        hudSo.FindProperty("speedFastSprite").objectReferenceValue = sp.btnGold;
        hudSo.FindProperty("speedButtonLabel").objectReferenceValue = speedTxt;
        hudSo.FindProperty("alertBannerObject").objectReferenceValue = alertBanner.gameObject;
        hudSo.FindProperty("alertBannerText").objectReferenceValue = alertTxt;
        hudSo.ApplyModifiedPropertiesWithoutUndo();

        // --- BOTTOM-LEFT ENERGY WIDGET (clean, no ad button inside mis-tap zone!) ---
        var energyGo = FindGO(scene, "EnergyPanel");
        var energyUI = FindFirst<EnergyUI>(scene);
        if (energyGo != null && energyUI != null) {
            for (int i = energyGo.transform.childCount - 1; i >= 0; i--) {
                Object.DestroyImmediate(energyGo.transform.GetChild(i).gameObject);
            }
            var eRt = energyGo.GetComponent<RectTransform>();
            SetAnchorPos(eRt, 0f, 0f, 0f, 0f, new Vector2(182f, 84f), new Vector2(316f, 118f));
            var eBg = energyGo.GetComponent<Image>();
            eBg.sprite = sp.panelHud;
            eBg.type = Image.Type.Sliced;
            eBg.color = Color.white;

            var boltIc = MakeImage("EnergyIcon", energyGo.transform, sp.iconBolt, Color.white, false, false);
            SetAnchorPos(boltIc.rectTransform, 0f, 1f, 0f, 1f, new Vector2(34f, -30f), new Vector2(34f, 38f));
            boltIc.preserveAspect = true;
            var eTxt = MakeTMP("EnergyText", energyGo.transform, "25 / 100", 30f, lilita, labelMat, CreamWhite, TextAlignmentOptions.Left);
            SetAnchorPos(eTxt.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(22f, -30f), new Vector2(204f, 40f));
            var barBg = MakeImage("FillBg", energyGo.transform, sp.barFrame, Color.white, false, true);
            SetAnchorPos(barBg.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -8f), new Vector2(276f, 32f));
            var fill = MakeImage("FillBar", barBg.transform, sp.barFill, UIStyleTokens.EnergyCyan, false, false);
            Stretch(fill.rectTransform, 5f, 5f, 5f, 5f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0.25f;
            var cap = MakeTMP("BountyCaption", energyGo.transform, "+2 per kill", 17f, nunitoExtra, labelMat, HeaderGold, TextAlignmentOptions.Center);
            SetAnchorPos(cap.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 18f), new Vector2(240f, 22f));

            // Relocated Floating Rewarded Ad Pill tucked below YOUR CITADEL (top-left, ZERO mis-taps!)
            var boostBtn = Make3DButton("EnergyBoostAdBtn", hudGo.transform, sp.btnGold, "+30", 24f, lilita, goldBtnMat, InkGoldDark, new Vector2(0f, 0f), new Vector2(182f, 56f));
            var bRt = boostBtn.GetComponent<RectTransform>();
            SetAnchorPos(bRt, 0f, 1f, 0f, 1f, new Vector2(115f, -150f), new Vector2(182f, 56f));
            var pv = MakeImage("PlayVideoIcon", boostBtn.transform, sp.iconPlayVideo, Color.white, false, false);
            SetAnchorPos(pv.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(30f, 2f), new Vector2(34f, 34f));
            pv.preserveAspect = true;
            var bBolt = MakeImage("Bolt", boostBtn.transform, sp.iconBolt, Color.white, false, false);
            SetAnchorPos(bBolt.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-30f, 2f), new Vector2(26f, 30f));
            bBolt.preserveAspect = true;
            var bTxt = boostBtn.GetComponentInChildren<TextMeshProUGUI>();
            SetAnchorPos(bTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 2f), new Vector2(88f, 38f));
            boostBtn.gameObject.AddComponent<CanvasGroup>();
            var bp = boostBtn.gameObject.AddComponent<UIBreathingPulse>();
            var bpSo = new SerializedObject(bp);
            bpSo.FindProperty("amplitude").floatValue = 0.045f;
            bpSo.FindProperty("frequency").floatValue = 4.0f;
            bpSo.ApplyModifiedPropertiesWithoutUndo();

            var euSo = new SerializedObject(energyUI);
            euSo.FindProperty("containerObject").objectReferenceValue = energyGo;
            euSo.FindProperty("fillBar").objectReferenceValue = fill;
            euSo.FindProperty("energyText").objectReferenceValue = eTxt;
            euSo.FindProperty("energyBoostButton").objectReferenceValue = boostBtn;
            euSo.FindProperty("energyBoostJuice").objectReferenceValue = boostBtn.GetComponent<UIButtonJuice>();
            euSo.FindProperty("energyBoostLabel").objectReferenceValue = bTxt;
            euSo.FindProperty("energyBoostPulse").objectReferenceValue = bp;
            euSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- DYNAMIC-FIT BOTTOM TROOP CARD DOCK ---
        var deployGo = FindGO(scene, "DeploymentMenu");
        var deployUI = FindFirst<DeploymentUI>(scene);
        if (deployGo != null && deployUI != null) {
            for (int i = deployGo.transform.childCount - 1; i >= 0; i--) {
                Object.DestroyImmediate(deployGo.transform.GetChild(i).gameObject);
            }
            var dRt = deployGo.GetComponent<RectTransform>();
            SetAnchorPos(dRt, 1f, 0f, 1f, 0f, new Vector2(-28f, 20f), new Vector2(200f, 214f));
            dRt.pivot = new Vector2(1f, 0f);
            var dBg = deployGo.GetComponent<Image>();
            dBg.sprite = sp.panelHud;
            dBg.type = Image.Type.Sliced;
            dBg.color = Color.white;

            var hlg = deployGo.GetComponent<HorizontalLayoutGroup>() ?? deployGo.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 10, 12);
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            var csf = deployGo.GetComponent<ContentSizeFitter>() ?? deployGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }
    }

    // -----------------------------------------------------------------------
    // 7. Victory & Defeat Modals (Sunburst, Stars, Unlock Spotlight, Stat Chips, Tactical Intel)
    // -----------------------------------------------------------------------
    private static void RebuildVictoryAndDefeat(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat, Material goldBtnMat) {
        var endUI = FindFirst<GameEndUI>(scene);
        if (endUI == null) return;
        var so = new SerializedObject(endUI);

        // --- VICTORY ---
        var vp = FindGO(scene, "VictoryPanel");
        if (vp != null) {
            for (int i = vp.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(vp.transform.GetChild(i).gameObject);
            SetAnchorPos(vp.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 18f), new Vector2(780f, 700f));
            var vpImg = vp.GetComponent<Image>();
            vpImg.sprite = sp.panelParchment;
            vpImg.type = Image.Type.Sliced;
            vpImg.color = Color.white;

            // Slowly rotating golden sunburst behind header crest!
            var sun = MakeImage("SunburstRays", vp.transform, sp.sunburst, new Color(1f, 0.92f, 0.55f, 0.85f), false, false);
            SetAnchorPos(sun.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -12f), new Vector2(460f, 460f));
            var sunRot = sun.gameObject.AddComponent<UIBreathingPulse>();
            var srSo = new SerializedObject(sunRot);
            srSo.FindProperty("amplitude").floatValue = 0f;
            srSo.FindProperty("rotateDegreesPerSecond").floatValue = 12f;
            srSo.ApplyModifiedPropertiesWithoutUndo();

            var hdr = MakeImage("VictoryHeader", vp.transform, sp.headerGold, Color.white, false, true);
            SetAnchorPos(hdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 14f), new Vector2(520f, 84f));
            var crL = MakeImage("CrownL", hdr.transform, sp.iconCrown, Color.white, false, false);
            SetAnchorPos(crL.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(56f, 4f), new Vector2(48f, 48f));
            crL.preserveAspect = true;
            var crR = MakeImage("CrownR", hdr.transform, sp.iconCrown, Color.white, false, false);
            SetAnchorPos(crR.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-56f, 4f), new Vector2(48f, 48f));
            crR.preserveAspect = true;
            var vt = MakeTMP("VictoryTitle", hdr.transform, "VICTORY!", 42f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
            Stretch(vt.rectTransform, 70f, 0f, 70f, 2f);

            var vStars = new Image[3];
            float[] sx = { -94f, 0f, 94f };
            float[] sy = { -94f, -80f, -94f };
            float[] ssz = { 78f, 94f, 78f };
            for (int i = 0; i < 3; i++) {
                var st = MakeImage($"VictoryStar_{i}", vp.transform, sp.starEmpty, Color.white, false, false);
                SetAnchorPos(st.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(sx[i], sy[i]), new Vector2(ssz[i], ssz[i]));
                st.preserveAspect = true;
                vStars[i] = st;
            }

            var sumBox = MakeImage("VictorySummaryCard", vp.transform, sp.cardFrame, new Color(0.95f, 0.89f, 0.76f, 1f), false, true);
            SetAnchorPos(sumBox.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 108f), new Vector2(676f, 152f));
            var vSum = MakeTMP("VictorySummary", sumBox.transform, "WAVE 1 CLEARED!", 24f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
            SetAnchorPos(vSum.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -26f), new Vector2(620f, 32f));
            var coinIc = MakeImage("RewardCoin", sumBox.transform, sp.iconCoin, Color.white, false, false);
            SetAnchorPos(coinIc.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-84f, 0f), new Vector2(56f, 56f));
            coinIc.preserveAspect = true;
            var heroGold = MakeTMP("VictoryHeroGold", sumBox.transform, "+108", 54f, lilita, parchmentMat, new Color32(0x9C, 0x60, 0x06, 0xFF), TextAlignmentOptions.Left);
            SetAnchorPos(heroGold.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(46f, 0f), new Vector2(190f, 64f));
            var bonusChips = MakeTMP("VictoryBonusChips", sumBox.transform, "FIRST CLEAR +50%   3-STAR +36", 19f, nunitoExtra, parchmentMat, InkMuted, TextAlignmentOptions.Center);
            SetAnchorPos(bonusChips.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(0f, 22f), new Vector2(640f, 28f));

            // New Troop Unlock Spotlight card
            var unlockCard = MakeImage("UnlockSpotlightCard", vp.transform, sp.cardFrameGold, Color.white, false, true);
            SetAnchorPos(unlockCard.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -12f), new Vector2(560f, 80f));
            var uWell = MakeImage("Well", unlockCard.transform, sp.portraitWell, Color.white, false, true);
            SetAnchorPos(uWell.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(48f, 0f), new Vector2(62f, 62f));
            var uPort = MakeImage("Portrait", uWell.transform, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI_Portraits/Man_Spear.png"), Color.white, false, false);
            Stretch(uPort.rectTransform, 4f, 4f, 4f, 4f);
            uPort.preserveAspect = true;
            var uTxt = MakeTMP("UnlockText", unlockCard.transform, "NEW TROOP: SPEAR!", 25f, lilita, parchmentMat, new Color32(0x1D, 0x60, 0x8C, 0xFF), TextAlignmentOptions.Left);
            SetAnchorPos(uTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(42f, 0f), new Vector2(440f, 40f));
            unlockCard.gameObject.SetActive(false);

            // 4 Mini Stat Chips
            var vStatVals = BuildStatChips("VictoryStatChips", vp.transform, sp, lilita, nunitoExtra, parchmentMat, -94f);
            var vStatsCompat = MakeTMP("VictoryStats", vp.transform, "SLAIN 0", 12f, nunitoExtra, parchmentMat, new Color(0, 0, 0, 0), TextAlignmentOptions.Center);
            SetAnchorPos(vStatsCompat.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -138f), new Vector2(10f, 10f));

            // Action Hierarchy
            var nextBtn = Make3DButton("NextWaveBtn", vp.transform, sp.btnEmerald, "NEXT WAVE", 32f, lilita, headingMat, CreamWhite, new Vector2(0f, -166f), new Vector2(480f, 78f));
            var dblBtn = Make3DButton("DoubleGoldBtn", vp.transform, sp.btnGold, "2x GOLD (+108)", 26f, lilita, goldBtnMat, InkGoldDark, new Vector2(0f, -248f), new Vector2(420f, 68f));
            var dblPv = MakeImage("PlayVideoIcon", dblBtn.transform, sp.iconPlayVideo, Color.white, false, false);
            SetAnchorPos(dblPv.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(42f, 2f), new Vector2(38f, 38f));
            dblPv.preserveAspect = true;
            var dblTxt = dblBtn.GetComponentInChildren<TextMeshProUGUI>();
            SetAnchorPos(dblTxt.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(18f, 2f), new Vector2(330f, 48f));

            var vShop = Make3DButton("VictoryShopBtn", vp.transform, sp.btnCobalt, "ARMORY", 25f, lilita, headingMat, CreamWhite, new Vector2(-128f, -312f), new Vector2(236f, 58f));
            var vBadge = MakeImage("ArmoryBadge", vShop.transform, sp.iconUpgradeArrow, Color.white, false, false);
            SetAnchorPos(vBadge.rectTransform, 1f, 1f, 0.5f, 0.5f, new Vector2(-2f, -2f), new Vector2(34f, 34f));
            vBadge.preserveAspect = true;
            var vMenu = Make3DButton("VictoryMenuBtn", vp.transform, sp.btnSlate, "MENU", 25f, lilita, headingMat, CreamWhite, new Vector2(128f, -312f), new Vector2(236f, 58f));

            so.FindProperty("victoryPanel").objectReferenceValue = vp;
            so.FindProperty("victorySummaryText").objectReferenceValue = vSum;
            so.FindProperty("victoryHeroGoldText").objectReferenceValue = heroGold;
            so.FindProperty("victoryBonusChipsText").objectReferenceValue = bonusChips;
            so.FindProperty("unlockSpotlightCard").objectReferenceValue = unlockCard.gameObject;
            so.FindProperty("unlockSpotlightPortrait").objectReferenceValue = uPort;
            so.FindProperty("unlockSpotlightText").objectReferenceValue = uTxt;
            so.FindProperty("nextWaveButton").objectReferenceValue = nextBtn;
            so.FindProperty("doubleGoldAdButton").objectReferenceValue = dblBtn;
            so.FindProperty("doubleGoldButtonText").objectReferenceValue = dblTxt;
            so.FindProperty("victoryShopButton").objectReferenceValue = vShop;
            so.FindProperty("victoryArmoryBadge").objectReferenceValue = vBadge.gameObject;
            so.FindProperty("victoryMenuButton").objectReferenceValue = vMenu;
            SetObjectArray(so, "victoryStarImages", vStars);
            so.FindProperty("starFilledSprite").objectReferenceValue = sp.starFilled;
            so.FindProperty("starEmptySprite").objectReferenceValue = sp.starEmpty;
            so.FindProperty("victoryStatsText").objectReferenceValue = vStatsCompat;
            SetObjectArray(so, "victoryStatValues", vStatVals);
        }

        // --- DEFEAT ---
        var dp = FindGO(scene, "DefeatPanel");
        if (dp != null) {
            for (int i = dp.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(dp.transform.GetChild(i).gameObject);
            SetAnchorPos(dp.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 18f), new Vector2(760f, 620f));
            var dpImg = dp.GetComponent<Image>();
            dpImg.sprite = sp.panelParchment;
            dpImg.type = Image.Type.Sliced;
            dpImg.color = Color.white;

            var hdr = MakeImage("DefeatHeader", dp.transform, sp.headerCrimson, Color.white, false, true);
            SetAnchorPos(hdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 14f), new Vector2(520f, 84f));
            var shIc = MakeImage("CrackedShield", hdr.transform, sp.iconDefeatShield, Color.white, false, false);
            SetAnchorPos(shIc.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(58f, 2f), new Vector2(50f, 50f));
            shIc.preserveAspect = true;
            var shR = MakeImage("CrackedShieldR", hdr.transform, sp.iconDefeatShield, Color.white, false, false);
            SetAnchorPos(shR.rectTransform, 1f, 0.5f, 1f, 0.5f, new Vector2(-58f, 2f), new Vector2(50f, 50f));
            shR.preserveAspect = true;
            var dt = MakeTMP("DefeatTitle", hdr.transform, "DEFEAT", 42f, lilita, headingMat, CreamWhite, TextAlignmentOptions.Center);
            Stretch(dt.rectTransform, 72f, 0f, 72f, 2f);

            var dSum = MakeTMP("DefeatSummary", dp.transform, "WAVE 1 FAILED  •  +17", 28f, lilita, parchmentMat, new Color32(0x99, 0x29, 0x1E, 0xFF), TextAlignmentOptions.Center);
            SetAnchorPos(dSum.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, -92f), new Vector2(640f, 40f));

            // Highlighted Tactical Intel Box
            var intel = MakeImage("TacticalIntelBox", dp.transform, sp.cardFrameGold, new Color(0.98f, 0.94f, 0.84f, 1f), false, true);
            SetAnchorPos(intel.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 76f), new Vector2(660f, 118f));
            var intelHdr = MakeTMP("IntelHeader", intel.transform, "TACTICAL INTEL", 17f, lilita, parchmentMat, new Color32(0x9C, 0x60, 0x06, 0xFF), TextAlignmentOptions.Left);
            SetAnchorPos(intelHdr.rectTransform, 0f, 1f, 0.5f, 0.5f, new Vector2(198f, -31f), new Vector2(200f, 24f));
            var ctrIcon = MakeImage("DefeatCounterIcon", intel.transform, sp.iconSlash, Color.white, false, false);
            SetAnchorPos(ctrIcon.rectTransform, 0f, 0.5f, 0.5f, 0.5f, new Vector2(58f, -4f), new Vector2(66f, 66f));
            ctrIcon.preserveAspect = true;
            var dTip = MakeTMP("DefeatTipText", intel.transform, "Weak to SLASH — Upgrade Sword!", 25f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
            SetAnchorPos(dTip.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(46f, -14f), new Vector2(520f, 58f));

            var dStatVals = BuildStatChips("DefeatStatChips", dp.transform, sp, lilita, nunitoExtra, parchmentMat, -36f);
            var dStatsCompat = MakeTMP("DefeatStats", dp.transform, "SLAIN 0", 12f, nunitoExtra, parchmentMat, new Color(0, 0, 0, 0), TextAlignmentOptions.Center);
            SetAnchorPos(dStatsCompat.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, -84f), new Vector2(10f, 10f));

            var retryBtn = Make3DButton("RetryBtn", dp.transform, sp.btnEmerald, "RETRY WAVE", 32f, lilita, headingMat, CreamWhite, new Vector2(0f, -142f), new Vector2(460f, 80f));
            // Outer pulsing gold halo MUST be a sibling behind DefeatShopBtn (never a child, or uGUI paints it over the blue button!)
            var dGlow = MakeImage("ArmoryGlow", dp.transform, sp.cardGlow, new Color(1f, 0.85f, 0.30f, 0.90f), false, true);
            SetAnchorPos(dGlow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-128f, -238f), new Vector2(262f, 94f));
            var dgp = dGlow.gameObject.AddComponent<UIBreathingPulse>();
            var dgpSo = new SerializedObject(dgp);
            dgpSo.FindProperty("amplitude").floatValue = 0.055f;
            dgpSo.FindProperty("frequency").floatValue = 4.0f;
            dgpSo.ApplyModifiedPropertiesWithoutUndo();

            var dShop = Make3DButton("DefeatShopBtn", dp.transform, sp.btnCobalt, "ARMORY", 26f, lilita, headingMat, CreamWhite, new Vector2(-128f, -238f), new Vector2(236f, 68f));

            var dMenu = Make3DButton("DefeatMenuBtn", dp.transform, sp.btnSlate, "MENU", 26f, lilita, headingMat, CreamWhite, new Vector2(128f, -238f), new Vector2(236f, 68f));

            so.FindProperty("defeatPanel").objectReferenceValue = dp;
            so.FindProperty("defeatSummaryText").objectReferenceValue = dSum;
            so.FindProperty("defeatCounterIcon").objectReferenceValue = ctrIcon;
            so.FindProperty("defeatTipText").objectReferenceValue = dTip;
            so.FindProperty("slashIconSprite").objectReferenceValue = sp.iconSlash;
            so.FindProperty("pierceIconSprite").objectReferenceValue = sp.iconPierce;
            so.FindProperty("bluntIconSprite").objectReferenceValue = sp.iconBlunt;
            so.FindProperty("retryButton").objectReferenceValue = retryBtn;
            so.FindProperty("defeatShopButton").objectReferenceValue = dShop;
            so.FindProperty("defeatArmoryGlow").objectReferenceValue = dGlow.gameObject;
            so.FindProperty("defeatMenuButton").objectReferenceValue = dMenu;
            so.FindProperty("defeatStatsText").objectReferenceValue = dStatsCompat;
            SetObjectArray(so, "defeatStatValues", dStatVals);
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TextMeshProUGUI[] BuildStatChips(string name, Transform parent, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra, Material parchmentMat, float y) {
        string[] labels = { "SLAIN", "DEPLOYED", "LOST", "TIME" };
        Sprite[] icons = { sp.iconSkull, sp.iconCrossedSwords, sp.iconDefeatShield, sp.iconHourglass };
        var values = new TextMeshProUGUI[4];
        var row = new GameObject(name, typeof(RectTransform));
        row.layer = 5;
        row.transform.SetParent(parent, false);
        SetAnchorPos(row.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, y), new Vector2(680f, 66f));

        for (int i = 0; i < 4; i++) {
            float x = -252f + i * 168f;
            var chip = MakeImage($"Chip_{labels[i]}", row.transform, sp.pillParchment, new Color(0.95f, 0.90f, 0.78f, 1f), false, true);
            SetAnchorPos(chip.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(x, 0f), new Vector2(154f, 62f));
            var ic = MakeImage("Icon", chip.transform, icons[i], Color.white, false, false);
            SetAnchorPos(ic.rectTransform, 0f, 0.5f, 0f, 0.5f, new Vector2(28f, 0f), new Vector2(30f, 30f));
            ic.preserveAspect = true;
            var lbl = MakeTMP("Lbl", chip.transform, labels[i], 13f, nunitoExtra, parchmentMat, InkMuted, TextAlignmentOptions.Left);
            SetAnchorPos(lbl.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(20f, -18f), new Vector2(96f, 18f));
            var val = MakeTMP("Val", chip.transform, i == 3 ? "0:00" : "0", 24f, lilita, parchmentMat, InkEspresso, TextAlignmentOptions.Left);
            SetAnchorPos(val.rectTransform, 0.5f, 0f, 0.5f, 0f, new Vector2(20f, 22f), new Vector2(96f, 28f));
            values[i] = val;
        }
        return values;
    }

    // -----------------------------------------------------------------------
    // 8. Tutorial Carousel (Centered, Zero Title Collision, Crossed Swords, Armor Icons)
    // -----------------------------------------------------------------------
    private static void RebuildHowToPlay(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat) {
        var panel = FindGO(scene, "HowToPlayPanel");
        var ht = FindFirst<HowToPlayUI>(scene);
        if (panel == null || ht == null) return;

        // Vertically centered cleanly so header NEVER collides with Main Menu crest behind it (plus 60% dark scrim!)
        var pRt = panel.GetComponent<RectTransform>();
        SetAnchorPos(pRt, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 0f), new Vector2(1060f, 640f));
        var pImg = panel.GetComponent<Image>();
        pImg.sprite = sp.panelParchment;
        pImg.type = Image.Type.Sliced;
        pImg.color = Color.white;

        var hdr = panel.transform.Find("HowToPlayHeader")?.GetComponent<Image>();
        if (hdr != null) {
            hdr.sprite = sp.headerWood;
            SetAnchorPos(hdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 12f), new Vector2(540f, 82f));
            var t = hdr.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) { t.font = lilita; t.fontSharedMaterial = headingMat; t.color = HeaderGold; t.fontSize = 36f; }
        }

        // Replace close button with crisp square X button
        var closeBtn = panel.transform.Find("HowToPlayCloseBtn")?.GetComponent<Button>();
        if (closeBtn != null) {
            var ci = closeBtn.GetComponent<Image>();
            ci.sprite = sp.btnCrimson;
            ci.type = Image.Type.Sliced;
            SetAnchorPos(closeBtn.GetComponent<RectTransform>(), 1f, 1f, 1f, 1f, new Vector2(-54f, -48f), new Vector2(72f, 72f));
            var oldT = closeBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (oldT != null) oldT.gameObject.SetActive(false);
            var existingX = closeBtn.transform.Find("XIcon");
            var xi = existingX != null ? existingX.GetComponent<Image>() : MakeImage("XIcon", closeBtn.transform, sp.iconCloseX, Color.white, false, false);
            Stretch(xi.rectTransform, 14f, 14f, 14f, 14f);
            xi.preserveAspect = true;
        }

        // Slide 0: replace shield icon above ATTACK! with Crossed Swords (nested inside Flow/)!
        Transform attackCard = panel.transform.Find("SlideStage/Slide_0_Deploy/Flow/GoalCard")
            ?? panel.transform.Find("SlideStage/Slide_0_Deploy/GoalCard");
        if (attackCard != null) {
            foreach (var img in attackCard.GetComponentsInChildren<Image>(true)) {
                if (img.gameObject != attackCard.gameObject) {
                    img.sprite = sp.iconCrossedSwords;
                    img.preserveAspect = true;
                }
            }
        }

        // Slide 1: Exact non-overlapping row rhythm: [Troop][ATK]  ▸  [ArmorIcon][HEAVY ARMOR]  [1.5x DMG]
        var slide1 = panel.transform.Find("SlideStage/Slide_1_Counters");
        if (slide1 != null) {
            Sprite[] armIcons = { sp.iconArmorHeavy, sp.iconArmorNone, sp.iconArmorLight };
            string[] rowNames = { "Row_BLUNT", "Row_SLASH", "Row_PIERCE" };
            for (int k = 0; k < rowNames.Length; k++) {
                Transform row = slide1.Find(rowNames[k]);
                if (row == null) continue;
                var arr = row.Find("Arr")?.GetComponent<RectTransform>();
                if (arr != null) SetAnchorPos(arr, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-126f, 0f), new Vector2(46f, 46f));

                var existing = row.Find("ArmorIcon");
                var ai = existing != null ? existing.GetComponent<Image>() : MakeImage("ArmorIcon", row, armIcons[k], Color.white, false, false);
                ai.sprite = armIcons[k];
                ai.preserveAspect = true;
                SetAnchorPos(ai.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-50f, 0f), new Vector2(52f, 52f));

                var defTmp = row.Find("Def")?.GetComponent<TextMeshProUGUI>();
                if (defTmp != null) {
                    defTmp.alignment = TextAlignmentOptions.Left;
                    defTmp.enableAutoSizing = true;
                    defTmp.fontSizeMin = 18f;
                    defTmp.fontSizeMax = 26f;
                    defTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    SetAnchorPos(defTmp.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(106f, 0f), new Vector2(240f, 52f));
                }

                var badge = row.Find("MultBadge")?.GetComponent<RectTransform>();
                if (badge != null) {
                    badge.sizeDelta = new Vector2(184f, badge.sizeDelta.y);
                    var bTmp = badge.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (bTmp != null) { bTmp.font = lilita; bTmp.fontSharedMaterial = labelMat; }
                }
            }
        }

        // Step counter pill readability ("1 / 4")
        var stepTmp = panel.transform.Find("StepCounterPill/StepCounterText")?.GetComponent<TextMeshProUGUI>();
        if (stepTmp != null) {
            stepTmp.font = lilita;
            stepTmp.fontSharedMaterial = labelMat;
            stepTmp.color = CreamWhite;
        }

        // Style navigation buttons consistently in LilitaOne!
        foreach (string bn in new[] { "PrevSlideBtn", "NextSlideBtn" }) {
            var b = panel.transform.Find(bn)?.GetComponent<Button>();
            if (b != null) {
                var bi = b.GetComponent<Image>();
                bi.sprite = bn == "NextSlideBtn" ? sp.btnEmerald : sp.btnCobalt;
                bi.type = Image.Type.Sliced;
                var bt = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (bt != null) { bt.font = lilita; bt.fontSharedMaterial = headingMat; bt.color = CreamWhite; }
            }
        }

        // Unify caption fonts to Nunito-ExtraBold!
        foreach (string sn in new[] { "Slide_0_Deploy", "Slide_2_Bosses", "Slide_3_Upgrade" }) {
            var cap = panel.transform.Find($"SlideStage/{sn}/Caption")?.GetComponent<TextMeshProUGUI>();
            if (cap != null) {
                cap.font = nunitoExtra;
                cap.fontSharedMaterial = parchmentMat;
                cap.color = InkEspresso;
            }
        }
    }

    // -----------------------------------------------------------------------
    // 9. Pause & Quit Modals (Audio moved into Pause! Bold white text on Quit!)
    // -----------------------------------------------------------------------
    private static void RebuildPauseAndQuit(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material labelMat, Material parchmentMat) {
        var pause = FindGO(scene, "PausePanel");
        var pUI = FindFirst<PauseUI>(scene);
        if (pause != null && pUI != null) {
            for (int i = pause.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(pause.transform.GetChild(i).gameObject);
            SetAnchorPos(pause.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, Vector2.zero, new Vector2(560f, 560f));
            var pi = pause.GetComponent<Image>();
            pi.sprite = sp.panelParchment;
            pi.type = Image.Type.Sliced;
            pi.color = Color.white;

            var hdr = MakeImage("PauseHeader", pause.transform, sp.headerWood, Color.white, false, true);
            SetAnchorPos(hdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 12f), new Vector2(400f, 78f));
            var pt = MakeTMP("PauseTitle", hdr.transform, "PAUSED", 38f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
            Stretch(pt.rectTransform, 20f, 0f, 20f, 2f);

            var resume = Make3DButton("ResumeBtn", pause.transform, sp.btnEmerald, "RESUME", 30f, lilita, headingMat, CreamWhite, new Vector2(0f, 148f), new Vector2(390f, 78f));
            var restart = Make3DButton("RestartBtn", pause.transform, sp.btnCobalt, "RESTART WAVE", 26f, lilita, headingMat, CreamWhite, new Vector2(0f, 54f), new Vector2(390f, 72f));
            var sound = Make3DButton("PauseSoundBtn", pause.transform, sp.btnSlate, "SOUND: ON", 26f, lilita, headingMat, CreamWhite, new Vector2(0f, -34f), new Vector2(390f, 72f));
            var menu = Make3DButton("PauseMenuBtn", pause.transform, sp.btnCrimson, "RETREAT TO MENU", 24f, lilita, headingMat, CreamWhite, new Vector2(0f, -122f), new Vector2(390f, 72f));
            var quit = Make3DButton("PauseQuitBtn", pause.transform, sp.btnSlate, "EXIT GAME", 22f, lilita, headingMat, CreamWhite, new Vector2(0f, -206f), new Vector2(260f, 56f));

            var so = new SerializedObject(pUI);
            so.FindProperty("pausePanel").objectReferenceValue = pause;
            so.FindProperty("resumeButton").objectReferenceValue = resume;
            so.FindProperty("restartButton").objectReferenceValue = restart;
            so.FindProperty("soundButton").objectReferenceValue = sound;
            so.FindProperty("soundButtonLabel").objectReferenceValue = sound.GetComponentInChildren<TextMeshProUGUI>();
            so.FindProperty("mainMenuButton").objectReferenceValue = menu;
            so.FindProperty("quitButton").objectReferenceValue = quit;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var quitPanel = FindGO(scene, "QuitPanel");
        var qUI = FindFirst<QuitUI>(scene);
        if (quitPanel != null && qUI != null) {
            for (int i = quitPanel.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(quitPanel.transform.GetChild(i).gameObject);
            SetAnchorPos(quitPanel.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, Vector2.zero, new Vector2(640f, 360f));
            var qi = quitPanel.GetComponent<Image>();
            qi.sprite = sp.panelParchment;
            qi.type = Image.Type.Sliced;
            qi.color = Color.white;

            var hdr = MakeImage("QuitHeader", quitPanel.transform, sp.headerWood, Color.white, false, true);
            SetAnchorPos(hdr.rectTransform, 0.5f, 1f, 0.5f, 1f, new Vector2(0f, 12f), new Vector2(440f, 76f));
            var qt = MakeTMP("QuitTitle", hdr.transform, "EXIT GAME?", 34f, lilita, headingMat, HeaderGold, TextAlignmentOptions.Center);
            Stretch(qt.rectTransform, 24f, 0f, 24f, 2f);

            var msgCard = MakeImage("QuitMessageCard", quitPanel.transform, sp.cardFrame, new Color(0.94f, 0.89f, 0.76f, 1f), false, true);
            SetAnchorPos(msgCard.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(0f, 20f), new Vector2(560f, 124f));
            var msg = MakeTMP("QuitMessage", msgCard.transform, "Your campaign progress and upgrades are saved automatically.", 24f, nunitoExtra, parchmentMat, InkEspresso, TextAlignmentOptions.Center);
            Stretch(msg.rectTransform, 24f, 12f, 24f, 12f);

            var stay = Make3DButton("CancelQuitBtn", quitPanel.transform, sp.btnEmerald, "STAY", 30f, lilita, headingMat, CreamWhite, new Vector2(-132f, -106f), new Vector2(236f, 78f));
            var confirm = Make3DButton("ConfirmQuitBtn", quitPanel.transform, sp.btnCrimson, "QUIT GAME", 26f, lilita, headingMat, CreamWhite, new Vector2(132f, -106f), new Vector2(236f, 72f));

            var so = new SerializedObject(qUI);
            so.FindProperty("mainMenuUI").objectReferenceValue = FindFirst<MainMenuUI>(scene);
            so.FindProperty("confirmQuitButton").objectReferenceValue = confirm;
            so.FindProperty("cancelQuitButton").objectReferenceValue = stay;
            so.FindProperty("titleText").objectReferenceValue = qt;
            so.FindProperty("messageText").objectReferenceValue = msg;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void RebuildSimulatedAdCard(Scene scene, SpriteCache sp, TMP_FontAsset lilita, TMP_FontAsset nunitoExtra,
        Material headingMat, Material parchmentMat) {
        var card = FindGO(scene, "SimulatedAdCard");
        if (card == null) return;
        var img = card.GetComponent<Image>();
        if (img != null) { img.sprite = sp.panelParchment; img.type = Image.Type.Sliced; }
        foreach (var t in card.GetComponentsInChildren<TextMeshProUGUI>(true)) {
            if (t.GetComponentInParent<Button>() != null) {
                t.font = lilita; t.fontSharedMaterial = headingMat; t.color = CreamWhite;
            } else {
                t.font = nunitoExtra; t.fontSharedMaterial = parchmentMat; t.color = InkEspresso;
            }
        }
        // Keep AdBannerBar GameObject inside SafeAreaFitter for layout/tests, but disable visible box & "SPONSORED" text
        // so AdMob's native Android banner renders cleanly without overlapping a framed box.
        var bannerGo = FindGO(scene, "AdBannerBar");
        if (bannerGo != null) {
            var bImg = bannerGo.GetComponent<Image>();
            if (bImg != null) { bImg.enabled = false; bImg.raycastTarget = false; }
            var bannerTxt = bannerGo.GetComponentInChildren<TextMeshProUGUI>(true);
            if (bannerTxt != null) { bannerTxt.gameObject.SetActive(false); }
        }
    }

    // -----------------------------------------------------------------------
    // 9b. BeerStudios Full-Screen Animated Splash Intro Overlay
    // -----------------------------------------------------------------------
    private static void RebuildSplashIntroOverlay(Scene scene) {
        var staticCanvas = FindGO(scene, "Static_Canvas");
        if (staticCanvas == null) return;

        Transform existing = staticCanvas.transform.Find("SplashIntroOverlay");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        // Video-only MP4 + separate MP3 avoids Android AAC negative priming sample stalls (-21333 us).
        const string clipPath = "Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/06_Animation/mp4/beer-studios_splash_1080p60.mp4";
        const string audioPath = "Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/06_Animation/beer-studios_splash-sound.mp3";
        var clip = AssetDatabase.LoadAssetAtPath<UnityEngine.Video.VideoClip>(clipPath);
        var audioClip = AssetDatabase.LoadAssetAtPath<AudioClip>(audioPath);

        var overlay = new GameObject("SplashIntroOverlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
            typeof(UnityEngine.Video.VideoPlayer), typeof(AudioSource), typeof(SplashIntroController));
        overlay.layer = 5;
        overlay.transform.SetParent(staticCanvas.transform, false);
        Stretch(overlay.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        overlay.transform.SetAsLastSibling();

        var bg = overlay.GetComponent<Image>();
        // Match the exact charcoal background (#171513) of the BeerStudios splash MP4 so 20:9 sidebars are invisible.
        bg.color = new Color32(0x17, 0x15, 0x13, 0xFF);
        bg.raycastTarget = true;

        var surfaceGo = new GameObject("SplashVideoSurface", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        surfaceGo.layer = 5;
        surfaceGo.transform.SetParent(overlay.transform, false);
        Stretch(surfaceGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var raw = surfaceGo.GetComponent<RawImage>();
        raw.color = Color.white;
        raw.raycastTarget = false;
        raw.enabled = false;
        var fitter = surfaceGo.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 16f / 9f;

        var vp = overlay.GetComponent<UnityEngine.Video.VideoPlayer>();
        vp.playOnAwake = false;
        vp.clip = clip;

        var audio = overlay.GetComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = false;

        var ctrl = overlay.GetComponent<SplashIntroController>();
        var so = new SerializedObject(ctrl);
        so.FindProperty("overlayRoot").objectReferenceValue = overlay;
        so.FindProperty("canvasGroup").objectReferenceValue = overlay.GetComponent<CanvasGroup>();
        so.FindProperty("videoSurface").objectReferenceValue = raw;
        so.FindProperty("videoAspectFitter").objectReferenceValue = fitter;
        so.FindProperty("videoPlayer").objectReferenceValue = vp;
        so.FindProperty("audioSource").objectReferenceValue = audio;
        so.FindProperty("splashClip").objectReferenceValue = clip;
        so.FindProperty("splashAudioClip").objectReferenceValue = audioClip;
        so.FindProperty("monetizationManager").objectReferenceValue = FindFirst<MonetizationManager>(scene);
        so.FindProperty("gameManager").objectReferenceValue = FindFirst<GameManager>(scene);
        so.ApplyModifiedPropertiesWithoutUndo();

        // Wire QuitUI.splashIntro reference so Back skips the splash intro cleanly
        var quitUI = FindFirst<QuitUI>(scene);
        if (quitUI != null) {
            var qSo = new SerializedObject(quitUI);
            qSo.FindProperty("splashIntro").objectReferenceValue = ctrl;
            qSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // -----------------------------------------------------------------------
    // 10. Battlefield Environment Polish (Zero edits to troop sprites!)
    // -----------------------------------------------------------------------
    private static void ApplyBattlefieldPolish(Scene scene, SpriteCache sp) {
        var skyRoot = FindGO(scene, "SkyAndField");
        if (skyRoot != null) {
            // Remove any old mis-scaled child copies created inside SkyAndField
            Transform oldMid = skyRoot.transform.Find("MidHillsPines");
            if (oldMid != null) Object.DestroyImmediate(oldMid.gameObject);
            Transform oldDecals = skyRoot.transform.Find("LaneDecals");
            if (oldDecals != null) Object.DestroyImmediate(oldDecals.gameObject);

            // Attach in world-scale container (sibling of SkyAndField) so units/coordinates match 1:1!
            Transform envParent = skyRoot.transform.parent;
            Transform oldWorld = envParent != null ? envParent.Find("BattlefieldPolish") : null;
            if (oldWorld != null) Object.DestroyImmediate(oldWorld.gameObject);
            var existingRoot = FindGO(scene, "BattlefieldPolish");
            if (existingRoot != null) Object.DestroyImmediate(existingRoot);

            var polishRoot = new GameObject("BattlefieldPolish").transform;
            if (envParent != null) polishRoot.SetParent(envParent, false);
            polishRoot.position = Vector3.zero;
            polishRoot.localScale = Vector3.one;

            // Mid-ground pine silhouettes + watchtower ridge (between FarMountains -496 & NearHills -490)
            if (sp.midHillsPines != null) {
                var go = new GameObject("MidHillsPines", typeof(SpriteRenderer));
                go.transform.SetParent(polishRoot, false);
                go.transform.position = new Vector3(0f, 1.35f, 0f);
                go.transform.localScale = new Vector3(2.40f, 1.15f, 1f);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = sp.midHillsPines;
                sr.color = new Color(0.28f, 0.50f, 0.42f, 0.72f);
                sr.sortingOrder = -492;
            }

            // Lane surface decals (above bg_color -500, strictly below units & shadows!)
            if (sp.laneTracks != null) {
                for (int i = -1; i <= 1; i++) {
                    var tr = new GameObject($"Tracks_{i}", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    tr.transform.SetParent(polishRoot, false);
                    tr.transform.position = new Vector3(i * 5.2f, -1.16f, 0f);
                    tr.transform.localScale = new Vector3(1.1f, 1.15f, 1f);
                    tr.sprite = sp.laneTracks;
                    tr.color = new Color(1f, 1f, 1f, 0.72f);
                    tr.sortingOrder = -40;
                }
            }
            if (sp.lanePebbles != null) {
                Vector3[] pPos = { new Vector3(-5.8f, -1.48f, 0f), new Vector3(-2.1f, -0.82f, 0f), new Vector3(2.8f, -1.52f, 0f), new Vector3(5.6f, -0.84f, 0f) };
                for (int i = 0; i < pPos.Length; i++) {
                    var pb = new GameObject($"Pebbles_{i}", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    pb.transform.SetParent(polishRoot, false);
                    pb.transform.position = pPos[i];
                    pb.transform.localScale = Vector3.one * (0.65f + (i % 2) * 0.25f);
                    pb.sprite = sp.lanePebbles;
                    pb.sortingOrder = -38;
                }
            }
            if (sp.laneTuft != null) {
                Vector3[] tPos = { new Vector3(-6.4f, 0.06f, 0f), new Vector3(-3.4f, 0.05f, 0f), new Vector3(0.4f, 0.06f, 0f), new Vector3(3.8f, 0.05f, 0f), new Vector3(6.5f, 0.06f, 0f) };
                for (int i = 0; i < tPos.Length; i++) {
                    var tf = new GameObject($"GrassTuft_{i}", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                    tf.transform.SetParent(polishRoot, false);
                    tf.transform.position = tPos[i];
                    tf.transform.localScale = Vector3.one * 0.56f;
                    tf.sprite = sp.laneTuft;
                    tf.sortingOrder = -37;
                }
            }
        }

        // Attach FortressDamageVisuals (crack overlay + rising smoke wisps) to PlayerCave & EnemyCave!
        foreach (var cave in FindAll<CaveBase>(scene)) {
            var fdv = cave.GetComponent<FortressDamageVisuals>() ?? cave.gameObject.AddComponent<FortressDamageVisuals>();
            Transform cracksTr = cave.transform.Find("FortCracksOverlay");
            SpriteRenderer cracksSr;
            if (cracksTr == null) {
                var cgo = new GameObject("FortCracksOverlay", typeof(SpriteRenderer));
                cgo.transform.SetParent(cave.transform, false);
                cgo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                cgo.transform.localScale = Vector3.one * 0.9f;
                cracksSr = cgo.GetComponent<SpriteRenderer>();
            } else {
                cracksSr = cracksTr.GetComponent<SpriteRenderer>();
            }
            cracksSr.sprite = sp.fortCracks;
            cracksSr.sortingOrder = 160;
            cracksSr.enabled = false;

            Transform smokeTr = cave.transform.Find("FortDamageSmoke");
            ParticleSystem ps;
            if (smokeTr == null) {
                var sgo = new GameObject("FortDamageSmoke");
                sgo.transform.SetParent(cave.transform, false);
                sgo.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                ps = sgo.AddComponent<ParticleSystem>();
            } else {
                ps = smokeTr.GetComponent<ParticleSystem>();
            }
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.65f);
            main.startColor = new Color(0.28f, 0.24f, 0.22f, 0.52f);
            main.gravityModifier = -0.15f;
            main.maxParticles = 24;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = 0.55f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.42f, 0.38f, 0.36f), 0f), new GradientColorKey(new Color(0.22f, 0.20f, 0.20f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.60f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;
            var psr = ps.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
            if (psr.sharedMaterial == null) psr.material = new Material(Shader.Find("Sprites/Default"));
            psr.sortingOrder = 165;

            var fSo = new SerializedObject(fdv);
            fSo.FindProperty("crackOverlay").objectReferenceValue = cracksSr;
            fSo.FindProperty("smokeParticles").objectReferenceValue = ps;
            fSo.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void ApplyUnitDropShadows(Sprite shadowSprite) {
        if (shadowSprite == null) return;
        string[] folders = { "Assets/Prefabs/Player", "Assets/Prefabs/Enemy" };
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", folders)) {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var root = PrefabUtility.LoadPrefabContents(p);
            try {
                bool changed = false;
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true)) {
                    if (sr.gameObject.name.Equals("Shadow", System.StringComparison.OrdinalIgnoreCase)) {
                        sr.sprite = shadowSprite;
                        sr.color = new Color(0.18f, 0.15f, 0.10f, 0.42f);
                        Vector3 s = sr.transform.localScale;
                        if (Mathf.Abs(s.x) < 0.7f) {
                            sr.transform.localScale = new Vector3(0.88f, 0.52f, 1f);
                        }
                        changed = true;
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, p);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    // -----------------------------------------------------------------------
    // UI Helpers
    // -----------------------------------------------------------------------
    private static Image MakeImage(string name, Transform parent, Sprite sprite, Color color, bool raycast, bool sliced) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = (sliced && sprite != null && sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
        img.raycastTarget = raycast;
        return img;
    }

    private static TextMeshProUGUI MakeTMP(string name, Transform parent, string text, float size, TMP_FontAsset font, Material mat, Color color, TextAlignmentOptions align) {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    private static Button Make3DButton(string name, Transform parent, Sprite sprite, string label, float fontSize,
        TMP_FontAsset font, Material mat, Color textColor, Vector2 pos, Vector2 size) {
        var img = MakeImage(name, parent, sprite, Color.white, true, true);
        SetAnchorPos(img.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, pos, size);
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        img.gameObject.AddComponent<UIButtonJuice>();
        var tmp = MakeTMP("Label", img.transform, label, fontSize, font, mat, textColor, TextAlignmentOptions.Center);
        Stretch(tmp.rectTransform, 14f, 6f, 14f, 2f);
        return btn;
    }

    private static Button MakeIconSquareBtn(string name, Transform parent, Sprite bgSprite, Sprite iconSprite, Vector2 pos, float size) {
        var img = MakeImage(name, parent, bgSprite, Color.white, true, true);
        SetAnchorPos(img.rectTransform, 1f, 1f, 1f, 1f, pos, new Vector2(size, size));
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        img.gameObject.AddComponent<UIButtonJuice>();
        var ic = MakeImage("Icon", img.transform, iconSprite, Color.white, false, false);
        Stretch(ic.rectTransform, 14f, 12f, 14f, 16f);
        ic.preserveAspect = true;
        return btn;
    }

    private static void SetAnchorPos(RectTransform rt, float ax, float ay, float px, float py, Vector2 pos, Vector2 size) {
        rt.anchorMin = new Vector2(ax, ay);
        rt.anchorMax = new Vector2(ax, ay);
        // Center pivot ensures every edge-relative offset positions the element's center cleanly!
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt, float left, float bottom, float right, float top) {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    private static void SetObjectArray<T>(SerializedObject so, string propName, T[] items) where T : Object {
        var prop = so.FindProperty(propName);
        if (prop == null) return;
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
    }

    private static GameObject FindGO(Scene scene, string name) {
        foreach (var r in scene.GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.name == name) return t.gameObject;
        return null;
    }

    private static T FindFirst<T>(Scene scene) where T : Component {
        foreach (var r in scene.GetRootGameObjects()) {
            var c = r.GetComponentInChildren<T>(true);
            if (c != null) return c;
        }
        return null;
    }

    private static List<T> FindAll<T>(Scene scene) where T : Component {
        var list = new List<T>();
        foreach (var r in scene.GetRootGameObjects()) list.AddRange(r.GetComponentsInChildren<T>(true));
        return list;
    }
}
