using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Replaces the 4 boss prefabs' modular negative-scaled rigs with the bespoke right-facing (+X)
/// cartoon-medieval boss sprites under Assets/_Assets/Sprites/Bosses/.
/// Preserves positive VisualRoot.localScale so facing=-1 marches/faces LEFT and facing=+1 faces RIGHT.
/// Also grounds shadows, attaches TroopAnimator to BoneTitan, and re-wires visualsTransform/shadowTransform.
/// </summary>
public static class SiegeFrontBossArtSetup {
    private const string BossSpriteDir = "Assets/_Assets/Sprites/Bosses/";
    private const string DropShadowPath = "Assets/_Assets/Sprites/Environment/env_drop_shadow.png";

    private struct BossSpec {
        public string prefabPath;
        public string spriteFile;
        public float ppu;
        public Vector2 pivot;
        public float visualScale;
        public float spriteYOffset;
        public float healthBarY;
        public float healthBarWidth;
        public Vector2 shadowScale;
        public Vector2 shadowOffset;
        public Vector2 colliderSize;
        public Vector2 colliderOffset;
    }

    private static readonly BossSpec[] Specs = {
        new BossSpec {
            prefabPath = "Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab",
            spriteFile = "boss_slime_queen.png",
            ppu = 200f,
            pivot = new Vector2(0.46f, 0.04f),
            visualScale = 1.05f,
            spriteYOffset = 0.04f,
            healthBarY = 2.40f,
            healthBarWidth = 1.95f,
            shadowScale = new Vector2(1.45f, 0.65f),
            shadowOffset = new Vector2(0.0f, 0.06f),
            colliderSize = new Vector2(1.55f, 1.75f),
            colliderOffset = new Vector2(0.0f, 0.90f),
        },
        new BossSpec {
            prefabPath = "Assets/Prefabs/Enemy/Boss/GoblinKing.prefab",
            spriteFile = "boss_goblin_king.png",
            ppu = 200f,
            pivot = new Vector2(0.46f, 0.04f),
            visualScale = 1.02f,
            spriteYOffset = 0.04f,
            healthBarY = 2.68f,
            healthBarWidth = 1.95f,
            shadowScale = new Vector2(1.38f, 0.60f),
            shadowOffset = new Vector2(0.02f, 0.05f),
            colliderSize = new Vector2(1.45f, 2.05f),
            colliderOffset = new Vector2(0.0f, 1.04f),
        },
        new BossSpec {
            prefabPath = "Assets/Prefabs/Enemy/Boss/Necromancer.prefab",
            spriteFile = "boss_necromancer.png",
            ppu = 200f,
            pivot = new Vector2(0.50f, 0.04f),
            visualScale = 1.00f,
            spriteYOffset = 0.04f,
            healthBarY = 2.75f,
            healthBarWidth = 1.95f,
            shadowScale = new Vector2(1.30f, 0.56f),
            shadowOffset = new Vector2(0.0f, 0.04f),
            colliderSize = new Vector2(1.40f, 2.15f),
            colliderOffset = new Vector2(0.0f, 1.08f),
        },
        new BossSpec {
            prefabPath = "Assets/Prefabs/Enemy/Boss/BoneTitan.prefab",
            spriteFile = "boss_bone_titan.png",
            ppu = 185f,
            pivot = new Vector2(0.45f, 0.04f),
            visualScale = 1.12f,
            spriteYOffset = 0.04f,
            healthBarY = 3.35f,
            healthBarWidth = 2.30f,
            shadowScale = new Vector2(1.75f, 0.72f),
            shadowOffset = new Vector2(0.0f, 0.06f),
            colliderSize = new Vector2(1.75f, 2.55f),
            colliderOffset = new Vector2(0.0f, 1.28f),
        },
    };

