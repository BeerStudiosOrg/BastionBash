using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Idempotent Editor wiring script for Balance Pass 2:
/// - Imports flat-cartoon shield/pill sprites
/// - Creates shared DamageTypeBadge.prefab using the existing icon_dmg_* icons
/// - Updates TroopButton.prefab, UpgradeShopCard.prefab, and all 4 boss prefabs
/// - Wires Armory order + Weak vs row, BattleHUD Timer/Par + Boss Shield UI + Tutorial Card,
///   MainMenu boss shield scout row, Defeat shield badge, HowToPlay Boss Shields slide (5 slides).
/// </summary>
public static class BalancePass2Setup {
    private const string UiDir = "Assets/_Assets/Sprites/UI/";
    private const string VfxDir = "Assets/_Assets/Sprites/VFX/";
    private const string BadgePrefabPath = "Assets/Prefabs/UI/DamageTypeBadge.prefab";

    [MenuItem("Tools/Bastion Bash/Run Balance Pass 2 Setup")]
    public static void RunAll() {
        ConfigureSprites();
        var sp = LoadSprites();
        var lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LilitaOne-Regular SDF.asset")
                     ?? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Assets/Fonts/LilitaOne-Regular SDF.asset")
                     ?? FindFont("Lilita");
        var nunito = FindFont("Nunito");
        var headingMat = AssetDatabase.LoadAssetAtPath<Material>(UiDir + "SiegeFront_Heading_Mat.mat");
        var parchmentMat = AssetDatabase.LoadAssetAtPath<Material>(UiDir + "SiegeFront_Parchment_Mat.mat");
        var goldBtnMat = AssetDatabase.LoadAssetAtPath<Material>(UiDir + "SiegeFront_GoldBtn_Mat.mat");

        DamageTypeBadgeUI badgePrefab = CreateOrUpdateBadgePrefab(sp, lilita, headingMat);
        UpdateTroopButtonPrefab(sp, badgePrefab, lilita, headingMat);
        UpdateUpgradeShopCardPrefab(sp, badgePrefab, lilita, nunito, headingMat, parchmentMat);
        UpdateBossPrefabs(sp, badgePrefab, lilita, headingMat);
        UpdateGameScene(sp, badgePrefab, lilita, nunito, headingMat, parchmentMat, goldBtnMat);

        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("[BalancePass2Setup] COMPLETE");
    }

    private struct SpritePack {
        public Sprite pillBadge;
        public Sprite dmgBlunt;
        public Sprite dmgSlash;
        public Sprite dmgPierce;
        public Sprite armorNone;
        public Sprite armorLight;
        public Sprite armorHeavy;
        public Sprite cardFrame;
        public Sprite cardFrameGold;
        public Sprite cardGlow;
        public Sprite shieldPulseBorder;
        public Sprite headerGold;
        public Sprite headerWood;
        public Sprite btnEmerald;
        public Sprite solidWhite;
        public Sprite barFrame;
        public Sprite barFill;
        public Sprite shieldFill;
        public Sprite shieldRim;
        public Sprite shieldOutline;
        public Sprite stunStars;
    }

    private static TMP_FontAsset FindFont(string contains) {
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset")) {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.ToLowerInvariant().Contains(contains.ToLowerInvariant())) {
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
            }
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static void ConfigureSprites() {
        SetSpriteImport(UiDir + "ui_dmg_badge_pill.png", new Vector4(30, 18, 30, 18), 100f);
        SetSpriteImport(UiDir + "ui_shield_pulse_border.png", new Vector4(32, 32, 32, 32), 100f);
        SetSpriteImport(VfxDir + "boss_shield_fill.png", Vector4.zero, 200f);
        SetSpriteImport(VfxDir + "boss_shield_rim.png", Vector4.zero, 200f);
        SetSpriteImport(VfxDir + "boss_shield_outline.png", Vector4.zero, 100f);
        SetSpriteImport(VfxDir + "boss_stun_stars.png", Vector4.zero, 100f);
        AssetDatabase.Refresh();
    }

    private static void SetSpriteImport(string path, Vector4 border, float ppu) {
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = ppu;
        imp.spriteBorder = border;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.SaveAndReimport();
    }

    private static SpritePack LoadSprites() {
        Sprite U(string f) => AssetDatabase.LoadAssetAtPath<Sprite>(UiDir + f);
        Sprite V(string f) => AssetDatabase.LoadAssetAtPath<Sprite>(VfxDir + f);
        return new SpritePack {
            pillBadge = U("ui_dmg_badge_pill.png"),
            dmgBlunt = U("icon_dmg_blunt.png"),
            dmgSlash = U("icon_dmg_slash.png"),
            dmgPierce = U("icon_dmg_pierce.png"),
            armorNone = U("icon_armor_none.png"),
            armorLight = U("icon_armor_light.png"),
            armorHeavy = U("icon_armor_heavy.png"),
            cardFrame = U("ui_card_frame.png"),
            cardFrameGold = U("ui_card_frame_gold.png"),
            cardGlow = U("ui_card_glow.png"),
            shieldPulseBorder = U("ui_shield_pulse_border.png"),
            headerGold = U("ui_header_ribbon_gold.png"),
            headerWood = U("ui_header_ribbon.png"),
            btnEmerald = U("ui_btn_emerald.png"),
            solidWhite = U("ui_solid_white.png"),
            barFrame = U("ui_bar_frame.png"),
            barFill = U("ui_bar_fill_gloss.png"),
            shieldFill = V("boss_shield_fill.png"),
            shieldRim = V("boss_shield_rim.png"),
            shieldOutline = V("boss_shield_outline.png"),
            stunStars = V("boss_stun_stars.png"),
        };
    }

