using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-shot & menu-invocable Hearthwood & Parchment UI Overhaul.
/// Applies warm espresso-on-parchment typography, timber/stone material outlines,
/// Battle HUD icons (Pause ||, Sound speaker, 1x/2x gold toggle), and cohesive colors
/// across GameScene.unity, TroopButton.prefab, and UpgradeShopCard.prefab without breaking
/// any CanvasScaler, SafeAreaFitter, animation component, or serialized test binding.
/// </summary>
public static class SiegeFrontHearthwoodOverhaul {
    private const string UI = "Assets/_Assets/Sprites/UI/";
    public const string ParchmentMatPath = UI + "SiegeFront_Parchment_Mat.mat";

    private static readonly Color InkEspresso = new Color(0.18f, 0.12f, 0.08f, 1f);
    private static readonly Color InkWalnut = new Color(0.42f, 0.31f, 0.22f, 1f);
    private static readonly Color InkCobalt = new Color(0.11f, 0.38f, 0.55f, 1f);
    private static readonly Color InkAmber = new Color(0.61f, 0.38f, 0.02f, 1f);
    private static readonly Color InkCrimson = new Color(0.64f, 0.16f, 0.13f, 1f);
    private static readonly Color InkEmerald = new Color(0.13f, 0.46f, 0.20f, 1f);
    private static readonly Color CreamLight = new Color(1.00f, 0.97f, 0.90f, 1f);
    private static readonly Color BrassGold = new Color(0.98f, 0.85f, 0.46f, 1f);
    private static readonly Color OutlineEspresso = new Color(0.17f, 0.12f, 0.08f, 1f);

