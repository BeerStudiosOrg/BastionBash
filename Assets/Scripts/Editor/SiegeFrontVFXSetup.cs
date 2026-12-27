using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures all 4 horizontal 4-frame VFX flipbook strips (using ISpriteEditorDataProvider
/// with capability checks), all 21 single-sprite VFX/particles/projectiles/telegraphs,
/// wires CombatVFXManager, FortressDamageVisuals, DamagePopupManager, and the 3 combat accent
/// AudioClips onto GameAudioController in GameScene.unity.
/// </summary>
public static class SiegeFrontVFXSetup {
    private const string VFX = "Assets/_Assets/Sprites/VFX/";
    private const string AudioProd = "Assets/_Assets/Audio/Production/";
    private const float PPU = 100f;

    [MenuItem("Tools/SiegeFront/Apply Combat VFX Setup")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1. Slice 4 horizontal 4-frame flipbooks
        var slashFrames = ConfigureAndSliceFlipbook("VFX_Slash_Arc.png", 4, 256, 256);
        var bluntFrames = ConfigureAndSliceFlipbook("VFX_Blunt_Impact.png", 4, 256, 256);
        var pierceFrames = ConfigureAndSliceFlipbook("VFX_Pierce_Thrust.png", 4, 256, 256);
        var spearFrames = ConfigureAndSliceFlipbook("VFX_Spear_Lance.png", 4, 400, 160);

        // 2. Configure 21 single VFX sprites (with 9-slice borders on Telegraph_Box_*)
        string[] singles = {
            "VFX_Crit_Starburst.png", "VFX_Resist_Clink.png", "VFX_Overpen_Streak.png",
            "VFX_Horn_WaveRing.png", "VFX_SpeedBuff_Chevron.png", "VFX_Necro_Portal.png",
            "VFX_CrackedEarth.png", "Part_DustPuff.png", "Part_SmokePuff.png",
            "Part_SlimeDrop.png", "Part_WoodSplinter.png", "Part_RockChip.png",
            "Part_SparkNeedle.png", "Proj_Arrow_Ally.png", "Proj_Arrow_Enemy.png",
            "Proj_Bolt_Crossbow.png", "Proj_Necro_Orb.png",
            "Telegraph_Circle_Border.png", "Telegraph_Circle_Fill.png",
            "Telegraph_Box_Border.png", "Telegraph_Box_Fill.png"
        };
        foreach (string s in singles) {
            bool nineSlice = s.StartsWith("Telegraph_Box_");
            ConfigureSingleSprite(VFX + s, nineSlice ? new Vector4(24, 24, 24, 24) : Vector4.zero);
        }

        // 3. Wire into GameScene.unity
        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
        Sprite L(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(VFX + n);

        foreach (var r in scene.GetRootGameObjects()) {
            var vfx = r.GetComponentInChildren<CombatVFXManager>(true);
            if (vfx != null) {
                var so = new SerializedObject(vfx);
                AssignArray(so.FindProperty("slashArcFrames"), slashFrames);
                AssignArray(so.FindProperty("bluntImpactFrames"), bluntFrames);
                AssignArray(so.FindProperty("pierceThrustFrames"), pierceFrames);
                AssignArray(so.FindProperty("spearLanceFrames"), spearFrames);

                so.FindProperty("critStarburstSprite").objectReferenceValue = L("VFX_Crit_Starburst.png");
                so.FindProperty("resistClinkSprite").objectReferenceValue = L("VFX_Resist_Clink.png");
                so.FindProperty("overpenStreakSprite").objectReferenceValue = L("VFX_Overpen_Streak.png");
                so.FindProperty("hornWaveRingSprite").objectReferenceValue = L("VFX_Horn_WaveRing.png");
                so.FindProperty("speedBuffChevronSprite").objectReferenceValue = L("VFX_SpeedBuff_Chevron.png");
                so.FindProperty("necroPortalSprite").objectReferenceValue = L("VFX_Necro_Portal.png");
                so.FindProperty("crackedEarthSprite").objectReferenceValue = L("VFX_CrackedEarth.png");
                so.FindProperty("dustPuffSprite").objectReferenceValue = L("Part_DustPuff.png");
                so.FindProperty("smokePuffSprite").objectReferenceValue = L("Part_SmokePuff.png");
                so.FindProperty("slimeDropSprite").objectReferenceValue = L("Part_SlimeDrop.png");
                so.FindProperty("woodSplinterSprite").objectReferenceValue = L("Part_WoodSplinter.png");
                so.FindProperty("rockChipSprite").objectReferenceValue = L("Part_RockChip.png");
                so.FindProperty("sparkNeedleSprite").objectReferenceValue = L("Part_SparkNeedle.png");
                so.FindProperty("arrowAllySprite").objectReferenceValue = L("Proj_Arrow_Ally.png");
                so.FindProperty("arrowEnemySprite").objectReferenceValue = L("Proj_Arrow_Enemy.png");
                so.FindProperty("boltCrossbowSprite").objectReferenceValue = L("Proj_Bolt_Crossbow.png");
                so.FindProperty("necroOrbSprite").objectReferenceValue = L("Proj_Necro_Orb.png");
                so.FindProperty("telegraphCircleBorderSprite").objectReferenceValue = L("Telegraph_Circle_Border.png");
                so.FindProperty("telegraphCircleFillSprite").objectReferenceValue = L("Telegraph_Circle_Fill.png");
                so.FindProperty("telegraphBoxBorderSprite").objectReferenceValue = L("Telegraph_Box_Border.png");
                so.FindProperty("telegraphBoxFillSprite").objectReferenceValue = L("Telegraph_Box_Fill.png");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            foreach (var fdv in r.GetComponentsInChildren<FortressDamageVisuals>(true)) {
                var so = new SerializedObject(fdv);
                so.FindProperty("smokePuffSprite").objectReferenceValue = L("Part_SmokePuff.png");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var flashMat = AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontBossArtSetup.FlashMatPath);
            foreach (var hf in r.GetComponentsInChildren<SpriteHitFlash>(true)) {
                if (flashMat != null) {
                    var hfSo = new SerializedObject(hf);
                    hfSo.FindProperty("flashMaterial").objectReferenceValue = flashMat;
                    hfSo.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var sr in hf.GetComponentsInChildren<SpriteRenderer>(true)) {
                        if (sr.name.Equals("Shadow", StringComparison.OrdinalIgnoreCase) ||
                            (sr.transform.parent != null && sr.transform.parent.name.Contains("HealthBar")) ||
                            sr.name.IndexOf("Crack", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        sr.sharedMaterial = flashMat;
                    }
                }
            }

            var audioCtrl = r.GetComponentInChildren<GameAudioController>(true);
            if (audioCtrl != null) {
                var so = new SerializedObject(audioCtrl);
                var existingResist = so.FindProperty("sfxResistClinkVariants");
                if (existingResist == null || existingResist.arraySize == 0) {
                    var clink = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioProd + "sfx_resist_clink.wav");
                    var crunch = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioProd + "sfx_crit_crunch.wav");
                    var zip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioProd + "sfx_overpen_zip.wav");
                    if (existingResist != null && clink != null) { existingResist.arraySize = 1; existingResist.GetArrayElementAtIndex(0).objectReferenceValue = clink; }
                    var existingCrit = so.FindProperty("sfxCritCrunchVariants");
                    if (existingCrit != null && crunch != null) { existingCrit.arraySize = 1; existingCrit.GetArrayElementAtIndex(0).objectReferenceValue = crunch; }
                    var existingOverpen = so.FindProperty("sfxOverpenZipVariants");
                    if (existingOverpen != null && zip != null) { existingOverpen.arraySize = 1; existingOverpen.GetArrayElementAtIndex(0).objectReferenceValue = zip; }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            var dpm = r.GetComponentInChildren<DamagePopupManager>(true);
            if (dpm != null) {
                var lilita = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LilitaOne-Regular SDF.asset");
                var headingMat = AssetDatabase.LoadAssetAtPath<Material>(SiegeFrontBlueprintOverhaul.HeadingMatPath);
                var so = new SerializedObject(dpm);
                if (lilita != null) so.FindProperty("fontAsset").objectReferenceValue = lilita;
                if (headingMat != null) so.FindProperty("outlinedMaterial").objectReferenceValue = headingMat;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SiegeFrontVFXSetup] All 4 flipbook strips, 21 VFX sprites, smoke decals, and 3 accent SFX wired!");
    }

    public static void ApplyBatchmode() => Apply();

    private static void AssignArray(SerializedProperty prop, Sprite[] sprites) {
        prop.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }

    private static void ConfigureSingleSprite(string path, Vector4 border) {
        if (!File.Exists(path)) {
            Debug.LogError($"[SiegeFrontVFXSetup] Missing VFX PNG: {path}");
            return;
        }
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = FilterMode.Bilinear;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.spriteBorder = border;
        ti.SaveAndReimport();
    }

    private static Sprite[] ConfigureAndSliceFlipbook(string filename, int frameCount, int frameW, int frameH) {
        string path = VFX + filename;
        if (!File.Exists(path)) {
            Debug.LogError($"[SiegeFrontVFXSetup] Missing flipbook strip: {path}");
            return Array.Empty<Sprite>();
        }

        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return Array.Empty<Sprite>();
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Multiple;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = FilterMode.Bilinear;
        ti.alphaIsTransparency = true;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dataProvider = factory.GetSpriteEditorDataProviderFromObject(ti);
        if (dataProvider == null) {
            Debug.LogError($"[SiegeFrontVFXSetup] Could not obtain ISpriteEditorDataProvider for {path}");
            return Array.Empty<Sprite>();
        }
        dataProvider.InitSpriteEditorDataProvider();

        string baseName = Path.GetFileNameWithoutExtension(filename);
        var rects = new SpriteRect[frameCount];
        for (int i = 0; i < frameCount; i++) {
            rects[i] = new SpriteRect {
                name = $"{baseName}_F{i + 1}",
                rect = new Rect(i * frameW, 0, frameW, frameH),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                spriteID = GUID.Generate()
            };
        }
        dataProvider.SetSpriteRects(rects);
        dataProvider.Apply();

        var importer = dataProvider.targetObject as AssetImporter;
        importer?.SaveAndReimport();

        var loaded = AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderBy(s => s.name)
            .ToArray();
        return loaded;
    }
}
