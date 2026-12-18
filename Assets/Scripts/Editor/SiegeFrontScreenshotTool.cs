using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Editor-only visual QA tool. Renders every major UI state of GameScene (menu, armory, HUD, pause, victory, defeat,
/// how-to-play) to PNG files without entering Play Mode, so layouts can be reviewed in CI / batchmode.
/// Usage: Tools/SiegeFront/Capture UI Screenshots, or
///   Unity -batchmode -projectPath . -executeMethod SiegeFrontScreenshotTool.CaptureFromCommandLine -screenshotDir &lt;dir&gt; -quit
/// The scene is reopened afterwards WITHOUT saving, so nothing in the project is modified.
/// </summary>
public static class SiegeFrontScreenshotTool {
    private const int Width = 1920;
    private const int Height = 1080;

    private static readonly string[] ToggledPanels = {
        "UI/Static_Canvas/SafeArea/DeploymentMenu",
        "UI/Static_Canvas/SafeArea/BattleHUD",
        "UI/Static_Canvas/SafeArea/BattleHUD/BossHpBanner",
        "UI/Static_Canvas/SafeArea/BattleHUD/BossIntroBanner",
        "UI/Static_Canvas/SafeArea/BattleHUD/AlertBanner",
        "UI/Static_Canvas/SafeArea/MainMenuPanel",
        "UI/Static_Canvas/SafeArea/UpgradeShopPanel",
        "UI/Static_Canvas/SafeArea/PausePanel",
        "UI/Static_Canvas/SafeArea/HowToPlayPanel",
        "UI/Static_Canvas/SafeArea/GameEndPanels/VictoryPanel",
        "UI/Static_Canvas/SafeArea/GameEndPanels/DefeatPanel",
        "UI/Static_Canvas/SafeArea/AdBannerBar",
        "UI/Static_Canvas/QuitConfirmOverlay",
        "UI/Static_Canvas/SimulatedAdOverlay",
        "UI/Dynamic_Canvas/SafeArea/EnergyPanel",
    };

    [MenuItem("Tools/SiegeFront/Capture UI Screenshots")]
    public static void CaptureMenu() {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "SiegeFrontScreenshots");
        CaptureAll(dir);
        EditorUtility.RevealInFinder(dir);
    }

    public static void CaptureFromCommandLine() {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "SiegeFrontScreenshots");
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-screenshotDir") dir = args[i + 1];
        }
        CaptureAll(dir);
    }

    public static void CaptureAll(string outputDir) {
        Directory.CreateDirectory(outputDir);
        var scene = EditorSceneManager.OpenScene(SiegeFrontSceneBuilder.GameScenePath, OpenSceneMode.Single);

        Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (cam == null) {
            Debug.LogError("[Screenshots] No camera in GameScene.");
            return;
        }
        var resp = cam.GetComponent<ResponsiveCamera2D>();
        if (resp != null) resp.RecalculateForResolution(Width, Height);

        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        foreach (var c in canvases) {
            if (!c.isRootCanvas) continue;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = 5f;
        }

        PopulateDeployDock();
        PopulateShopCards();
        var demoUnits = SpawnDemoBattlefield();

        Capture(cam, outputDir, "01_main_menu", "UI/Static_Canvas/SafeArea/MainMenuPanel", "UI/Static_Canvas/SafeArea/AdBannerBar");
        Capture(cam, outputDir, "02_armory", "UI/Static_Canvas/SafeArea/UpgradeShopPanel");
        Capture(cam, outputDir, "03_battle_hud",
            "UI/Static_Canvas/SafeArea/DeploymentMenu", "UI/Static_Canvas/SafeArea/BattleHUD",
            "UI/Static_Canvas/SafeArea/BattleHUD/AlertBanner", "UI/Dynamic_Canvas/SafeArea/EnergyPanel");
        Capture(cam, outputDir, "04_boss_hud",
            "UI/Static_Canvas/SafeArea/DeploymentMenu", "UI/Static_Canvas/SafeArea/BattleHUD",
            "UI/Static_Canvas/SafeArea/BattleHUD/BossHpBanner", "UI/Static_Canvas/SafeArea/BattleHUD/BossIntroBanner",
            "UI/Dynamic_Canvas/SafeArea/EnergyPanel");
        Capture(cam, outputDir, "05_pause", "UI/Static_Canvas/SafeArea/BattleHUD", "UI/Static_Canvas/SafeArea/PausePanel");
        Capture(cam, outputDir, "06_victory", "UI/Static_Canvas/SafeArea/GameEndPanels/VictoryPanel", "UI/Static_Canvas/SafeArea/AdBannerBar");
        Capture(cam, outputDir, "07_defeat", "UI/Static_Canvas/SafeArea/GameEndPanels/DefeatPanel");
        Capture(cam, outputDir, "08_how_to_play", "UI/Static_Canvas/SafeArea/HowToPlayPanel");
        Capture(cam, outputDir, "09_quit", "UI/Static_Canvas/SafeArea/MainMenuPanel", "UI/Static_Canvas/QuitConfirmOverlay");

        foreach (var u in demoUnits) if (u != null) Object.DestroyImmediate(u);

        // Discard every temporary change made for the captures.
        EditorSceneManager.OpenScene(SiegeFrontSceneBuilder.GameScenePath, OpenSceneMode.Single);
        Debug.Log($"[Screenshots] Saved UI captures to {outputDir}");
    }

    private static void Capture(Camera cam, string dir, string fileName, params string[] activePaths) {
        foreach (string p in ToggledPanels) SetActive(p, false);
        foreach (string p in activePaths) SetActive(p, true);

        Canvas.ForceUpdateCanvases();
        foreach (var lg in Object.FindObjectsByType<LayoutGroup>(FindObjectsInactive.Exclude)) {
            LayoutRebuilder.ForceRebuildLayoutImmediate(lg.GetComponent<RectTransform>());
        }
        Canvas.ForceUpdateCanvases();

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var prevTarget = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();

        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
        tex.Apply();
        RenderTexture.active = prevActive;
        cam.targetTexture = prevTarget;

        File.WriteAllBytes(Path.Combine(dir, fileName + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    private static void SetActive(string path, bool active) {
        GameObject go = FindByPath(path);
        if (go != null) go.SetActive(active);
    }

    private static GameObject FindByPath(string path) {
        int slash = path.IndexOf('/');
        string rootName = slash < 0 ? path : path.Substring(0, slash);
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) {
            if (root.name != rootName) continue;
            if (slash < 0) return root;
            Transform t = root.transform.Find(path.Substring(slash + 1));
            return t != null ? t.gameObject : null;
        }
        return null;
    }

    private static void PopulateDeployDock() {
        GameObject dock = FindByPath("UI/Static_Canvas/SafeArea/DeploymentMenu");
        var prefab = AssetDatabase.LoadAssetAtPath<TroopButton>(SiegeFrontAssetBuilder.TroopButtonPrefabPath);
        var profile = Object.FindAnyObjectByType<PlayerProfileManager>(FindObjectsInactive.Include);
        if (dock == null || prefab == null || profile == null) return;

        int energy = 37;
        foreach (TroopData data in profile.AllAvailableTroops) {
            if (data == null) continue;
            var btn = (TroopButton)PrefabUtility.InstantiatePrefab(prefab, dock.transform);
            btn.Initialize(data, 3, energy);
        }
    }

    private static void PopulateShopCards() {
        GameObject content = FindByPath("UI/Static_Canvas/SafeArea/UpgradeShopPanel/ScrollFrame/ScrollView/Viewport/Content");
        var prefab = AssetDatabase.LoadAssetAtPath<UpgradeShopCardUI>(SiegeFrontAssetBuilder.UpgradeShopCardPrefabPath);
        var profile = Object.FindAnyObjectByType<PlayerProfileManager>(FindObjectsInactive.Include);
        if (content == null || prefab == null || profile == null) return;

        foreach (TroopData data in profile.AllAvailableTroops) {
            if (data == null) continue;
            var card = (UpgradeShopCardUI)PrefabUtility.InstantiatePrefab(prefab, content.transform);
            card.Bind(data, profile, null);
        }
    }

    private static List<GameObject> SpawnDemoBattlefield() {
        var spawned = new List<GameObject>();
        var profile = Object.FindAnyObjectByType<PlayerProfileManager>(FindObjectsInactive.Include);
        if (profile != null) {
            float x = -5.6f;
            foreach (TroopData data in profile.AllAvailableTroops) {
                if (data == null || data.Prefab == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(data.Prefab);
                go.transform.position = new Vector3(x, BattlefieldBounds.DefaultLaneCenterY + ((spawned.Count % 2 == 0) ? 0.2f : -0.2f), 0f);
                go.SetActive(true);
                spawned.Add(go);
                x += 0.85f;
            }
        }

        string[] enemyNames = { "goblin", "goblin_warrior", "skull_archer", "stone_slime", "slime_king" };
        float ex = 1.2f;
        foreach (string n in enemyNames) {
            var data = AssetDatabase.LoadAssetAtPath<TroopData>($"Assets/ScriptableObjects/EnemyTroops/{n}.asset");
            if (data == null || data.Prefab == null) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(data.Prefab);
            go.transform.position = new Vector3(ex, BattlefieldBounds.DefaultLaneCenterY + ((spawned.Count % 2 == 0) ? 0.2f : -0.2f), 0f);
            Transform visual = go.transform.Find("VisualRoot");
            if (visual != null) {
                Vector3 s = visual.localScale;
                visual.localScale = new Vector3(-Mathf.Abs(s.x), s.y, s.z);
            }
            go.SetActive(true);
            spawned.Add(go);
            ex += 1.0f;
        }
        return spawned;
    }
}