    [MenuItem("Tools/SiegeFront/Apply Hearthwood & Parchment UI Overhaul")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1. Ensure icon_pause.png imported cleanly as Single Sprite
        EnsureSpriteImport(UI + "icon_pause.png", 128, Vector4.zero);
        var iconPause = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "icon_pause.png");
        var iconSoundOn = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "icon_sound_on.png");
        var iconSoundOff = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "icon_sound_off.png");
        var btnSlate = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_btn_slate.png");
        var btnGold = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_btn_gold.png");
        var btnEmerald = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_btn_emerald.png");
        var circleBtn = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_circle_btn_obsidian.png");
        var cardFrame = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_card_frame.png");
        var cardFrameGold = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_card_frame_gold.png");
        var portraitWell = AssetDatabase.LoadAssetAtPath<Sprite>(UI + "ui_portrait_well.png");

        // 2. Tune TMP Material Presets (warm espresso ink outlines + clean dark-on-parchment material)
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LilitaOne-Regular SDF.asset");
        var headingMat = AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontUIArtBuilder.HeadingMatPath);
        var labelMat = AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontUIArtBuilder.LabelMatPath);
        var parchmentMat = EnsureParchmentMaterial(font, headingMat);

        if (headingMat != null) {
            headingMat.SetColor("_OutlineColor", OutlineEspresso);
            headingMat.SetFloat("_OutlineWidth", 0.20f);
            headingMat.SetColor("_UnderlayColor", new Color(0.11f, 0.08f, 0.05f, 0.72f));
            headingMat.SetFloat("_UnderlayOffsetX", 0.18f);
            headingMat.SetFloat("_UnderlayOffsetY", -0.55f);
            headingMat.SetFloat("_UnderlaySoftness", 0.22f);
            EditorUtility.SetDirty(headingMat);
        }
        if (labelMat != null) {
            labelMat.SetColor("_OutlineColor", OutlineEspresso);
            labelMat.SetFloat("_OutlineWidth", 0.13f);
            labelMat.SetColor("_UnderlayColor", new Color(0.11f, 0.08f, 0.05f, 0.55f));
            labelMat.SetFloat("_UnderlayOffsetX", 0.12f);
            labelMat.SetFloat("_UnderlayOffsetY", -0.40f);
            labelMat.SetFloat("_UnderlaySoftness", 0.20f);
            EditorUtility.SetDirty(labelMat);
        }

        // 3. Overhaul Prefabs: TroopButton & UpgradeShopCard
        UpdateTroopButtonPrefab(cardFrameGold, parchmentMat, headingMat);
        UpdateUpgradeShopCardPrefab(cardFrame, portraitWell, btnEmerald, btnGold, btnSlate, parchmentMat, headingMat);

        // 4. Overhaul GameScene.unity
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);

        // Warm scrim dimmer instead of harsh pure black
        foreach (var scrim in FindAll<ModalScrim>(scene)) {
            var si = scrim.GetComponent<Image>();
            if (si != null) {
                si.color = new Color(0.12f, 0.09f, 0.06f, si.color.a);
                EditorUtility.SetDirty(si);
            }
        }

        UpdateMainMenu(scene, parchmentMat, headingMat, labelMat);
        UpdateHowToPlay(scene, parchmentMat, headingMat, labelMat);
        UpdateBattleHUD(scene, iconPause, iconSoundOn, iconSoundOff, btnSlate, btnGold, circleBtn, parchmentMat, headingMat, labelMat);
        UpdateModals(scene, parchmentMat, headingMat, labelMat);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[SiegeFrontHearthwoodOverhaul] Completed successfully!");
    }

    /// <summary>Headless entry point for Unity batchmode verification.</summary>
    public static void ApplyBatchmode() {
        Apply();
    }

    /// <summary>Builds an IL2CPP ARM64 QA APK for live physical device testing.</summary>
    public static void BuildTestApkBatchmode() {
        string apkPath = "Builds/QA_Android/SiegeFront_Test.apk";
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(apkPath));
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.development = false;
        var opts = new BuildPlayerOptions {
            scenes = new[] { "Assets/Scenes/GameScene.unity" },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[BuildTestApk] {report.summary.result} errors={report.summary.totalErrors} path={apkPath}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    private static void EnsureSpriteImport(string path, int maxSize, Vector4 border) {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.maxTextureSize = maxSize;
        ti.spriteBorder = border;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }

    private static Material EnsureParchmentMaterial(TMP_FontAsset font, Material referenceMat) {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(ParchmentMatPath);
        if (mat == null) {
            Material baseMat = font != null ? font.material : referenceMat;
            mat = new Material(baseMat);
            mat.name = "SiegeFront_Parchment_Mat";
            AssetDatabase.CreateAsset(mat, ParchmentMatPath);
        }
        mat.SetColor("_OutlineColor", new Color(0.98f, 0.94f, 0.84f, 0.35f));
        mat.SetFloat("_OutlineWidth", 0.0f);
        mat.DisableKeyword("OUTLINE_ON");
        mat.DisableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", new Color(1f, 0.98f, 0.90f, 0.35f));
        mat.SetFloat("_UnderlayOffsetX", 0f);
        mat.SetFloat("_UnderlayOffsetY", -0.25f);
        mat.SetFloat("_UnderlayDilate", 0f);
        mat.SetFloat("_UnderlaySoftness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void StyleTMP(TextMeshProUGUI tmp, Color color, Material mat = null) {
        if (tmp == null) return;
        if (mat != null) tmp.fontSharedMaterial = mat;
        tmp.color = color;
        EditorUtility.SetDirty(tmp);
    }

    private static void UpdateTroopButtonPrefab(Sprite cardFrameGold, Material parchmentMat, Material headingMat) {
        const string path = "Assets/Prefabs/UI/TroopButton.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            var rootImg = root.GetComponent<Image>();
            if (rootImg != null && cardFrameGold != null) {
                rootImg.sprite = cardFrameGold;
                rootImg.type = Image.Type.Sliced;
                rootImg.color = Color.white;
            }
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                string n = tmp.gameObject.name;
                if (n.Contains("Name")) StyleTMP(tmp, InkEspresso, parchmentMat);
                else if (n.Contains("Type")) StyleTMP(tmp, InkWalnut, parchmentMat);
                else if (n.Contains("Cost") || n.Contains("Level")) StyleTMP(tmp, CreamLight, headingMat);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateUpgradeShopCardPrefab(Sprite cardFrame, Sprite portraitWell, Sprite btnEmerald, Sprite btnGold, Sprite btnSlate, Material parchmentMat, Material headingMat) {
        const string path = "Assets/Prefabs/UI/UpgradeShopCard.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try {
            var rootImg = root.GetComponent<Image>();
            if (rootImg != null && cardFrame != null) {
                rootImg.sprite = cardFrame;
                rootImg.type = Image.Type.Sliced;
                rootImg.color = Color.white;
            }
            var well = root.transform.Find("PortraitWell")?.GetComponent<Image>();
            if (well != null && portraitWell != null) {
                well.sprite = portraitWell;
                well.type = Image.Type.Sliced;
                well.color = Color.white;
            }
            foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                string n = tmp.gameObject.name;
                if (n.Contains("Name")) StyleTMP(tmp, InkEspresso, parchmentMat);
                else if (n.Contains("Stats")) StyleTMP(tmp, InkWalnut, parchmentMat);
                else if (n.Contains("Level")) StyleTMP(tmp, InkCobalt, parchmentMat);
                else StyleTMP(tmp, CreamLight, headingMat); // Action button label
            }
            var cardUI = root.GetComponent<UpgradeShopCardUI>();
            if (cardUI != null) {
                var so = new SerializedObject(cardUI);
                if (btnEmerald != null) so.FindProperty("upgradeSprite").objectReferenceValue = btnEmerald;
                if (btnGold != null) so.FindProperty("unlockSprite").objectReferenceValue = btnGold;
                if (btnSlate != null) so.FindProperty("disabledSprite").objectReferenceValue = btnSlate;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void UpdateMainMenu(Scene scene, Material parchmentMat, Material headingMat, Material labelMat) {
        var menu = FindGO(scene, "MainMenuPanel");
        if (menu == null) return;

        // Resolve MainMenuUI text fields directly via SerializedObject so zero name mismatches occur!
        var mm = FindFirst<MainMenuUI>(scene);
        if (mm != null) {
            var mmSo = new SerializedObject(mm);
            TextMeshProUGUI GetRefTmp(string prop) {
                var obj = mmSo.FindProperty(prop)?.objectReferenceValue;
                if (obj is TextMeshProUGUI t) return t;
                if (obj is Component c) return c.GetComponent<TextMeshProUGUI>();
                return null;
            }
            var goldTmp = GetRefTmp("goldText") ?? GetRefTmp("goldCounter");
            if (goldTmp != null) { goldTmp.enableVertexGradient = false; StyleTMP(goldTmp, InkEspresso, parchmentMat); }
            var starsTmp = GetRefTmp("totalStarsText");
            if (starsTmp != null) { starsTmp.enableVertexGradient = false; StyleTMP(starsTmp, InkEspresso, parchmentMat); }
            var progTmp = GetRefTmp("progressText");
            if (progTmp != null) { progTmp.enableVertexGradient = false; StyleTMP(progTmp, InkEspresso, parchmentMat); }
            var chapTmp = GetRefTmp("chapterLabelText");
            if (chapTmp != null) { chapTmp.enableVertexGradient = false; StyleTMP(chapTmp, InkCobalt, parchmentMat); }
            var waveTmp = GetRefTmp("selectedWaveText");
            if (waveTmp != null) { waveTmp.enableVertexGradient = false; StyleTMP(waveTmp, InkEspresso, parchmentMat); }
            var scoutTmp = GetRefTmp("scoutReportText");
            if (scoutTmp != null) { scoutTmp.enableVertexGradient = false; StyleTMP(scoutTmp, InkWalnut, parchmentMat); }
        }
        // Top-left Gold pill & Top-right Stars pill fallback
        var mg = FindGO(scene, "MenuGoldText")?.GetComponent<TextMeshProUGUI>();
        if (mg != null) { mg.enableVertexGradient = false; StyleTMP(mg, InkEspresso, parchmentMat); }
        var ts = FindGO(scene, "TotalStars")?.GetComponent<TextMeshProUGUI>();
        if (ts != null) { ts.enableVertexGradient = false; StyleTMP(ts, InkEspresso, parchmentMat); }

        // Title Banner (dark oak + brass) -> warm brass-gold title, crisp cream subtitle
        var titleBanner = FindGO(scene, "GameTitleBanner");
        if (titleBanner != null) {
            foreach (var t in titleBanner.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                if (t.fontSize >= 30f) StyleTMP(t, BrassGold, headingMat);
                else StyleTMP(t, CreamLight, labelMat);
            }
        }

        // Center WaveSelectorCard (warm parchment) -> crisp espresso ink!
        var waveCard = FindGO(scene, "WaveSelectorCard");
        if (waveCard != null) {
            StyleTMP(waveCard.transform.Find("ChapterLabel")?.GetComponent<TextMeshProUGUI>(), InkCobalt, parchmentMat);
            StyleTMP(waveCard.transform.Find("SelectedWaveText")?.GetComponent<TextMeshProUGUI>(), InkEspresso, parchmentMat);
            StyleTMP(waveCard.transform.Find("ScoutReport")?.GetComponent<TextMeshProUGUI>(), InkWalnut, parchmentMat);
            var progPill = waveCard.transform.Find("CampaignProgressPill");
            if (progPill != null) {
                var pTxt = progPill.Find("ProgressText")?.GetComponent<TextMeshProUGUI>();
                if (pTxt != null) { pTxt.enableVertexGradient = false; StyleTMP(pTxt, InkEspresso, parchmentMat); }
                var fill = progPill.Find("CampBarBg/CampBarFill")?.GetComponent<Image>();
                if (fill != null) {
                    fill.color = new Color(0.28f, 0.68f, 0.34f, 1f);
                    EditorUtility.SetDirty(fill);
                }
            }
            // Keep arrow button glyphs bright cream on slate 3D buttons
            StyleTMP(waveCard.transform.Find("PrevWaveBtn")?.GetComponentInChildren<TextMeshProUGUI>(true), CreamLight, headingMat);
            StyleTMP(waveCard.transform.Find("NextWaveBtn")?.GetComponentInChildren<TextMeshProUGUI>(true), CreamLight, headingMat);
        }

        // Sleek StudioBadge parchment pill -> crisp espresso ink
        var studioBadge = FindGO(scene, "StudioBadge");
        if (studioBadge != null) {
            StyleTMP(studioBadge.transform.Find("StudioText")?.GetComponent<TextMeshProUGUI>(), InkEspresso, parchmentMat);
        }

        // Button text crisp cream with warm espresso outline
        foreach (string btnName in new[] { "BattleBtn", "ArmoryShopBtn", "RemoveAdsBtn", "MenuQuitBtn" }) {
            var go = FindGO(scene, btnName);
            if (go != null) {
                foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))
                    StyleTMP(t, CreamLight, headingMat);
            }
        }
        StyleTMP(FindGO(scene, "StatusNotice")?.GetComponent<TextMeshProUGUI>(), CreamLight, labelMat);
    }

    private static void UpdateHowToPlay(Scene scene, Material parchmentMat, Material headingMat, Material labelMat) {
        var panel = FindGO(scene, "HowToPlayPanel");
        if (panel == null) return;

        // Header ribbon text -> brass gold; step pill -> espresso ink
        StyleTMP(panel.transform.Find("HowToPlayHeader/HowToPlayTitle")?.GetComponent<TextMeshProUGUI>(), BrassGold, headingMat);
        StyleTMP(panel.transform.Find("StepCounterPill/StepCounterText")?.GetComponent<TextMeshProUGUI>(), InkEspresso, parchmentMat);

        // Slide captions inside warm linen inset well -> crisp espresso ink!
        foreach (string slideName in new[] { "Slide_0_Deploy", "Slide_2_Bosses", "Slide_3_Upgrade" }) {
            var s = panel.transform.Find($"SlideStage/{slideName}");
            if (s != null) {
                StyleTMP(s.Find("Caption")?.GetComponent<TextMeshProUGUI>(), InkEspresso, parchmentMat);
            }
        }
        // Cards inside SlideStage use dark river-stone slate (ui_panel_hud), so their labels stay bright cream/gold!
        // Buttons (< PREV, NEXT > / PLAY!, X) stay bright cream!
        foreach (string b in new[] { "PrevSlideBtn", "NextSlideBtn", "HowToPlayCloseBtn" }) {
            var bt = panel.transform.Find(b)?.GetComponentInChildren<TextMeshProUGUI>(true);
            StyleTMP(bt, CreamLight, headingMat);
        }
    }

    private static void UpdateBattleHUD(Scene scene, Sprite iconPause, Sprite iconSoundOn, Sprite iconSoundOff,
        Sprite btnSlate, Sprite btnGold, Sprite circleBtn, Material parchmentMat, Material headingMat, Material labelMat) {

        var hud = FindFirst<BattleHUDUI>(scene);
        // Softer meadow-green Player Citadel fill & warm terracotta Enemy Stronghold fill
        var pFill = FindGO(scene, "PlayerHpPanel")?.transform.Find("HpBarBg/Fill")?.GetComponent<Image>();
        if (pFill != null) { pFill.color = new Color(0.32f, 0.74f, 0.36f, 1f); EditorUtility.SetDirty(pFill); }

        var enemyPanel = FindGO(scene, "EnemyHpPanel");
        if (enemyPanel != null) {
            foreach (var t in enemyPanel.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                t.enableVertexGradient = false;
                StyleTMP(t, t.gameObject.name.Contains("Hp") ? InkEspresso : InkCrimson, parchmentMat);
            }
            var eFill = enemyPanel.transform.Find("HpBarBg/Fill")?.GetComponent<Image>();
            if (eFill != null) { eFill.color = new Color(0.86f, 0.34f, 0.28f, 1f); EditorUtility.SetDirty(eFill); }
        }
        // Also style BattleHUDUI enemyTargetLabel & enemyTargetHpText directly via SerializedObject
        if (hud != null) {
            var hSo = new SerializedObject(hud);
            var etLbl = hSo.FindProperty("enemyTargetLabel")?.objectReferenceValue as TextMeshProUGUI;
            if (etLbl != null) { etLbl.enableVertexGradient = false; StyleTMP(etLbl, InkCrimson, parchmentMat); }
            var etHp = hSo.FindProperty("enemyTargetHpText")?.objectReferenceValue as TextMeshProUGUI;
            if (etHp != null) { etHp.enableVertexGradient = false; StyleTMP(etHp, InkEspresso, parchmentMat); }
        }

        var waveFill = FindGO(scene, "WaveProgressFill")?.GetComponent<Image>();
        if (waveFill != null) { waveFill.color = new Color(0.94f, 0.72f, 0.24f, 1f); EditorUtility.SetDirty(waveFill); }

        var energyFill = FindGO(scene, "EnergyPanel")?.transform.Find("FillBg/FillBar")?.GetComponent<Image>();
        if (energyFill != null) { energyFill.color = new Color(0.28f, 0.68f, 0.88f, 1f); EditorUtility.SetDirty(energyFill); }

        // Pause Button -> crisp Pause '||' icon!
        var pauseBtn = FindGO(scene, "PauseBtn");
        if (pauseBtn != null && iconPause != null) {
            var pTxt = pauseBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (pTxt != null) pTxt.gameObject.SetActive(false);
            var existing = pauseBtn.transform.Find("PauseIcon");
            var pi = existing != null ? existing.GetComponent<Image>() : CreateChildIcon("PauseIcon", pauseBtn.transform, iconPause, new Vector2(28, 28));
            pi.sprite = iconPause;
            pi.preserveAspect = true;
            EditorUtility.SetDirty(pi);
        }

        // Mute Button -> circular speaker icon matching Main Menu!
        var muteBtn = FindGO(scene, "MuteBtn");
        Image muteIcon = null;
        if (muteBtn != null && iconSoundOn != null) {
            var mImg = muteBtn.GetComponent<Image>();
            if (mImg != null && circleBtn != null) {
                mImg.sprite = circleBtn;
                mImg.type = Image.Type.Simple;
                mImg.preserveAspect = true;
                mImg.color = Color.white;
                EditorUtility.SetDirty(mImg);
            }
            var mTxt = muteBtn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (mTxt != null) mTxt.gameObject.SetActive(false);
            var existing = muteBtn.transform.Find("SoundIcon");
            muteIcon = existing != null ? existing.GetComponent<Image>() : CreateChildIcon("SoundIcon", muteBtn.transform, iconSoundOn, new Vector2(30, 30));
            muteIcon.sprite = iconSoundOn;
            muteIcon.preserveAspect = true;
            EditorUtility.SetDirty(muteIcon);
        }

        // Wire SpeedBtn tint toggle + MuteBtn icon swap in BattleHUDUI
        var speedBtn = FindGO(scene, "SpeedBtn");
        if (hud != null) {
            var so = new SerializedObject(hud);
            if (speedBtn != null) {
                so.FindProperty("speedButtonBg").objectReferenceValue = speedBtn.GetComponent<Image>();
                if (btnSlate != null) so.FindProperty("speedNormalSprite").objectReferenceValue = btnSlate;
                if (btnGold != null) so.FindProperty("speedFastSprite").objectReferenceValue = btnGold;
            }
            if (muteIcon != null) {
                so.FindProperty("muteButtonIcon").objectReferenceValue = muteIcon;
                so.FindProperty("soundOnSprite").objectReferenceValue = iconSoundOn;
                so.FindProperty("soundOffSprite").objectReferenceValue = iconSoundOff;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        // Boss HP Banner text crisp cream/gold on terracotta header
        var bossBanner = FindGO(scene, "BossHpBanner");
        if (bossBanner != null) {
            StyleTMP(bossBanner.transform.Find("BossNameText")?.GetComponent<TextMeshProUGUI>(), BrassGold, headingMat);
            StyleTMP(bossBanner.transform.Find("BossHpText")?.GetComponent<TextMeshProUGUI>(), CreamLight, labelMat);
        }
        // Clean BossIntroBanner & AlertBanner
        foreach (string bn in new[] { "BossIntroBanner", "AlertBanner" }) {
            var go = FindGO(scene, bn);
            if (go != null) {
                foreach (var t in go.GetComponentsInChildren<TextMeshProUGUI>(true))
                    StyleTMP(t, BrassGold, headingMat);
            }
        }
    }

    private static void UpdateModals(Scene scene, Material parchmentMat, Material headingMat, Material labelMat) {
        // Armory Shop Panel (warm parchment modal!)
        var shop = FindGO(scene, "UpgradeShopPanel");
        if (shop != null) {
            foreach (var t in shop.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                string n = t.gameObject.name;
                if (n.Contains("Title") && t.transform.parent != null && t.transform.parent.name.Contains("Header"))
                    StyleTMP(t, BrassGold, headingMat);
                else if (n.Contains("Gold"))
                    StyleTMP(t, InkEspresso, parchmentMat);
                else if (t.GetComponentInParent<Button>() != null)
                    StyleTMP(t, CreamLight, headingMat);
            }
        }

        // Pause, Quit, Victory, Defeat, SimulatedAdCard -> warm espresso on parchment body, brass gold on oak headers, cream on 3D buttons!
        foreach (string panelName in new[] { "PausePanel", "QuitPanel", "VictoryPanel", "DefeatPanel", "SimulatedAdCard" }) {
            var p = FindGO(scene, panelName);
            if (p == null) continue;
            foreach (var t in p.GetComponentsInChildren<TextMeshProUGUI>(true)) {
                if (t.GetComponentInParent<Button>() != null) {
                    StyleTMP(t, CreamLight, headingMat);
                } else if (t.transform.parent != null && t.transform.parent.name.Contains("Header")) {
                    StyleTMP(t, BrassGold, headingMat);
                } else {
                    StyleTMP(t, InkEspresso, parchmentMat);
                }
            }
        }

        // Clean AdBannerBar subtle copy
        var bannerTxt = FindGO(scene, "AdBannerBar")?.GetComponentInChildren<TextMeshProUGUI>(true);
        if (bannerTxt != null) {
            bannerTxt.text = "SPONSORED";
            StyleTMP(bannerTxt, new Color(0.92f, 0.88f, 0.78f, 0.72f), labelMat);
        }
    }

    private static Image CreateChildIcon(string name, Transform parent, Sprite sprite, Vector2 size) {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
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
        foreach (var r in scene.GetRootGameObjects())
            list.AddRange(r.GetComponentsInChildren<T>(true));
        return list;
    }
}
