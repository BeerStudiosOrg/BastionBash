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
                    "QuitPanel", "RemoveAdsPopup", "AdBannerBar", "BossHpBanner", "EnemyHpPanel", "ModalScrim",
                    "SplashIntroOverlay"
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

            // 1. Main Menu 1920x1080 & 2400x1080 (normal + Wave 10 Boss + locked counter + greyed > arrow)
            ShowOnly("MainMenuPanel", "AdBannerBar");
            var nextBtn = FindGO(scene, "NextWaveBtn")?.GetComponent<Button>();
            var nextBg = nextBtn != null ? nextBtn.GetComponent<Image>() : null;
            var slateSp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/Sprites/UI/ui_btn_slate.png");
            if (nextBg != null && slateSp != null) { nextBg.sprite = slateSp; nextBg.color = new Color(0.68f, 0.68f, 0.72f, 0.72f); }
            var nextLbl = nextBtn != null ? nextBtn.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
            if (nextLbl != null) nextLbl.color = new Color(0.82f, 0.82f, 0.86f, 0.50f);
            var cDmg = FindGO(scene, "CounterDmgIcon");
            var ct0 = FindGO(scene, "CounterTroop_0");
            var ct1 = FindGO(scene, "CounterTroop_1");
            var cLock = FindGO(scene, "CounterLockedBadge");
            if (cDmg != null) cDmg.SetActive(false);
            if (ct0 != null) ct0.SetActive(false);
            if (ct1 != null) ct1.SetActive(false);
            if (cLock != null) cLock.SetActive(true);
            var srTxt = FindGO(scene, "ScoutReport")?.GetComponent<TMPro.TextMeshProUGUI>();
            if (srTxt != null) srTxt.text = "<color=#5E4533>SCOUTS:</color> <color=#332117>5 foes (5 No Armor)</color>  •  <color=#5E4533>COUNTER:</color> <color=#7A6654>??? (Lose or clear once)</color>";
            Snap("01_main_menu_16x9.png", 1920, 1080);
            Snap("01b_main_menu_20x9.png", 2400, 1080);

            // Wave 10 Boss Select preview (inline BOSS badge next to WAVE 10 + crimson button!)
            var wTxt = FindGO(scene, "SelectedWaveText")?.GetComponent<TMPro.TextMeshProUGUI>();
            var bossBadge = FindGO(scene, "BossWaveBadge");
            var bBg = FindGO(scene, "BattleBtn")?.GetComponent<Image>();
            var bTxt = bBg != null ? bBg.GetComponentInChildren<TMPro.TextMeshProUGUI>() : null;
            if (wTxt != null) wTxt.text = "WAVE 10";
            if (bossBadge != null) bossBadge.SetActive(true);
            if (bBg != null) bBg.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Assets/Sprites/UI/ui_btn_crimson.png");
            if (bTxt != null) bTxt.text = "BOSS WAVE 10";
            if (cDmg != null) cDmg.SetActive(true);
            if (ct0 != null) ct0.SetActive(true);
            if (ct1 != null) ct1.SetActive(true);
            if (cLock != null) cLock.SetActive(false);
            if (srTxt != null) srTxt.text = "<color=#5E4533>SCOUTS:</color> <color=#332117>8 foes (5 No Armor, 3 Light)</color> <color=#A42820>+ BOSS</color>  •  <color=#5E4533>COUNTER:</color> <color=#AE2A22>SLASH</color> <color=#332117>(Sword, Knife)</color>";
            LayoutRebuilder.ForceRebuildLayoutImmediate(FindGO(scene, "WaveTitleRow")?.GetComponent<RectTransform>());
            Snap("01c_wave10_boss_unlocked.png", 1920, 1080);

            // 12. Bespoke right-facing Bosses lineup (facing LEFT at -1 scale, vs player Sword facing RIGHT!)
            ShowOnly("BattleHUD", "BossHpBanner", "EnergyPanel");
            var tempLineup = new List<GameObject>();
            var pPref = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/Man_Sword.prefab");
            if (pPref != null) {
                var knight = Object.Instantiate(pPref, new Vector3(-5.0f, -1.1f, 0f), Quaternion.identity);
                tempLineup.Add(knight);
            }
            string[] bossPrefabs = {
                "Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab",
                "Assets/Prefabs/Enemy/Boss/GoblinKing.prefab",
                "Assets/Prefabs/Enemy/Boss/Necromancer.prefab",
                "Assets/Prefabs/Enemy/Boss/BoneTitan.prefab"
            };
            float[] bossXs = { -2.2f, 0.4f, 3.0f, 5.8f };
            for (int i = 0; i < bossPrefabs.Length; i++) {
                var bp = AssetDatabase.LoadAssetAtPath<GameObject>(bossPrefabs[i]);
                if (bp == null) continue;
                var b = Object.Instantiate(bp, new Vector3(bossXs[i], -1.1f, 0f), Quaternion.identity);
                var vr = b.transform.Find("VisualRoot");
                if (vr != null) {
                    var ls = vr.localScale;
                    vr.localScale = new Vector3(Mathf.Abs(ls.x), ls.y, ls.z); // natively left-facing bosses marching LEFT toward Player!
                }
                tempLineup.Add(b);
            }
            Snap("12_bosses_lineup.png", 1920, 1080);
            foreach (var g in tempLineup) Object.DestroyImmediate(g);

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