    private static DamageTypeBadgeUI CreateOrUpdateBadgePrefab(SpritePack sp, TMP_FontAsset font, Material headingMat) {
        var root = new GameObject("DamageTypeBadge", typeof(RectTransform), typeof(Image), typeof(DamageTypeBadgeUI));
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(126f, 34f);

        var bg = root.GetComponent<Image>();
        bg.sprite = sp.pillBadge;
        bg.type = Image.Type.Sliced;
        bg.pixelsPerUnitMultiplier = 2.0f;
        bg.color = UIStyleTokens.BadgePierce;
        bg.raycastTarget = false;

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        var iconRt = iconGo.GetComponent<RectTransform>();
        iconRt.SetParent(root.transform, false);
        iconRt.anchorMin = new Vector2(0f, 0.12f);
        iconRt.anchorMax = new Vector2(0f, 0.88f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(7f, 0f);
        iconRt.sizeDelta = new Vector2(26f, 0f);
        var icon = iconGo.GetComponent<Image>();
        icon.sprite = sp.dmgPierce;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var lblRt = lblGo.GetComponent<RectTransform>();
        lblRt.SetParent(root.transform, false);
        lblRt.anchorMin = Vector2.zero;
        lblRt.anchorMax = Vector2.one;
        lblRt.offsetMin = new Vector2(34f, 2f);
        lblRt.offsetMax = new Vector2(-8f, -2f);
        var tmp = lblGo.GetComponent<TextMeshProUGUI>();
        tmp.font = font;
        if (headingMat != null) tmp.fontSharedMaterial = headingMat;
        tmp.text = "PIERCING";
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 9f;
        tmp.fontSizeMax = 16f;
        tmp.raycastTarget = false;

        var ui = root.GetComponent<DamageTypeBadgeUI>();
        var so = new SerializedObject(ui);
        so.FindProperty("pillBackground").objectReferenceValue = bg;
        so.FindProperty("iconImage").objectReferenceValue = icon;
        so.FindProperty("labelText").objectReferenceValue = tmp;
        so.FindProperty("bluntIcon").objectReferenceValue = sp.dmgBlunt;
        so.FindProperty("slashIcon").objectReferenceValue = sp.dmgSlash;
        so.FindProperty("pierceIcon").objectReferenceValue = sp.dmgPierce;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, BadgePrefabPath);
        Object.DestroyImmediate(root);
        return AssetDatabase.LoadAssetAtPath<DamageTypeBadgeUI>(BadgePrefabPath);
    }

    private static void UpdateTroopButtonPrefab(SpritePack sp, DamageTypeBadgeUI badgePrefab, TMP_FontAsset lilita, Material headingMat) {
        const string path = "Assets/Prefabs/UI/TroopButton.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            var tb = root.GetComponent<TroopButton>();
            var so = new SerializedObject(tb);

            // Shield pulse outline frame drawn crisply around card border when matching boss shield is up
            Transform oldPulse = root.transform.Find("ShieldPulseOutline");
            if (oldPulse != null) Object.DestroyImmediate(oldPulse.gameObject);
            var pulseGo = new GameObject("ShieldPulseOutline", typeof(RectTransform), typeof(Image));
            pulseGo.transform.SetParent(root.transform, false);
            pulseGo.transform.SetAsLastSibling();
            var pRt = pulseGo.GetComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = new Vector2(-5f, -5f);
            pRt.offsetMax = new Vector2(5f, 5f);
            var pImg = pulseGo.GetComponent<Image>();
            pImg.sprite = sp.shieldPulseBorder != null ? sp.shieldPulseBorder : sp.cardGlow;
            pImg.type = Image.Type.Sliced;
            pImg.pixelsPerUnitMultiplier = 1.6f;
            pImg.color = UIStyleTokens.BadgePierce;
            pImg.raycastTarget = false;
            pulseGo.SetActive(false);

            // Move LevelBadge cleanly to bottom-right (replacing old DamageSocket), left-fit NameText with generous frame margins
            var oldSocket = root.transform.Find("DamageSocket");
            if (oldSocket != null) oldSocket.gameObject.SetActive(false);

            var lvlBadge = root.transform.Find("LevelBadge") as RectTransform;
            if (lvlBadge != null) {
                lvlBadge.anchorMin = new Vector2(1f, 0f);
                lvlBadge.anchorMax = new Vector2(1f, 0f);
                lvlBadge.pivot = new Vector2(1f, 0.5f);
                lvlBadge.anchoredPosition = new Vector2(-11f, 20f);
                lvlBadge.sizeDelta = new Vector2(46f, 22f);
            }
            var nameTr = root.transform.Find("NameText") as RectTransform;
            if (nameTr != null) {
                nameTr.anchorMin = new Vector2(0f, 0f);
                nameTr.anchorMax = new Vector2(0f, 0f);
                nameTr.pivot = new Vector2(0f, 0.5f);
                nameTr.anchoredPosition = new Vector2(14f, 20f);
                nameTr.sizeDelta = new Vector2(68f, 22f);
                var nTmp = nameTr.GetComponent<TextMeshProUGUI>();
                if (nTmp != null) {
                    nTmp.alignment = TextAlignmentOptions.Left;
                    nTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    nTmp.overflowMode = TextOverflowModes.Overflow;
                    nTmp.enableAutoSizing = true;
                    nTmp.fontSizeMin = 8.5f;
                    nTmp.fontSizeMax = 14f;
                    nTmp.color = UIStyleTokens.InkEspresso;
                    if (nTmp.font != null) {
                        var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(UiDir + "SiegeFront_Parchment_Mat.mat");
                        if (bodyMat != null && bodyMat.GetTexture(ShaderUtilities.ID_MainTex) == nTmp.font.atlasTexture) {
                            nTmp.fontSharedMaterial = bodyMat;
                        } else {
                            nTmp.fontSharedMaterial = nTmp.font.material;
                        }
                    }
                }
            }
            // Shift CostBadge slightly right-top so it never touches the top-left 36x36 badge!
            var costBadge = root.transform.Find("CostBadge") as RectTransform;
            if (costBadge != null) {
                costBadge.anchoredPosition = new Vector2(-34f, -16f);
                costBadge.sizeDelta = new Vector2(64f, 32f);
            }

            // Shared DamageTypeBadge icon-only in TOP-LEFT corner, 38x38 px (>= 28px at 1920x1080!)
            Transform oldBadge = root.transform.Find("DamageTypeBadge");
            if (oldBadge != null) Object.DestroyImmediate(oldBadge.gameObject);
            var badge = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, root.transform);
            var bRt = badge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(0f, 1f);
            bRt.pivot = new Vector2(0f, 1f);
            bRt.anchoredPosition = new Vector2(4f, -4f);
            bRt.sizeDelta = new Vector2(38f, 38f);
            badge.SetDamageType(DamageType.Slashing, iconOnly: true);

