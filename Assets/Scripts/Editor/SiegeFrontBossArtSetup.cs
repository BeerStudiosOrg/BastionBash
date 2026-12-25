using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds all 4 modular flat-vector chibi Boss prefabs (SlimeQueen, GoblinKing, Necromancer, BoneTitan)
/// from Assets/_Assets/Sprites/Bosses/&lt;BossName&gt;/*.png, natively facing LEFT (-X) per the
/// Siege Front Boss Sprites &amp; Combat VFX Production Spec (§1, §2, §5.1, §5.4).
/// Also creates Assets/Resources/SiegeFront_SpriteFlash.mat and applies it to SpriteHitFlash across units.
/// </summary>
public static class SiegeFrontBossArtSetup {
    private const string BossSpriteDir = "Assets/_Assets/Sprites/Bosses/";
    private const string DropShadowPath = "Assets/_Assets/Sprites/Environment/env_drop_shadow.png";
    private const string FlashShaderPath = "Assets/_Assets/Shaders/SiegeFrontSpriteFlash.shader";
    public const string FlashMatPath = "Assets/Resources/SiegeFront_SpriteFlash.mat";
    private const float PPU = 100f;

    [MenuItem("Tools/SiegeFront/Apply Modular Boss Sprites & Flash Shader")]
    public static void Apply() {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        Material flashMat = EnsureFlashMaterial();
        Sprite dropShadow = AssetDatabase.LoadAssetAtPath<Sprite>(DropShadowPath);

        BuildSlimeQueen(dropShadow, flashMat);
        BuildGoblinKing(dropShadow, flashMat);
        BuildNecromancer(dropShadow, flashMat);
        BuildBoneTitan(dropShadow, flashMat);

        // Apply multi-tint SpriteFlash material across all player/enemy troop prefabs
        ApplyFlashMatToFolder("Assets/Prefabs/Player", flashMat);
        ApplyFlashMatToFolder("Assets/Prefabs/Enemy", flashMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[SiegeFrontBossArtSetup] All 4 modular left-facing boss rigs and SpriteFlash material applied!");
    }

    public static void ApplyBatchmode() => Apply();

    public static Material EnsureFlashMaterial() {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(FlashShaderPath);
        if (shader == null) shader = Shader.Find("SiegeFront/SpriteFlash");
        if (shader == null) {
            Debug.LogError("[SiegeFrontBossArtSetup] Missing SiegeFront/SpriteFlash shader!");
            return null;
        }
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(FlashMatPath);
        if (mat == null) {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, FlashMatPath);
        } else if (mat.shader != shader) {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    private static void ApplyFlashMatToFolder(string folder, Material flashMat) {
        if (flashMat == null) return;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
        foreach (string g in guids) {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("/Boss/")) continue;
            var root = PrefabUtility.LoadPrefabContents(p);
            try {
                var hf = root.GetComponent<SpriteHitFlash>();
                if (hf != null) {
                    var so = new SerializedObject(hf);
                    so.FindProperty("flashMaterial").objectReferenceValue = flashMat;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true)) {
                        if (sr.name.Equals("Shadow", System.StringComparison.OrdinalIgnoreCase) ||
                            sr.transform.parent != null && sr.transform.parent.name.Contains("HealthBar")) continue;
                        sr.sharedMaterial = flashMat;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, p);
                }
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static Sprite ImportPart(string folder, string file, Vector2 pivot) {
        string path = $"{BossSpriteDir}{folder}/{file}";
        if (!File.Exists(path)) {
            Debug.LogError($"[SiegeFrontBossArtSetup] Missing boss part PNG: {path}");
            return null;
        }
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;

        var settings = new TextureImporterSettings();
        ti.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        ti.SetTextureSettings(settings);

        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = PPU;
        ti.filterMode = FilterMode.Bilinear;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Transform ResetBossVisualRoot(GameObject root, Sprite dropShadow, Vector2 shadowScale, float healthBarY, float healthBarWidth, Vector2 colSize, Vector2 colOffset, Material flashMat, out Transform shadowTr) {
        // Ensure root SortingGroup
        var sg = root.GetComponent<SortingGroup>();
        if (sg == null) sg = root.AddComponent<SortingGroup>();

        // Disable Animator controller so C# procedural animations fully drive modular parts!
        var anim = root.GetComponent<Animator>();
        if (anim != null) {
            anim.runtimeAnimatorController = null;
            anim.enabled = false;
        }

        // Remove any previous detached shadow at root
        Transform oldShadow = root.transform.Find("Shadow");
        if (oldShadow != null) Object.DestroyImmediate(oldShadow.gameObject);

        // Detached flat oval ground shadow (#1A261F @ 25% opacity) pinned to ground plane as sibling of VisualRoot!
        var shGo = new GameObject("Shadow", typeof(SpriteRenderer));
        shGo.transform.SetParent(root.transform, false);
        shGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        shGo.transform.localScale = new Vector3(shadowScale.x, shadowScale.y, 1f);
        var shSr = shGo.GetComponent<SpriteRenderer>();
        shSr.sprite = dropShadow;
        shSr.color = new Color32(0x1A, 0x26, 0x1F, 0x40); // #1A261F @ 25% opacity per §1
        shSr.sortingOrder = -2;
        shadowTr = shGo.transform;

        // VisualRoot (positive scale = natively facing LEFT!)
        Transform vr = root.transform.Find("VisualRoot");
        if (vr == null) {
            var vrGo = new GameObject("VisualRoot");
            vrGo.transform.SetParent(root.transform, false);
            vr = vrGo.transform;
        }
        vr.localPosition = Vector3.zero;
        vr.localRotation = Quaternion.identity;
        vr.localScale = Vector3.one;
        for (int i = vr.childCount - 1; i >= 0; i--) {
            Object.DestroyImmediate(vr.GetChild(i).gameObject);
        }

        // HealthBar above crown/horns
        Transform hb = root.transform.Find("WorldHealthBar");
        if (hb != null) {
            hb.localPosition = new Vector3(0f, healthBarY, 0f);
            Transform barBg = hb.Find("BarBg");
            Transform barFill = hb.Find("BarFill");
            if (barBg != null) barBg.localScale = new Vector3(healthBarWidth, 0.15f, 1f);
            if (barFill != null) barFill.localScale = new Vector3(healthBarWidth - 0.06f, 0.10f, 1f);
        }

        // Collider sized to silhouette
        var box = root.GetComponent<BoxCollider2D>();
        if (box != null) {
            box.size = colSize;
            box.offset = colOffset;
        }

        // Ensure SpriteHitFlash references shared flashMaterial
        var hf = root.GetComponent<SpriteHitFlash>();
        if (hf != null && flashMat != null) {
            var so = new SerializedObject(hf);
            so.FindProperty("flashMaterial").objectReferenceValue = flashMat;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        return vr;
    }

    private static Transform AddPart(Transform parent, string name, Sprite sprite, Vector2 localPos, float rotZ, int order, Material flashMat) {
        var go = new GameObject(name, typeof(SpriteRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = Vector3.one;
        var sr = go.GetComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.color = Color.white;
        if (flashMat != null) sr.sharedMaterial = flashMat;
        return go.transform;
    }

    private static void BuildSlimeQueen(Sprite shadow, Material flashMat) {
        string prefabPath = "Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab";
        var body = ImportPart("SlimeQueen", "Body_Main.png", new Vector2(0.50f, 0.05f));
        var face = ImportPart("SlimeQueen", "Face.png", new Vector2(0.50f, 0.50f));
        var crown = ImportPart("SlimeQueen", "Crown.png", new Vector2(0.50f, 0.10f));
        var cape = ImportPart("SlimeQueen", "Cape_Back.png", new Vector2(0.12f, 0.82f));
        var scepter = ImportPart("SlimeQueen", "Scepter_Hand.png", new Vector2(0.54f, 0.36f));

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try {
            Transform vr = ResetBossVisualRoot(root, shadow, new Vector2(1.45f, 0.56f), 2.18f, 1.95f, new Vector2(1.62f, 1.75f), new Vector2(0f, 0.88f), flashMat, out Transform shTr);
            var tCape = AddPart(vr, "Cape_Back", cape, new Vector2(0.62f, 1.16f), 0f, -1, flashMat);
            var tBody = AddPart(vr, "Body_Main", body, new Vector2(0f, 0f), 0f, 1, flashMat);
            var tFace = AddPart(vr, "Face", face, new Vector2(-0.10f, 0.72f), 0f, 2, flashMat);
            var tCrown = AddPart(vr, "Crown", crown, new Vector2(0.02f, 1.32f), -6f, 3, flashMat);
            var tScepter = AddPart(vr, "Scepter_Hand", scepter, new Vector2(-0.78f, 0.50f), -12f, 4, flashMat);

            var sq = root.GetComponent<SlimeQueen>();
            var so = new SerializedObject(sq);
            so.FindProperty("visualsTransform").objectReferenceValue = vr;
            so.FindProperty("shadowTransform").objectReferenceValue = shTr;
            so.FindProperty("bodyMain").objectReferenceValue = tBody;
            so.FindProperty("facePart").objectReferenceValue = tFace;
            so.FindProperty("crownPart").objectReferenceValue = tCrown;
            so.FindProperty("capeBack").objectReferenceValue = tCape;
            so.FindProperty("scepterHand").objectReferenceValue = tScepter;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.GetComponent<SpriteHitFlash>()?.CacheRenderers();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildGoblinKing(Sprite shadow, Material flashMat) {
        string prefabPath = "Assets/Prefabs/Enemy/Boss/GoblinKing.prefab";
        var cape = ImportPart("GoblinKing", "Cape_Back.png", new Vector2(0.12f, 0.84f));
        var torso = ImportPart("GoblinKing", "Body_Torso.png", new Vector2(0.50f, 0.05f));
        var head = ImportPart("GoblinKing", "Head_Crown.png", new Vector2(0.46f, 0.12f));
        var pFront = ImportPart("GoblinKing", "Pauldron_Front.png", new Vector2(0.50f, 0.50f));
        var pBack = ImportPart("GoblinKing", "Pauldron_Back.png", new Vector2(0.50f, 0.50f));
        var cleaver = ImportPart("GoblinKing", "Weapon_Cleaver.png", new Vector2(0.68f, 0.40f));
        var horn = ImportPart("GoblinKing", "Weapon_WarHorn.png", new Vector2(0.46f, 0.32f));
        var fFront = ImportPart("GoblinKing", "Foot_Front.png", new Vector2(0.50f, 0.78f));
        var fBack = ImportPart("GoblinKing", "Foot_Back.png", new Vector2(0.50f, 0.78f));

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try {
            Transform vr = ResetBossVisualRoot(root, shadow, new Vector2(1.38f, 0.54f), 2.28f, 1.95f, new Vector2(1.52f, 2.02f), new Vector2(0f, 1.01f), flashMat, out _);
            var tCape = AddPart(vr, "Cape_Back", cape, new Vector2(0.34f, 1.16f), 0f, -2, flashMat);
            var tFootBack = AddPart(vr, "Foot_Back", fBack, new Vector2(0.28f, 0.24f), 0f, -1, flashMat);
            var tFootFront = AddPart(vr, "Foot_Front", fFront, new Vector2(-0.26f, 0.24f), 0f, 0, flashMat);
            AddPart(vr, "Pauldron_Back", pBack, new Vector2(0.54f, 0.76f), 0f, 1, flashMat);
            var tHorn = AddPart(vr, "Weapon_WarHorn", horn, new Vector2(0.74f, 0.60f), 0f, 2, flashMat);
            var tTorso = AddPart(vr, "Body_Torso", torso, new Vector2(0f, 0.16f), 0f, 3, flashMat);
            AddPart(vr, "Pauldron_Front", pFront, new Vector2(-0.54f, 0.78f), 0f, 4, flashMat);
            var tHead = AddPart(vr, "Head_Crown", head, new Vector2(-0.02f, 0.84f), 0f, 5, flashMat);
            var tCleaver = AddPart(vr, "Weapon_Cleaver", cleaver, new Vector2(-0.68f, 0.48f), 6f, 6, flashMat);

            var gk = root.GetComponent<GoblinKing>();
            var so = new SerializedObject(gk);
            so.FindProperty("visualsTransform").objectReferenceValue = vr;
            so.FindProperty("bodyTorso").objectReferenceValue = tTorso;
            so.FindProperty("headCrown").objectReferenceValue = tHead;
            so.FindProperty("capeBack").objectReferenceValue = tCape;
            so.FindProperty("weaponCleaver").objectReferenceValue = tCleaver;
            so.FindProperty("weaponWarHorn").objectReferenceValue = tHorn;
            so.FindProperty("footFront").objectReferenceValue = tFootFront;
            so.FindProperty("footBack").objectReferenceValue = tFootBack;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.GetComponent<SpriteHitFlash>()?.CacheRenderers();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildNecromancer(Sprite shadow, Material flashMat) {
        string prefabPath = "Assets/Prefabs/Enemy/Boss/Necromancer.prefab";
        var cloak = ImportPart("Necromancer", "Cloak_Body.png", new Vector2(0.50f, 0.08f));
        var hoodBack = ImportPart("Necromancer", "Hood_Back.png", new Vector2(0.42f, 0.08f));
        var hoodFront = ImportPart("Necromancer", "Hood_Front.png", new Vector2(0.50f, 0.12f));
        var skull = ImportPart("Necromancer", "Skull_Head.png", new Vector2(0.50f, 0.15f));
        var mantle = ImportPart("Necromancer", "Mantle_Shoulders.png", new Vector2(0.50f, 0.40f));
        var staff = ImportPart("Necromancer", "Staff_Hand.png", new Vector2(0.51f, 0.39f));
        var orb = ImportPart("Necromancer", "Staff_Orb.png", new Vector2(0.50f, 0.50f));

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try {
            Transform vr = ResetBossVisualRoot(root, shadow, new Vector2(1.25f, 0.48f), 2.50f, 1.95f, new Vector2(1.42f, 2.25f), new Vector2(0f, 1.12f), flashMat, out _);
            vr.localPosition = new Vector3(0f, 0.22f, 0f); // Hovering cleanly above detached shadow!
            var tCloak = AddPart(vr, "Cloak_Body", cloak, new Vector2(0f, 0f), 0f, 1, flashMat);
            AddPart(vr, "Hood_Back", hoodBack, new Vector2(0.10f, 1.02f), 0f, 2, flashMat);
            AddPart(vr, "Mantle_Shoulders", mantle, new Vector2(-0.02f, 1.14f), 0f, 3, flashMat);
            AddPart(vr, "Skull_Head", skull, new Vector2(-0.06f, 1.18f), 0f, 4, flashMat);
            AddPart(vr, "Hood_Front", hoodFront, new Vector2(-0.06f, 1.14f), 0f, 5, flashMat);
            var tStaff = AddPart(vr, "Staff_Hand", staff, new Vector2(-0.62f, 0.72f), 0f, 6, flashMat);
            var tOrb = AddPart(vr, "Staff_Orb", orb, new Vector2(-0.64f, 1.52f), 0f, 7, flashMat);

            var nc = root.GetComponent<Necromancer>();
            var so = new SerializedObject(nc);
            so.FindProperty("visualsTransform").objectReferenceValue = vr;
            so.FindProperty("cloakBody").objectReferenceValue = tCloak;
            so.FindProperty("staffHand").objectReferenceValue = tStaff;
            so.FindProperty("staffOrb").objectReferenceValue = tOrb;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.GetComponent<SpriteHitFlash>()?.CacheRenderers();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildBoneTitan(Sprite shadow, Material flashMat) {
        string prefabPath = "Assets/Prefabs/Enemy/Boss/BoneTitan.prefab";
        var torso = ImportPart("BoneTitan", "Torso_Ribs.png", new Vector2(0.50f, 0.05f));
        var head = ImportPart("BoneTitan", "Head_Helm.png", new Vector2(0.49f, 0.12f));
        var pFront = ImportPart("BoneTitan", "Pauldron_Front.png", new Vector2(0.50f, 0.45f));
        var pBack = ImportPart("BoneTitan", "Pauldron_Back.png", new Vector2(0.50f, 0.45f));
        var fFront = ImportPart("BoneTitan", "Foot_Front.png", new Vector2(0.50f, 0.78f));
        var fBack = ImportPart("BoneTitan", "Foot_Back.png", new Vector2(0.50f, 0.78f));
        var handBack = ImportPart("BoneTitan", "Hand_Back.png", new Vector2(0.50f, 0.50f));
        var axe = ImportPart("BoneTitan", "Weapon_GiantAxe.png", new Vector2(0.63f, 0.34f));

        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try {
            Transform vr = ResetBossVisualRoot(root, shadow, new Vector2(1.75f, 0.65f), 2.95f, 2.30f, new Vector2(1.80f, 2.70f), new Vector2(0f, 1.35f), flashMat, out _);
            var tFootBack = AddPart(vr, "Foot_Back", fBack, new Vector2(0.34f, 0.36f), 0f, -1, flashMat);
            var tFootFront = AddPart(vr, "Foot_Front", fFront, new Vector2(-0.34f, 0.36f), 0f, 0, flashMat);
            AddPart(vr, "Pauldron_Back", pBack, new Vector2(0.68f, 1.22f), 0f, 1, flashMat);
            AddPart(vr, "Hand_Back", handBack, new Vector2(0.76f, 0.76f), 0f, 2, flashMat);
            var tTorso = AddPart(vr, "Torso_Ribs", torso, new Vector2(0f, 0.26f), 0f, 3, flashMat);
            AddPart(vr, "Pauldron_Front", pFront, new Vector2(-0.68f, 1.24f), 0f, 4, flashMat);
            var tHead = AddPart(vr, "Head_Helm", head, new Vector2(-0.02f, 1.44f), 0f, 5, flashMat);
            var tAxe = AddPart(vr, "Weapon_GiantAxe", axe, new Vector2(-0.86f, 0.84f), 8f, 6, flashMat);

            var bt = root.GetComponent<BoneTitan>();
            var so = new SerializedObject(bt);
            so.FindProperty("visualsTransform").objectReferenceValue = vr;
            so.FindProperty("torsoRibs").objectReferenceValue = tTorso;
            so.FindProperty("headHelm").objectReferenceValue = tHead;
            so.FindProperty("footFront").objectReferenceValue = tFootFront;
            so.FindProperty("footBack").objectReferenceValue = tFootBack;
            so.FindProperty("weaponGiantAxe").objectReferenceValue = tAxe;
            so.ApplyModifiedPropertiesWithoutUndo();

            root.GetComponent<SpriteHitFlash>()?.CacheRenderers();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        } finally {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