    [MenuItem("Tools/SiegeFront/Apply Bespoke Boss Sprites")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Sprite dropShadow = AssetDatabase.LoadAssetAtPath<Sprite>(DropShadowPath);
        // Reuse SlimeQueen's TroopAnimator controller for all 4 bosses (animates VisualRoot/AnimPivot)
        RuntimeAnimatorController sharedBossAnim = null;
        var sq = AssetDatabase.LoadAssetAtPath<GameObject>(Specs[0].prefabPath);
        if (sq != null) {
            var sqAnim = sq.GetComponent<Animator>();
            if (sqAnim != null) sharedBossAnim = sqAnim.runtimeAnimatorController;
        }

        foreach (var spec in Specs) {
            string spritePath = BossSpriteDir + spec.spriteFile;
            ConfigureBossSpriteImporter(spritePath, spec.ppu, spec.pivot);
            Sprite bossSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (bossSprite == null) {
                Debug.LogError($"[SiegeFrontBossArtSetup] Missing sprite at {spritePath}");
                continue;
            }
            UpdateBossPrefab(spec, bossSprite, dropShadow, sharedBossAnim);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[SiegeFrontBossArtSetup] All 4 bespoke right-facing boss sprites applied!");
    }

    private static void ConfigureBossSpriteImporter(string path, float ppu, Vector2 pivot) {
        if (!File.Exists(path)) return;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;

        bool dirty = false;
        if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
        if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
        if (Mathf.Abs(ti.spritePixelsPerUnit - ppu) > 0.01f) { ti.spritePixelsPerUnit = ppu; dirty = true; }
        if (ti.spritePivot != pivot) {
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            ti.SetTextureSettings(settings);
            dirty = true;
        }
        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
        if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
        if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
        if (dirty) ti.SaveAndReimport();
    }

    private static void UpdateBossPrefab(BossSpec spec, Sprite bossSprite, Sprite dropShadow, RuntimeAnimatorController sharedAnim) {
        var root = PrefabUtility.LoadPrefabContents(spec.prefabPath);
        try {
            // 1. VisualRoot with POSITIVE scale (sprites natively face +X RIGHT!)
            Transform visualRoot = root.transform.Find("VisualRoot");
            if (visualRoot == null) {
                var vrGo = new GameObject("VisualRoot");
                vrGo.transform.SetParent(root.transform, false);
                visualRoot = vrGo.transform;
            }
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
            visualRoot.localScale = new Vector3(spec.visualScale, spec.visualScale, 1f);

            // Clear old modular parts / skeleton rig under VisualRoot
            for (int i = visualRoot.childCount - 1; i >= 0; i--) {
                Object.DestroyImmediate(visualRoot.GetChild(i).gameObject);
            }

            // 2. Ground shadow (excluded from SpriteHitFlash because name is "Shadow")
            var shadowGo = new GameObject("Shadow", typeof(SpriteRenderer));
            shadowGo.transform.SetParent(visualRoot, false);
            shadowGo.transform.localPosition = new Vector3(spec.shadowOffset.x, spec.shadowOffset.y, 0f);
            shadowGo.transform.localScale = new Vector3(spec.shadowScale.x, spec.shadowScale.y, 1f);
            var shadowSr = shadowGo.GetComponent<SpriteRenderer>();
            shadowSr.sprite = dropShadow;
            shadowSr.color = new Color(0.14f, 0.11f, 0.08f, 0.48f);
            shadowSr.sortingOrder = 1;

            // 3. AnimPivot (matches TroopAnimator clip bindings: VisualRoot/AnimPivot)
            var animPivotGo = new GameObject("AnimPivot");
            animPivotGo.transform.SetParent(visualRoot, false);
            animPivotGo.transform.localPosition = Vector3.zero;
            animPivotGo.transform.localRotation = Quaternion.identity;
            animPivotGo.transform.localScale = Vector3.one;

            // 4. Bespoke single crisp boss sprite (right-facing +X natively!)
            var bossGo = new GameObject("BossSprite", typeof(SpriteRenderer));
            bossGo.transform.SetParent(animPivotGo.transform, false);
            bossGo.transform.localPosition = new Vector3(0f, spec.spriteYOffset, 0f);
            bossGo.transform.localRotation = Quaternion.identity;
            bossGo.transform.localScale = Vector3.one;
            var bossSr = bossGo.GetComponent<SpriteRenderer>();
            bossSr.sprite = bossSprite;
            bossSr.color = Color.white;
            bossSr.flipX = false;
            bossSr.sortingOrder = 4;

            // 5. Ensure Animator uses TroopAnimator (so BoneTitan also gets idle/move/attack/death motion!)
            var anim = root.GetComponent<Animator>();
            if (anim != null && sharedAnim != null && anim.runtimeAnimatorController == null) {
                anim.runtimeAnimatorController = sharedAnim;
            }

            // 6. Reposition WorldHealthBar cleanly above boss crown/horns
            Transform hb = root.transform.Find("WorldHealthBar");
            if (hb != null) {
                hb.localPosition = new Vector3(0f, spec.healthBarY, 0f);
                Transform barBg = hb.Find("BarBg");
                Transform barFill = hb.Find("BarFill");
                if (barBg != null) barBg.localScale = new Vector3(spec.healthBarWidth, 0.15f, 1f);
                if (barFill != null) barFill.localScale = new Vector3(spec.healthBarWidth - 0.06f, 0.10f, 1f);
            }

            // 7. Match BoxCollider2D to new silhouette height
            var box = root.GetComponent<BoxCollider2D>();
            if (box != null) {
                box.size = spec.colliderSize;
                box.offset = spec.colliderOffset;
            }

            // 8. Re-wire boss controller serialized transform references
            var sq = root.GetComponent<SlimeQueen>();
            if (sq != null) {
                var so = new SerializedObject(sq);
                so.FindProperty("visualsTransform").objectReferenceValue = visualRoot;
                so.FindProperty("shadowTransform").objectReferenceValue = shadowGo.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var gk = root.GetComponent<GoblinKing>();
            if (gk != null) {
                var so = new SerializedObject(gk);
                so.FindProperty("visualsTransform").objectReferenceValue = visualRoot;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var nc = root.GetComponent<Necromancer>();
            if (nc != null) {
                var so = new SerializedObject(nc);
                so.FindProperty("visualsTransform").objectReferenceValue = visualRoot;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var bt = root.GetComponent<BoneTitan>();
            if (bt != null) {
                var so = new SerializedObject(bt);
                so.FindProperty("visualsTransform").objectReferenceValue = visualRoot;
                if (anim != null) so.FindProperty("animator").objectReferenceValue = anim;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // 9. Rebuild SpriteHitFlash cleanly on Awake (no stale cached renderers)
            var hf = root.GetComponent<SpriteHitFlash>();
            if (hf != null) hf.CacheRenderers();

            PrefabUtility.SaveAsPrefabAsset(root, spec.prefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
