using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public static class SiegeFrontAssetBuilder {
    public const string UIRoundedSpritePath = "Assets/_Assets/Sprites/UI/ui_rounded_rect.png";
    public const string UICircleSpritePath = "Assets/_Assets/Sprites/UI/ui_circle.png";
    public const string UIWhiteSpritePath = "Assets/_Assets/Sprites/UI/ui_solid_white.png";
    public const string TroopControllerPath = "Assets/Animations/TroopAnimator.controller";
    public const string BoneTitanControllerPath = "Assets/Animations/BoneTitanAnimator.controller";
    public const string TroopButtonPrefabPath = "Assets/Prefabs/UI/TroopButton.prefab";
    public const string UpgradeShopCardPrefabPath = "Assets/Prefabs/UI/UpgradeShopCard.prefab";

    private const int PlayerLayer = 7;
    private const int EnemyLayer = 8;

    [MenuItem("Tools/SiegeFront/2. Build Animations, UI Sprites & Prefabs")]
    public static void BuildAllAssetsAndPrefabs() {
        EnsureUISpriteAssets();
        SiegeFrontUIArtBuilder.BuildAllUIArtAndPortraits();
        SiegeFrontUIArtBuilder.EnsureTMPMaterials(ResolveDefaultTMPFont());
        CreateOrUpdateAnimations();
        MoveAndUpgradeUIPrefabs();
        UpgradeAllTroopPrefabs();
        BuildOrUpgradeAllBossPrefabs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SiegeFrontAssetBuilder] Completed UI art kit, animations, 16 troop prefabs, 4 boss prefabs, and UI prefabs.");
    }

    public static TMP_FontAsset ResolveDefaultTMPFont() {
        string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
        foreach (string guid in guids) {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("LiberationSans")) {
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            }
        }
        if (guids.Length > 0) {
            return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }
        return TMP_Settings.defaultFontAsset;
    }

    public static void EnsureUISpriteAssets() {
        string dir = "Assets/_Assets/Sprites/UI";
        Directory.CreateDirectory(dir);

        GenerateRoundedRectPng(UIRoundedSpritePath, 64, 64, 14f);
        GenerateCirclePng(UICircleSpritePath, 64, 64);
        GenerateSolidWhitePng(UIWhiteSpritePath, 100, 100);

        AssetDatabase.Refresh();

        ConfigureSpriteImporter(UIRoundedSpritePath, new Vector4(16f, 16f, 16f, 16f));
        ConfigureSpriteImporter(UICircleSpritePath, Vector4.zero);
        ConfigureSpriteImporter(UIWhiteSpritePath, Vector4.zero);
    }

    private static void ConfigureSpriteImporter(string assetPath, Vector4 border) {
        if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti) {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = border;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
        }
    }

    private static void GenerateSolidWhitePng(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static void GenerateCirclePng(string path, int w, int h) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color[w * h];
        float cx = (w - 1) * 0.5f;
        float cy = (h - 1) * 0.5f;
        float r = Mathf.Min(cx, cy) - 1f;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                float alpha = Mathf.Clamp01(r - d + 0.5f);
                pixels[y * w + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    private static void GenerateRoundedRectPng(string path, int w, int h, float radius) {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var pixels = new Color[w * h];
        float halfW = (w - 1) * 0.5f;
        float halfH = (h - 1) * 0.5f;
        float innerW = halfW - radius;
        float innerH = halfH - radius;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                float dx = Mathf.Max(0f, Mathf.Abs(x - halfW) - innerW);
                float dy = Mathf.Max(0f, Mathf.Abs(y - halfH) - innerH);
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * w + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    public static void CreateOrUpdateAnimations() {
        Directory.CreateDirectory("Assets/Animations");

        AnimationClip idleClip = CreateTroopIdleClip("Assets/Animations/Troop_Idle.anim");
        AnimationClip moveClip = CreateTroopMoveClip("Assets/Animations/Troop_Move.anim");
        AnimationClip attackClip = CreateTroopAttackClip("Assets/Animations/Troop_Attack.anim");
        AnimationClip deathClip = CreateTroopDeathClip("Assets/Animations/Troop_Death.anim");

        BuildTroopController(TroopControllerPath, idleClip, moveClip, attackClip, deathClip);
        BuildBoneTitanController(BoneTitanControllerPath);
    }

    private static void SetLoopClip(AnimationClip clip, bool loop) {
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    private static AnimationClip SaveOrOverwriteClip(string path, AnimationClip clip) {
        AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) {
            EditorUtility.CopySerialized(clip, existing);
            UnityEngine.Object.DestroyImmediate(clip);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static AnimationClip CreateTroopIdleClip(string path) {
        var clip = new AnimationClip { name = "Troop_Idle", frameRate = 30f };
        const string target = "VisualRoot/AnimPivot";

        var scaleY = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.45f, 1.035f),
            new Keyframe(0.9f, 1f)
        );
        clip.SetCurve(target, typeof(Transform), "localScale.y", scaleY);
        clip.SetCurve(target, typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, 0.9f, 0f));
        clip.SetCurve(target, typeof(Transform), "localPosition.y", AnimationCurve.Constant(0f, 0.9f, 0f));
        clip.SetCurve(target, typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Constant(0f, 0.9f, 0f));
        SetLoopClip(clip, true);
        return SaveOrOverwriteClip(path, clip);
    }

    private static AnimationClip CreateTroopMoveClip(string path) {
        var clip = new AnimationClip { name = "Troop_Move", frameRate = 30f };
        const string target = "VisualRoot/AnimPivot";

        var posY = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.11f, 0.08f),
            new Keyframe(0.22f, 0f),
            new Keyframe(0.33f, 0.07f),
            new Keyframe(0.44f, 0f)
        );
        var rotZ = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.11f, -3.5f),
            new Keyframe(0.22f, 0f),
            new Keyframe(0.33f, 3.5f),
            new Keyframe(0.44f, 0f)
        );
        var scaleY = new AnimationCurve(
            new Keyframe(0f, 0.97f),
            new Keyframe(0.11f, 1.04f),
            new Keyframe(0.22f, 0.97f),
            new Keyframe(0.33f, 1.04f),
            new Keyframe(0.44f, 0.97f)
        );

        clip.SetCurve(target, typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, 0.44f, 0f));
        clip.SetCurve(target, typeof(Transform), "localPosition.y", posY);
        clip.SetCurve(target, typeof(Transform), "localEulerAnglesRaw.z", rotZ);
        clip.SetCurve(target, typeof(Transform), "localScale.y", scaleY);
        SetLoopClip(clip, true);
        return SaveOrOverwriteClip(path, clip);
    }

    private static AnimationClip CreateTroopAttackClip(string path) {
        var clip = new AnimationClip { name = "Troop_Attack", frameRate = 30f };
        const string target = "VisualRoot/AnimPivot";

        var posX = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.08f, -0.09f),
            new Keyframe(0.16f, 0.28f),
            new Keyframe(0.34f, 0f)
        );
        var rotZ = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.08f, 9f),
            new Keyframe(0.16f, -15f),
            new Keyframe(0.34f, 0f)
        );
        var scaleY = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.08f, 0.93f),
            new Keyframe(0.16f, 1.08f),
            new Keyframe(0.34f, 1f)
        );

        clip.SetCurve(target, typeof(Transform), "localPosition.x", posX);
        clip.SetCurve(target, typeof(Transform), "localPosition.y", AnimationCurve.Constant(0f, 0.34f, 0f));
        clip.SetCurve(target, typeof(Transform), "localEulerAnglesRaw.z", rotZ);
        clip.SetCurve(target, typeof(Transform), "localScale.y", scaleY);
        SetLoopClip(clip, false);
        return SaveOrOverwriteClip(path, clip);
    }

    private static AnimationClip CreateTroopDeathClip(string path) {
        var clip = new AnimationClip { name = "Troop_Death", frameRate = 30f };
        const string target = "VisualRoot/AnimPivot";

        var posY = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.14f, 0.14f),
            new Keyframe(0.45f, -0.06f)
        );
        var rotZ = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.45f, 82f)
        );
        var scaleY = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(0.45f, 0.85f)
        );

        clip.SetCurve(target, typeof(Transform), "localPosition.x", AnimationCurve.Constant(0f, 0.45f, -0.12f));
        clip.SetCurve(target, typeof(Transform), "localPosition.y", posY);
        clip.SetCurve(target, typeof(Transform), "localEulerAnglesRaw.z", rotZ);
        clip.SetCurve(target, typeof(Transform), "localScale.y", scaleY);
        SetLoopClip(clip, false);
        return SaveOrOverwriteClip(path, clip);
    }

    private static void BuildTroopController(string controllerPath, AnimationClip idle, AnimationClip move, AnimationClip attack, AnimationClip death) {
        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);

        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

        var rootSm = controller.layers[0].stateMachine;
        var idleState = rootSm.AddState("Idle");
        idleState.motion = idle;
        rootSm.defaultState = idleState;

        var moveState = rootSm.AddState("Move");
        moveState.motion = move;

        var attackState = rootSm.AddState("Attack");
        attackState.motion = attack;

        var deathState = rootSm.AddState("Death");
        deathState.motion = death;

        var toMove = idleState.AddTransition(moveState);
        toMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        toMove.hasExitTime = false;
        toMove.duration = 0.06f;

        var toIdle = moveState.AddTransition(idleState);
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
        toIdle.hasExitTime = false;
        toIdle.duration = 0.06f;

        var anyToAttack = rootSm.AddAnyStateTransition(attackState);
        anyToAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        anyToAttack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
        anyToAttack.hasExitTime = false;
        anyToAttack.duration = 0.04f;

        var attackToMove = attackState.AddTransition(moveState);
        attackToMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        attackToMove.hasExitTime = true;
        attackToMove.exitTime = 0.92f;
        attackToMove.duration = 0.05f;

        var attackToIdle = attackState.AddTransition(idleState);
        attackToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
        attackToIdle.hasExitTime = true;
        attackToIdle.exitTime = 0.92f;
        attackToIdle.duration = 0.05f;

        var anyToDeath = rootSm.AddAnyStateTransition(deathState);
        anyToDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
        anyToDeath.hasExitTime = false;
        anyToDeath.canTransitionToSelf = false;
        anyToDeath.duration = 0.05f;

        var deathToIdle = deathState.AddTransition(idleState);
        deathToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
        deathToIdle.hasExitTime = false;
        deathToIdle.duration = 0.02f;

        EditorUtility.SetDirty(controller);
    }

    private static void BuildBoneTitanController(string controllerPath) {
        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);

        const string animBase = "Assets/Dark fantasy - popular enemies- Free Sample/Skeleton/Animations/";
        var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(animBase + "Skeleton_Idle.anim");
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(animBase + "Skeleton_Walking.anim");
        var cleave = AssetDatabase.LoadAssetAtPath<AnimationClip>(animBase + "Skeleton_Attack.anim");
        var stomp = AssetDatabase.LoadAssetAtPath<AnimationClip>(animBase + "Skeleton_Attack_2.anim");
        var die = AssetDatabase.LoadAssetAtPath<AnimationClip>(animBase + "Skeleton_Dying.anim");

        var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("SpecialAlt", AnimatorControllerParameterType.Trigger);

        var rootSm = controller.layers[0].stateMachine;
        var idleState = rootSm.AddState("Idle");
        idleState.motion = idle;
        rootSm.defaultState = idleState;

        var moveState = rootSm.AddState("Move");
        moveState.motion = walk;

        var attackState = rootSm.AddState("Attack");
        attackState.motion = cleave;

        var specialState = rootSm.AddState("Stomp");
        specialState.motion = stomp != null ? stomp : cleave;

        var deathState = rootSm.AddState("Death");
        deathState.motion = die;

        var toMove = idleState.AddTransition(moveState);
        toMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");
        toMove.hasExitTime = false;
        toMove.duration = 0.08f;

        var toIdle = moveState.AddTransition(idleState);
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");
        toIdle.hasExitTime = false;
        toIdle.duration = 0.08f;

        var anyAttack = rootSm.AddAnyStateTransition(attackState);
        anyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        anyAttack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
        anyAttack.hasExitTime = false;
        anyAttack.duration = 0.06f;

        var anyStomp = rootSm.AddAnyStateTransition(specialState);
        anyStomp.AddCondition(AnimatorConditionMode.If, 0f, "SpecialAlt");
        anyStomp.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDead");
        anyStomp.hasExitTime = false;
        anyStomp.duration = 0.06f;

        var atkDone = attackState.AddTransition(idleState);
        atkDone.hasExitTime = true;
        atkDone.exitTime = 0.92f;
        atkDone.duration = 0.08f;

        var stompDone = specialState.AddTransition(idleState);
        stompDone.hasExitTime = true;
        stompDone.exitTime = 0.92f;
        stompDone.duration = 0.08f;

        var anyDeath = rootSm.AddAnyStateTransition(deathState);
        anyDeath.AddCondition(AnimatorConditionMode.If, 0f, "IsDead");
        anyDeath.hasExitTime = false;
        anyDeath.canTransitionToSelf = false;
        anyDeath.duration = 0.05f;

        EditorUtility.SetDirty(controller);
    }

    public static void MoveAndUpgradeUIPrefabs() {
        Directory.CreateDirectory("Assets/Prefabs/UI");
        AssetDatabase.Refresh();

        Sprite cardFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.CardFrameGoldPath)
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(UIRoundedSpritePath);
        Sprite cardFrameSilver = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.CardFramePath)
            ?? cardFrame;
        Sprite portraitWell = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.PortraitWellPath)
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(UIRoundedSpritePath);
        Sprite pillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.PillBadgePath)
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(UIRoundedSpritePath);
        Sprite btnEmerald = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.BtnEmeraldPath)
            ?? AssetDatabase.LoadAssetAtPath<Sprite>(UIRoundedSpritePath);
        Sprite btnGold = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.BtnGoldPath)
            ?? btnEmerald;
        Sprite btnSlate = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.BtnSlatePath)
            ?? btnEmerald;
        Sprite energyIcon = AssetDatabase.LoadAssetAtPath<Sprite>(SiegeFrontUIArtBuilder.IconEnergyBoltPath);

        TMP_FontAsset font = ResolveDefaultTMPFont();
        var (headingMat, labelMat) = SiegeFrontUIArtBuilder.EnsureTMPMaterials(font);

        // Upgrade TroopButton.prefab (Clash Royale inspired tactical troop card)
        bool loadedExistingButton = File.Exists(TroopButtonPrefabPath);
        GameObject root = loadedExistingButton
            ? PrefabUtility.LoadPrefabContents(TroopButtonPrefabPath)
            : new GameObject("TroopButton", typeof(RectTransform));

        ClearChildrenImmediate(root.transform);

        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(140f, 162f);

        var bgImg = GetOrAdd<Image>(root);
        bgImg.sprite = cardFrame;
        bgImg.type = Image.Type.Sliced;
        bgImg.color = Color.white;

        var btn = GetOrAdd<Button>(root);
        btn.targetGraphic = bgImg;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        cb.disabledColor = new Color(0.70f, 0.72f, 0.76f, 1f);
        btn.colors = cb;

        var cg = GetOrAdd<CanvasGroup>(root);
        var juice = GetOrAdd<UIButtonJuice>(root);
        var troopBtn = GetOrAdd<TroopButton>(root);

        // Dark recessed portrait well
        var wellGo = CreateUIElement("PortraitWell", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 16f), new Vector2(116f, 90f));
        var wellImg = wellGo.AddComponent<Image>();
        wellImg.sprite = portraitWell;
        wellImg.type = Image.Type.Sliced;
        wellImg.color = Color.white;
        wellImg.raycastTarget = false;

        var portraitGo = CreateUIElement("Portrait", wellGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 82f));
        var portraitImg = portraitGo.AddComponent<Image>();
        portraitImg.preserveAspect = true;
        portraitImg.raycastTarget = false;

        // Crisp dark outlined name plate at bottom
        var nameTmp = CreateTMP("NameText", root.transform, font, "Troop", 16f, TextAlignmentOptions.Center,
            new Color(0.97f, 0.94f, 0.86f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 33f), new Vector2(-14f, 22f));
        nameTmp.fontStyle = FontStyles.Bold;
        nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
        nameTmp.enableAutoSizing = true;
        nameTmp.fontSizeMin = 10f;
        nameTmp.fontSizeMax = 16f;
        if (labelMat != null) nameTmp.fontSharedMaterial = labelMat;

        // Damage / armor tag (e.g. "SLASH · CLOTH") so counters are readable mid-battle
        var typeTmp = CreateTMP("TypeText", root.transform, font, "SLASH · CLOTH", 12f, TextAlignmentOptions.Center,
            Color.white, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(-14f, 16f));
        typeTmp.fontStyle = FontStyles.Bold;
        typeTmp.textWrappingMode = TextWrappingModes.NoWrap;
        typeTmp.enableAutoSizing = true;
        typeTmp.fontSizeMin = 9f;
        typeTmp.fontSizeMax = 12f;
        if (labelMat != null) typeTmp.fontSharedMaterial = labelMat;

        // Top-right arcane Energy Cost gem pill
        var costBg = CreateUIElement("CostBadge", root.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -18f), new Vector2(56f, 28f));
        var costBgImg = costBg.AddComponent<Image>();
        costBgImg.sprite = pillSprite;
        costBgImg.type = Image.Type.Sliced;
        costBgImg.color = new Color(0.14f, 0.72f, 0.96f, 1f);
        costBgImg.raycastTarget = false;
        if (energyIcon != null) {
            var eIconGo = CreateUIElement("BoltIcon", costBg.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(13f, 0f), new Vector2(16f, 18f));
            var eIconImg = eIconGo.AddComponent<Image>();
            eIconImg.sprite = energyIcon;
            eIconImg.preserveAspect = true;
            eIconImg.raycastTarget = false;
        }
        var costTmp = CreateTMP("CostText", costBg.transform, font, "10", 16f, TextAlignmentOptions.Center, Color.white,
            Vector2.zero, Vector2.one, new Vector2(7f, 0f), new Vector2(-14f, 0f));
        costTmp.fontStyle = FontStyles.Bold;
        if (labelMat != null) costTmp.fontSharedMaterial = labelMat;

        // Top-left golden Level badge
        var lvlBg = CreateUIElement("LevelBadge", root.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(31f, -18f), new Vector2(56f, 26f));
        var lvlBgImg = lvlBg.AddComponent<Image>();
        lvlBgImg.sprite = pillSprite;
        lvlBgImg.type = Image.Type.Sliced;
        lvlBgImg.color = new Color(0.95f, 0.72f, 0.16f, 1f);
        lvlBgImg.raycastTarget = false;
        var lvlTmp = CreateTMP("LevelText", lvlBg.transform, font, "Lv.1", 14f, TextAlignmentOptions.Center, new Color(0.12f, 0.08f, 0.02f, 1f),
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        lvlTmp.fontStyle = FontStyles.Bold;

        SetSerializedFields(troopBtn,
            ("myButton", btn),
            ("cardFrameImage", bgImg),
            ("costBadgeImage", costBgImg),
            ("buttonJuice", juice),
            ("costText", costTmp),
            ("nameText", nameTmp),
            ("levelText", lvlTmp),
            ("typeText", typeTmp),
            ("iconImage", portraitImg),
            ("canvasGroup", cg)
        );

        PrefabUtility.SaveAsPrefabAsset(root, TroopButtonPrefabPath);
        if (loadedExistingButton) PrefabUtility.UnloadPrefabContents(root);
        else UnityEngine.Object.DestroyImmediate(root);

        // Build UpgradeShopCard.prefab (Wide Armory Card with recessed portrait well & 3D action CTA)
        var cardRoot = new GameObject("UpgradeShopCard", typeof(RectTransform));
        var cardRt = cardRoot.GetComponent<RectTransform>();
        cardRt.sizeDelta = new Vector2(850f, 122f);

        var cardBg = cardRoot.AddComponent<Image>();
        cardBg.sprite = cardFrameSilver;
        cardBg.type = Image.Type.Sliced;
        cardBg.color = Color.white;

        var le = cardRoot.AddComponent<LayoutElement>();
        le.preferredWidth = 850f;
        le.preferredHeight = 122f;
        le.minHeight = 122f;

        var cardWellGo = CreateUIElement("PortraitWell", cardRoot.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(96f, 96f));
        var cardWellImg = cardWellGo.AddComponent<Image>();
        cardWellImg.sprite = portraitWell;
        cardWellImg.type = Image.Type.Sliced;
        cardWellImg.color = Color.white;
        cardWellImg.raycastTarget = false;

        var cardPortraitGo = CreateUIElement("Portrait", cardWellGo.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12f, -12f));
        var cardPortrait = cardPortraitGo.AddComponent<Image>();
        cardPortrait.preserveAspect = true;
        cardPortrait.raycastTarget = false;

        var cName = CreateTMP("NameText", cardRoot.transform, font, "Sword • 10 Energy", 23f, TextAlignmentOptions.Left,
            new Color(0.98f, 0.95f, 0.88f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(370f, 28f), new Vector2(480f, 34f));
        cName.fontStyle = FontStyles.Bold;
        if (headingMat != null) cName.fontSharedMaterial = headingMat;

        var cStats = CreateTMP("StatsText", cardRoot.transform, font, "HP 120   |   DMG 20   |   Unarmored", 16f, TextAlignmentOptions.Left,
            new Color(0.76f, 0.85f, 0.96f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(370f, -4f), new Vector2(480f, 28f));
        cStats.textWrappingMode = TextWrappingModes.NoWrap;
        cStats.enableAutoSizing = true;
        cStats.fontSizeMin = 11f;
        cStats.fontSizeMax = 16f;
        if (labelMat != null) cStats.fontSharedMaterial = labelMat;

        var cLevel = CreateTMP("LevelText", cardRoot.transform, font, "LV 1 / 10   (+12% per level)", 16f, TextAlignmentOptions.Left,
            new Color(0.54f, 0.90f, 1f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(370f, -34f), new Vector2(480f, 26f));
        cLevel.fontStyle = FontStyles.Bold;
        if (labelMat != null) cLevel.fontSharedMaterial = labelMat;

        var actionGo = CreateUIElement("ActionButton", cardRoot.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-116f, 0f), new Vector2(204f, 66f));
        var actionImg = actionGo.AddComponent<Image>();
        actionImg.sprite = btnEmerald;
        actionImg.type = Image.Type.Sliced;
        actionImg.color = Color.white;
        var actionBtn = actionGo.AddComponent<Button>();
        actionBtn.targetGraphic = actionImg;
        var actionJuice = actionGo.AddComponent<UIButtonJuice>();
        var actionTmp = CreateTMP("Label", actionGo.transform, font, "UPGRADE  50 G", 20f, TextAlignmentOptions.Center, Color.white,
            Vector2.zero, Vector2.one, new Vector2(0f, 2f), new Vector2(-14f, -8f));
        actionTmp.fontStyle = FontStyles.Bold;
        if (headingMat != null) actionTmp.fontSharedMaterial = headingMat;

        var cardComp = cardRoot.AddComponent<UpgradeShopCardUI>();
        SetSerializedFields(cardComp,
            ("cardFrameImage", cardBg),
            ("portraitImage", cardPortrait),
            ("nameText", cName),
            ("statsText", cStats),
            ("levelText", cLevel),
            ("actionButton", actionBtn),
            ("actionButtonImage", actionImg),
            ("upgradeSprite", btnEmerald),
            ("unlockSprite", btnGold),
            ("disabledSprite", btnSlate),
            ("actionJuice", actionJuice),
            ("actionButtonText", actionTmp)
        );

        PrefabUtility.SaveAsPrefabAsset(cardRoot, UpgradeShopCardPrefabPath);
        UnityEngine.Object.DestroyImmediate(cardRoot);
    }

    public static void UpgradeAllTroopPrefabs() {
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(TroopControllerPath);
        Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UIWhiteSpritePath);

        string[] troopGuids = AssetDatabase.FindAssets("t:TroopData", new[] { "Assets/ScriptableObjects" });
        var portraitLookup = BuildPortraitLookup();

        foreach (string guid in troopGuids) {
            string soPath = AssetDatabase.GUIDToAssetPath(guid);
            TroopData data = AssetDatabase.LoadAssetAtPath<TroopData>(soPath);
            if (data == null) continue;

            bool isPlayer = soPath.Contains("PlayerTroops");
            int targetLayer = isPlayer ? PlayerLayer : EnemyLayer;

            // Ensure portrait icon assigned and cleanly bound to the active Single portrait sprite
            if (portraitLookup.TryGetValue(data.TroopName, out Sprite icon) &&
                (data.TroopIcon == null || (isPlayer && data.TroopIcon != icon))) {
                SetSerializedFields(data, ("troopIcon", icon));
                EditorUtility.SetDirty(data);
            }

            string expectedPrefabPath = isPlayer
                ? $"Assets/Prefabs/Player/{data.TroopName}.prefab"
                : $"Assets/Prefabs/Enemy/{data.TroopName}.prefab";

            GameObject prefabAsset = data.Prefab != null ? data.Prefab : AssetDatabase.LoadAssetAtPath<GameObject>(expectedPrefabPath);
            if (prefabAsset == null) {
                Debug.LogWarning($"[AssetBuilder] Prefab missing for TroopData {data.TroopName}");
                continue;
            }

            string prefabPath = AssetDatabase.GetAssetPath(prefabAsset);
            if (data.Prefab == null) {
                SetSerializedFields(data, ("prefab", prefabAsset));
                EditorUtility.SetDirty(data);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try {
                SetLayerRecursive(root, targetLayer);

                // Remove old non-poolable Health
                var oldHealth = root.GetComponent<MyLib.Combat.Health>();
                if (oldHealth != null) UnityEngine.Object.DestroyImmediate(oldHealth);

                var unitHealth = GetOrAdd<UnitHealth>(root);
                SetSerializedFields(unitHealth, ("maxHealth", data.MaxHealth));

                // Ensure VisualRoot / AnimPivot hierarchy
                Transform visualRoot = EnsureVisualHierarchy(root.transform, targetLayer);

                // Ensure Animator & SortingGroup & HitFlash
                var anim = GetOrAdd<Animator>(root);
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var sg = GetOrAdd<SortingGroup>(root);
                sg.sortingOrder = 0;

                var hitFlash = GetOrAdd<SpriteHitFlash>(root);
                var statusMgr = GetOrAdd<StatusEffectManager>(root);

                var movement = GetOrAdd<TroopMovement>(root);
                SetSerializedFields(movement, ("visualRoot", visualRoot));

                var combat = GetOrAdd<TroopCombat>(root);

                var healthBar = EnsureWorldHealthBar(root.transform, unitHealth, whiteSprite,
                    isPlayer ? new Color(0.24f, 0.88f, 0.42f, 1f) : new Color(0.95f, 0.28f, 0.28f, 1f),
                    1.05f, 1.45f, targetLayer);

                var brain = GetOrAdd<TroopBrain>(root);
                SetSerializedFields(brain,
                    ("data", data),
                    ("healthComponent", unitHealth),
                    ("animator", anim),
                    ("sortingGroup", sg),
                    ("hitFlash", hitFlash)
                );

                // Ensure Collider2D exists
                if (root.GetComponent<Collider2D>() == null) {
                    var box = root.AddComponent<BoxCollider2D>();
                    box.offset = new Vector2(0f, 0.55f);
                    box.size = new Vector2(0.75f, 1.0f);
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            } finally {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    public static void BuildOrUpgradeAllBossPrefabs() {
        Directory.CreateDirectory("Assets/Prefabs/Enemy/Boss");

        BuildLayerLabBossPrefab<SlimeQueen>(
            "Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab",
            "Assets/Layer Lab/2D Characters-CasualMonsters/Prefabs/green_slime_king.prefab",
            "Assets/ScriptableObjects/EnemyTroops/Boss/SlimeQueen.asset",
            new Vector3(1.65f, 1.65f, 1f),
            new Color(0.92f, 0.65f, 1f, 1f),
            new Vector2(1.55f, 1.75f),
            1.75f, 2.25f
        );

        BuildLayerLabBossPrefab<GoblinKing>(
            "Assets/Prefabs/Enemy/Boss/GoblinKing.prefab",
            "Assets/Layer Lab/2D Characters-CasualMonsters/Prefabs/green_goblin_warrior.prefab",
            "Assets/ScriptableObjects/EnemyTroops/Boss/GoblinKing.asset",
            new Vector3(1.75f, 1.75f, 1f),
            new Color(1f, 0.78f, 0.42f, 1f),
            new Vector2(1.45f, 2.0f),
            1.65f, 2.35f
        );

        BuildLayerLabBossPrefab<Necromancer>(
            "Assets/Prefabs/Enemy/Boss/Necromancer.prefab",
            "Assets/Layer Lab/2D Characters-CasualMonsters/Prefabs/posion_skull_warrior.prefab",
            "Assets/ScriptableObjects/EnemyTroops/Boss/Necromancer.asset",
            new Vector3(1.70f, 1.70f, 1f),
            new Color(0.76f, 0.54f, 1f, 1f),
            new Vector2(1.4f, 1.95f),
            1.60f, 2.3f
        );

        BuildBoneTitanPrefab();
    }

    private static void BuildLayerLabBossPrefab<T>(
        string outPrefabPath,
        string sourceVisualPrefabPath,
        string bossDataPath,
        Vector3 visualScale,
        Color bossTint,
        Vector2 colliderSize,
        float hpBarWidth,
        float hpBarHeightY) where T : MonoBehaviour {

        BossData bossData = AssetDatabase.LoadAssetAtPath<BossData>(bossDataPath);
        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(TroopControllerPath);
        Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UIWhiteSpritePath);

        GameObject sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(sourceVisualPrefabPath);
        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(outPrefabPath));
        root.layer = EnemyLayer;

        var visualRoot = new GameObject("VisualRoot");
        visualRoot.layer = EnemyLayer;
        visualRoot.transform.SetParent(root.transform, false);
        visualRoot.transform.localScale = new Vector3(-Mathf.Abs(visualScale.x), Mathf.Abs(visualScale.y), visualScale.z);

        var animPivot = new GameObject("AnimPivot");
        animPivot.layer = EnemyLayer;
        animPivot.transform.SetParent(visualRoot.transform, false);

        Transform foundShadow = null;
        if (sourcePrefab != null) {
            GameObject instance = UnityEngine.Object.Instantiate(sourcePrefab);
            for (int i = instance.transform.childCount - 1; i >= 0; i--) {
                Transform child = instance.transform.GetChild(i);
                if (child.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0) {
                    child.SetParent(visualRoot.transform, true);
                    foundShadow = child;
                } else {
                    child.SetParent(animPivot.transform, true);
                }
            }
            UnityEngine.Object.DestroyImmediate(instance);
        }

        if (foundShadow == null) {
            var shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(visualRoot.transform, false);
            var sr = shadowGo.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(UICircleSpritePath);
            sr.color = new Color(0f, 0f, 0f, 0.35f);
            sr.sortingOrder = 0;
            shadowGo.transform.localScale = new Vector3(1.5f, 0.45f, 1f);
            foundShadow = shadowGo.transform;
        }

        SetLayerRecursive(root, EnemyLayer);

        // Apply subtle royal boss tint to SpriteRenderers (except shadow)
        foreach (var sr in animPivot.GetComponentsInChildren<SpriteRenderer>(true)) {
            sr.color = bossTint;
        }

        var col = root.AddComponent<BoxCollider2D>();
        col.offset = new Vector2(0f, colliderSize.y * 0.5f);
        col.size = colliderSize;

        var sg = root.AddComponent<SortingGroup>();
        var unitHealth = root.AddComponent<UnitHealth>();
        SetSerializedFields(unitHealth, ("maxHealth", bossData != null ? bossData.MaxHealth : 1200));

        var anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var hitFlash = root.AddComponent<SpriteHitFlash>();
        EnsureWorldHealthBar(root.transform, unitHealth, whiteSprite, new Color(0.95f, 0.22f, 0.35f, 1f), hpBarWidth, hpBarHeightY, EnemyLayer);

        var boss = root.AddComponent<T>();
        SetSerializedFields(boss,
            ("healthComponent", unitHealth),
            ("bossData", bossData),
            ("animator", anim),
            ("sortingGroup", sg),
            ("hitFlash", hitFlash),
            ("visualsTransform", visualRoot.transform),
            ("shadowTransform", foundShadow),
            ("enemyLayer", (LayerMask)(1 << PlayerLayer)),
            ("allyLayer", (LayerMask)(1 << EnemyLayer))
        );

        PrefabUtility.SaveAsPrefabAsset(root, outPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static void BuildBoneTitanPrefab() {
        const string outPath = "Assets/Prefabs/Enemy/Boss/BoneTitan.prefab";
        const string skeletonPsbPath = "Assets/Dark fantasy - popular enemies- Free Sample/Skeleton/Sprite/skeleton.psb";
        BossData bossData = AssetDatabase.LoadAssetAtPath<BossData>("Assets/ScriptableObjects/EnemyTroops/Boss/BoneTitan.asset");
        RuntimeAnimatorController boneCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BoneTitanControllerPath);
        Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(UIWhiteSpritePath);
        GameObject psbAsset = AssetDatabase.LoadAssetAtPath<GameObject>(skeletonPsbPath);

        GameObject root = new GameObject("BoneTitan");
        root.layer = EnemyLayer;

        var visualRoot = new GameObject("VisualRoot");
        visualRoot.layer = EnemyLayer;
        visualRoot.transform.SetParent(root.transform, false);
        // Normalize VisualRoot scale so BossCombatHelper flips BoneTitan identically to all Layer Lab bosses
        visualRoot.transform.localScale = new Vector3(-2.1f, 2.1f, 1f);

        Animator rigAnimator = null;
        if (psbAsset != null) {
            GameObject skel = (GameObject)PrefabUtility.InstantiatePrefab(psbAsset, visualRoot.transform);
            skel.name = "SkeletonRig";
            skel.transform.localPosition = Vector3.zero;
            skel.transform.localScale = Vector3.one;
            SetLayerRecursive(skel, EnemyLayer);
            foreach (var sr in skel.GetComponentsInChildren<SpriteRenderer>(true)) {
                sr.color = new Color(0.95f, 0.68f, 0.68f, 1f);
            }
            rigAnimator = GetOrAdd<Animator>(skel);
            rigAnimator.runtimeAnimatorController = boneCtrl;
            rigAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        var col = root.AddComponent<BoxCollider2D>();
        col.offset = new Vector2(0f, 1.25f);
        col.size = new Vector2(1.7f, 2.5f);

        var sg = root.AddComponent<SortingGroup>();
        var unitHealth = root.AddComponent<UnitHealth>();
        SetSerializedFields(unitHealth, ("maxHealth", bossData != null ? bossData.MaxHealth : 3000));

        var hitFlash = root.AddComponent<SpriteHitFlash>();
        EnsureWorldHealthBar(root.transform, unitHealth, whiteSprite, new Color(0.92f, 0.16f, 0.25f, 1f), 1.85f, 2.75f, EnemyLayer);

        var titan = root.AddComponent<BoneTitan>();
        SetSerializedFields(titan,
            ("healthComponent", unitHealth),
            ("bossData", bossData),
            ("animator", rigAnimator),
            ("sortingGroup", sg),
            ("hitFlash", hitFlash),
            ("visualsTransform", visualRoot.transform),
            ("enemyLayer", (LayerMask)(1 << PlayerLayer))
        );

        PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    private static Transform EnsureVisualHierarchy(Transform root, int targetLayer) {
        Transform visualRoot = root.Find("VisualRoot");
        if (visualRoot == null) {
            var vrGo = new GameObject("VisualRoot");
            vrGo.layer = targetLayer;
            vrGo.transform.SetParent(root, false);
            visualRoot = vrGo.transform;

            var apGo = new GameObject("AnimPivot");
            apGo.layer = targetLayer;
            apGo.transform.SetParent(visualRoot, false);

            var children = new List<Transform>();
            for (int i = 0; i < root.childCount; i++) {
                Transform c = root.GetChild(i);
                if (c != visualRoot && c.name != "WorldHealthBar") {
                    children.Add(c);
                }
            }

            foreach (Transform c in children) {
                if (c.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0) {
                    c.SetParent(visualRoot, true);
                } else {
                    c.SetParent(apGo.transform, true);
                }
            }
        } else if (visualRoot.Find("AnimPivot") == null) {
            var apGo = new GameObject("AnimPivot");
            apGo.layer = targetLayer;
            apGo.transform.SetParent(visualRoot, false);

            var children = new List<Transform>();
            for (int i = 0; i < visualRoot.childCount; i++) {
                Transform c = visualRoot.GetChild(i);
                if (c != apGo.transform && c.name.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) < 0) {
                    children.Add(c);
                }
            }
            foreach (Transform c in children) {
                c.SetParent(apGo.transform, true);
            }
        }
        return visualRoot;
    }

    private static WorldHealthBar EnsureWorldHealthBar(Transform root, UnitHealth targetHealth, Sprite whiteSprite, Color fillColor, float width, float yOffset, int layer) {
        Transform oldBar = root.Find("WorldHealthBar");
        if (oldBar != null) UnityEngine.Object.DestroyImmediate(oldBar.gameObject);

        var barObj = new GameObject("WorldHealthBar");
        barObj.layer = layer;
        barObj.transform.SetParent(root, false);
        barObj.transform.localPosition = new Vector3(0f, yOffset, 0f);

        var bgGo = new GameObject("BarBg");
        bgGo.layer = layer;
        bgGo.transform.SetParent(barObj.transform, false);
        bgGo.transform.localScale = new Vector3(width + 0.06f, 0.14f, 1f);
        var bgSr = bgGo.AddComponent<SpriteRenderer>();
        bgSr.sprite = whiteSprite;
        bgSr.color = new Color(0.06f, 0.07f, 0.10f, 0.85f);
        bgSr.sortingOrder = 200;

        var fillGo = new GameObject("BarFill");
        fillGo.layer = layer;
        fillGo.transform.SetParent(barObj.transform, false);
        fillGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        fillGo.transform.localScale = new Vector3(width, 0.09f, 1f);
        var fillSr = fillGo.AddComponent<SpriteRenderer>();
        fillSr.sprite = whiteSprite;
        fillSr.color = fillColor;
        fillSr.sortingOrder = 201;

        var whb = root.gameObject.GetComponent<WorldHealthBar>() ?? root.gameObject.AddComponent<WorldHealthBar>();
        SetSerializedFields(whb,
            ("healthTarget", targetHealth),
            ("barRoot", barObj.transform),
            ("fillTransform", fillGo.transform),
            ("bgRenderer", bgSr),
            ("fillRenderer", fillSr),
            ("baseWidth", width)
        );
        return whb;
    }

    private static Dictionary<string, Sprite> BuildPortraitLookup() {
        var map = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { "Assets/_Assets/UI_Portraits" });
        foreach (string g in guids) {
            string p = AssetDatabase.GUIDToAssetPath(g);
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(p);
            if (s != null) {
                map[Path.GetFileNameWithoutExtension(p)] = s;
            }
        }
        return map;
    }

    public static void SetLayerRecursive(GameObject obj, int layer) {
        obj.layer = layer;
        foreach (Transform child in obj.transform) {
            SetLayerRecursive(child.gameObject, layer);
        }
    }

    public static T GetOrAdd<T>(GameObject go) where T : Component {
        return go.TryGetComponent(out T comp) ? comp : go.AddComponent<T>();
    }

    public static void ClearChildrenImmediate(Transform parent) {
        for (int i = parent.childCount - 1; i >= 0; i--) {
            UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }

    public static GameObject CreateUIElement(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta) {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return go;
    }

    public static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, string text, float size,
        TextAlignmentOptions align, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta) {
        var go = CreateUIElement(name, parent, anchorMin, anchorMax, anchoredPos, sizeDelta);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        return tmp;
    }

    public static void SetSerializedFields(UnityEngine.Object target, params (string fieldName, object value)[] assignments) {
        if (target == null) return;
        var so = new SerializedObject(target);
        foreach (var (fieldName, val) in assignments) {
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null) continue;

            switch (prop.propertyType) {
                case SerializedPropertyType.Integer:
                    if (val is LayerMask mask) prop.intValue = mask.value;
                    else prop.intValue = Convert.ToInt32(val);
                    break;
                case SerializedPropertyType.Boolean:
                    prop.boolValue = Convert.ToBoolean(val);
                    break;
                case SerializedPropertyType.Float:
                    prop.floatValue = Convert.ToSingle(val);
                    break;
                case SerializedPropertyType.String:
                    prop.stringValue = val?.ToString() ?? string.Empty;
                    break;
                case SerializedPropertyType.LayerMask:
                    prop.intValue = val is LayerMask lm ? lm.value : Convert.ToInt32(val);
                    break;
                case SerializedPropertyType.Enum:
                    prop.enumValueIndex = Convert.ToInt32(val);
                    break;
                case SerializedPropertyType.ObjectReference:
                    prop.objectReferenceValue = val as UnityEngine.Object;
                    break;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
