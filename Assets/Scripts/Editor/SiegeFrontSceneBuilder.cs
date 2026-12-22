using System;
using System.Collections.Generic;
using System.Reflection;
using MyLib.Cameras;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class SiegeFrontSceneBuilder {
    public const string GameScenePath = "Assets/Scenes/GameScene.unity";

    [MenuItem("Tools/SiegeFront/Run Complete Project Setup (All Milestones)")]
    public static void RunCompleteSetup() {
        PlaceholderAudioGenerator.GenerateAllAudio();
        SiegeFrontAssetBuilder.BuildAllAssetsAndPrefabs();
        SiegeFrontWaveAuthoring.GenerateAll40Waves();
        BuildAndWireGameScene();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        AuditGameSceneReferences();
        Debug.Log("[SiegeFrontSceneBuilder] COMPLETE SETUP FINISHED CLEANLY!");
    }

    // Batchmode CLI entry point (-executeMethod SiegeFrontSceneBuilder.RunBatchSetup)
    public static void RunBatchSetup() {
        RunCompleteSetup();
    }

    /// <summary>
    /// Lightweight rebuild used after UI/layout changes: regenerates backdrop art, UI prefabs and the GameScene
    /// wiring without touching audio, animations or unit prefabs.
    /// CLI: -executeMethod SiegeFrontSceneBuilder.RunUIRefresh
    /// </summary>
    [MenuItem("Tools/SiegeFront/Rebuild UI & Scene Only")]
    public static void RunUIRefresh() {
        SiegeFrontEnvironmentArtBuilder.BuildAll();
        SiegeFrontAssetBuilder.MoveAndUpgradeUIPrefabs();
        AssetDatabase.SaveAssets();
        BuildAndWireGameScene();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        AuditGameSceneReferences();
        Debug.Log("[SiegeFrontSceneBuilder] UI REFRESH FINISHED CLEANLY!");
    }

    private static void BuildAndWireGameScene() {
        Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);

        // Load all 40 WaveData assets AFTER OpenScene so UnloadUnusedAssets cannot clear references before serialization
        var allWaves = new List<WaveData>(40);
        for (int w = 1; w <= 40; w++) {
            string wavePath = $"{SiegeFrontWaveAuthoring.WaveFolder}/Wave{w}.asset";
            var wd = AssetDatabase.LoadAssetAtPath<WaveData>(wavePath);
            if (wd == null) Debug.LogError($"[SiegeFrontSceneBuilder] Missing WaveData at {wavePath}");
            allWaves.Add(wd);
        }

        // Clean legacy orphaned root "HealthBar" if present
        var orphanHealthBar = FindRootObject(scene, "HealthBar");
        if (orphanHealthBar != null) UnityEngine.Object.DestroyImmediate(orphanHealthBar);

        // 1. Camera Setup (Frames both opposite-end bases cleanly across 4:3, 16:9, 20:9, and 21:9)
        Camera mainCam = Camera.main ?? UnityEngine.Object.FindAnyObjectByType<Camera>();
        CameraShake camShake = null;
        if (mainCam != null) {
            mainCam.orthographic = true;
            mainCam.orthographicSize = 5.37f;
            mainCam.transform.position = new Vector3(0f, 0f, -10f);
            camShake = SiegeFrontAssetBuilder.GetOrAdd<CameraShake>(mainCam.gameObject);
            var respCam = SiegeFrontAssetBuilder.GetOrAdd<ResponsiveCamera2D>(mainCam.gameObject);
            SiegeFrontAssetBuilder.SetSerializedFields(respCam,
                ("targetHalfWorldWidth", 9.55f),
                ("minOrthoSize", 4.10f),
                ("maxOrthoSize", 7.40f)
            );
        }

        // 2. Environment Caves, Backdrop & Spawn Points
        GameObject envRoot = EnsureRootObject(scene, "ENVIRONMENT");
        var straySpawnRoot = FindRootObject(scene, "SpawnPoints");
        if (straySpawnRoot != null) UnityEngine.Object.DestroyImmediate(straySpawnRoot);

        EnsureEnvironmentBackdrop(envRoot.transform);

        Transform spawnRoot = EnsureChildTransform(envRoot.transform, "SpawnPoints", Vector3.zero);
        Transform playerSpawn = EnsureChildTransform(spawnRoot, "PlayerSpawnPoint",
            new Vector3(-6.85f, BattlefieldBounds.DefaultLaneCenterY, 0f));
        Transform enemySpawn = EnsureChildTransform(spawnRoot, "EnemySpawnPoint",
            new Vector3(6.85f, BattlefieldBounds.DefaultLaneCenterY, 0f));

        Sprite slimeFort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/fortress_slime.png");
        Sprite goblinFort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/fortress_goblin.png");
        Sprite skullFort = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/fortress_skull.png");

        CaveBase playerCave = EnsureCaveSetup(
            envRoot.transform,
            "PlayerCave",
            Faction.Player,
            7,
            new Vector3(BattlefieldBounds.DefaultPlayerCaveX, BattlefieldBounds.DefaultLaneCenterY, 0f),
            Quaternion.identity,
            goblinFort,
            new Color(0.62f, 0.84f, 1.0f, 1f),
            900
        );
        CaveBase enemyCave = EnsureCaveSetup(
            envRoot.transform,
            "EnemyCave",
            Faction.Enemy,
            8,
            new Vector3(BattlefieldBounds.DefaultEnemyCaveX, BattlefieldBounds.DefaultLaneCenterY, 0f),
            Quaternion.Euler(0f, 180f, 0f),
            slimeFort,
            Color.white,
            500
        );

        // 3. Pools Setup
        GameObject poolsRoot = EnsureRootObject(scene, "POOLS");
        Transform playerPoolsGroup = EnsureChildTransform(poolsRoot.transform, "PlayerPools", Vector3.zero);
        Transform enemyPoolsGroup = EnsureChildTransform(poolsRoot.transform, "EnemyPools", Vector3.zero);

        var playerTroopDatas = LoadTroopDatas("Assets/ScriptableObjects/PlayerTroops", PlayerPreferredOrder());
        var enemyTroopDatas = LoadTroopDatas("Assets/ScriptableObjects/EnemyTroops", null);

        var playerMappings = EnsurePoolMappings(playerPoolsGroup, playerTroopDatas, true);
        var enemyMappings = EnsurePoolMappings(enemyPoolsGroup, enemyTroopDatas, false);

        // 4. Managers Setup
        GameObject managersRoot = EnsureRootObject(scene, "MANAGERS");

        var battleManager = EnsureManagerComponent<BattleManager>(managersRoot.transform, "BattleManager");
        var profileManager = EnsureManagerComponent<PlayerProfileManager>(managersRoot.transform, "PlayerProfileManager");
        var deploymentManager = EnsureManagerComponent<DeploymentManager>(managersRoot.transform, "DeploymentManager");
        var waveManager = EnsureManagerComponent<WaveManager>(managersRoot.transform, "WaveManager");
        var monetizationManager = EnsureManagerComponent<MonetizationManager>(managersRoot.transform, "MonetizationManager");
        var gameManager = EnsureManagerComponent<GameManager>(managersRoot.transform, "GameManager");
        var audioController = EnsureAudioController(managersRoot.transform);
        var vfxManager = EnsureManagerComponent<CombatVFXManager>(managersRoot.transform, "CombatVFXManager");
        var popupManager = EnsureManagerComponent<DamagePopupManager>(managersRoot.transform, "DamagePopupManager");
        var statsTracker = EnsureManagerComponent<BattleStatsTracker>(managersRoot.transform, "BattleStatsTracker");

        TMP_FontAsset defaultFont = SiegeFrontAssetBuilder.ResolveDefaultTMPFont();
        SiegeFrontAssetBuilder.SetSerializedFields(popupManager, ("fontAsset", defaultFont));
        SiegeFrontAssetBuilder.SetSerializedFields(vfxManager, ("cameraShake", camShake));

        // PlayerProfileManager database
        SetListProperty(profileManager, "allAvailableTroops", playerTroopDatas);

        // DeploymentManager
        WirePoolMappingsProperty(deploymentManager, "poolMappings", playerMappings);
        SiegeFrontAssetBuilder.SetSerializedFields(deploymentManager,
            ("battleManager", battleManager),
            ("profileManager", profileManager),
            ("spawnPoint", playerSpawn),
            ("targetLayer", (LayerMask)(1 << 8)),
            ("moveDirection", 1f),
            ("spawnXJitter", 0.14f),
            ("spawnYJitter", 0.28f),
            ("minLaneY", BattlefieldBounds.DefaultMinLaneY),
            ("maxLaneY", BattlefieldBounds.DefaultMaxLaneY)
        );

        // WaveManager
        SetListProperty(waveManager, "wavesList", allWaves);
        WirePoolMappingsProperty(waveManager, "poolMappings", enemyMappings);
        TroopData smallSlimeData = enemyTroopDatas.Find(t => t != null && t.TroopName == "slime");
        TroopData goblinRunnerData = enemyTroopDatas.Find(t => t != null && t.TroopName == "goblin");
        TroopData skeletonData = enemyTroopDatas.Find(t => t != null && t.TroopName == "skull");

        SiegeFrontAssetBuilder.SetSerializedFields(waveManager,
            ("enemySpawnPoint", enemySpawn),
            ("targetLayer", (LayerMask)(1 << 7)),
            ("moveDirection", -1f),
            ("playerCave", playerCave),
            ("enemyCave", enemyCave),
            ("slimeFortressSprite", slimeFort),
            ("goblinFortressSprite", goblinFort),
            ("skullFortressSprite", skullFort),
            ("spawnYJitter", 0.28f),
            ("minLaneY", BattlefieldBounds.DefaultMinLaneY),
            ("maxLaneY", BattlefieldBounds.DefaultMaxLaneY),
            ("smallSlimeData", smallSlimeData),
            ("goblinRunnerData", goblinRunnerData),
            ("skeletonData", skeletonData)
        );

        // GameManager
        SiegeFrontAssetBuilder.SetSerializedFields(gameManager,
            ("battleManager", battleManager),
            ("deploymentManager", deploymentManager),
            ("waveManager", waveManager),
            ("profileManager", profileManager),
            ("monetizationManager", monetizationManager)
        );

        // DebugController
        GameObject debugRoot = EnsureRootObject(scene, "DEBUG");
        Transform dbgChild = debugRoot.transform.Find("DebugController") ?? debugRoot.transform;
        var dbgCtrl = dbgChild.GetComponent<GameDebugController>() ?? UnityEngine.Object.FindAnyObjectByType<GameDebugController>();
        if (dbgCtrl != null) {
            SiegeFrontAssetBuilder.SetSerializedFields(dbgCtrl,
                ("waveManager", waveManager),
                ("gameManager", gameManager),
                ("profileManager", profileManager)
            );
        }

        // 5. Split UI Canvases (Static_Canvas & Dynamic_Canvas)
        BuildSplitUI(scene, defaultFont, gameManager, battleManager, profileManager, monetizationManager, audioController, playerCave, enemyCave,
            waveManager, statsTracker);

        EditorSceneManager.MarkSceneDirty(scene);
    }

    private static void EnsureEnvironmentBackdrop(Transform envParent) {
        Transform bgRoot = envParent.Find("Background");
        if (bgRoot == null) {
            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(envParent, false);
            bgRoot = bgGo.transform;
        }
        SiegeFrontAssetBuilder.ClearChildrenImmediate(bgRoot);

        Sprite bgColor = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/bg_color.png");
        Sprite bgRoad = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/bg_road_color.png");
        Sprite bgStone = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/bg_stone.png");
        Sprite bgWeed = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Layer Lab/2D Characters-CasualMonsters/PNG/Bg/bg_weed.png");
        Sprite whiteFallback = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontAssetBuilder.UIWhiteSpritePath);

        if (!SiegeFrontEnvironmentArtBuilder.AllAssetsExist()) {
            SiegeFrontEnvironmentArtBuilder.BuildAll();
        }
        Sprite skyGradient = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontEnvironmentArtBuilder.SkyGradientPath);
        Sprite mountainsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontEnvironmentArtBuilder.MountainsPath);
        Sprite hillsSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontEnvironmentArtBuilder.HillsPath);
        Sprite cloudSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontEnvironmentArtBuilder.CloudPath);

        // Oversized full-bleed field covering ultrawide (21:9) and taller 4:3 displays without void borders
        SpriteRenderer fieldRenderer = CreateBackdropLayer(bgRoot, "SkyAndField", bgColor != null ? bgColor : whiteFallback,
            bgColor != null ? Color.white : new Color(0.28f, 0.45f, 0.38f, 1f),
            new Vector3(0f, 0f, 0f), new Vector2(52f, 32f), -500);

        // Layered, chapter-tinted sky: base color + horizon glow + far mountains + drifting clouds + near hills
        SpriteRenderer skyBase = CreateBackdropLayer(bgRoot, "SkyBase", whiteFallback, Color.white,
            new Vector3(0f, 6.2f, 0f), new Vector2(52f, 11.2f), -499);
        SpriteRenderer skyGlow = CreateBackdropLayer(bgRoot, "SkyHorizonGlow", skyGradient, Color.white,
            new Vector3(0f, 3.1f, 0f), new Vector2(52f, 5.0f), -498);
        SpriteRenderer mountains = CreateBackdropLayer(bgRoot, "FarMountains", mountainsSprite, Color.white,
            new Vector3(0f, 2.05f, 0f), new Vector2(40f, 3.6f), -496);

        var cloudRenderers = new List<SpriteRenderer>(5);
        if (cloudSprite != null) {
            Vector3[] cloudSpots = {
                new Vector3(-10.5f, 4.35f, 1.15f), new Vector3(-4.2f, 3.65f, 0.80f), new Vector3(1.8f, 4.55f, 1.30f),
                new Vector3(7.4f, 3.85f, 0.95f), new Vector3(12.6f, 4.25f, 1.10f)
            };
            for (int i = 0; i < cloudSpots.Length; i++) {
                var cr = CreateBackdropLayer(bgRoot, $"Cloud_{i}", cloudSprite, Color.white,
                    new Vector3(cloudSpots[i].x, cloudSpots[i].y, 0f),
                    new Vector2(3.4f * cloudSpots[i].z, 1.7f * cloudSpots[i].z), -494);
                if (cr != null) cloudRenderers.Add(cr);
            }
        }

        SpriteRenderer hills = CreateBackdropLayer(bgRoot, "NearHills", hillsSprite, Color.white,
            new Vector3(0f, 0.72f, 0f), new Vector2(34f, 2.2f), -490);

        var theme = SiegeFrontAssetBuilder.GetOrAdd<BattlefieldThemeController>(bgRoot.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(theme,
            ("skyBase", skyBase),
            ("skyGlow", skyGlow),
            ("mountains", mountains),
            ("hills", hills),
            ("field", fieldRenderer)
        );
        SetObjectArray(theme, "clouds", cloudRenderers.ToArray());
        theme.ApplyImmediate(0);

        // Forecourt shadow framing behind battle lane
        CreateBackdropLayer(bgRoot, "RoadEdgeBorder", whiteFallback,
            new Color(0.18f, 0.14f, 0.12f, 0.55f),
            new Vector3(0f, BattlefieldBounds.DefaultLaneCenterY, 0f), new Vector2(52f, 2.68f), -460);

        CreateBackdropLayer(bgRoot, "BattleLaneRoad", bgRoad != null ? bgRoad : whiteFallback,
            bgRoad != null ? Color.white : new Color(0.48f, 0.40f, 0.32f, 1f),
            new Vector3(0f, BattlefieldBounds.DefaultLaneCenterY, 0f), new Vector2(52f, 2.35f), -450);

        CreateBackdropLayer(bgRoot, "RoadCenterPathHighlight", whiteFallback,
            new Color(1f, 0.95f, 0.85f, 0.12f),
            new Vector3(0f, BattlefieldBounds.DefaultLaneCenterY, 0f), new Vector2(52f, 1.05f), -440);

        if (bgStone != null) {
            float[] stoneXs = { -5.4f, -1.9f, 1.8f, 5.3f };
            for (int i = 0; i < stoneXs.Length; i++) {
                var sGo = new GameObject($"PropStone_{i}");
                sGo.transform.SetParent(bgRoot, false);
                sGo.transform.localPosition = new Vector3(stoneXs[i], i % 2 == 0 ? 0.34f : -2.55f, 0f);
                var sr = sGo.AddComponent<SpriteRenderer>();
                sr.sprite = bgStone;
                sr.sortingOrder = -400;
            }
        }

        if (bgWeed != null) {
            float[] weedXs = { -6.3f, -3.5f, 0.1f, 3.6f, 6.4f };
            for (int i = 0; i < weedXs.Length; i++) {
                var wGo = new GameObject($"PropWeed_{i}");
                wGo.transform.SetParent(bgRoot, false);
                wGo.transform.localPosition = new Vector3(weedXs[i], i % 2 == 0 ? 0.24f : -2.44f, 0f);
                var sr = wGo.AddComponent<SpriteRenderer>();
                sr.sprite = bgWeed;
                sr.sortingOrder = -390;
            }
        }
    }

    private static SpriteRenderer CreateBackdropLayer(Transform parent, string name, Sprite sprite, Color color, Vector3 pos, Vector2 targetWorldSize, int sortingOrder) {
        if (sprite == null) return null;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;

        Vector2 size = sprite.bounds.size;
        float sx = size.x > 0.01f ? targetWorldSize.x / size.x : targetWorldSize.x;
        float sy = size.y > 0.01f ? targetWorldSize.y / size.y : targetWorldSize.y;
        go.transform.localScale = new Vector3(sx, sy, 1f);
        return sr;
    }

    private static void SetObjectArray<T>(UnityEngine.Object target, string propertyName, T[] items) where T : UnityEngine.Object {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(propertyName);
        if (prop == null) {
            Debug.LogError($"[SiegeFrontSceneBuilder] Missing array property '{propertyName}' on '{target.name}'");
            return;
        }
        prop.ClearArray();
        prop.arraySize = items.Length;
        for (int i = 0; i < items.Length; i++) {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static string[] PlayerPreferredOrder() => new[] {
        "Man_Sword", "Man_Knife", "Man_Spear", "Man_Bow", "Man_StoneShield", "Man_Crossbow", "Man_StoneHammer"
    };

    private static List<TroopData> LoadTroopDatas(string folder, string[] preferredOrder) {
        var found = new List<TroopData>();
        string[] guids = AssetDatabase.FindAssets("t:TroopData", new[] { folder });
        foreach (string g in guids) {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("/Boss/")) continue;
            var td = AssetDatabase.LoadAssetAtPath<TroopData>(p);
            if (td != null) found.Add(td);
        }

        if (preferredOrder != null) {
            found.Sort((a, b) => {
                int ia = Array.IndexOf(preferredOrder, a.TroopName);
                int ib = Array.IndexOf(preferredOrder, b.TroopName);
                if (ia < 0) ia = 999;
                if (ib < 0) ib = 999;
                return ia.CompareTo(ib);
            });
        }
        return found;
    }

    private static List<TroopPoolMapping> EnsurePoolMappings(Transform poolsParent, List<TroopData> datas, bool isPlayer) {
        var mappings = new List<TroopPoolMapping>(datas.Count);
        foreach (var data in datas) {
            if (data == null || data.Prefab == null) continue;

            string poolName = data.TroopName + "_Pool";
            Transform existing = FindChildIgnoreCase(poolsParent, poolName);
            GameObject poolGo = existing != null ? existing.gameObject : new GameObject(poolName);
            if (existing == null) poolGo.transform.SetParent(poolsParent, false);

            var pool = SiegeFrontAssetBuilder.GetOrAdd<TroopPool>(poolGo);
            var brainPrefab = data.Prefab.GetComponent<TroopBrain>();
            int initialCount = isPlayer ? 12 : (data.TroopName is "goblin" or "skull" or "slime" ? 18 : 10);

            SiegeFrontAssetBuilder.SetSerializedFields(pool,
                ("prefab", brainPrefab),
                ("initialPoolSize", initialCount)
            );

            mappings.Add(new TroopPoolMapping { data = data, pool = pool });
        }
        return mappings;
    }

    private static Transform FindChildIgnoreCase(Transform parent, string name) {
        string normalizedTarget = name.Replace("_", string.Empty);
        for (int i = 0; i < parent.childCount; i++) {
            Transform c = parent.GetChild(i);
            if (string.Equals(c.name, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.name.Replace("_", string.Empty), normalizedTarget, StringComparison.OrdinalIgnoreCase)) {
                return c;
            }
        }
        return null;
    }

    private static CaveBase EnsureCaveSetup(Transform envParent, string name, Faction faction, int layer, Vector3 pos, Quaternion rot,
        Sprite sprite, Color tint, int defaultHp) {
        Transform t = envParent.Find(name);
        GameObject go = t != null ? t.gameObject : new GameObject(name);
        if (t == null) go.transform.SetParent(envParent, false);
        go.layer = layer;
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = Vector3.one;

        var oldHealth = go.GetComponent<MyLib.Combat.Health>();
        if (oldHealth != null) UnityEngine.Object.DestroyImmediate(oldHealth);

        var unitHealth = SiegeFrontAssetBuilder.GetOrAdd<UnitHealth>(go);
        SiegeFrontAssetBuilder.SetSerializedFields(unitHealth, ("maxHealth", defaultHp));

        var col = SiegeFrontAssetBuilder.GetOrAdd<BoxCollider2D>(go);
        col.offset = new Vector2(0f, 0.65f);
        col.size = new Vector2(1.70f, 2.80f);

        SpriteRenderer sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr == null) {
            var visGo = new GameObject("FortressVisual");
            visGo.layer = layer;
            visGo.transform.SetParent(go.transform, false);
            sr = visGo.AddComponent<SpriteRenderer>();
        }
        sr.gameObject.layer = layer;
        sr.transform.localPosition = new Vector3(0f, 1.35f, 0f);
        sr.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
        sr.sortingOrder = -5;
        if (sprite != null) sr.sprite = sprite;
        sr.color = tint;

        var hitFlash = SiegeFrontAssetBuilder.GetOrAdd<SpriteHitFlash>(go);
        hitFlash.SetBaseColor(tint);

        var cave = SiegeFrontAssetBuilder.GetOrAdd<CaveBase>(go);
        SiegeFrontAssetBuilder.SetSerializedFields(cave,
            ("<CaveFaction>k__BackingField", faction),
            ("healthComponent", unitHealth),
            ("caveCollider", col),
            ("caveRenderer", sr),
            ("hitFlash", hitFlash)
        );
        return cave;
    }

    private static GameAudioController EnsureAudioController(Transform parent) {
        var existing = UnityEngine.Object.FindAnyObjectByType<GameAudioController>();
        GameObject go = existing != null ? existing.gameObject : new GameObject("AudioController");
        if (existing == null) go.transform.SetParent(parent, false);

        var sources = go.GetComponents<AudioSource>();
        AudioSource bgm = sources.Length > 0 ? sources[0] : go.AddComponent<AudioSource>();
        AudioSource sfx = sources.Length > 1 ? sources[1] : go.AddComponent<AudioSource>();
        bgm.playOnAwake = false;
        bgm.loop = true;
        sfx.playOnAwake = false;
        sfx.loop = false;

        var ctrl = SiegeFrontAssetBuilder.GetOrAdd<GameAudioController>(go);
        const string audioBase = "Assets/_Assets/Audio/Placeholders/";
        SiegeFrontAssetBuilder.SetSerializedFields(ctrl,
            ("bgmSource", bgm),
            ("sfxSource", sfx),
            ("bgmBattleLoop", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "bgm_battle_loop.wav")),
            ("sfxUiClick", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_ui_click.wav")),
            ("sfxSpawnUnit", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_spawn_unit.wav")),
            ("sfxHitSlash", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_hit_slash.wav")),
            ("sfxHitBlunt", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_hit_blunt.wav")),
            ("sfxHitPierce", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_hit_pierce.wav")),
            ("sfxUnitDeath", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_unit_death.wav")),
            ("sfxBossSlam", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_boss_slam.wav")),
            ("sfxBossHorn", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_boss_horn.wav")),
            ("sfxBossSummon", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_boss_summon.wav")),
            ("sfxCaveExplosion", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_cave_explosion.wav")),
            ("sfxVictory", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_victory.wav")),
            ("sfxDefeat", AssetDatabase.LoadAssetAtPath<AudioClip>(audioBase + "sfx_defeat.wav"))
        );
        return ctrl;
    }

    private static void BuildSplitUI(
        Scene scene,
        TMP_FontAsset font,
        GameManager gameManager,
        BattleManager battleManager,
        PlayerProfileManager profileManager,
        MonetizationManager monetizationManager,
        GameAudioController audioController,
        CaveBase playerCave,
        CaveBase enemyCave,
        WaveManager waveManager,
        BattleStatsTracker statsTracker) {

        GameObject uiRoot = EnsureRootObject(scene, "UI");

        // Load rich medieval fantasy UI art sprites + tuned TMP typography materials
        Sprite panelObsidian = LoadUISprite(SiegeFrontUIArtBuilder.PanelObsidianPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite panelHud = LoadUISprite(SiegeFrontUIArtBuilder.PanelHudPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite panelCrimson = LoadUISprite(SiegeFrontUIArtBuilder.PanelCrimsonPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite headerRibbon = LoadUISprite(SiegeFrontUIArtBuilder.HeaderRibbonPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite cardFrame = LoadUISprite(SiegeFrontUIArtBuilder.CardFramePath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite portraitWell = LoadUISprite(SiegeFrontUIArtBuilder.PortraitWellPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);

        Sprite btnEmerald = LoadUISprite(SiegeFrontUIArtBuilder.BtnEmeraldPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite btnCobalt = LoadUISprite(SiegeFrontUIArtBuilder.BtnCobaltPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite btnGold = LoadUISprite(SiegeFrontUIArtBuilder.BtnGoldPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite btnCrimson = LoadUISprite(SiegeFrontUIArtBuilder.BtnCrimsonPath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite btnSlate = LoadUISprite(SiegeFrontUIArtBuilder.BtnSlatePath, SiegeFrontAssetBuilder.UIRoundedSpritePath);

        Sprite barFrame = LoadUISprite(SiegeFrontUIArtBuilder.BarFramePath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite barGloss = LoadUISprite(SiegeFrontUIArtBuilder.BarFillGlossPath, SiegeFrontAssetBuilder.UIWhiteSpritePath);
        Sprite pillSprite = LoadUISprite(SiegeFrontUIArtBuilder.PillBadgePath, SiegeFrontAssetBuilder.UIRoundedSpritePath);
        Sprite dividerGold = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.DividerGoldPath);
        Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontAssetBuilder.UIWhiteSpritePath);

        Sprite iconGold = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconGoldCoinPath);
        Sprite iconEnergy = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconEnergyBoltPath);
        Sprite iconSword = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconSwordCrestPath);
        Sprite iconSkull = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconSkullBossPath);
        Sprite iconCrown = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconCrownVictoryPath);
        Sprite iconShield = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconShieldCitadelPath);
        Sprite studioLogo = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/UI/BeerStudios_Mark.png");
        if (!SiegeFrontEnvironmentArtBuilder.AllAssetsExist()) SiegeFrontEnvironmentArtBuilder.BuildAll();
        Sprite iconStar = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontEnvironmentArtBuilder.IconStarPath);

        var (headingMat, labelMat) = SiegeFrontUIArtBuilder.EnsureTMPMaterials(font);

        TroopButton troopBtnPrefab = AssetDatabase.LoadAssetAtPath<TroopButton>(SiegeFrontAssetBuilder.TroopButtonPrefabPath);
        UpgradeShopCardUI cardPrefab = AssetDatabase.LoadAssetAtPath<UpgradeShopCardUI>(SiegeFrontAssetBuilder.UpgradeShopCardPrefabPath);

        Canvas staticCanvas = EnsureCanvas(uiRoot.transform, "Static_Canvas", 10);
        Canvas dynamicCanvas = EnsureCanvas(uiRoot.transform, "Dynamic_Canvas", 5);
        SiegeFrontAssetBuilder.ClearChildrenImmediate(staticCanvas.transform);
        SiegeFrontAssetBuilder.ClearChildrenImmediate(dynamicCanvas.transform);

        // --- 1. DYNAMIC CANVAS (Isolated Per-Frame Energy HUD) ---
        var dynSafe = CreateSafeArea(dynamicCanvas.transform);
        var energyPanel = CreatePanel("EnergyPanel", dynSafe.transform, panelHud, Color.white,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(204f, 108f), new Vector2(368f, 152f));

        CreateIcon("EnergyIcon", energyPanel.transform, iconEnergy,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -26f), new Vector2(28f, 28f));

        var energyLbl = SiegeFrontAssetBuilder.CreateTMP("EnergyLabel", energyPanel.transform, font, "ENERGY", 17f, TextAlignmentOptions.Left,
            new Color(0.55f, 0.88f, 1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -26f), new Vector2(140f, 28f));
        energyLbl.fontStyle = FontStyles.Bold;
        if (labelMat != null) energyLbl.fontSharedMaterial = labelMat;

        var eValTmp = SiegeFrontAssetBuilder.CreateTMP("EnergyText", energyPanel.transform, font, "25 / 100", 21f, TextAlignmentOptions.Right,
            Color.white, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-94f, -26f), new Vector2(146f, 28f));
        eValTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) eValTmp.fontSharedMaterial = headingMat;

        var barBgGo = SiegeFrontAssetBuilder.CreateUIElement("FillBg", energyPanel.transform,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 10f), new Vector2(-34f, 26f));
        var barBgImg = barBgGo.AddComponent<Image>();
        barBgImg.sprite = barFrame;
        barBgImg.type = Image.Type.Sliced;
        barBgImg.color = Color.white;
        barBgImg.raycastTarget = false;

        var fillGo = SiegeFrontAssetBuilder.CreateUIElement("FillBar", barBgGo.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-6f, -6f));
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = barGloss;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.color = new Color(0.16f, 0.74f, 1f, 1f);
        fillImg.raycastTarget = false;

        var (boostBtn, boostLbl, boostJuice) = CreateStyledButton("EnergyBoostAdBtn", energyPanel.transform, btnGold, font, headingMat,
            "+30 ENERGY (AD)", 16f, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(332f, 44f));

        var energyUI = SiegeFrontAssetBuilder.GetOrAdd<EnergyUI>(dynamicCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(energyUI,
            ("containerObject", energyPanel),
            ("fillBar", fillImg),
            ("energyText", eValTmp),
            ("battleManager", battleManager),
            ("gameManager", gameManager),
            ("energyBoostButton", boostBtn),
            ("energyBoostJuice", boostJuice),
            ("energyBoostLabel", boostLbl),
            ("monetizationManager", monetizationManager)
        );

        // --- 2. STATIC CANVAS (Safe Container + Low-Frequency Panels) ---
        var scrimGo = CreatePanel("ModalScrim", staticCanvas.transform, white, new Color(0.02f, 0.03f, 0.07f, 0f),
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
        var modalScrim = scrimGo.AddComponent<ModalScrim>();
        var staticSafe = CreateSafeArea(staticCanvas.transform);

        // 2a. DeploymentMenu (Clash Royale style bottom-right troop deck dock)
        var deployPanel = CreatePanel("DeploymentMenu", staticSafe.transform, panelHud, Color.white,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(194f, 118f), new Vector2(-426f, 186f));
        var deployHlg = deployPanel.AddComponent<HorizontalLayoutGroup>();
        deployHlg.padding = new RectOffset(12, 12, 10, 10);
        deployHlg.spacing = 8f;
        deployHlg.childAlignment = TextAnchor.MiddleLeft;
        deployHlg.childControlWidth = false;
        deployHlg.childControlHeight = false;
        deployHlg.childForceExpandWidth = false;
        deployHlg.childForceExpandHeight = false;

        var deployUI = SiegeFrontAssetBuilder.GetOrAdd<DeploymentUI>(staticCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(deployUI,
            ("troopButtonPrefab", troopBtnPrefab),
            ("horizontalLayoutGroup", deployPanel.transform),
            ("playerProfileManager", profileManager),
            ("battleManager", battleManager),
            ("gameManager", gameManager),
            ("menuContainer", deployPanel)
        );

        // 2b. Battle HUD Top Bar & Dedicated Boss Bars
        var battleHudGo = SiegeFrontAssetBuilder.CreateUIElement("BattleHUD", staticSafe.transform,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // Top-Left: Player Citadel HP
        var pBox = CreatePanel("PlayerHpPanel", battleHudGo.transform, panelHud, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(204f, -54f), new Vector2(368f, 80f));
        CreateIcon("ShieldIcon", pBox.transform, iconShield,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(26f, 26f));
        var pLabel = SiegeFrontAssetBuilder.CreateTMP("Label", pBox.transform, font, "YOUR CITADEL", 15f, TextAlignmentOptions.Left,
            new Color(0.54f, 0.88f, 1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -22f), new Vector2(160f, 24f));
        pLabel.fontStyle = FontStyles.Bold;
        if (labelMat != null) pLabel.fontSharedMaterial = labelMat;
        var pHpText = SiegeFrontAssetBuilder.CreateTMP("Value", pBox.transform, font, "900 / 900", 16f, TextAlignmentOptions.Right,
            Color.white, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -22f), new Vector2(140f, 24f));
        pHpText.fontStyle = FontStyles.Bold;
        if (labelMat != null) pHpText.fontSharedMaterial = labelMat;
        var (pBarFill, pSmoothBar) = CreateSmoothHealthBarGraphic(pBox.transform, barFrame, barGloss,
            new Color(0.22f, 0.84f, 0.44f, 1f), new Vector2(0f, 22f), new Vector2(-32f, 22f));

        // Top-Right: Enemy Stronghold HP (automatically yields to Dedicated Boss Banner during boss battle)
        var eBox = CreatePanel("EnemyHpPanel", battleHudGo.transform, panelCrimson, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-204f, -54f), new Vector2(368f, 80f));
        CreateIcon("EnemySkullIcon", eBox.transform, iconSkull,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -22f), new Vector2(24f, 24f));
        var eLabel = SiegeFrontAssetBuilder.CreateTMP("Label", eBox.transform, font, "ENEMY STRONGHOLD", 14f, TextAlignmentOptions.Left,
            new Color(1f, 0.62f, 0.62f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(132f, -22f), new Vector2(174f, 24f));
        eLabel.fontStyle = FontStyles.Bold;
        if (labelMat != null) eLabel.fontSharedMaterial = labelMat;
        var eHpText = SiegeFrontAssetBuilder.CreateTMP("Value", eBox.transform, font, "500 / 500", 16f, TextAlignmentOptions.Right,
            Color.white, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -22f), new Vector2(138f, 24f));
        eHpText.fontStyle = FontStyles.Bold;
        if (labelMat != null) eHpText.fontSharedMaterial = labelMat;
        var (eBarFill, eSmoothBar) = CreateSmoothHealthBarGraphic(eBox.transform, barFrame, barGloss,
            new Color(0.92f, 0.24f, 0.30f, 1f), new Vector2(0f, 22f), new Vector2(-32f, 22f));

        // Top-Center: Wave + Gold + Controls
        var centerBox = CreatePanel("WaveControlsPanel", battleHudGo.transform, panelHud, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(560f, 80f));
        var waveTitleTmp = SiegeFrontAssetBuilder.CreateTMP("WaveTitle", centerBox.transform, font, "WAVE 1 / 40", 20f, TextAlignmentOptions.Left,
            new Color(0.98f, 0.95f, 0.88f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(114f, 13f), new Vector2(190f, 28f));
        waveTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) waveTitleTmp.fontSharedMaterial = headingMat;

        CreateIcon("HudGoldIcon", centerBox.transform, iconGold,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, -15f), new Vector2(22f, 22f));
        var hudGoldTmp = SiegeFrontAssetBuilder.CreateTMP("GoldText", centerBox.transform, font, "60 G", 17f, TextAlignmentOptions.Left,
            new Color(1f, 0.84f, 0.28f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(126f, -15f), new Vector2(158f, 26f));
        hudGoldTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) hudGoldTmp.fontSharedMaterial = labelMat;
        var hudGoldCounter = hudGoldTmp.gameObject.AddComponent<AnimatedCounterTMP>();

        var (speedBtn, speedLbl, _) = CreateStyledButton("SpeedBtn", centerBox.transform, btnCobalt, font, headingMat, "1x", 17f,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-232f, 0f), new Vector2(78f, 50f));
        var (hudMuteBtn, hudMuteLbl, _) = CreateStyledButton("MuteBtn", centerBox.transform, btnSlate, font, labelMat, "SFX ON", 14f,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-140f, 0f), new Vector2(92f, 50f));
        var (pauseBtn, _, _) = CreateStyledButton("PauseBtn", centerBox.transform, btnCrimson, font, headingMat, "II", 20f,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-50f, 0f), new Vector2(70f, 50f));

        // Wave progress strip: fills as enemies fall, with a live "FOES LEFT" counter
        var progressStrip = CreatePanel("WaveProgressStrip", battleHudGo.transform, barFrame, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(420f, 30f), false);
        var progressFillGo = SiegeFrontAssetBuilder.CreateUIElement("ProgressFill", progressStrip.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-6f, -6f));
        var progressFillImg = progressFillGo.AddComponent<Image>();
        progressFillImg.sprite = barGloss;
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;
        progressFillImg.fillOrigin = 0;
        progressFillImg.fillAmount = 0f;
        progressFillImg.color = new Color(0.98f, 0.62f, 0.22f, 1f);
        progressFillImg.raycastTarget = false;
        var foesLeftTmp = SiegeFrontAssetBuilder.CreateTMP("FoesLeftText", progressStrip.transform, font, "FOES LEFT  5", 15f, TextAlignmentOptions.Center,
            Color.white, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero);
        foesLeftTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) foesLeftTmp.fontSharedMaterial = labelMat;

        // Dedicated Top-Center Boss Health Banner (appears on BossSpawnedEvent)
        var bossBannerGo = CreatePanel("BossHpBanner", battleHudGo.transform, panelCrimson, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(680f, 76f));
        var bossAnim = bossBannerGo.AddComponent<UIPanelAnimator>();
        SiegeFrontAssetBuilder.SetSerializedFields(bossAnim,
            ("style", (int)UIPanelAnimator.EntranceStyle.SlideDown),
            ("duration", 0.25f)
        );
        CreateIcon("BossBadgeIcon", bossBannerGo.transform, iconSkull,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -24f), new Vector2(34f, 34f));
        var bossNameTmp = SiegeFrontAssetBuilder.CreateTMP("BossName", bossBannerGo.transform, font, "BOSS • SLIME QUEEN", 20f, TextAlignmentOptions.Left,
            new Color(1f, 0.84f, 0.34f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(246f, -24f), new Vector2(370f, 28f));
        bossNameTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) bossNameTmp.fontSharedMaterial = headingMat;

        var bossHpTmp = SiegeFrontAssetBuilder.CreateTMP("BossHpText", bossBannerGo.transform, font, "1500 / 1500", 19f, TextAlignmentOptions.Right,
            Color.white, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-132f, -24f), new Vector2(220f, 28f));
        bossHpTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) bossHpTmp.fontSharedMaterial = labelMat;
        var (_, bossSmoothBar) = CreateSmoothHealthBarGraphic(bossBannerGo.transform, barFrame, barGloss,
            new Color(0.95f, 0.18f, 0.26f, 1f), new Vector2(0f, 22f), new Vector2(-42f, 24f));

        // Dramatic Boss Intro Sweep Banner (non-blocking)
        var bossIntroGo = CreatePanel("BossIntroBanner", battleHudGo.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -274f), new Vector2(740f, 84f), false);
        var bossIntroAnim = bossIntroGo.AddComponent<UIPanelAnimator>();
        SiegeFrontAssetBuilder.SetSerializedFields(bossIntroAnim,
            ("style", (int)UIPanelAnimator.EntranceStyle.PopScale),
            ("duration", 0.24f)
        );
        CreateIcon("IntroSkullL", bossIntroGo.transform, iconSkull,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(44f, 44f));
        CreateIcon("IntroSkullR", bossIntroGo.transform, iconSkull,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-54f, 0f), new Vector2(44f, 44f));
        var bossIntroTmp = SiegeFrontAssetBuilder.CreateTMP("BossIntroName", bossIntroGo.transform, font, "SLIME QUEEN APPROACHES!", 28f, TextAlignmentOptions.Center,
            new Color(1f, 0.86f, 0.30f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-120f, -10f));
        bossIntroTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) bossIntroTmp.fontSharedMaterial = headingMat;

        // Wave Start Toast Alert Banner
        var alertGo = CreatePanel("AlertBanner", battleHudGo.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(520f, 52f), false);
        var alertAnim = alertGo.AddComponent<UIPanelAnimator>();
        SiegeFrontAssetBuilder.SetSerializedFields(alertAnim, ("style", (int)UIPanelAnimator.EntranceStyle.SlideDown));
        var alertTmp = SiegeFrontAssetBuilder.CreateTMP("AlertText", alertGo.transform, font, "WAVE 1", 21f, TextAlignmentOptions.Center,
            new Color(1f, 0.86f, 0.32f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, -6f));
        alertTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) alertTmp.fontSharedMaterial = headingMat;

        var battleHud = SiegeFrontAssetBuilder.GetOrAdd<BattleHUDUI>(staticCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(battleHud,
            ("hudContainer", battleHudGo),
            ("gameManager", gameManager),
            ("profileManager", profileManager),
            ("audioController", audioController),
            ("playerCave", playerCave),
            ("enemyCave", enemyCave),
            ("waveManager", waveManager),
            ("waveProgressFill", progressFillImg),
            ("enemiesLeftText", foesLeftTmp),
            ("playerCaveFill", pBarFill),
            ("playerCaveSmoothBar", pSmoothBar),
            ("playerCaveHpText", pHpText),
            ("enemyTargetPanel", eBox),
            ("enemyTargetFill", eBarFill),
            ("enemyTargetSmoothBar", eSmoothBar),
            ("enemyTargetLabel", eLabel),
            ("enemyTargetHpText", eHpText),
            ("bossHpBannerObject", bossBannerGo),
            ("bossHpSmoothBar", bossSmoothBar),
            ("bossNameText", bossNameTmp),
            ("bossHpText", bossHpTmp),
            ("bossIntroBannerObject", bossIntroGo),
            ("bossIntroNameText", bossIntroTmp),
            ("waveTitleText", waveTitleTmp),
            ("goldText", hudGoldTmp),
            ("goldCounter", hudGoldCounter),
            ("pauseButton", pauseBtn),
            ("speedButton", speedBtn),
            ("speedButtonLabel", speedLbl),
            ("muteButton", hudMuteBtn),
            ("muteButtonLabel", hudMuteLbl),
            ("alertBannerObject", alertGo),
            ("alertBannerText", alertTmp)
        );

        // 2c. MainMenu Panel (Medieval Obsidian Crest Modal + Wave Selector + Studio Signature)
        var menuPanel = CreatePanel("MainMenuPanel", staticSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(960f, 796f));
        menuPanel.AddComponent<UIPanelAnimator>();

        // Top Gold Pill
        var goldPill = CreatePanel("GoldTreasuryPill", menuPanel.transform, cardFrame, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(158f, -48f), new Vector2(246f, 52f), false);
        CreateIcon("MenuGoldCoin", goldPill.transform, iconGold,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(30f, 30f));
        var menuGoldTmp = SiegeFrontAssetBuilder.CreateTMP("MenuGold", goldPill.transform, font, "60 GOLD", 22f, TextAlignmentOptions.Left,
            new Color(1f, 0.84f, 0.30f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-64f, 34f));
        menuGoldTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) menuGoldTmp.fontSharedMaterial = headingMat;
        var menuGoldCounter = menuGoldTmp.gameObject.AddComponent<AnimatedCounterTMP>();

        // Top Progress Pill
        var progPill = CreatePanel("CampaignProgressPill", menuPanel.transform, cardFrame, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-180f, -48f), new Vector2(290f, 56f), false);
        CreateIcon("MenuCrown", progPill.transform, iconCrown,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 6f), new Vector2(26f, 26f));
        var menuProgTmp = SiegeFrontAssetBuilder.CreateTMP("MenuProgress", progPill.transform, font, "Cleared: 0 / 40", 18f, TextAlignmentOptions.Left,
            new Color(0.84f, 0.92f, 1f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -20f), new Vector2(-60f, 24f));
        menuProgTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) menuProgTmp.fontSharedMaterial = labelMat;
        var campBg = SiegeFrontAssetBuilder.CreateUIElement("CampBarBg", progPill.transform,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 12f), new Vector2(-28f, 10f));
        var campBgImg = campBg.AddComponent<Image>();
        campBgImg.sprite = barFrame;
        campBgImg.type = Image.Type.Sliced;
        campBgImg.raycastTarget = false;
        var campFillGo = SiegeFrontAssetBuilder.CreateUIElement("CampBarFill", campBg.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-3f, -3f));
        var campFillImg = campFillGo.AddComponent<Image>();
        campFillImg.sprite = barGloss;
        campFillImg.type = Image.Type.Filled;
        campFillImg.fillMethod = Image.FillMethod.Horizontal;
        campFillImg.fillOrigin = 0;
        campFillImg.color = new Color(0.26f, 0.86f, 0.48f, 1f);
        campFillImg.raycastTarget = false;

        // Top-Center Star Collection Pill
        var starPill = CreatePanel("StarCollectionPill", menuPanel.transform, cardFrame, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(214f, 52f), false);
        CreateIcon("MenuStarIcon", starPill.transform, iconStar,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 1f), new Vector2(30f, 30f));
        TintLastIcon(starPill.transform, "MenuStarIcon", new Color(1f, 0.83f, 0.25f, 1f));
        var totalStarsTmp = SiegeFrontAssetBuilder.CreateTMP("TotalStars", starPill.transform, font, "0 / 120", 21f, TextAlignmentOptions.Left,
            new Color(1f, 0.90f, 0.55f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-64f, 34f));
        totalStarsTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) totalStarsTmp.fontSharedMaterial = headingMat;

        // Hero Game Title Crest Banner ("SIEGE FRONT")
        var titleRibbon = CreatePanel("GameTitleBanner", menuPanel.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -134f), new Vector2(720f, 104f), false);
        CreateIcon("TitleCrestL", titleRibbon.transform, iconSword,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(62f, 62f));
        CreateIcon("TitleCrestR", titleRibbon.transform, iconSword,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-58f, 0f), new Vector2(62f, 62f));

        var titleTmp = SiegeFrontAssetBuilder.CreateTMP("GameTitle", titleRibbon.transform, font, "SIEGE FRONT", 48f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(540f, 62f));
        titleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) titleTmp.fontSharedMaterial = headingMat;

        var subtitleTmp = SiegeFrontAssetBuilder.CreateTMP("GameSubtitle", titleRibbon.transform, font, "MEDIEVAL CITADEL STRATEGY", 15f, TextAlignmentOptions.Center,
            new Color(0.72f, 0.84f, 0.98f, 1f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(460f, 22f));
        subtitleTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) subtitleTmp.fontSharedMaterial = labelMat;

        // Filigree Divider
        if (dividerGold != null) {
            var divGo = SiegeFrontAssetBuilder.CreateUIElement("Divider", menuPanel.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(660f, 12f));
            var divImg = divGo.AddComponent<Image>();
            divImg.sprite = dividerGold;
            divImg.type = Image.Type.Sliced;
            divImg.raycastTarget = false;
        }

        // Center Wave Arena Selector Card
        var waveCard = CreatePanel("WaveSelectorCard", menuPanel.transform, cardFrame, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(640f, 176f), false);

        var chapterTmp = SiegeFrontAssetBuilder.CreateTMP("ChapterLabel", waveCard.transform, font, "CHAPTER I • SLIME MIRE", 19f, TextAlignmentOptions.Center,
            new Color(0.52f, 0.88f, 1f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(480f, 30f));
        chapterTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) chapterTmp.fontSharedMaterial = labelMat;

        var bossWaveBadge = CreatePanel("BossWaveBadge", waveCard.transform, pillSprite, new Color(0.86f, 0.20f, 0.24f, 1f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-92f, -2f), new Vector2(170f, 28f), false);
        var bossBadgeTxt = SiegeFrontAssetBuilder.CreateTMP("Label", bossWaveBadge.transform, font, "BOSS ENCOUNTER", 14f, TextAlignmentOptions.Center,
            Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bossBadgeTxt.fontStyle = FontStyles.Bold;
        bossWaveBadge.SetActive(false);

        var waveSelTmp = SiegeFrontAssetBuilder.CreateTMP("SelectedWaveText", waveCard.transform, font, "WAVE 1", 34f, TextAlignmentOptions.Center,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), new Vector2(390f, 48f));
        waveSelTmp.fontStyle = FontStyles.Bold;

        var waveStarImgs = new Image[3];
        for (int i = 0; i < 3; i++) {
            float size = i == 1 ? 38f : 32f;
            var starGo = SiegeFrontAssetBuilder.CreateUIElement($"WaveStar_{i}", waveCard.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 42f, i == 1 ? -40f : -44f), new Vector2(size, size));
            var starImg = starGo.AddComponent<Image>();
            starImg.sprite = iconStar;
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;
            starImg.color = new Color(0.22f, 0.26f, 0.36f, 0.9f);
            waveStarImgs[i] = starImg;
        }
        if (headingMat != null) waveSelTmp.fontSharedMaterial = headingMat;

        var (prevBtn, _, _) = CreateStyledButton("PrevWaveBtn", waveCard.transform, btnSlate, font, headingMat, "<", 30f,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(72f, 66f));
        var (nextBtn, _, _) = CreateStyledButton("NextWaveBtn", waveCard.transform, btnSlate, font, headingMat, ">", 30f,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-58f, 0f), new Vector2(72f, 66f));

        // Scout report: enemy armor breakdown + recommended damage type for the selected wave
        var scoutTmp = SiegeFrontAssetBuilder.CreateTMP("ScoutReport", menuPanel.transform, font, "SCOUTS: 5 foes", 17f, TextAlignmentOptions.Center,
            new Color(0.92f, 0.94f, 0.98f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -416f), new Vector2(780f, 52f));
        if (labelMat != null) scoutTmp.fontSharedMaterial = labelMat;

        // Primary & Secondary CTAs
        var (battleBtn, battleBtnLbl, _) = CreateStyledButton("BattleBtn", menuPanel.transform, btnEmerald, font, headingMat, "BATTLE WAVE 1", 26f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -486f), new Vector2(460f, 80f));
        var battleBtnImg = battleBtn.GetComponent<Image>();

        var (shopBtn, _, _) = CreateStyledButton("ArmoryShopBtn", menuPanel.transform, btnCobalt, font, headingMat, "ARMORY & UPGRADES", 22f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -568f), new Vector2(460f, 64f));

        var (menuSoundBtn, menuSoundLbl, _) = CreateStyledButton("MenuSoundBtn", menuPanel.transform, btnSlate, font, labelMat, "SOUND: ON", 17f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-327f, -644f), new Vector2(200f, 56f));
        var (howToPlayBtn, _, _) = CreateStyledButton("HowToPlayBtn", menuPanel.transform, btnCobalt, font, labelMat, "HOW TO PLAY", 17f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-109f, -644f), new Vector2(200f, 56f));
        var (removeAdsBtn, removeAdsLbl, _) = CreateStyledButton("RemoveAdsBtn", menuPanel.transform, btnGold, font, labelMat, "REMOVE ADS ($0.99)", 16f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(109f, -644f), new Vector2(200f, 56f));
        var (menuQuitBtn, _, _) = CreateStyledButton("MenuQuitBtn", menuPanel.transform, btnCrimson, font, headingMat, "QUIT", 18f,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(327f, -644f), new Vector2(200f, 56f));

        var noticeTmp = SiegeFrontAssetBuilder.CreateTMP("StatusNotice", menuPanel.transform, font, "", 17f, TextAlignmentOptions.Center,
            new Color(0.56f, 1f, 0.66f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -696f), new Vector2(740f, 26f));
        if (labelMat != null) noticeTmp.fontSharedMaterial = labelMat;

        // Compact Framed Studio Crest Signature at bottom of MainMenu
        var studioBadge = CreatePanel("StudioBadge", menuPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(310f, 58f), false);
        if (studioLogo != null) {
            var logoGo = SiegeFrontAssetBuilder.CreateUIElement("Logo", studioBadge.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(68f, 52f));
            var logoImg = logoGo.AddComponent<Image>();
            logoImg.sprite = studioLogo;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
        }
        var studioTxt = SiegeFrontAssetBuilder.CreateTMP("StudioText", studioBadge.transform, font, "PRESENTED BY BEER STUDIOS", 13f, TextAlignmentOptions.Center,
            new Color(0.76f, 0.80f, 0.90f, 1f), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(32f, 0f), new Vector2(-84f, 0f));
        studioTxt.fontStyle = FontStyles.Bold;

        var mainMenuUI = SiegeFrontAssetBuilder.GetOrAdd<MainMenuUI>(staticCanvas.gameObject);

        // 2d. Upgrade Shop Panel
        var shopPanel = CreatePanel("UpgradeShopPanel", staticSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 26f), new Vector2(960f, 776f));
        shopPanel.AddComponent<UIPanelAnimator>();

        var shopHeader = CreatePanel("ShopHeader", shopPanel.transform, headerRibbon, Color.white,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(276f, -54f), new Vector2(490f, 62f), false);
        var shopTitleTmp = SiegeFrontAssetBuilder.CreateTMP("ShopTitle", shopHeader.transform, font, "ARMORY & UPGRADES", 26f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24f, -8f));
        shopTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) shopTitleTmp.fontSharedMaterial = headingMat;

        var shopGoldPill = CreatePanel("ShopGoldPill", shopPanel.transform, cardFrame, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-264f, -54f), new Vector2(214f, 52f), false);
        CreateIcon("ShopGoldIcon", shopGoldPill.transform, iconGold,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(26f, 26f));
        var shopGoldTmp = SiegeFrontAssetBuilder.CreateTMP("ShopGold", shopGoldPill.transform, font, "60 G", 21f, TextAlignmentOptions.Left,
            new Color(1f, 0.85f, 0.30f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, 0f), new Vector2(-58f, 34f));
        shopGoldTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) shopGoldTmp.fontSharedMaterial = headingMat;
        var shopGoldCounter = shopGoldTmp.gameObject.AddComponent<AnimatedCounterTMP>();

        var (shopCloseBtn, _, _) = CreateStyledButton("CloseShopBtn", shopPanel.transform, btnCrimson, font, headingMat, "BACK", 19f,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-84f, -54f), new Vector2(118f, 54f));

        var scrollFrame = CreatePanel("ScrollFrame", shopPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -34f), new Vector2(902f, 636f), false);
        var scrollGo = SiegeFrontAssetBuilder.CreateUIElement("ScrollView", scrollFrame.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-14f, -14f));
        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        var viewportGo = SiegeFrontAssetBuilder.CreateUIElement("Viewport", scrollGo.transform,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        viewportGo.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0.01f);
        viewportGo.AddComponent<Mask>().showMaskGraphic = false;

        var contentGo = SiegeFrontAssetBuilder.CreateUIElement("Content", viewportGo.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(860f, 920f));
        contentGo.GetComponent<RectTransform>().pivot = new Vector2(0.5f, 1f);
        var contentVlg = contentGo.AddComponent<VerticalLayoutGroup>();
        contentVlg.spacing = 10f;
        contentVlg.padding = new RectOffset(8, 8, 8, 8);
        contentVlg.childAlignment = TextAnchor.UpperCenter;
        contentVlg.childControlWidth = false;
        contentVlg.childControlHeight = false;
        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect.viewport = viewportGo.GetComponent<RectTransform>();
        scrollRect.content = contentGo.GetComponent<RectTransform>();

        var upgradeShopUI = SiegeFrontAssetBuilder.GetOrAdd<UpgradeShopUI>(staticCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(upgradeShopUI,
            ("shopPanel", shopPanel),
            ("profileManager", profileManager),
            ("cardsContainer", contentGo.transform),
            ("cardPrefab", cardPrefab),
            ("goldText", shopGoldTmp),
            ("goldCounter", shopGoldCounter),
            ("closeButton", shopCloseBtn)
        );
        shopPanel.SetActive(false);

        // 2d-2. Field Manual (How To Play) panel
        var howPanel = CreatePanel("HowToPlayPanel", staticSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(980f, 700f));
        howPanel.AddComponent<UIPanelAnimator>();
        var howHeader = CreatePanel("HowToPlayHeader", howPanel.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(500f, 68f), false);
        CreateIcon("HowCrestL", howHeader.transform, iconSword,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(42f, 0f), new Vector2(40f, 40f));
        CreateIcon("HowCrestR", howHeader.transform, iconSword,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-42f, 0f), new Vector2(40f, 40f));
        var howTitle = SiegeFrontAssetBuilder.CreateTMP("HowToPlayTitle", howHeader.transform, font, "FIELD MANUAL", 30f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-110f, -6f));
        howTitle.fontStyle = FontStyles.Bold;
        if (headingMat != null) howTitle.fontSharedMaterial = headingMat;

        var howBodyCard = CreatePanel("HowToPlayBodyCard", howPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -248f), new Vector2(880f, 270f), false);
        var howBody = SiegeFrontAssetBuilder.CreateTMP("HowToPlayBody", howBodyCard.transform, font, HowToPlayUI.BuildBodyText(), 20f, TextAlignmentOptions.TopLeft,
            new Color(0.93f, 0.94f, 0.97f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-48f, -36f));
        howBody.lineSpacing = 14f;
        if (labelMat != null) howBody.fontSharedMaterial = labelMat;

        var matrixCard = CreatePanel("DamageMatrixCard", howPanel.transform, cardFrame, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -488f), new Vector2(620f, 176f), false);
        var matrixTmp = SiegeFrontAssetBuilder.CreateTMP("DamageMatrix", matrixCard.transform, font, HowToPlayUI.BuildMatrixText(), 22f, TextAlignmentOptions.Left,
            Color.white, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-60f, -30f));
        matrixTmp.fontStyle = FontStyles.Bold;
        matrixTmp.lineSpacing = 10f;
        if (labelMat != null) matrixTmp.fontSharedMaterial = labelMat;

        var (howCloseBtn, _, _) = CreateStyledButton("HowToPlayCloseBtn", howPanel.transform, btnEmerald, font, headingMat,
            "GOT IT — TO BATTLE!", 22f, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(400f, 66f));
        howPanel.SetActive(false);

        var howToPlayUI = SiegeFrontAssetBuilder.GetOrAdd<HowToPlayUI>(staticCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(howToPlayUI,
            ("panel", howPanel),
            ("profileManager", profileManager),
            ("bodyText", howBody),
            ("matrixText", matrixTmp),
            ("closeButton", howCloseBtn)
        );

        var quitUI = SiegeFrontAssetBuilder.GetOrAdd<QuitUI>(staticCanvas.gameObject);

        SiegeFrontAssetBuilder.SetSerializedFields(mainMenuUI,
            ("menuPanel", menuPanel),
            ("gameManager", gameManager),
            ("profileManager", profileManager),
            ("monetizationManager", monetizationManager),
            ("audioController", audioController),
            ("upgradeShopUI", upgradeShopUI),
            ("quitUI", quitUI),
            ("waveManager", waveManager),
            ("howToPlayUI", howToPlayUI),
            ("scoutReportText", scoutTmp),
            ("totalStarsText", totalStarsTmp),
            ("howToPlayButton", howToPlayBtn),
            ("goldText", menuGoldTmp),
            ("goldCounter", menuGoldCounter),
            ("progressText", menuProgTmp),
            ("campaignProgressFill", campFillImg),
            ("selectedWaveText", waveSelTmp),
            ("chapterLabelText", chapterTmp),
            ("bossWaveBadgeObject", bossWaveBadge),
            ("statusNoticeText", noticeTmp),
            ("battleButton", battleBtn),
            ("battleButtonBg", battleBtnImg),
            ("normalBattleSprite", btnEmerald),
            ("bossBattleSprite", btnCrimson),
            ("battleButtonText", battleBtnLbl),
            ("prevWaveButton", prevBtn),
            ("nextWaveButton", nextBtn),
            ("shopButton", shopBtn),
            ("soundButton", menuSoundBtn),
            ("soundButtonText", menuSoundLbl),
            ("removeAdsButton", removeAdsBtn),
            ("removeAdsButtonText", removeAdsLbl),
            ("quitButton", menuQuitBtn)
        );
        SetObjectArray(mainMenuUI, "waveStarImages", waveStarImgs);

        // 2e. Pause Panel
        var pausePanel = CreatePanel("PausePanel", staticSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 556f));
        pausePanel.AddComponent<UIPanelAnimator>();

        var pauseHdr = CreatePanel("PauseHeader", pausePanel.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(420f, 66f), false);
        var pauseTitleTmp = SiegeFrontAssetBuilder.CreateTMP("PauseTitle", pauseHdr.transform, font, "GAME PAUSED", 29f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20f, -6f));
        pauseTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) pauseTitleTmp.fontSharedMaterial = headingMat;

        var (pResumeBtn, _, _) = CreateStyledButton("ResumeBtn", pausePanel.transform, btnEmerald, font, headingMat, "RESUME", 22f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(360f, 64f));
        var (pRestartBtn, _, _) = CreateStyledButton("RestartBtn", pausePanel.transform, btnCobalt, font, headingMat, "RESTART WAVE", 21f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(360f, 60f));
        var (pSoundBtn, pSoundLbl, _) = CreateStyledButton("PauseSoundBtn", pausePanel.transform, btnSlate, font, labelMat, "SOUND: ON", 19f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -38f), new Vector2(360f, 58f));
        var (pMenuBtn, _, _) = CreateStyledButton("PauseMenuBtn", pausePanel.transform, btnSlate, font, headingMat, "MAIN MENU", 20f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(360f, 58f));
        var (pQuitBtn, _, _) = CreateStyledButton("PauseQuitBtn", pausePanel.transform, btnCrimson, font, headingMat, "QUIT GAME", 20f,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -182f), new Vector2(360f, 58f));

        var pauseUI = SiegeFrontAssetBuilder.GetOrAdd<PauseUI>(staticCanvas.gameObject);
        SiegeFrontAssetBuilder.SetSerializedFields(pauseUI,
            ("pausePanel", pausePanel),
            ("gameManager", gameManager),
            ("audioController", audioController),
            ("quitUI", quitUI),
            ("resumeButton", pResumeBtn),
            ("restartButton", pRestartBtn),
            ("soundButton", pSoundBtn),
            ("soundButtonLabel", pSoundLbl),
            ("mainMenuButton", pMenuBtn),
            ("quitButton", pQuitBtn)
        );

        // 2f. Victory & Defeat Panels
        var endPanelsRoot = SiegeFrontAssetBuilder.CreateUIElement("GameEndPanels", staticSafe.transform,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var victoryPanel = CreatePanel("VictoryPanel", endPanelsRoot.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 24f), new Vector2(700f, 660f));
        victoryPanel.AddComponent<UIPanelAnimator>();

        var vicRibbon = CreatePanel("VictoryHeader", victoryPanel.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(490f, 76f), false);
        CreateIcon("VictoryCrownL", vicRibbon.transform, iconCrown,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 2f), new Vector2(40f, 40f));
        CreateIcon("VictoryCrownR", vicRibbon.transform, iconCrown,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-44f, 2f), new Vector2(40f, 40f));
        var vicTitleTmp = SiegeFrontAssetBuilder.CreateTMP("VictoryTitle", vicRibbon.transform, font, "VICTORY!", 40f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.34f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-96f, -8f));
        vicTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) vicTitleTmp.fontSharedMaterial = headingMat;

        var victoryStarImgs = new Image[3];
        for (int i = 0; i < 3; i++) {
            float size = i == 1 ? 84f : 66f;
            var starGo = SiegeFrontAssetBuilder.CreateUIElement($"VictoryStar_{i}", victoryPanel.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 92f, i == 1 ? 196f : 184f), new Vector2(size, size));
            var starImg = starGo.AddComponent<Image>();
            starImg.sprite = iconStar;
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;
            starImg.color = new Color(0.20f, 0.24f, 0.33f, 0.95f);
            victoryStarImgs[i] = starImg;
        }

        var vicSummaryCard = CreatePanel("VictorySummaryCard", victoryPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 68f), new Vector2(608f, 150f), false);
        var vicSummaryTmp = SiegeFrontAssetBuilder.CreateTMP("VictorySummary", vicSummaryCard.transform, font, "Wave 1 Cleared!", 21f, TextAlignmentOptions.Center,
            Color.white, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-28f, -16f));
        vicSummaryTmp.enableAutoSizing = true;
        vicSummaryTmp.fontSizeMin = 14f;
        vicSummaryTmp.fontSizeMax = 21f;
        var vicStatsTmp = SiegeFrontAssetBuilder.CreateTMP("VictoryStats", victoryPanel.transform, font, "SLAIN 0    DEPLOYED 0    LOST 0    TIME 0:00", 17f, TextAlignmentOptions.Center,
            new Color(0.95f, 0.96f, 1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(620f, 28f));
        vicStatsTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) vicStatsTmp.fontSharedMaterial = labelMat;
        vicSummaryTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) vicSummaryTmp.fontSharedMaterial = labelMat;

        var (doubleGoldBtn, doubleGoldLbl, _) = CreateStyledButton("DoubleGoldBtn", victoryPanel.transform, btnGold, font, headingMat,
            "2x GOLD (AD)", 20f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -88f), new Vector2(440f, 60f));
        var (nextWaveBtn, _, _) = CreateStyledButton("NextWaveBtn", victoryPanel.transform, btnEmerald, font, headingMat,
            "NEXT WAVE", 24f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -164f), new Vector2(440f, 68f));
        var (vShopBtn, _, _) = CreateStyledButton("VictoryShopBtn", victoryPanel.transform, btnCobalt, font, headingMat,
            "ARMORY", 19f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-112f, -246f), new Vector2(212f, 56f));
        var (vMenuBtn, _, _) = CreateStyledButton("VictoryMenuBtn", victoryPanel.transform, btnSlate, font, labelMat,
            "MENU", 19f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(112f, -246f), new Vector2(212f, 56f));

        var defeatPanel = CreatePanel("DefeatPanel", endPanelsRoot.transform, panelCrimson, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(660f, 560f));
        defeatPanel.AddComponent<UIPanelAnimator>();

        var defRibbon = CreatePanel("DefeatHeader", defeatPanel.transform, headerRibbon, new Color(0.95f, 0.72f, 0.72f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(450f, 74f), false);
        CreateIcon("DefeatSkullL", defRibbon.transform, iconSkull,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(44f, 0f), new Vector2(38f, 38f));
        CreateIcon("DefeatSkullR", defRibbon.transform, iconSkull,
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-44f, 0f), new Vector2(38f, 38f));
        var defTitleTmp = SiegeFrontAssetBuilder.CreateTMP("DefeatTitle", defRibbon.transform, font, "DEFEAT", 40f, TextAlignmentOptions.Center,
            new Color(1f, 0.40f, 0.42f, 1f), Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-92f, -8f));
        defTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) defTitleTmp.fontSharedMaterial = headingMat;

        var defSummaryCard = CreatePanel("DefeatSummaryCard", defeatPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 86f), new Vector2(590f, 150f), false);
        var defSummaryTmp = SiegeFrontAssetBuilder.CreateTMP("DefeatSummary", defSummaryCard.transform, font, "Try upgrading your troops!", 20f, TextAlignmentOptions.Center,
            Color.white, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-28f, -14f));
        defSummaryTmp.enableAutoSizing = true;
        defSummaryTmp.fontSizeMin = 14f;
        defSummaryTmp.fontSizeMax = 20f;
        if (labelMat != null) defSummaryTmp.fontSharedMaterial = labelMat;
        var defStatsTmp = SiegeFrontAssetBuilder.CreateTMP("DefeatStats", defeatPanel.transform, font, "SLAIN 0    DEPLOYED 0    LOST 0    TIME 0:00", 17f, TextAlignmentOptions.Center,
            new Color(0.95f, 0.92f, 0.92f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -10f), new Vector2(600f, 28f));
        defStatsTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) defStatsTmp.fontSharedMaterial = labelMat;

        var (retryBtn, _, _) = CreateStyledButton("RetryBtn", defeatPanel.transform, btnEmerald, font, headingMat,
            "RETRY WAVE", 24f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -82f), new Vector2(420f, 70f));
        var (dShopBtn, _, _) = CreateStyledButton("DefeatShopBtn", defeatPanel.transform, btnCobalt, font, headingMat,
            "ARMORY", 19f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-108f, -176f), new Vector2(204f, 58f));
        var (dMenuBtn, _, _) = CreateStyledButton("DefeatMenuBtn", defeatPanel.transform, btnSlate, font, labelMat,
            "MENU", 19f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(108f, -176f), new Vector2(204f, 58f));

        var gameEndUI = endPanelsRoot.AddComponent<GameEndUI>();
        SiegeFrontAssetBuilder.SetSerializedFields(gameEndUI,
            ("victoryPanel", victoryPanel),
            ("defeatPanel", defeatPanel),
            ("gameManager", gameManager),
            ("profileManager", profileManager),
            ("monetizationManager", monetizationManager),
            ("upgradeShopUI", upgradeShopUI),
            ("statsTracker", statsTracker),
            ("waveManager", waveManager),
            ("victoryStatsText", vicStatsTmp),
            ("defeatStatsText", defStatsTmp),
            ("victorySummaryText", vicSummaryTmp),
            ("nextWaveButton", nextWaveBtn),
            ("doubleGoldAdButton", doubleGoldBtn),
            ("doubleGoldButtonText", doubleGoldLbl),
            ("victoryShopButton", vShopBtn),
            ("victoryMenuButton", vMenuBtn),
            ("defeatSummaryText", defSummaryTmp),
            ("retryButton", retryBtn),
            ("defeatShopButton", dShopBtn),
            ("defeatMenuButton", dMenuBtn)
        );
        SetObjectArray(gameEndUI, "victoryStarImages", victoryStarImgs);

        // 2g. Banner Ad Reservation Strip (Inside SafeArea) + Safe-Area Modals (Quit & Simulated Ad)
        var bannerBar = CreatePanel("AdBannerBar", staticSafe.transform, panelHud, Color.white,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(728f, 54f), false);
        SiegeFrontAssetBuilder.CreateTMP("BannerPlaceholderText", bannerBar.transform, font, "BANNER AD SLOT (Auto-Hidden In Combat & If Removed)",
            15f, TextAlignmentOptions.Center, new Color(0.68f, 0.76f, 0.88f, 1f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        var quitOverlay = CreatePanel("QuitConfirmOverlay", staticCanvas.transform, white, new Color(0.02f, 0.03f, 0.06f, 0.88f),
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var quitSafe = CreateSafeArea(quitOverlay.transform);
        var quitPanel = CreatePanel("QuitPanel", quitSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 368f));
        quitPanel.AddComponent<UIPanelAnimator>();

        var quitHeader = CreatePanel("QuitHeader", quitPanel.transform, headerRibbon, Color.white,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(460f, 66f), false);
        CreateIcon("QuitCrestIcon", quitHeader.transform, iconShield,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(34f, 34f));
        var quitTitleTmp = SiegeFrontAssetBuilder.CreateTMP("QuitTitle", quitHeader.transform, font, "LEAVE BATTLEFIELD?", 25f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-84f, -6f));
        quitTitleTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) quitTitleTmp.fontSharedMaterial = headingMat;

        var quitMsgCard = CreatePanel("QuitMessageCard", quitPanel.transform, portraitWell, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 14f), new Vector2(512f, 128f), false);
        var quitMsgTmp = SiegeFrontAssetBuilder.CreateTMP("QuitMessage", quitMsgCard.transform, font,
            "Your campaign progress and upgrades are saved automatically.\n\nExit Siege Front?",
            19f, TextAlignmentOptions.Center, new Color(0.95f, 0.94f, 0.90f, 1f),
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-34f, -18f));
        if (labelMat != null) quitMsgTmp.fontSharedMaterial = labelMat;

        var (cancelQuitBtn, _, _) = CreateStyledButton("CancelQuitBtn", quitPanel.transform, btnEmerald, font, headingMat,
            "STAY", 22f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-134f, -114f), new Vector2(236f, 66f));
        var (confirmQuitBtn, _, _) = CreateStyledButton("ConfirmQuitBtn", quitPanel.transform, btnCrimson, font, headingMat,
            "QUIT GAME", 22f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(134f, -114f), new Vector2(236f, 66f));
        quitOverlay.SetActive(false);

        SiegeFrontAssetBuilder.SetSerializedFields(quitUI,
            ("quitOverlay", quitOverlay),
            ("quitPanel", quitPanel),
            ("gameManager", gameManager),
            ("upgradeShopUI", upgradeShopUI),
            ("monetizationManager", monetizationManager),
            ("howToPlayUI", howToPlayUI),
            ("confirmQuitButton", confirmQuitBtn),
            ("cancelQuitButton", cancelQuitBtn),
            ("titleText", quitTitleTmp),
            ("messageText", quitMsgTmp)
        );

        var simAdOverlay = CreatePanel("SimulatedAdOverlay", staticCanvas.transform, white, new Color(0.02f, 0.03f, 0.06f, 0.90f),
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var simSafe = CreateSafeArea(simAdOverlay.transform);
        var simCard = CreatePanel("SimulatedAdCard", simSafe.transform, panelObsidian, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(580f, 340f));
        simCard.AddComponent<UIPanelAnimator>();

        var simTitle = SiegeFrontAssetBuilder.CreateTMP("Title", simCard.transform, font, "Sponsored Ad Preview", 26f, TextAlignmentOptions.Center,
            new Color(1f, 0.87f, 0.36f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(520f, 56f));
        simTitle.fontStyle = FontStyles.Bold;
        if (headingMat != null) simTitle.fontSharedMaterial = headingMat;
        var simCountdown = SiegeFrontAssetBuilder.CreateTMP("Countdown", simCard.transform, font, "Granting reward...", 22f, TextAlignmentOptions.Center,
            Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(480f, 40f));
        if (labelMat != null) simCountdown.fontSharedMaterial = labelMat;
        var (simSkipBtn, _, _) = CreateStyledButton("CompleteNowBtn", simCard.transform, btnEmerald, font, headingMat,
            "CLAIM & SKIP", 20f, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 62f), new Vector2(280f, 58f));
        simAdOverlay.SetActive(false);

        SetObjectArray(modalScrim, "watchedPanels", new[] { menuPanel, shopPanel, howPanel, pausePanel, victoryPanel, defeatPanel });

        SiegeFrontAssetBuilder.SetSerializedFields(monetizationManager,
            ("profileManager", profileManager),
            ("bannerBarObject", bannerBar),
            ("simulatedAdOverlay", simAdOverlay),
            ("simulatedAdTitleText", simTitle),
            ("simulatedAdCountdownText", simCountdown),
            ("simulatedAdSkipButton", simSkipBtn)
        );
    }

    private static Sprite LoadUISprite(string primaryPath, string fallbackPath) {
        return AssetDatabase.LoadAssetAtPath<Sprite>(primaryPath)
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(fallbackPath);
    }

    private static Canvas EnsureCanvas(Transform parent, string name, int sortOrder) {
        Transform existing = parent.Find(name);
        GameObject go = existing != null ? existing.gameObject : new GameObject(name);
        if (existing == null) go.transform.SetParent(parent, false);
        go.layer = 5;

        var canvas = SiegeFrontAssetBuilder.GetOrAdd<Canvas>(go);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortOrder;

        var scaler = SiegeFrontAssetBuilder.GetOrAdd<CanvasScaler>(go);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        SiegeFrontAssetBuilder.GetOrAdd<GraphicRaycaster>(go);
        return canvas;
    }

    private static GameObject CreateSafeArea(Transform canvasTransform) {
        var go = new GameObject("SafeArea", typeof(RectTransform));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(canvasTransform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        go.AddComponent<SafeAreaFitter>();
        return go;
    }

    private static GameObject CreatePanel(string name, Transform parent, Sprite sprite, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, bool raycastTarget = true) {
        var go = SiegeFrontAssetBuilder.CreateUIElement(name, parent, anchorMin, anchorMax, anchoredPos, sizeDelta);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = raycastTarget;
        return go;
    }

    private static void CreateIcon(string name, Transform parent, Sprite iconSprite,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta) {
        if (iconSprite == null) return;
        var go = SiegeFrontAssetBuilder.CreateUIElement(name, parent, anchorMin, anchorMax, anchoredPos, sizeDelta);
        var img = go.AddComponent<Image>();
        img.sprite = iconSprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    private static void TintLastIcon(Transform parent, string name, Color color) {
        Transform t = parent.Find(name);
        if (t != null && t.TryGetComponent(out Image img)) img.color = color;
    }

    private static (Image primaryFill, SmoothHealthBar smoothBar) CreateSmoothHealthBarGraphic(
        Transform parent, Sprite frameSprite, Sprite glossFillSprite, Color fillColor, Vector2 pos, Vector2 sizeDelta) {

        var bgGo = SiegeFrontAssetBuilder.CreateUIElement("HpBarBg", parent,
            new Vector2(0f, 0f), new Vector2(1f, 0f), pos, sizeDelta);
        var bgImg = bgGo.AddComponent<Image>();
        bgImg.sprite = frameSprite;
        bgImg.type = frameSprite != null && frameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        bgImg.color = Color.white;
        bgImg.raycastTarget = false;

        var trailGo = SiegeFrontAssetBuilder.CreateUIElement("DamageTrail", bgGo.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-6f, -6f));
        var trailImg = trailGo.AddComponent<Image>();
        trailImg.sprite = glossFillSprite;
        trailImg.type = Image.Type.Filled;
        trailImg.fillMethod = Image.FillMethod.Horizontal;
        trailImg.fillOrigin = 0;
        trailImg.color = new Color(1f, 0.90f, 0.56f, 0.85f);
        trailImg.raycastTarget = false;

        var fillGo = SiegeFrontAssetBuilder.CreateUIElement("Fill", bgGo.transform,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-6f, -6f));
        var fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = glossFillSprite;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        var smooth = bgGo.AddComponent<SmoothHealthBar>();
        SiegeFrontAssetBuilder.SetSerializedFields(smooth,
            ("primaryFill", fillImg),
            ("damageTrailFill", trailImg),
            ("shakeTarget", bgGo.GetComponent<RectTransform>())
        );

        return (fillImg, smooth);
    }

    private static (Button button, TextMeshProUGUI label, UIButtonJuice juice) CreateStyledButton(
        string name, Transform parent, Sprite sprite, TMP_FontAsset font, Material textMaterial,
        string text, float fontSize, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size) {

        var go = CreatePanel(name, parent, sprite, Color.white, anchorMin, anchorMax, pos, size, true);
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = go.GetComponent<Image>();
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cb.disabledColor = new Color(0.62f, 0.65f, 0.70f, 0.82f);
        btn.colors = cb;

        var juice = go.AddComponent<UIButtonJuice>();
        var tmp = SiegeFrontAssetBuilder.CreateTMP("Label", go.transform, font, text, fontSize, TextAlignmentOptions.Center,
            Color.white, Vector2.zero, Vector2.one, new Vector2(0f, 2f), new Vector2(-14f, -8f));
        tmp.fontStyle = FontStyles.Bold;
        if (textMaterial != null) tmp.fontSharedMaterial = textMaterial;
        return (btn, tmp, juice);
    }

    private static T EnsureManagerComponent<T>(Transform parent, string objectName) where T : Component {
        var existing = UnityEngine.Object.FindAnyObjectByType<T>();
        GameObject go = existing != null ? existing.gameObject : new GameObject(objectName);
        if (existing == null) go.transform.SetParent(parent, false);
        return existing ?? go.AddComponent<T>();
    }

    private static GameObject EnsureRootObject(Scene scene, string name) {
        GameObject existing = FindRootObject(scene, name);
        if (existing != null) return existing;
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go;
    }

    private static GameObject FindRootObject(Scene scene, string name) {
        foreach (GameObject go in scene.GetRootGameObjects()) {
            if (go.name == name) return go;
        }
        return null;
    }

    private static Transform EnsureChildTransform(Transform parent, string name, Vector3 localPos) {
        Transform child = parent.Find(name);
        if (child == null) {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            child = go.transform;
        }
        child.localPosition = localPos;
        return child;
    }

    private static void SetListProperty<T>(UnityEngine.Object target, string propertyName, List<T> items) where T : UnityEngine.Object {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(propertyName);
        prop.ClearArray();
        prop.arraySize = items.Count;
        for (int i = 0; i < items.Count; i++) {
            if (items[i] == null) {
                Debug.LogError($"[SiegeFrontSceneBuilder] Null element at index {i} assigning '{propertyName}' on '{target.name}'");
            }
            prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    private static void WirePoolMappingsProperty(UnityEngine.Object target, string propertyName, List<TroopPoolMapping> mappings) {
        var so = new SerializedObject(target);
        var prop = so.FindProperty(propertyName);
        prop.ClearArray();
        prop.arraySize = mappings.Count;
        for (int i = 0; i < mappings.Count; i++) {
            var elem = prop.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("data").objectReferenceValue = mappings[i].data;
            elem.FindPropertyRelative("pool").objectReferenceValue = mappings[i].pool;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/SiegeFront/Audit GameScene Serialized References")]
    public static void AuditGameSceneReferences() {
        int issues = 0;
        var allBehaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include);
        foreach (var mb in allBehaviours) {
            if (mb == null) {
                Debug.LogError("[Audit] Missing script reference on GameObject!");
                issues++;
                continue;
            }
            string typeNs = mb.GetType().Namespace ?? string.Empty;
            if (typeNs.StartsWith("UnityEngine") || typeNs.StartsWith("TMPro") || typeNs.StartsWith("Unity.")) continue;

            var fields = mb.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var f in fields) {
                bool isSerialized = f.IsPublic || f.GetCustomAttribute<SerializeField>() != null;
                if (!isSerialized) continue;
                if (typeof(UnityEngine.Object).IsAssignableFrom(f.FieldType)) {
                    if (mb is GameAudioController && f.Name.StartsWith("optional")) continue;

                    object val = f.GetValue(mb);
                    if (val == null || val.Equals(null)) {
                        Debug.LogWarning($"[Audit] Null serialized field '{mb.GetType().Name}.{f.Name}' on '{mb.gameObject.name}'");
                        issues++;
                    }
                } else if (typeof(System.Collections.IList).IsAssignableFrom(f.FieldType)) {
                    if (f.GetValue(mb) is System.Collections.IList list) {
                        for (int i = 0; i < list.Count; i++) {
                            object item = list[i];
                            if (item == null || item.Equals(null)) {
                                Debug.LogWarning($"[Audit] Null element at index {i} in '{mb.GetType().Name}.{f.Name}' on '{mb.gameObject.name}'");
                                issues++;
                            } else if (item is TroopPoolMapping mapping) {
                                if (mapping.data == null || mapping.pool == null) {
                                    Debug.LogWarning($"[Audit] Incomplete TroopPoolMapping at index {i} in '{mb.GetType().Name}.{f.Name}' on '{mb.gameObject.name}'");
                                    issues++;
                                }
                            }
                        }
                    }
                }
            }
        }
        Debug.Log($"[Audit] Completed GameScene audit. Null/Missing issues found: {issues}");
    }
}
