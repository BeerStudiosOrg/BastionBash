// [UNITY-SKILL:SPRITEATLAS]
// [TYPE:PREBUILD]
// Option A: Built-in Data (includeInBuild = true) — immediate loading, zero runtime latency.
// Generates 3 SpriteAtlasV2 assets containing only active project sprites referenced by
// GameScene.unity, Assets/Prefabs, and Assets/ScriptableObjects, matching each group's
// original texture compression so appearance stays identical.

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

public class SpriteAtlasPrebuildGenerator : IPreprocessBuildWithReport {
    public int callbackOrder => 0;

    private const string AtlasDir = "Assets/Atlases";
    public const string UiAtlasPath = AtlasDir + "/UI_Atlas.spriteatlasv2";
    public const string VfxAtlasPath = AtlasDir + "/VFX_Atlas.spriteatlasv2";
    public const string CharactersAtlasPath = AtlasDir + "/Characters_Atlas.spriteatlasv2";

    public void OnPreprocessBuild(BuildReport report) {
        GenerateAllAtlases();
    }

    public static void GenerateAllAtlases() {
        EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

        if (!AssetDatabase.IsValidFolder(AtlasDir)) {
            Directory.CreateDirectory(AtlasDir);
            AssetDatabase.Refresh();
        }

        var roots = new List<string> { "Assets/Scenes/GameScene.unity" };
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })) {
            roots.Add(AssetDatabase.GUIDToAssetPath(guid));
        }
        foreach (string guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/ScriptableObjects" })) {
            roots.Add(AssetDatabase.GUIDToAssetPath(guid));
        }

        string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);

        var uiSprites = new List<Object>();
        var vfxSprites = new List<Object>();
        var charSprites = new List<Object>();
        var seen = new HashSet<Object>();

        foreach (string path in deps) {
            if (!IsValidProjectSpritePath(path)) continue;

            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".png" && ext != ".psb" && ext != ".psd") continue;

            // Keep scrolling/parallax environment textures outside atlases (wrap/tiling safety).
            if (path.StartsWith("Assets/_Assets/Sprites/Environment/")) continue;

            // Classify into matching-compression buckets.
            List<Object> targetList = null;
            if (path.StartsWith("Assets/_Assets/Sprites/UI/")) {
                targetList = uiSprites;
            } else if (path.StartsWith("Assets/_Assets/Sprites/VFX/")) {
                targetList = vfxSprites;
            } else if (path.StartsWith("Assets/_Assets/Sprites/Bosses/") ||
                       path.StartsWith("Assets/_Assets/UI_Portraits/") ||
                       path.StartsWith("Assets/Layer Lab/2D Characters-CasualMonsters/") ||
                       path.StartsWith("Assets/Layer Lab/2D Characters-MinimalCharacters/")) {
                targetList = charSprites;
            }

            if (targetList == null) continue;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object obj in subAssets) {
                if (obj is Sprite sprite && sprite != null && seen.Add(sprite)) {
                    targetList.Add(sprite);
                }
            }
        }

        WriteAtlas(UiAtlasPath, uiSprites, uncompressed: true, padding: 4, maxSize: 2048);
        WriteAtlas(VfxAtlasPath, vfxSprites, uncompressed: true, padding: 4, maxSize: 2048);
        WriteAtlas(CharactersAtlasPath, charSprites, uncompressed: false, padding: 4, maxSize: 2048);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static bool IsValidProjectSpritePath(string assetPath) {
        return !string.IsNullOrEmpty(assetPath) &&
               assetPath.StartsWith("Assets/") &&
               !assetPath.Contains("/Packages/");
    }

    private static void WriteAtlas(string atlasPath, List<Object> sprites, bool uncompressed, int padding, int maxSize) {
        if (sprites == null || sprites.Count == 0) {
            Debug.LogWarning($"[SpriteAtlas] Skipping {atlasPath}: 0 sprites collected.");
            return;
        }

        SpriteAtlasAsset atlasAsset;
        bool exists = File.Exists(atlasPath);
        if (exists) {
            atlasAsset = SpriteAtlasAsset.Load(atlasPath);
            SpriteAtlas runtimeAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
            if (runtimeAtlas != null) {
                Object[] existingPackables = runtimeAtlas.GetPackables();
                if (existingPackables != null && existingPackables.Length > 0) {
                    atlasAsset.Remove(existingPackables);
                }
            }
        } else {
            atlasAsset = new SpriteAtlasAsset();
        }

        atlasAsset.Add(sprites.ToArray());
        SpriteAtlasAsset.Save(atlasAsset, atlasPath);
        AssetDatabase.ImportAsset(atlasPath);

        SpriteAtlasImporter importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
        if (importer == null) {
            Debug.LogError($"[SpriteAtlas] Could not load SpriteAtlasImporter for {atlasPath}");
            return;
        }

        var textureSettings = importer.textureSettings;
        textureSettings.filterMode = FilterMode.Bilinear;
        textureSettings.generateMipMaps = false;
        textureSettings.readable = false;
        textureSettings.sRGB = true;
        importer.textureSettings = textureSettings;

        var packingSettings = importer.packingSettings;
        packingSettings.padding = padding;
        packingSettings.enableTightPacking = false;
        packingSettings.enableRotation = false;
        packingSettings.enableAlphaDilation = false;
        importer.packingSettings = packingSettings;

        var defaultPlatform = importer.GetPlatformSettings("DefaultTexturePlatform");
        defaultPlatform.maxTextureSize = maxSize;
        defaultPlatform.textureCompression = uncompressed
            ? TextureImporterCompression.Uncompressed
            : TextureImporterCompression.Compressed;
        defaultPlatform.format = TextureImporterFormat.Automatic;
        importer.SetPlatformSettings(defaultPlatform);

        importer.includeInBuild = true;
        importer.SaveAndReimport();

        Debug.Log($"[SpriteAtlas] Wrote {atlasPath}: {sprites.Count} sprites (uncompressed={uncompressed}, includeInBuild=true)");
    }
}
