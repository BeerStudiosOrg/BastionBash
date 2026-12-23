using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Captures high-res screenshots of every redesigned screen, combat VFX preview, boss HUD,
/// and multiple aspect ratios (16:9, 20:9 notch, 21:9, 4:3) into Temp/BlueprintQA/.
/// </summary>
public static class SiegeFrontVisualQA {
    [MenuItem("Tools/SiegeFront/Capture Blueprint Visual QA")]
    public static void CaptureAll() {
        string outDir = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "BlueprintQA");
        Directory.CreateDirectory(outDir);

        Scene scene = EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);

        // Temporarily ensure we capture cleanly without modifying scene on disk
        try {
            var canvasStatic = FindGO(scene, "Static_Canvas")?.GetComponent<Canvas>();
            var canvasDynamic = FindGO(scene, "Dynamic_Canvas")?.GetComponent<Canvas>();
            Camera cam = Camera.main;

            // Helper to render camera + canvases to PNG at given size
            void Snap(string fileName, int w, int h) {
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                RenderMode oldS = canvasStatic != null ? canvasStatic.renderMode : RenderMode.ScreenSpaceOverlay;
                RenderMode oldD = canvasDynamic != null ? canvasDynamic.renderMode : RenderMode.ScreenSpaceOverlay;
                Camera oldCamS = canvasStatic != null ? canvasStatic.worldCamera : null;
                Camera oldCamD = canvasDynamic != null ? canvasDynamic.worldCamera : null;

                var resp = cam != null ? cam.GetComponent<ResponsiveCamera2D>() : null;
                resp?.RecalculateForResolution(w, h);

                if (canvasStatic != null) { canvasStatic.renderMode = RenderMode.ScreenSpaceCamera; canvasStatic.worldCamera = cam; canvasStatic.planeDistance = 1f; }
                if (canvasDynamic != null) { canvasDynamic.renderMode = RenderMode.ScreenSpaceCamera; canvasDynamic.worldCamera = cam; canvasDynamic.planeDistance = 1f; }
                Canvas.ForceUpdateCanvases();

                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                cam.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);

                if (canvasStatic != null) { canvasStatic.renderMode = oldS; canvasStatic.worldCamera = oldCamS; }
                if (canvasDynamic != null) { canvasDynamic.renderMode = oldD; canvasDynamic.worldCamera = oldCamD; }
            }

            void ShowOnly(params string[] activeNames) {
                var set = new HashSet<string>(activeNames);
                string[] all = {
                    "MainMenuPanel", "UpgradeShopPanel", "BattleHUD", "DeploymentMenu", "EnergyPanel",
                    "VictoryPanel", "DefeatPanel", "PausePanel", "HowToPlayPanel", "QuitConfirmOverlay",
                    "QuitPanel", "RemoveAdsPopup", "AdBannerBar", "BossHpBanner", "EnemyHpPanel", "ModalScrim"
                };
                foreach (string n in all) {
                    var go = FindGO(scene, n);
                    if (go != null) go.SetActive(set.Contains(n));
                }
                var scrim = FindGO(scene, "ModalScrim")?.GetComponent<Image>();
                if (scrim != null && set.Contains("ModalScrim")) {
                    scrim.enabled = true;
                    var c = scrim.color; c.a = 0.60f; scrim.color = c;
                }
            }

            // 1. Main Menu 1920x1080 & 2400x1080
            ShowOnly("MainMenuPanel", "AdBannerBar");
            Snap("01_main_menu_16x9.png", 1920, 1080);
            Snap("01b_main_menu_20x9.png", 2400, 1080);

            // 2. Tutorial Slide 1 & Slide 2 over scrim
            ShowOnly("MainMenuPanel", "ModalScrim", "HowToPlayPanel", "AdBannerBar");
            var ht = FindGO(scene, "HowToPlayPanel")?.GetComponent<HowToPlayUI>();
            if (ht != null) { ht.ShowSlide(0); }
            Snap("02_tutorial_s1.png", 1920, 1080);
            if (ht != null) { ht.ShowSlide(1); }
            Snap("03_tutorial_s2.png", 1920, 1080);

            // 3. Armory Master-Detail populated with real roster cards!
            ShowOnly("MainMenuPanel", "ModalScrim", "UpgradeShopPanel", "AdBannerBar");
            var shopContent = FindGO(scene, "UpgradeShopPanel")?.transform.Find("RosterWell/ScrollView/Content");
            var cardPref = AssetDatabase.LoadAssetAtPath<UpgradeShopCardUI>("Assets/Prefabs/UI/UpgradeShopCard.prefab");
            var playerGuids = AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects/PlayerTroops" });
            if (shopContent != null && cardPref != null) {
                for (int i = 0; i < playerGuids.Length; i++) {
                    var td = AssetDatabase.LoadAssetAtPath<TroopData>(AssetDatabase.GUIDToAssetPath(playerGuids[i]));
                    var inst = Object.Instantiate(cardPref, shopContent);
                    var imgP = inst.transform.Find("PortraitWell/Portrait")?.GetComponent<Image>();
                    if (imgP != null && td != null) { imgP.sprite = td.TroopIcon; imgP.preserveAspect = true; }
                    var nm = inst.transform.Find("NameText")?.GetComponent<TMPro.TextMeshProUGUI>();
                    if (nm != null && td != null) nm.text = TroopDisplay.FormatName(td.TroopName);
                    inst.SetSelected(i == 0);
                }
            }
            Snap("04_armory_master_detail.png", 1920, 1080);

            // 4. Battle HUD (normal + boss)
            ShowOnly("BattleHUD", "EnemyHpPanel", "DeploymentMenu", "EnergyPanel");
            var deploy = FindGO(scene, "DeploymentMenu");
            var tbPrefab = AssetDatabase.LoadAssetAtPath<TroopButton>("Assets/Prefabs/UI/TroopButton.prefab");
            var playerTroops = playerGuids;
            if (deploy != null && tbPrefab != null) {
                for (int i = 0; i < Mathf.Min(7, playerTroops.Length); i++) {
                    var td = AssetDatabase.LoadAssetAtPath<TroopData>(AssetDatabase.GUIDToAssetPath(playerTroops[i]));
                    var inst = Object.Instantiate(tbPrefab, deploy.transform);
                    inst.Initialize(td, (i % 3) + 1, 25);
                }
            }
            Snap("05_battle_hud_16x9.png", 1920, 1080);
            Snap("05b_battle_hud_21x9.png", 2560, 1080);
            Snap("05c_battle_hud_4x3.png", 1600, 1200);

            ShowOnly("BattleHUD", "BossHpBanner", "DeploymentMenu", "EnergyPanel");
            Snap("06_boss_hud.png", 1920, 1080);

            // 5. Victory (with unlock spotlight visible) & Defeat
            ShowOnly("BattleHUD", "ModalScrim", "VictoryPanel", "AdBannerBar");
            var ul = FindGO(scene, "UnlockSpotlightCard");
            if (ul != null) ul.SetActive(true);
            Snap("07_victory.png", 1920, 1080);

            ShowOnly("BattleHUD", "ModalScrim", "DefeatPanel", "AdBannerBar");
            Snap("08_defeat.png", 1920, 1080);

            // 6. Pause & Quit
            ShowOnly("BattleHUD", "ModalScrim", "PausePanel");
            Snap("09_pause.png", 1920, 1080);

            ShowOnly("MainMenuPanel", "ModalScrim", "QuitConfirmOverlay", "QuitPanel");
            Snap("10_quit.png", 1920, 1080);

            ShowOnly("MainMenuPanel", "ModalScrim", "RemoveAdsPopup", "AdBannerBar");
            Snap("11_remove_ads_popup.png", 1920, 1080);

            Debug.Log($"[SiegeFrontVisualQA] Captured screenshots to {outDir}");
        } finally {
            // Reopen GameScene without saving temp preview mutations
            EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
        }
    }

    public static void CaptureBatchmode() {
        CaptureAll();
    }

    private static GameObject FindGO(Scene scene, string name) {
        foreach (var r in scene.GetRootGameObjects())
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                if (t.gameObject.name == name) return t.gameObject;
        return null;
    }
}