            so.FindProperty("damageTypeBadge").objectReferenceValue = badge;
            so.FindProperty("shieldPulseOutline").objectReferenceValue = pImg;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateUpgradeShopCardPrefab(SpritePack sp, DamageTypeBadgeUI badgePrefab, TMP_FontAsset lilita, TMP_FontAsset nunito, Material headingMat, Material parchmentMat) {
        const string path = "Assets/Prefabs/UI/UpgradeShopCard.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            var well = root.transform.Find("PortraitWell") as RectTransform;
            if (well != null) {
                well.anchoredPosition = new Vector2(0f, 34f);
                well.sizeDelta = new Vector2(114f, 92f);
            }
            var nameTr = root.transform.Find("NameText") as RectTransform;
            if (nameTr != null) {
                nameTr.anchoredPosition = new Vector2(0f, 73f);
                nameTr.sizeDelta = new Vector2(246f, 24f);
                var tmp = nameTr.GetComponent<TextMeshProUGUI>();
                if (tmp != null) { tmp.enableAutoSizing = true; tmp.fontSizeMin = 12f; tmp.fontSizeMax = 20f; tmp.textWrappingMode = TextWrappingModes.NoWrap; }
            }
            var lvlTr = root.transform.Find("LevelText") as RectTransform;
            if (lvlTr != null) {
                lvlTr.anchoredPosition = new Vector2(0f, 19f);
                lvlTr.sizeDelta = new Vector2(200f, 20f);
            }

            Transform oldBadge = root.transform.Find("DamageTypeBadge");
            if (oldBadge != null) Object.DestroyImmediate(oldBadge.gameObject);
            var badge = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, root.transform);
            var bRt = badge.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 0f);
            bRt.anchorMax = new Vector2(0.5f, 0f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, 46f);
            bRt.sizeDelta = new Vector2(126f, 28f);
            badge.SetDamageType(DamageType.Slashing, iconOnly: false);

            var cardUI = root.GetComponent<UpgradeShopCardUI>();
            var so = new SerializedObject(cardUI);
            so.FindProperty("damageTypeBadge").objectReferenceValue = badge;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateBossPrefabs(SpritePack sp, DamageTypeBadgeUI badgePrefab, TMP_FontAsset lilita, Material headingMat) {
        (string name, Vector3 shellOff, Vector2 shellSz, Vector3 barOff, float cdY)[] bosses = {
            ("SlimeQueen",  new Vector3(0f, 0.90f, 0f), new Vector2(1.12f, 1.12f), new Vector3(0f, 2.66f, 0f), 2.68f),
            ("GoblinKing",  new Vector3(0f, 1.02f, 0f), new Vector2(1.18f, 1.18f), new Vector3(0f, 2.86f, 0f), 2.88f),
            ("Necromancer", new Vector3(0f, 1.12f, 0f), new Vector2(1.22f, 1.24f), new Vector3(0f, 3.04f, 0f), 3.06f),
            ("BoneTitan",   new Vector3(0f, 1.38f, 0f), new Vector2(1.48f, 1.48f), new Vector3(0f, 3.58f, 0f), 3.62f),
        };

        // Ensure barBg/barFill use pure flat white sprite (pixelsPerUnit=100, size=1x1 or scaled cleanly)
        Sprite flatBar = sp.solidWhite != null ? sp.solidWhite : sp.barFill;
        foreach (var b in bosses) {
            string path = $"Assets/Prefabs/Enemy/Boss/{b.name}.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try {
                var shield = root.GetComponent<BossColorShield>() ?? root.AddComponent<BossColorShield>();
                shield.ConfigureVisualSprites(sp.shieldFill, sp.shieldRim, sp.shieldOutline, sp.stunStars,
                    flatBar, flatBar, sp.dmgBlunt, sp.dmgSlash, sp.dmgPierce,
                    b.shellOff, b.shellSz, b.barOff);
                // Persist serialized refs cleanly
                var so = new SerializedObject(shield);
                so.FindProperty("shieldFillSprite").objectReferenceValue = sp.shieldFill;
                so.FindProperty("shieldRimSprite").objectReferenceValue = sp.shieldRim;
                so.FindProperty("shieldOutlineSprite").objectReferenceValue = sp.shieldOutline;
                so.FindProperty("stunStarsSprite").objectReferenceValue = sp.stunStars;
                so.FindProperty("barBgSprite").objectReferenceValue = flatBar;
                so.FindProperty("barFillSprite").objectReferenceValue = flatBar;
                so.FindProperty("bluntIconSprite").objectReferenceValue = sp.dmgBlunt;
                so.FindProperty("slashIconSprite").objectReferenceValue = sp.dmgSlash;
                so.FindProperty("pierceIconSprite").objectReferenceValue = sp.dmgPierce;
                so.FindProperty("shellOffset").vector3Value = b.shellOff;
                so.FindProperty("shellScale").vector2Value = b.shellSz;
                so.FindProperty("barOffset").vector3Value = b.barOff;
                so.FindProperty("badgePrefab").objectReferenceValue = badgePrefab;
                so.FindProperty("countdownPillSprite").objectReferenceValue = sp.pillBadge;
                so.FindProperty("countdownFont").objectReferenceValue = lilita;
                so.FindProperty("countdownFontMat").objectReferenceValue = headingMat;
                so.FindProperty("countdownOffset").vector3Value = new Vector3(0f, b.cdY, 0f);
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void UpdateGameScene(SpritePack sp, DamageTypeBadgeUI badgePrefab, TMP_FontAsset lilita, TMP_FontAsset nunito, Material headingMat, Material parchmentMat, Material goldBtnMat) {
        Transform Find(string name) {
            foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)) {
                if (tr.name == name) return tr;
            }
            return null;
        }

        var profile = Object.FindAnyObjectByType<PlayerProfileManager>();
        var rootCanvas = Find("Static_Canvas") ?? Find("Canvas");

        // 1. Armory UnitInspector: full DamageTypeBadge + Strong vs + Weak vs
        var shopUI = Object.FindAnyObjectByType<UpgradeShopUI>();
        var inspector = Find("UnitInspector");
        if (shopUI != null && inspector != null) {
            var oldDmgTag = inspector.Find("DmgTag");
            if (oldDmgTag != null) oldDmgTag.gameObject.SetActive(false);
            var armorTag = inspector.Find("ArmorTag") as RectTransform;
            if (armorTag != null) { armorTag.anchoredPosition = new Vector2(734f, -138f); }

            Transform oldIB = inspector.Find("InspectorDmgBadge");
            if (oldIB != null) Object.DestroyImmediate(oldIB.gameObject);
            var ib = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, inspector);
            ib.name = "InspectorDmgBadge";
            var ibRt = ib.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0f, 1f);
            ibRt.anchorMax = new Vector2(0f, 1f);
            ibRt.pivot = new Vector2(0.5f, 0.5f);
            ibRt.anchoredPosition = new Vector2(516f, -138f);
            ibRt.sizeDelta = new Vector2(168f, 42f);
            ib.SetDamageType(DamageType.Slashing, iconOnly: false);

            var strongBox = inspector.Find("StrongVsBox") as RectTransform;
            Material cleanBodyMat = parchmentMat;
            if (strongBox != null) {
                strongBox.anchoredPosition = new Vector2(422f, -206f);
                strongBox.sizeDelta = new Vector2(276f, 52f);
                var stTxt = strongBox.Find("StrongTxt") as RectTransform;
                if (stTxt != null) {
                    stTxt.anchoredPosition = new Vector2(18f, 0f);
                    stTxt.sizeDelta = new Vector2(204f, 36f);
                    var tmp = stTxt.GetComponent<TextMeshProUGUI>();
                    if (tmp != null) {
                        tmp.enableAutoSizing = true; tmp.fontSizeMin = 12f; tmp.fontSizeMax = 18f; tmp.textWrappingMode = TextWrappingModes.NoWrap;
                        if (tmp.fontSharedMaterial != null) cleanBodyMat = tmp.fontSharedMaterial;
                    }
                }
            }

            Transform oldWeak = inspector.Find("WeakVsBox");
            if (oldWeak != null) Object.DestroyImmediate(oldWeak.gameObject);
            var weakBox = MakeSliced("WeakVsBox", inspector, sp.cardFrame, new Color(0.96f, 0.86f, 0.84f, 1f));
            var wRt = weakBox.rectTransform;
            wRt.anchorMin = new Vector2(0f, 1f);
            wRt.anchorMax = new Vector2(0f, 1f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.anchoredPosition = new Vector2(710f, -206f);
            wRt.sizeDelta = new Vector2(276f, 52f);
            var wIcon = MakeImg("WeakIcon", weakBox.transform, sp.armorHeavy, Color.white);
            wIcon.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            wIcon.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            wIcon.rectTransform.anchoredPosition = new Vector2(30f, 0f);
            wIcon.rectTransform.sizeDelta = new Vector2(34f, 34f);
            var wTxt = MakeTmp("WeakTxt", weakBox.transform, nunito, cleanBodyMat, "Weak vs: Heavy Armor", 17f, new Color32(0x8C, 0x24, 0x1D, 0xFF), TextAlignmentOptions.Left);
            wTxt.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            wTxt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            wTxt.rectTransform.anchoredPosition = new Vector2(18f, 0f);
            wTxt.rectTransform.sizeDelta = new Vector2(204f, 36f);
            wTxt.textWrappingMode = TextWrappingModes.NoWrap;
            wTxt.enableAutoSizing = true;
            wTxt.fontSizeMin = 12f;
            wTxt.fontSizeMax = 18f;

            var shopSo = new SerializedObject(shopUI);
            shopSo.FindProperty("inspectorDamageBadge").objectReferenceValue = ib;
            shopSo.FindProperty("inspectorWeakVsIcon").objectReferenceValue = wIcon;
            shopSo.FindProperty("inspectorWeakVsText").objectReferenceValue = wTxt;
            shopSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 2. MainMenuUI ScoutWell: full CounterDmgBadge + damageTypeBadgePrefab
        var mainMenu = Object.FindAnyObjectByType<MainMenuUI>();
        var scoutWell = Find("ScoutWell");
        if (mainMenu != null && scoutWell != null) {
            var cLbl = scoutWell.Find("CounterLbl") as RectTransform;
            if (cLbl != null) { cLbl.anchoredPosition = new Vector2(34f, 22f); cLbl.sizeDelta = new Vector2(104f, 26f); }
            var cIcon = scoutWell.Find("CounterDmgIcon");
            if (cIcon != null) cIcon.gameObject.SetActive(false);
            var ct0 = scoutWell.Find("CounterTroop_0") as RectTransform;
            if (ct0 != null) { ct0.anchoredPosition = new Vector2(226f, 22f); ct0.sizeDelta = new Vector2(42f, 42f); }
            var ct1 = scoutWell.Find("CounterTroop_1") as RectTransform;
            if (ct1 != null) { ct1.anchoredPosition = new Vector2(272f, 22f); ct1.sizeDelta = new Vector2(42f, 42f); }

            Transform oldCb = scoutWell.Find("CounterDmgBadge");
            if (oldCb != null) Object.DestroyImmediate(oldCb.gameObject);
            var cb = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, scoutWell);
            cb.name = "CounterDmgBadge";
            var cbRt = cb.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.5f, 0.5f);
            cbRt.anchorMax = new Vector2(0.5f, 0.5f);
            cbRt.pivot = new Vector2(0.5f, 0.5f);
            cbRt.anchoredPosition = new Vector2(142f, 22f);
            cbRt.sizeDelta = new Vector2(118f, 30f);
            cb.SetDamageType(DamageType.Slashing, iconOnly: false);

            var scoutCaption = scoutWell.Find("ScoutReport") as RectTransform;
            if (scoutCaption != null) {
                scoutCaption.anchoredPosition = new Vector2(scoutCaption.anchoredPosition.x, 30f);
                var stmp = scoutCaption.GetComponent<TextMeshProUGUI>();
                if (stmp != null) { stmp.fontSizeMax = 14f; }
            }

            var mmSo = new SerializedObject(mainMenu);
            mmSo.FindProperty("damageTypeBadgePrefab").objectReferenceValue = badgePrefab;
            mmSo.FindProperty("counterDamageBadge").objectReferenceValue = cb;
            mmSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 3. DefeatPanel TacticalIntelBox: full DefeatCounterBadge
        var gameEnd = Object.FindAnyObjectByType<GameEndUI>();
        var intel = Find("TacticalIntelBox");
        if (gameEnd != null && intel != null) {
            var oldIc = intel.Find("DefeatCounterIcon");
            if (oldIc != null) oldIc.gameObject.SetActive(false);
            Transform oldDb = intel.Find("DefeatCounterBadge");
            if (oldDb != null) Object.DestroyImmediate(oldDb.gameObject);
            var db = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, intel);
            db.name = "DefeatCounterBadge";
            var dbRt = db.GetComponent<RectTransform>();
            dbRt.anchorMin = new Vector2(0f, 0.5f);
            dbRt.anchorMax = new Vector2(0f, 0.5f);
            dbRt.pivot = new Vector2(0f, 0.5f);
            dbRt.anchoredPosition = new Vector2(16f, -4f);
            dbRt.sizeDelta = new Vector2(128f, 36f);
            db.SetDamageType(DamageType.Piercing, iconOnly: false);
            var tip = intel.Find("DefeatTipText") as RectTransform;
            if (tip != null) { tip.anchoredPosition = new Vector2(74f, -14f); tip.sizeDelta = new Vector2(476f, 58f); }

            var geSo = new SerializedObject(gameEnd);
            geSo.FindProperty("defeatCounterBadge").objectReferenceValue = db;
            geSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 3b. Fit Victory & Defeat TIME/PAR chips onto one clean unwrapped line
        foreach (string chipRootName in new[] { "VictoryStatChips", "DefeatStatChips" }) {
            var chipRoot = Find(chipRootName);
            var timeChip = chipRoot != null ? chipRoot.Find("Chip_TIME") : null;
            if (timeChip == null) continue;
            var lbl = timeChip.Find("Label")?.GetComponent<TextMeshProUGUI>();
            if (lbl != null) {
                lbl.text = "TIME / PAR";
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.rectTransform.offsetMin = new Vector2(44f, lbl.rectTransform.offsetMin.y);
            }
            var val = timeChip.Find("Value")?.GetComponent<TextMeshProUGUI>();
            if (val != null) {
                val.textWrappingMode = TextWrappingModes.NoWrap;
                val.enableAutoSizing = true;
                val.fontSizeMin = 10f;
                val.fontSizeMax = 17f;
                var vRt = val.rectTransform;
                vRt.offsetMin = new Vector2(42f, vRt.offsetMin.y);
                vRt.offsetMax = new Vector2(-6f, vRt.offsetMax.y);
            }
        }

        // 4. BattleHUD: Timer/Par pill, Boss Shield Row, Reminder Banner, First-Shield Tutorial Card
        var battleHud = Object.FindAnyObjectByType<BattleHUDUI>();
        var hudRoot = Find("BattleHUD");
        if (battleHud != null && hudRoot != null) {
            Transform oldTp = hudRoot.Find("TimerParPill");
            if (oldTp != null) Object.DestroyImmediate(oldTp.gameObject);
            var tpPill = MakeSliced("TimerParPill", hudRoot, sp.cardFrame, new Color32(0x2E, 0x3B, 0x46, 0xF2));
            tpPill.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            tpPill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            tpPill.rectTransform.anchoredPosition = new Vector2(0f, -130f);
            tpPill.rectTransform.sizeDelta = new Vector2(246f, 34f);
            var tpTmp = MakeTmp("TimerParText", tpPill.transform, lilita, headingMat, "0:00 / PAR 0:38", 17f, Color.white, TextAlignmentOptions.Center);
            Stretch(tpTmp.rectTransform, 10f, 2f, 10f, 2f);
            tpTmp.textWrappingMode = TextWrappingModes.NoWrap;
            tpTmp.enableAutoSizing = true;
            tpTmp.fontSizeMin = 12f;
            tpTmp.fontSizeMax = 17f;

            // Boss shield HUD row right below BossHpBanner
            Transform oldBs = hudRoot.Find("BossShieldHudRow");
            if (oldBs != null) Object.DestroyImmediate(oldBs.gameObject);
            var bsRow = MakeSliced("BossShieldHudRow", hudRoot, sp.cardFrame, new Color32(0x2A, 0x1C, 0x14, 0xE8));
            bsRow.rectTransform.anchorMin = new Vector2(1f, 1f);
            bsRow.rectTransform.anchorMax = new Vector2(1f, 1f);
            bsRow.rectTransform.anchoredPosition = new Vector2(-246f, -140f);
            bsRow.rectTransform.sizeDelta = new Vector2(448f, 40f);
            var bsBadge = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, bsRow.transform);
            bsBadge.name = "BossShieldHudBadge";
            var bsBRt = bsBadge.GetComponent<RectTransform>();
            bsBRt.anchorMin = new Vector2(0f, 0.5f);
            bsBRt.anchorMax = new Vector2(0f, 0.5f);
            bsBRt.pivot = new Vector2(0f, 0.5f);
            bsBRt.anchoredPosition = new Vector2(10f, 0f);
            bsBRt.sizeDelta = new Vector2(118f, 28f);
            var bsBarBg = MakeSliced("ShieldBarBg", bsRow.transform, sp.barFrame, Color.white);
            bsBarBg.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            bsBarBg.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            bsBarBg.rectTransform.offsetMin = new Vector2(136f, -11f);
            bsBarBg.rectTransform.offsetMax = new Vector2(-12f, 11f);
            var bsFill = MakeImg("ShieldBarFill", bsBarBg.transform, sp.solidWhite, UIStyleTokens.BadgePierce);
            Stretch(bsFill.rectTransform, 4f, 4f, 4f, 4f);
            bsFill.preserveAspect = false;
            bsFill.type = Image.Type.Filled;
            bsFill.fillMethod = Image.FillMethod.Horizontal;
            bsFill.fillOrigin = 0;
            var bsHpTxt = MakeTmp("ShieldHpText", bsBarBg.transform, lilita, headingMat, "92 / 92", 14f, Color.white, TextAlignmentOptions.Center);
            Stretch(bsHpTxt.rectTransform, 6f, 0f, 6f, 0f);
            bsHpTxt.textWrappingMode = TextWrappingModes.NoWrap;
            bsRow.gameObject.SetActive(false);

            // AlertBanner pushed down slightly so it never overlaps TimerParPill
            var alertTr = hudRoot.Find("AlertBanner") as RectTransform;
            if (alertTr != null) alertTr.anchoredPosition = new Vector2(0f, -182f);

            // No-progress shield reminder banner
            Transform oldRem = hudRoot.Find("ShieldReminderBanner");
            if (oldRem != null) Object.DestroyImmediate(oldRem.gameObject);
            var rem = MakeSliced("ShieldReminderBanner", hudRoot, sp.pillBadge, UIStyleTokens.BadgePierce);
            rem.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            rem.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            rem.rectTransform.anchoredPosition = new Vector2(0f, -242f);
            rem.rectTransform.sizeDelta = new Vector2(450f, 52f);
            var remBadge = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, rem.transform);
            remBadge.name = "ReminderBadge";
            var remBRt = remBadge.GetComponent<RectTransform>();
            remBRt.anchorMin = new Vector2(0f, 0.5f);
            remBRt.anchorMax = new Vector2(0f, 0.5f);
            remBRt.pivot = new Vector2(0f, 0.5f);
            remBRt.anchoredPosition = new Vector2(10f, 0f);
            remBRt.sizeDelta = new Vector2(36f, 36f);
            remBadge.SetDamageType(DamageType.Piercing, iconOnly: true);
            var remTxt = MakeTmp("ReminderText", rem.transform, lilita, headingMat, "Deploy a Piercing troop!", 22f, Color.white, TextAlignmentOptions.Center);
            Stretch(remTxt.rectTransform, 52f, 4f, 16f, 4f);
            rem.gameObject.SetActive(false);

            // First-shield-ever wooden tutorial card (parented to Static_Canvas root so scrim covers edge-to-edge)
            Transform parentForPopup = rootCanvas != null ? rootCanvas : hudRoot;
            Transform oldTut = parentForPopup.Find("FirstShieldCardOverlay");
            if (oldTut != null) Object.DestroyImmediate(oldTut.gameObject);
            var tutOverlay = new GameObject("FirstShieldCardOverlay", typeof(RectTransform), typeof(Image));
            tutOverlay.layer = hudRoot.gameObject.layer;
            var tutRt = tutOverlay.GetComponent<RectTransform>();
            tutRt.SetParent(parentForPopup, false);
            Stretch(tutRt, 0f, 0f, 0f, 0f);
            tutOverlay.GetComponent<Image>().color = new Color(0.05f, 0.07f, 0.10f, 0.72f);

            var card = MakeSliced("Card", tutOverlay.transform, sp.cardFrame, UIStyleTokens.ParchmentFill);
            card.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            card.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            card.rectTransform.sizeDelta = new Vector2(680f, 430f);

            var hdr = MakeSliced("Header", card.transform, sp.headerGold, Color.white);
            hdr.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            hdr.rectTransform.anchoredPosition = new Vector2(0f, 10f);
            hdr.rectTransform.sizeDelta = new Vector2(400f, 72f);
            var hdrTxt = MakeTmp("Title", hdr.transform, lilita, headingMat, "BOSS SHIELD!", 30f, UIStyleTokens.HeaderTextGold, TextAlignmentOptions.Center);
            Stretch(hdrTxt.rectTransform, 16f, 2f, 16f, 2f);

            var tutBadge = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, card.transform);
            tutBadge.name = "ShieldBadge";
            var tbRt = tutBadge.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.5f, 1f);
            tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0f, -84f);
            tbRt.sizeDelta = new Vector2(180f, 44f);
            tutBadge.SetDamageType(DamageType.Piercing, iconOnly: false);

            var tutBody = MakeTmp("BodyText", card.transform, nunito, parchmentMat,
                "Shield up! Only Blue (Piercing) attacks break it.", 24f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Center);
            tutBody.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            tutBody.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tutBody.rectTransform.anchoredPosition = new Vector2(0f, 48f);
            tutBody.rectTransform.sizeDelta = new Vector2(580f, 68f);

            var portraitsGo = new GameObject("MatchingPortraits", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            portraitsGo.layer = hudRoot.gameObject.layer;
            var prRt = portraitsGo.GetComponent<RectTransform>();
            prRt.SetParent(card.transform, false);
            prRt.anchorMin = new Vector2(0.5f, 0.5f);
            prRt.anchorMax = new Vector2(0.5f, 0.5f);
            prRt.anchoredPosition = new Vector2(0f, -44f);
            prRt.sizeDelta = new Vector2(460f, 92f);
            var hlg = portraitsGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;

            var gotIt = MakeSliced("GotItBtn", card.transform, sp.btnEmerald, Color.white);
            gotIt.raycastTarget = true;
            gotIt.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            gotIt.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            gotIt.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            gotIt.rectTransform.sizeDelta = new Vector2(260f, 70f);
            var gotItBtn = gotIt.gameObject.AddComponent<Button>();
            gotItBtn.targetGraphic = gotIt;
            gotIt.gameObject.AddComponent<UIButtonJuice>();
            var gotItTxt = MakeTmp("Label", gotIt.transform, lilita, headingMat, "Got it", 28f, UIStyleTokens.CtaWhiteText, TextAlignmentOptions.Center);
            Stretch(gotItTxt.rectTransform, 12f, 4f, 12f, 4f);
            tutOverlay.SetActive(false);

            var hudSo = new SerializedObject(battleHud);
            hudSo.FindProperty("badgePrefab").objectReferenceValue = badgePrefab;
            hudSo.FindProperty("timerParText").objectReferenceValue = tpTmp;
            hudSo.FindProperty("bossShieldHudRow").objectReferenceValue = bsRow.gameObject;
            hudSo.FindProperty("bossShieldHudFill").objectReferenceValue = bsFill;
            hudSo.FindProperty("bossShieldHudBadge").objectReferenceValue = bsBadge;
            hudSo.FindProperty("bossShieldHudText").objectReferenceValue = bsHpTxt;
            hudSo.FindProperty("shieldReminderBanner").objectReferenceValue = rem.gameObject;
            hudSo.FindProperty("shieldReminderBg").objectReferenceValue = rem;
            hudSo.FindProperty("shieldReminderBadge").objectReferenceValue = remBadge;
            hudSo.FindProperty("shieldReminderText").objectReferenceValue = remTxt;
            hudSo.FindProperty("firstShieldCardOverlay").objectReferenceValue = tutOverlay;
            hudSo.FindProperty("firstShieldCardText").objectReferenceValue = tutBody;
            hudSo.FindProperty("firstShieldCardBadge").objectReferenceValue = tutBadge;
            hudSo.FindProperty("firstShieldPortraitsRoot").objectReferenceValue = portraitsGo.transform;
            hudSo.FindProperty("firstShieldGotItButton").objectReferenceValue = gotItBtn;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 5. HowToPlayPanel: add Slide_3_BossShields (5 slides total)
        var howTo = Object.FindAnyObjectByType<HowToPlayUI>();
        var htpPanel = Find("HowToPlayPanel");
        var stage = htpPanel != null ? htpPanel.Find("SlideStage") : null;
        if (howTo != null && htpPanel != null && stage != null) {
            Transform oldSlide = stage.Find("Slide_BossShields");
            if (oldSlide != null) Object.DestroyImmediate(oldSlide.gameObject);
            var slide = new GameObject("Slide_BossShields", typeof(RectTransform));
            slide.layer = stage.gameObject.layer;
            var sRt = slide.GetComponent<RectTransform>();
            sRt.SetParent(stage, false);
            Stretch(sRt, 0f, 0f, 0f, 0f);
            // Insert before Slide_3_Upgrade
            var upSlide = stage.Find("Slide_3_Upgrade");
            if (upSlide != null) slide.transform.SetSiblingIndex(upSlide.GetSiblingIndex());

            // Left shield illustration card
            var leftCard = MakeSliced("ShieldIllustrationCard", slide.transform, sp.cardFrame, new Color(0.94f, 0.89f, 0.78f, 1f));
            leftCard.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            leftCard.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            leftCard.rectTransform.anchoredPosition = new Vector2(180f, 16f);
            leftCard.rectTransform.sizeDelta = new Vector2(260f, 270f);
            var dome = MakeImg("Dome", leftCard.transform, sp.shieldFill, new Color(UIStyleTokens.BadgePierce.r, UIStyleTokens.BadgePierce.g, UIStyleTokens.BadgePierce.b, 0.45f));
            dome.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            dome.rectTransform.sizeDelta = new Vector2(168f, 168f);
            var domeRim = MakeImg("DomeRim", leftCard.transform, sp.shieldRim, UIStyleTokens.BadgePierce);
            domeRim.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            domeRim.rectTransform.sizeDelta = new Vector2(168f, 168f);
            var domeOut = MakeImg("DomeOut", leftCard.transform, sp.shieldOutline, UIStyleTokens.OutlineEspresso);
            domeOut.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            domeOut.rectTransform.sizeDelta = new Vector2(168f, 168f);
            var leftLbl = MakeTmp("Lbl", leftCard.transform, lilita, parchmentMat, "66% & 33% HP", 20f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Center);
            leftLbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            leftLbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            leftLbl.rectTransform.anchoredPosition = new Vector2(0f, 34f);
            leftLbl.rectTransform.sizeDelta = new Vector2(220f, 34f);

            // Right 3 rows: Piercing (Blue), Blunt (Orange), Slashing (Red) + troop portraits
            DamageType[] types = { DamageType.Piercing, DamageType.Blunt, DamageType.Slashing };
            string[] colorLabels = { "BLUE", "ORANGE", "RED" };
            var allTroops = profile != null ? profile.GetTroopsSortedByUnlockOrder() : new List<TroopData>();
            for (int i = 0; i < 3; i++) {
                DamageType dt = types[i];
                var row = MakeSliced($"ShieldRow_{dt}", slide.transform, sp.cardFrame, new Color(0.95f, 0.91f, 0.83f, 1f));
                row.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                row.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                row.rectTransform.anchoredPosition = new Vector2(-356f, 110f - i * 94f);
                row.rectTransform.sizeDelta = new Vector2(640f, 80f);

                var rb = (DamageTypeBadgeUI)PrefabUtility.InstantiatePrefab(badgePrefab, row.transform);
                rb.GetComponent<RectTransform>().anchorMin = new Vector2(0f, 0.5f);
                rb.GetComponent<RectTransform>().anchorMax = new Vector2(0f, 0.5f);
                rb.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
                rb.GetComponent<RectTransform>().anchoredPosition = new Vector2(18f, 0f);
                rb.GetComponent<RectTransform>().sizeDelta = new Vector2(158f, 40f);
                rb.SetDamageType(dt, iconOnly: false);

                var cl = MakeTmp("ColorName", row.transform, lilita, parchmentMat, colorLabels[i], 19f, UIStyleTokens.BadgeColor(dt), TextAlignmentOptions.Left);
                cl.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                cl.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                cl.rectTransform.pivot = new Vector2(0f, 0.5f);
                cl.rectTransform.anchoredPosition = new Vector2(190f, 0f);
                cl.rectTransform.sizeDelta = new Vector2(110f, 34f);

                float px = 326f;
                foreach (var td in allTroops) {
                    if (td == null || td.DamageType != dt || td.TroopIcon == null) continue;
                    var ti = MakeImg($"Troop_{td.TroopName}", row.transform, td.TroopIcon, Color.white);
                    ti.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                    ti.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                    ti.rectTransform.pivot = new Vector2(0f, 0.5f);
                    ti.rectTransform.anchoredPosition = new Vector2(px, 0f);
                    ti.rectTransform.sizeDelta = new Vector2(64f, 64f);
                    px += 78f;
                }
            }

            var cap = MakeTmp("Caption", slide.transform, nunito, parchmentMat,
                "Bosses raise colour shields at 66% and 33% HP — only matching attacks break them!", 20f, UIStyleTokens.InkEspresso, TextAlignmentOptions.Center);
            cap.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            cap.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            cap.rectTransform.anchoredPosition = new Vector2(0f, 26f);
            cap.rectTransform.sizeDelta = new Vector2(960f, 44f);
            slide.SetActive(false);

            // Ensure StepDot_4 exists and spread 5 dots cleanly
            Transform dotTemplate = htpPanel.Find("StepDot_3");
            Transform dot4 = htpPanel.Find("StepDot_4");
            if (dot4 == null && dotTemplate != null) {
                var cloned = Object.Instantiate(dotTemplate.gameObject, htpPanel);
                cloned.name = "StepDot_4";
                dot4 = cloned.transform;
            }
            var htpSo = new SerializedObject(howTo);
            var slidesProp = htpSo.FindProperty("slides");
            var orderedSlides = new[] {
                stage.Find("Slide_0_Deploy")?.gameObject,
                stage.Find("Slide_1_Counters")?.gameObject,
                stage.Find("Slide_2_Bosses")?.gameObject,
                slide,
                stage.Find("Slide_3_Upgrade")?.gameObject
            };
            slidesProp.arraySize = 5;
            for (int i = 0; i < 5; i++) slidesProp.GetArrayElementAtIndex(i).objectReferenceValue = orderedSlides[i];

            var dotsProp = htpSo.FindProperty("stepDots");
            var dotBtnsProp = htpSo.FindProperty("stepDotButtons");
            dotsProp.arraySize = 5;
            dotBtnsProp.arraySize = 5;
            for (int i = 0; i < 5; i++) {
                var dTr = htpPanel.Find($"StepDot_{i}") as RectTransform;
                if (dTr != null) {
                    dTr.anchoredPosition = new Vector2(-96f + i * 48f, 60f);
                    dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dTr.GetComponent<Image>();
                    dotBtnsProp.GetArrayElementAtIndex(i).objectReferenceValue = dTr.GetComponent<Button>();
                }
            }
            htpSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 6. QuitUI: wire battleHudUI
        var quitUI = Object.FindAnyObjectByType<QuitUI>();
        if (quitUI != null && battleHud != null) {
            var qSo = new SerializedObject(quitUI);
            qSo.FindProperty("battleHudUI").objectReferenceValue = battleHud;
            qSo.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static Image MakeSliced(string name, Transform parent, Sprite sprite, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Image MakeImg(string name, Transform parent, Sprite sprite, Color color) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI MakeTmp(string name, Transform parent, TMP_FontAsset font, Material mat, string text, float size, Color color, TextAlignmentOptions align) {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.richText = true;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static void Stretch(RectTransform rt, float l, float b, float r, float t) {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }
}
