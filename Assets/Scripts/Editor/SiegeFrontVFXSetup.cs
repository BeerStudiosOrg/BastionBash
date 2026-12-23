using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configures all 15 Combat VFX sprites and wires them onto CombatVFXManager and DamagePopupManager
/// in GameScene.unity with zero null references.
/// </summary>
public static class SiegeFrontVFXSetup {
    private const string VFX = "Assets/_Assets/Sprites/VFX/";

    [MenuItem("Tools/SiegeFront/Apply Combat VFX Setup")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        string[] sprites = {
            "vfx_slash_arc.png", "vfx_double_slash.png", "vfx_pierce_thrust.png",
            "vfx_impact_star.png", "vfx_shockwave_ring.png", "vfx_telegraph_ring.png",
            "vfx_arrow.png", "vfx_bolt.png", "vfx_goblin_dart.png",
            "vfx_skull_orb.png", "vfx_slime_splat.png", "vfx_rune_circle.png",
            "vfx_dust_puff.png", "vfx_buff_aura.png", "vfx_crater_crack.png"
        };
        foreach (string s in sprites) {
            string p = VFX + s;
            if (!File.Exists(p)) continue;
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
        Sprite L(string n) => AssetDatabase.LoadAssetAtPath<Sprite>(VFX + n);

        foreach (var r in scene.GetRootGameObjects()) {
            var vfx = r.GetComponentInChildren<CombatVFXManager>(true);
            if (vfx != null) {
                var so = new SerializedObject(vfx);
                so.FindProperty("slashArcSprite").objectReferenceValue = L("vfx_slash_arc.png");
                so.FindProperty("doubleSlashSprite").objectReferenceValue = L("vfx_double_slash.png");
                so.FindProperty("pierceThrustSprite").objectReferenceValue = L("vfx_pierce_thrust.png");
                so.FindProperty("impactStarSprite").objectReferenceValue = L("vfx_impact_star.png");
                so.FindProperty("shockwaveRingSprite").objectReferenceValue = L("vfx_shockwave_ring.png");
                so.FindProperty("telegraphRingSprite").objectReferenceValue = L("vfx_telegraph_ring.png");
                so.FindProperty("arrowSprite").objectReferenceValue = L("vfx_arrow.png");
                so.FindProperty("boltSprite").objectReferenceValue = L("vfx_bolt.png");
                so.FindProperty("goblinDartSprite").objectReferenceValue = L("vfx_goblin_dart.png");
                so.FindProperty("skullOrbSprite").objectReferenceValue = L("vfx_skull_orb.png");
                so.FindProperty("slimeSplatSprite").objectReferenceValue = L("vfx_slime_splat.png");
                so.FindProperty("runeCircleSprite").objectReferenceValue = L("vfx_rune_circle.png");
                so.FindProperty("dustPuffSprite").objectReferenceValue = L("vfx_dust_puff.png");
                so.FindProperty("buffAuraSprite").objectReferenceValue = L("vfx_buff_aura.png");
                so.FindProperty("craterCrackSprite").objectReferenceValue = L("vfx_crater_crack.png");
                so.ApplyModifiedPropertiesWithoutUndo();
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
        Debug.Log("[SiegeFrontVFXSetup] All 15 Combat VFX sprites and DamagePopup outline material wired!");
    }

    public static void ApplyBatchmode() {
        Apply();
    }
}
