# Siege Front — Manual Completion & Release Guide

Welcome! All core C# gameplay systems, UI flows (including Quit confirmation & Back navigation), 40 campaign waves, 4 multi-state bosses, pooled combat VFX/popups, audio routing, asynchronous JSON persistence, notch/orientation-flip safe areas, repository cleanup, automated EditMode + PlayMode integration tests, and scene wiring for **Siege Front** are complete and verified in Unity `6000.5.1f1`.

This guide documents **every task that still requires your manual action** (external accounts, Android build signing, third-party ad/billing SDKs, optional replacement of temporary placeholder art/audio, device testing, and Google Play Console publishing). It is written step-by-step so you can follow it even if you are newer to Unity or Android publishing.

---

## Dependency Graph & Order of Completion

Follow the phases in order so later steps do not fail due to missing identifiers, packages, or signing keys:

```text
[1. Priority 0: Android Identity & Keystore]
       │  (Sets Package Name, Icons, Version Code, Signing Keystore)
       ▼
[2. Priority 1: AdMob & Unity IAP SDK Setup]
       │  (Requires Package Name; needs AdMob App ID + Play Console Product ID)
       ▼
[3. Priority 2: Replace Placeholder Audio, UI Art, Boss Art & Animations]
       │  (Swap clips/sprites/prefabs WITHOUT erasing scene bindings)
       ▼
[4. Priority 3: Build Test APK / AAB & Playtest on Physical Android Device]
       │  (Verify touch layout, Landscape Left/Right notches, Quit flow, 60 FPS, ads, IAP, saves)
       ▼
[5. Priority 3B: Google Play Console Upload & Store Listing Compliance]
       │  (Privacy Policy, Data Safety, Content Rating, Store Graphics)
       ▼
[6. Priority 4: Optional Campaign & Economy Balance Tuning]
```

> **CRITICAL WARNING BEFORE YOU EDIT ASSETS OR SCENE WIRING:**
> Do **not** click `Tools > SiegeFront > Run Complete Project Setup (All Milestones)` after manually swapping custom audio clips or UI sprites on scene objects or prefabs. That one-click automation script (`Assets/Scripts/Editor/SiegeFrontSceneBuilder.cs`) rebuilds `Assets/Scenes/GameScene.unity`, regenerates the 13 placeholder `.wav` files in `Assets/_Assets/Audio/Placeholders/`, regenerates the 25 UI PNGs (`22` medieval-fantasy UI sprites + `3` legacy primitives) and 2 TMP material presets in `Assets/_Assets/Sprites/UI/`, re-crops `Assets/_Assets/UI_Portraits/Man_*.png`, and rebinds Inspector references back to default asset paths. If you want automation scripts to preserve custom assets permanently, update the asset paths inside `Assets/Scripts/Editor/SiegeFrontSceneBuilder.cs`, `Assets/Scripts/Editor/SiegeFrontAssetBuilder.cs`, and `Assets/Scripts/Editor/SiegeFrontUIArtBuilder.cs` first. For full details on custom UI art and font swapping, see [UI_ASSET_REPLACEMENT_GUIDE.md](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/UI_ASSET_REPLACEMENT_GUIDE.md).

---

## Current Project Baseline (Verified State)

| Setting / Component | Current Value in Project | Target Before Release |
| :--- | :--- | :--- |
| Unity Version | `6000.5.1f1` | Keep `6000.5.1f1` |
| Active Build Profile | `Assets/Settings/Build Profiles/Android™.asset` (**Android** active) | Keep **Android** active |
| Main Playable Scene | `Assets/Scenes/GameScene.unity` (only scene, enabled at index `0`; obsolete `TestingScene`/`PhotoBooth` removed) | Keep enabled as index `0` |
| Company / Product Name | `DefaultCompany` / `Siegefront` | Set Studio Name & `Siege Front` |
| Android Package Name | Not yet set (`overrideDefaultApplicationIdentifier: 1`, only `Standalone` set) | e.g. `com.yourstudio.siegefront` |
| Android Min / Target SDK | Min SDK `26` (Android 8.0), Target SDK `Automatic` | Keep Min `26`; Target latest Play requirement |
| Scripting Backend & CPU | `IL2CPP` + `ARM64` (already configured!) | Keep `IL2CPP` + `ARM64` |
| Orientation & Notch Handling | Landscape Left & Right enabled (`AutoRotation`), Portrait disabled, `androidRenderOutsideSafeArea: 1`; `ScaleWithScreenSize` (`1920x1080`) + [`SafeAreaFitter`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/UI/SafeAreaFitter.cs) re-anchors all UI on `Screen.safeArea` & orientation flips | Keep configured & verify on device |
| Quit & Back Navigation | Complete ([`QuitUI.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/UI/QuitUI.cs) wired to `MenuQuitBtn`, `PauseQuitBtn`, and Android Back / `Escape` via New Input System; flushes [`SaveManager.FlushPendingSaves()`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/SaveSystem/SaveManager.cs) before exit) | Verify on Android device |
| Release Keystore | `androidUseCustomKeystore: 0` (Debug signing only) | Create & back up `.keystore` |
| App Icons & Banners | Empty (`m_BuildTargetIcons` / `m_BuildTargetPlatformIcons` unassigned) | Assign Adaptive + Legacy Icons |
| Monetization SDKs | Simulated preview UI (`MonetizationManager.cs`, no SDK installed) | Install AdMob + Unity In-App Purchasing |
| Debug Hotkeys | `GameDebugController.cs` wrapped in `#if UNITY_EDITOR` (`X` = Wave 1, `G` = +500 Gold) | Safe (automatically stripped from Android builds) |

---

## Priority 0 — Critical Android Build & Identity Setup (Required Before Any Store Upload)

### Task 0.1 — Verify Android Build Support Modules & External Tools
- **What is incomplete & why:** The project's active Build Profile is already set to **Android** (`Assets/Settings/Build Profiles/Android™.asset`) and Android settings are partially configured in `ProjectSettings/ProjectSettings.asset`, but building an `.apk` or `.aab` requires Unity's **Android Build Support** module (Android SDK, NDK, OpenJDK, Gradle) installed on your PC.
- **Required software:** Unity Hub + Unity `6000.5.1f1` with **Android Build Support** (including **OpenJDK** and **Android SDK & NDK Tools**).
- **Step-by-step instructions:**
  1. Open **Unity Hub** -> **Installs** -> click the gear icon next to `6000.5.1f1` -> **Add Modules**.
  2. Check **Android Build Support**, expand it, and ensure **Android SDK & NDK Tools** and **OpenJDK** are checked, then click **Install**.
  3. Open the `Siegefront` project in Unity Editor.
  4. In the top menu bar, open **`File > Build Profiles`** (or **`File > Build Settings`** in older layouts).
  5. Under **Platforms**, confirm **`Android`** shows as **`Active`** (click **`Switch Platform`** only if another platform is active on your machine).
  6. Confirm **Scene List** contains `Assets/Scenes/GameScene.unity` checked at index `0`.
- **How to verify:** In `File > Build Profiles`, **Android** shows as **`Active`**, and clicking **`Edit > Preferences > External Tools`** shows green/valid paths for JDK, Android SDK, Android NDK, and Gradle.

### Task 0.2 — Set Studio Name, Product Title, Android Package Name & Version
- **What is incomplete & why:** `ProjectSettings/ProjectSettings.asset` currently lists `companyName: DefaultCompany`, `productName: Siegefront`, and no Android-specific `applicationIdentifier` (Google Play requires a globally unique reverse-domain package ID).
- **Exact Unity location:** **`Edit > Project Settings > Player`** (select the **Android robot tab**).
- **Step-by-step instructions:**
  1. At the top of **`Player`** settings:
     - **Company Name:** Change from `DefaultCompany` to your studio or developer name (e.g., `BeersDev` or your own brand).
     - **Product Name:** Change from `Siegefront` to `Siege Front` (or keep `Siegefront`).
  2. Switch to the **Android** icon tab, expand **`Other Settings > Identification`**:
     - **Override Default Package Name:** Check/enable if needed, or uncheck to auto-generate, and explicitly set **Package Name** to a unique lowercase ID such as `com.yourname.siegefront` (only letters, numbers, underscores; at least 2 dots). **Write this down — it can never be changed after publishing on Google Play.**
     - **Version:** `1.0.0` (player-facing string).
     - **Bundle Version Code:** `1` (must increment by +1 every time you upload a new `.aab` to Google Play).
     - **Minimum API Level:** `Android 8.0 'Oreo' (API level 26)` (already `26`).
     - **Target API Level:** Leave `Automatic (highest installed)` or select the API level currently mandated by Google Play Console (e.g., API 35/36 for 2026+ submissions).
  3. Under **`Other Settings > Configuration`**:
     - Confirm **Scripting Backend** = `IL2CPP`.
     - Confirm **Api Compatibility Level** = `.NET Standard 2.1`.
     - Confirm **Target Architectures** = **`ARM64` checked** (required by Google Play; do not leave ARMv7-only).
- **How to verify:** Save (`Ctrl+S`), open `ProjectSettings/ProjectSettings.asset` (or inspect `Player Settings`), and verify `applicationIdentifier.Android` shows your custom `com.<studio>.siegefront`.

### Task 0.3 — Create & Configure an Android Release Keystore
- **What is incomplete & why:** `androidUseCustomKeystore` is currently `0`. Google Play rejects unsigned/debug-signed bundles.
- **Exact Unity location:** **`Edit > Project Settings > Player` (Android tab) > `Publishing Settings`**.
- **Step-by-step instructions:**
  1. Expand **`Publishing Settings`**.
  2. Click **`Keystore Manager...`**.
  3. Click **`Keystore... > Create New > Anywhere...`**.
  4. Choose a safe folder **outside** or safely excluded from public sharing (for example `C:/Users/<you>/AndroidKeys/siegefront-release.keystore`). **Never lose this file or its passwords — if lost, you cannot update your app on Google Play.**
  5. Enter a strong **Keystore Password** and **Confirm Password**.
  6. Under **New Key Values**:
     - **Alias:** `siegefront_release`
     - **Password / Confirm:** Enter a strong key password.
     - **Validity (years):** `50` (minimum 25+ recommended).
     - Fill at least **First and Last Name** or **Organization** (other fields optional).
  7. Click **`Add Key`**, then click **`Yes`** when Unity asks whether to set this as your project keystore and key.
  8. Back up the `.keystore` file and both passwords in a password manager + offline USB/cloud backup immediately.
  9. Note: Whenever you reopen Unity to make a release build, re-enter the keystore/key passwords in **Publishing Settings** (Unity clears passwords from memory when restarting).
- **How to verify:** In **`Publishing Settings`**, **Custom Keystore** is checked, **Keystore Path** points to `.keystore`, and **Project Key Alias** shows `siegefront_release`.

### Task 0.4 — Configure App Icons & Splash Screen
- **What is incomplete & why:** Android Adaptive/Round/Legacy icon slots in `ProjectSettings/ProjectSettings.asset` are empty, and the Unity Splash Screen still has `Default Company` branding / optional Unity logo configuration.
- **Existing project asset:** `Assets/_Assets/UI/BeerStudios_Horizontal_Dark.png` (Splash Screen) and `Assets/_Assets/UI/BeerStudios_Mark.png` (`MainMenuPanel/StudioBadge`). Legacy `Logo2.png` has been removed.
- **Step-by-step instructions:**
  1. Prepare a clean square `1024x1024` `.png` icon for Siege Front (and optionally separate background + foreground transparent PNG layers for Android Adaptive Icons, keeping main artwork inside the center 66% safe zone).
  2. Copy it into `Assets/_Assets/UI/AppIcon.png`, select it in the **Project** window, and in the **Inspector** set:
     - **Texture Type:** `Sprite (2D and UI)` (or `Default`), **Max Size:** `1024`, click **Apply**.
  3. Go to **`Edit > Project Settings > Player` (Android tab) > `Icon`**:
     - Enable **`Override for Android`**.
     - Expand **`Adaptive Icons`** -> assign Background & Foreground (e.g., solid/textured slate square background + Siege Front emblem/helmet foreground), OR assign `AppIcon` to **Round** & **Legacy** icon slots.
  4. Expand **`Splash Image`**:
     - Review **`m_ShowUnitySplashScreen`** (Unity Personal/Pro dependent; preview with **`Preview`** button in Inspector) and ensure `Assets/_Assets/UI/BeerStudios_Horizontal_Dark.png` displays cleanly on Beer Studios warm charcoal background `#161513`.
- **How to verify:** All red/empty warnings disappear in the **`Icon`** foldout, and installing a test build on Android displays the Siege Front icon on the home screen.

---

## Priority 1 — External Monetization SDK Integrations (AdMob & Google Play Billing)

Right now, monetization is **architecturally complete** behind clean C# interfaces ([`IAdService`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/IMonetizationServices.cs#L3-L11) and [`IIAPService`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/IMonetizationServices.cs#L13-L19)) and [`MonetizationManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs), with built-in simulated preview flows (`AdBannerBar` and `SimulatedAdOverlay` in `GameScene.unity`) so the game plays end-to-end offline.

The MDD calls for:
- **Banner Ad** (menu/post-wave only — hidden during active battle!).
- **Interstitial Ad** (every 3 waves, starting from Wave 3+, disabled forever once Remove Ads is bought).
- **Opt-In Rewarded Ads** (`"energy_surge"` for +30 Energy once per wave; `"double_gold"` for 2x gold once per victory).
- **Remove Ads Non-Consumable IAP (`$0.99`)** (`Product ID`: `com.siegefront.remove_ads`).

### Task 1.1 — Google Mobile Ads (AdMob) SDK Setup

- **Required accounts & downloads:**
  - Free **Google AdMob** account: [https://admob.google.com](https://admob.google.com)
  - Official **Google Mobile Ads Unity Plugin** (`.unitypackage`): [https://github.com/googleads/googleads-mobile-unity/releases](https://github.com/googleads/googleads-mobile-unity/releases) (Free, official Google SDK).
- **Step-by-step setup:**
  1. Sign in to **AdMob** -> **Apps > Add App** -> Choose **Android**, enter your app name (**Siege Front**), and note your **AdMob App ID** (`ca-app-pub-xxxxxxxxxxxxxxxx~yyyyyyyyyy`).
  2. Inside that AdMob app, create **3 Ad Units** and record their **Ad Unit IDs**:
     - **Banner** (`ca-app-pub-.../...`)
     - **Interstitial** (`ca-app-pub-.../...`)
     - **Rewarded** (`ca-app-pub-.../...`)
     > While developing and testing on your phone, ALWAYS use Google's official **Android Test Ad Unit IDs** first (otherwise Google can ban your AdMob account for invalid self-clicks!):
     > - Test Banner: `ca-app-pub-3940256099942544/6300978111`
     > - Test Interstitial: `ca-app-pub-3940256099942544/1033173712`
     > - Test Rewarded: `ca-app-pub-3940256099942544/5224354917`
  3. In Unity Editor, double-click/import the downloaded `GoogleMobileAds-vX.Y.Z.unitypackage` via **`Assets > Import Package > Custom Package...`**.
  4. When prompted by **External Dependency Manager (EDM4U)**, allow **Enable Android Auto-resolution** (or run **`Assets > External Dependency Manager > Android Resolver > Resolve`**).
  5. Open **`Assets > Google Mobile Ads > Settings...`**:
     - Enable Google Mobile Ads for **Android** and paste your **AdMob App ID**.
  6. Enable the preprocessor define **`ADMOB_SDK`** in Unity:
     - Go to **`Edit > Project Settings > Player` (Android tab) > `Other Settings > Script Compilation > Scripting Define Symbols`**.
     - Click **`+`**, type `ADMOB_SDK`, and click **Apply**.
  7. Update [`Assets/Scripts/Monetization/MonetizationManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs) inside the `#if ADMOB_SDK` blocks (and add `using GoogleMobileAds.Api;` at the top under `#if ADMOB_SDK`) using the template snippet below.
  8. Also hide or disable the placeholder text inside `UI/Static_Canvas/AdBannerBar` when real AdMob banner loads cleanly so the real bottom banner isn't obscured (you can deactivate `BannerPlaceholderText` or hide `AdBannerBar` while keeping the bottom safe margin in menus).

#### Code Snippet for `MonetizationManager.cs` (`ADMOB_SDK` Integration — Verify against your installed plugin version)
```csharp
#if ADMOB_SDK
using GoogleMobileAds.Api;
#endif

// Add fields inside MonetizationManager:
#if ADMOB_SDK
    [Header("AdMob Android Ad Unit IDs (Replace Test IDs before Play upload!)")]
    [SerializeField] private string androidBannerId = "ca-app-pub-3940256099942544/6300978111";
    [SerializeField] private string androidInterstitialId = "ca-app-pub-3940256099942544/1033173712";
    [SerializeField] private string androidRewardedId = "ca-app-pub-3940256099942544/5224354917";

    private BannerView bannerView;
    private InterstitialAd interstitialAd;
    private RewardedAd rewardedAd;
#endif
```
Then inside `Initialize`, `ShowBanner`, `HideBanner`, `ShowInterstitial`, and `ShowRewardedAd`:
- On `Initialize`: call `MobileAds.Initialize(_ => { if (!IsRemoveAdsActive) LoadBanner(); LoadInterstitial(); LoadRewarded(); });`
- On `ShowBanner()`: create/show `BannerView` with `AdPosition.Bottom` only when `!IsRemoveAdsActive`.
- On `HideBanner()`: call `bannerView?.Hide();` (and `Destroy()` permanently when `SetRemoveAds(true)` is called).
- On `ShowInterstitial(Action onClosed)`: if `interstitialAd != null && interstitialAd.CanShowAd()`, attach `OnAdFullScreenContentClosed` (dispatching back to main thread if needed via `MobileAdsEventExecutor.ExecuteInUpdate`) to reload and invoke `onClosed?.Invoke()`. Always call `onClosed?.Invoke()` on failure/not-ready so the player is never stuck!
- On `ShowRewardedAd(string placementId, Action<bool> onCompleted)`: if `rewardedAd != null && rewardedAd.CanShowAd()`, call `rewardedAd.Show(reward => { ... })`, mark `MarkPlacementUsed(placementId)`, reload, and invoke `onCompleted?.Invoke(earned)`. If not ready, invoke `onCompleted?.Invoke(false)`.
- **Assembly Definition note:** Because [`Assets/Scripts/SiegeFront.Runtime.asmdef`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/SiegeFront.Runtime.asmdef) currently references only `Unity.TextMeshPro` and `Unity.InputSystem`, if Google Mobile Ads installs its own `.asmdef` (e.g., `GoogleMobileAds`), either select `SiegeFront.Runtime.asmdef` in the **Inspector** and add `GoogleMobileAds` to **Assembly Definition References**, OR verify whether AdMob uses `Assembly-CSharp` without `.asmdef`. (Test by letting Unity recompile — zero red Console errors!)

- **How to verify:** Build APK with Test Ad Unit IDs onto an Android device, watch Test Banner appear at bottom in Main Menu, disappear during battle, show a Test Interstitial after finishing Wave 3 -> Next Wave, and grant +30 Energy / 2x Gold after watching a Test Rewarded Ad.

---

### Task 1.2 — Unity In-App Purchasing (`com.siegefront.remove_ads` — `$0.99`)

- **What is incomplete & why:** Clicking **REMOVE ADS ($0.99)** on the Main Menu currently runs the local preview fallback in [`MonetizationManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs#L141-L152) (`SetRemoveAds(true)` immediately without charging Google Play) because `com.unity.purchasing` is not installed yet.
- **Required accounts & packages:**
  - **Google Play Developer Account** (needed to register the in-app product ID and test licensed Google Play billing).
  - Unity Package **`In-App Purchasing`** (`com.unity.purchasing`) installed from Package Manager (**Free**).
- **Step-by-step instructions:**
  1. In Unity Editor, open **`Window > Package Manager`**.
  2. Switch the top-left filter to **`Unity Registry`**, search for **`In App Purchasing`**, and click **`Install`**.
  3. Enable Google Play Billing in **`Services`** / **`Edit > Project Settings > Services > In-App Purchasing`**:
     - Select Target Store: **Google Play**.
  4. In **`Edit > Project Settings > Player` (Android tab) > `Other Settings > Script Compilation > Scripting Define Symbols`**, add `UNITY_IAP` and click **Apply**.
  5. If you add `.asmdef` isolation errors, open [`Assets/Scripts/SiegeFront.Runtime.asmdef`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/SiegeFront.Runtime.asmdef) in the Inspector and add `UnityEngine.Purchasing` (and `Unity.Services.Core` if using IAP 4.x+) under **Assembly Definition References**.
  6. In **Google Play Console** (once your app listing draft exists):
     - Navigate to **Monetize with Play > Products > In-app products > Create product**.
     - **Product ID:** **`com.siegefront.remove_ads`** (must match [`MonetizationManager.RemoveAdsProductId`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs#L12) character-for-character!).
     - **Name:** `Remove Ads`
     - **Description:** `Permanently removes all Banner and Interstitial ads. Opt-in rewarded bonuses remain available.`
     - **Price:** `$0.99` (USD default, auto-converted by Google Play), set status to **Active**.
  7. Implement real store initialization, `PurchaseRemoveAds`, and `RestorePurchases` inside the `#if UNITY_IAP` blocks in [`MonetizationManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs):
     - Initialize `ConfigurationBuilder` with `builder.AddProduct(RemoveAdsProductId, ProductType.NonConsumable);` and `UnityPurchasing.Initialize(this, builder);` (note: initialize `UnityServices.InitializeAsync()` first if using Unity Purchasing v4.11+ / v5).
     - In `ProcessPurchase(...)` / purchase-confirmed callback: call `SetRemoveAds(true);`, save profile, hide banner, and invoke the pending UI callback `(true, "Remove Ads unlocked!")`.
     - Notice [`MonetizationManager`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Monetization/MonetizationManager.cs) keeps **opt-in** rewarded ads (`+30 Energy (Ad)`, `2x Gold`) working even after Remove Ads is bought, strictly honoring ethical monetization!
- **How to verify:** Upload an Internal Testing `.aab` to Google Play Console, add your Gmail as a **License Tester** (`Play Console > Setup > License Testing`), install from the Internal Testing link on a phone, tap `REMOVE ADS ($0.99)`, confirm Google Play test purchase sheet appears (labeled *"Test card, always approves"*), complete purchase, uninstall/reinstall or restart app, and confirm Banner & Interstitials stay disabled forever.

---

## Priority 2 — Replace Temporary Placeholder Assets With Final Production Assets

Every placeholder currently in the game **works cleanly right now** so gameplay is never blocked. Replace them in any order below whenever you want commercial visual/audio polish!

### Complete Placeholder Inventory & Replacement Matrix

| # | Category | Current Placeholder File(s) / Location | What It Currently Represents | Recommended Asset Type & Free Sources | Target Location & Swap Steps (Zero Code Changes Needed!) |
| :-: | :--- | :--- | :--- | :--- | :--- |
| **1** | **BGM (1 clip)** | `Assets/_Assets/Audio/Placeholders/bgm_battle_loop.wav` | 8-second procedurally synthesized chiptune/synth battle loop | Seamless orchestral/medieval battle loop (`.ogg` or `.wav`, 30–90s) | Replace file with same name **OR** drag new clip into `AudioController` (`GameAudioController > Bgm Battle Loop`). Set Import **Load Type = Streaming** & **Vorbis Quality ~70%** for mobile RAM savings. |
| **2** | **Combat & UI SFX (12 clips)** | `Assets/_Assets/Audio/Placeholders/` (`sfx_ui_click.wav`, `sfx_spawn_unit.wav`, `sfx_hit_slash.wav`, `sfx_hit_blunt.wav`, `sfx_hit_pierce.wav`, `sfx_unit_death.wav`, `sfx_boss_slam.wav`, `sfx_boss_horn.wav`, `sfx_boss_summon.wav`, `sfx_cave_explosion.wav`, `sfx_victory.wav`, `sfx_defeat.wav`) | Procedural waveform SFX | Crisp layered RPG/combat/UI SFX (`.wav`/`.ogg`, short mono clips) | Select `MANAGERS/AudioController` in `GameScene.unity` -> expand `GameAudioController` -> drag each new clip into its matching Inspector slot. For short SFX set **Load Type = Decompress On Load**. |
| **3** | **UI Art Kit, Icons & Typography** | `Assets/_Assets/Sprites/UI/` (`22` custom medieval-fantasy PNGs + `3` legacy primitives + `2` TMP outline/shadow `.mat` files) & `Assets/_Assets/UI_Portraits/Man_*.png` (`256x256`) | Cohesive procedural fantasy stone/obsidian frames, 3D bevel buttons, gloss fills, 6 icons, and TMP heading/label presets across all menus and HUD | Illustrated 2D fantasy UI art + commercial-safe display fonts (e.g., Cinzel, Lilita One) | Follow the full sprite/material inventory, 9-slice border table, TMP preset settings, and UI animation preservation instructions in [UI_ASSET_REPLACEMENT_GUIDE.md](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/UI_ASSET_REPLACEMENT_GUIDE.md). |
| **4** | **Troop Animations (4 clips + 1 controller)** | `Assets/Animations/TroopAnimator.controller` (`Troop_Idle.anim`, `Troop_Move.anim`, `Troop_Attack.anim`, `Troop_Death.anim`) | Single-pivot squash/bob/lunge/collapse animations on `VisualRoot/AnimPivot` across all 7 player + 9 enemy + 3 Layer Lab bosses | Full multi-bone skeletal keyframe clips (limb swings, bow draw, staff cast, death fall) | Replace or duplicate `TroopAnimator.controller` per archetype using **exact same parameter names**: `IsMoving` (Bool), `Attack` (Trigger), `IsDead` (Bool). Assign the new controller on troop prefabs' `Animator` component. |
| **5** | **Boss #1–#3 Visuals (3 prefabs)** | `Assets/Prefabs/Enemy/Boss/SlimeQueen.prefab`, `GoblinKing.prefab`, `Necromancer.prefab` | Upscaled (`1.7x–1.95x`) & tinted Layer Lab stand-in rigs (`green_slime_king`, `green_goblin_warrior`, `posion_skull_warrior`) | Custom unique boss artwork/rigs (crowned slime queen with tiara, armored goblin king with horn/mace, hooded skull necromancer with staff) | Open each boss prefab in Prefab Mode -> swap sprites/child rig inside `VisualRoot/AnimPivot` (keep `BoxCollider2D`, `UnitHealth`, `SortingGroup`, `SpriteHitFlash`, `WorldHealthBar`, and the Boss script on root!). Verify `visualsTransform` & `shadowTransform` remain assigned! |
| **6** | **Boss #4 Visual (`BoneTitan`)** | `Assets/Prefabs/Enemy/Boss/BoneTitan.prefab` + `Assets/Dark fantasy - popular enemies- Free Sample/Skeleton/Sprite/skeleton.psb` + `Assets/Animations/BoneTitanAnimator.controller` | Free sample Skeleton rig scaled `2.1x` with red/bone tint | Dedicated giant skeletal boss / Dark Fantasy paid full pack boss or custom PSB rig | Open `BoneTitan.prefab`, swap `VisualRoot/SkeletonRig`, update `BoneTitan.animator` and `BoneTitan.visualsTransform` if rig changes, keep root `BoneTitan` + `UnitHealth` + `WorldHealthBar` intact. |
| **7** | **Particle Texture (`CombatVFXManager`)** | Runtime-generated 32x32 radial gradient texture in `CombatVFXManager.cs` | Soft circular hit sparks, death puffs, boss shockwaves | Custom artist sprite sheets for slashes, bloodless sparks, smoke clouds, ground cracks | Optional: add `[SerializeField] Material customParticleMaterial;` or prefab `ParticleSystem` slots in [`CombatVFXManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/VFX/CombatVFXManager.cs). |
| **8** | **Portrait Generator (Optional)** | `Assets/_Assets/UI_Portraits/*.png` (already crisp portraits!) + `Assets/Scripts/Editor/PhotoBoothTool.cs` | Used on deploy buttons & Armory cards | Re-capture portraits automatically whenever you change character art | Place modified prefab in a blank/framing stage in front of a camera -> **`Tools > Photo Booth`** -> assign Camera -> **Take Transparent Screenshot** -> saves to `Assets/_Assets/UI_Portraits/`. Assign sprite to `TroopData.TroopIcon` (in `Assets/ScriptableObjects/PlayerTroops/*.asset`). |

### Recommended Free Asset Sources (Commercial-Safe — Always Check Each License!)
- **SFX & Combat Audio (CC0 / Free):**
  - **Kenney RPG Audio & Interface Sounds** (CC0 Public Domain, zero attribution required): [https://kenney.nl/assets/rpg-audio](https://kenney.nl/assets/rpg-audio) & [https://kenney.nl/assets/interface-sounds](https://kenney.nl/assets/interface-sounds)
  - **Pixabay Sound Effects / Music** (Free for commercial use, check individual track license): [https://pixabay.com/sound-effects/](https://pixabay.com/sound-effects/)
  - **Freesound.org** (Filter specifically by **Creative Commons 0** before downloading): [https://freesound.org](https://freesound.org)
- **Background Music (Free / CC0 / Royalty-Free):**
  - **OpenGameArt.org** (Filter by `CC0` — great medieval/fantasy battle loops): [https://opengameart.org](https://opengameart.org)
  - **Kevin MacLeod / Incompetech** (CC-BY 4.0 requires credit screen if used; check CC0 alternatives first).
- **2D Fantasy UI Frames & Icons (CC0 / Free):**
  - **Kenney Fantasy UI Borders & UI Pack Adventure** (CC0 Public Domain): [https://kenney.nl/assets/ui-pack-adventure](https://kenney.nl/assets/ui-pack-adventure) & [https://kenney.nl/assets/fantasy-ui-borders](https://kenney.nl/assets/fantasy-ui-borders)
- **2D Boss Sprites / Rigs (Unity Asset Store Free / itch.io):**
  - Search Unity Asset Store (filter **Price: Free**): *"Dark Fantasy Enemies"*, *"2D Monster Boss"*, *"GUI Pro - Fantasy"* (Layer Lab also offers matching GUI packs on Asset Store if you want an exact art-style match with your existing Layer Lab characters!).

### Task 2.1 — Exact Safe Method to Swap Audio Clips Without Breaking `AudioController`
1. Open `Assets/Scenes/GameScene.unity`.
2. In the **Hierarchy**, expand **`MANAGERS`** and click **`AudioController`**.
3. Create a folder `Assets/_Assets/Audio/Production/` and drag your downloaded `.ogg` or `.wav` files into it.
4. Select all **SFX clips** in that folder -> in the **Inspector**:
   - **Force To Mono:** Checked (halves mobile audio memory)
   - **Load Type:** `Decompress On Load` (zero playback latency for combat hits)
   - Click **Apply**.
5. Select your **BGM music track** -> in the **Inspector**:
   - **Load Type:** `Streaming` (low RAM usage on Android)
   - **Compression Format:** `Vorbis` (~70% Quality)
   - Click **Apply**.
6. Click **`MANAGERS > AudioController`** again and drag each production clip into its corresponding field on [`GameAudioController`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Audio/GameAudioController.cs#L10-L23) (`Bgm Battle Loop`, `Sfx Ui Click`, `Sfx Spawn Unit`, `Sfx Hit Slash`, `Sfx Hit Blunt`, `Sfx Hit Pierce`, `Sfx Unit Death`, `Sfx Boss Slam`, `Sfx Boss Horn`, `Sfx Boss Summon`, `Sfx Cave Explosion`, `Sfx Victory`, `Sfx Defeat`).
7. Press **`Ctrl+S`** to save `GameScene.unity`, then press **Play** in Unity Editor to hear the new audio immediately.

### Task 2.2 — Exact Safe Method to Swap Boss Visuals (`SlimeQueen`, `GoblinKing`, `Necromancer`, `BoneTitan`)
1. Locate the boss prefab in `Assets/Prefabs/Enemy/Boss/` and double-click it to open **Prefab Mode**.
2. Notice the hierarchy structure:
   - Root GameObject (`BoxCollider2D`, `SortingGroup`, `UnitHealth`, `Animator`, `SpriteHitFlash`, `WorldHealthBar`, plus Boss Script like [`SlimeQueen`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/EnemyStateSystem/SlimeQueen.cs))
   - `VisualRoot` -> **`AnimPivot`** (contains all sprite parts; flipped negatively in X so the boss faces left toward the player's cave)
   - `VisualRoot` -> `Shadow`
   - `WorldHealthBar`
3. Replace or restyle the child `SpriteRenderer`s **inside `AnimPivot`** (do NOT delete `BoxCollider2D`, `UnitHealth`, `SortingGroup`, `WorldHealthBar`, or the Boss script on the root!).
4. If your new art faces **left** naturally instead of **right**, set `VisualRoot.localScale.x` to positive; if it faces **right**, keep `VisualRoot.localScale.x` negative.
5. Verify on the root Boss component Inspector that:
   - **`Visuals Transform`** still points to `AnimPivot` (or `VisualRoot` for `BoneTitan`)
   - **`Animator`** still points to the active `Animator` and uses parameter names **`IsMoving` (Bool)**, **`Attack` (Trigger)**, **`IsDead` (Bool)** (plus **`HeavyAttack` (Trigger)** on `BoneTitan`).
   - **`Enemy Layer`** = `Player` (Layer 7); **`Ally Layer`** (on `GoblinKing`) = `Enemy` (Layer 8).
6. Exit Prefab Mode (auto-saves), then run **PlayMode Tests** (`Window > General > Test Runner > PlayMode > Run All`) to confirm Wave 10 Boss behavior still passes!

### Task 2.3 — Adding Dedicated Keyframe Animations (Optional Polish)
Right now, [`TroopBrain.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/Troop/TroopBrain.cs) already triggers `Animator` parameters cleanly:
- `IsMoving` (`bool`)
- `Attack` (`trigger`)
- `IsDead` (`bool`)
If you import artist-created frame-by-frame or 2D skeletal animations:
1. Create a new `Animator Controller` (e.g., `Assets/Animations/ArcherAnimator.controller`) or **`Animator Override Controller`** pointing to `Assets/Animations/TroopAnimator.controller`.
2. Add the **3 exact parameters** (`IsMoving` Bool, `Attack` Trigger, `IsDead` Bool) and wire transitions (`Idle <-> Move` via `IsMoving`, `AnyState -> Attack` on `Attack` trigger, `AnyState -> Death` on `IsDead` true).
3. Assign that controller to the specific troop prefab (e.g., `Assets/Prefabs/Player/Man_Bow.prefab`) and verify in Play mode.

---

## Priority 3 — Android Profiling, Physical Device QA & Google Play Store Submission

### Task 3.1 — Build a Test APK / AAB & Test on Real Android Hardware
- **What is incomplete & why:** All automated checks ran in Unity Windows Batchmode/Editor. Mobile touch ergonomics, Notch/SafeArea inset margins (`SafeAreaFitter.cs`), `ResponsiveCamera2D` aspect scaling, performance (`60 FPS`), and Android file persistence (`Application.persistentDataPath/save.json`) must be verified on real Android hardware.
- **Step-by-step instructions:**
  1. Connect an Android phone via USB (with **Developer Options > USB Debugging** enabled), or plan to transfer an `.apk` manually.
  2. Open **`File > Build Profiles`** -> select **Android**.
  3. For quick local phone testing, ensure **`Build App Bundle (Google Play)`** is **unchecked** (produces a directly installable `.apk`), check **`Development Build`** ONLY for your profiling test run.
  4. Click **`Build`** (or **`Build And Run`** if phone is plugged in) and save e.g. `Builds/SiegeFront_Test.apk`.
  5. Test on device:
     - Launch game -> Verify `MainMenuPanel` & `AdBannerBar` sit cleanly inside notch/rounded-corner safe areas.
     - **Rotate the phone 180° (`Landscape Left` <-> `Landscape Right`):** Confirm [`SafeAreaFitter`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/UI/SafeAreaFitter.cs) dynamically shifts padding away from the active camera notch / island side across `MainMenuPanel`, `UpgradeShopPanel`, `BattleHUD`, `EnergyPanel`, `DeploymentMenu`, `PausePanel`, `QuitPanel`, and `SimulatedAdCard`.
     - **Test Quit & Hardware Back Flow:** Tap **`QUIT`** on Main Menu and confirm `STAY` cancels cleanly; open Armory Shop and press hardware **Back** (closes Shop first), then press **Back** at Main Menu or tap **`QUIT GAME`** inside the Pause Menu to confirm `QuitPanel` opens, flushes `save.json`, and exits cleanly.
     - Play **Wave 1**: tap troop buttons with thumb, toggle **1x / 2x**, tap **Pause**, verify energy regenerates smoothly and battle wins -> saves progress.
     - Close app completely (swipe away from recent apps) -> relaunch -> verify **Gold**, **Waves Cleared**, and **Unlocked Troops** loaded cleanly from `save.json`.
     - Open **`Window > Analysis > Profiler`** connected to your phone (when built with Development Build + Autoconnect Profiler) to confirm frame time stays under `16.6 ms` (60 FPS) with minimal GC allocations.
  6. **For Google Play Production Build:** Uncheck `Development Build`, check **`Build App Bundle (Google Play)`**, verify Version Code incremented, re-enter Keystore passwords, and click **Build** to output `Builds/SiegeFront_v1.0.0.aab`.

### Task 3.2 — Google Play Console Setup & Store Listing Compliance
- **Required account:** Google Play Developer Console (`$25` one-time registration fee): [https://play.google.com/console](https://play.google.com/console).
- **What you must prepare manually:**
  1. **Privacy Policy URL (Mandatory if using AdMob / Internet):** Host a public privacy policy webpage disclosing AdMob advertising/device identifiers & local save data (no account login). Free options: GitHub Pages or privacy-policy generator hosted on your site. Paste this URL in **Play Console > App content > Privacy policy**.
  2. **Data Safety Form:** In Play Console, declare AdMob SDK data collection (Device or other IDs / Advertising ID, Diagnostics/Performance if AdMob collects it — refer to Google Mobile Ads' official Play Data Safety guide). Note that Siege Front's own `SaveManager` stores `save.json` locally on-device only.
  3. **Advertising ID Declaration:** Answer **Yes** (your app uses AdMob Advertising ID).
  4. **Store Listing Visual Assets (Create externally in Canva / Figma / Photoshop / in-game screenshots):**
     - **App Icon:** `512 x 512 px` PNG (32-bit, max 1 MB).
     - **Feature Graphic:** `1024 x 500 px` PNG/JPG.
     - **Screenshots:** At least 2–8 Landscape `1920 x 1080 px` gameplay screenshots (Main Menu, Wave Combat with Boss, Armory Shop, Victory Screen).
  5. **Content Rating Questionnaire (IARC):** Complete rating survey (mild fantasy/cartoon combat, digital purchases `$0.99`, ads).
  6. **Closed Testing (if personal developer account created after Nov 2023):** Google requires 12+ testers opted in for 14 continuous days before Production access is unlocked on new personal accounts. Upload your `.aab` to **Internal Testing** -> **Closed Testing** first, then promote to **Production**.

---

## Priority 4 — Optional Campaign & Balance Tuning (Not Blocking)

> *Note:* Repository cleanup has already been completed and verified — legacy `Assets/Prefabs/Old/`, `Assets/ScriptableObjects/Old/`, obsolete scenes (`TestingScene.unity`, `PhotoBooth.unity`), unused `Assets/Scripts/Input/` & `UIClickSoundTrigger.cs`, broken demo prefab references, and stale `Builds/` / `Assembly-CSharp*.csproj` build artifacts have all been removed.

### Task 4.1 — Campaign Difficulty & Economy Tuning (Optional)
All unit, boss, and wave numbers are data-driven in ScriptableObjects, so you can rebalance without writing any code:
- **Player Troops:** `Assets/ScriptableObjects/PlayerTroops/*.asset` (`Man_Sword`, `Man_Knife`, `Man_Spear`, `Man_Bow`, `Man_StoneShield`, `Man_Crossbow`, `Man_StoneHammer`) — edit `EnergyCost`, `MaxHealth`, `AttackDamage`, `AttackRange`, `AttackCooldown`, `MoveSpeed`, `DamageType`, `ArmorType`.
- **Enemy Troops:** `Assets/ScriptableObjects/EnemyTroops/*.asset` (`goblin`, `goblin_warrior`, `goblin_archer`, `skull`, `skull_warrior`, `skull_archer`, `slime`, `stone_slime`, `slime_king`).
- **4 Bosses:** `Assets/ScriptableObjects/EnemyTroops/Boss/*.asset` (`SlimeQueen`, `GoblinKing`, `Necromancer`, `BoneTitan`).
- **40 Waves:** `Assets/ScriptableObjects/WaveData/Wave1.asset` through `Wave40.asset`.
- **Economy & Unlock Milestones:** [`Assets/Scripts/SaveSystem/PlayerProfileManager.cs`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Assets/Scripts/SaveSystem/PlayerProfileManager.cs) (`UnlockSchedule`, `MaxUpgradeLevel = 10`, upgrade scaling `+12%/level` in `TroopBrain.cs`).

---

## Final Manual Completion Checklist

Use this checklist before clicking **Submit for Review** on Google Play:

### Build & Identity (Priority 0)
- [ ] Android Build Support (SDK, NDK, OpenJDK) installed via Unity Hub (`6000.5.1f1`)
- [ ] Confirmed active build profile is **Android** in `File > Build Profiles`, `GameScene.unity` enabled at index `0`
- [ ] **Company Name** & **Product Name** updated in `Project Settings > Player`
- [ ] Unique **Android Package Name** set (`com.<studio>.siegefront`) and documented permanently
- [ ] **Bundle Version Code** set (`>= 1`), **Scripting Backend** = `IL2CPP`, **ARM64** checked
- [ ] Release `.keystore` created, assigned in **Publishing Settings**, and backed up safely offline
- [ ] App Icons (Adaptive + Round/Legacy) & Splash Screen finalized

### Monetization & Accounts (Priority 1)
- [ ] AdMob account + Android App + Banner / Interstitial / Rewarded Ad Units created
- [ ] Google Mobile Ads Unity Plugin imported, App ID set, EDM4U resolved, **`ADMOB_SDK`** define added & wired in `MonetizationManager.cs`
- [ ] Test Ad Unit IDs verified on device, then swapped to **real Production Ad Unit IDs** before store submission
- [ ] `In-App Purchasing` (`com.unity.purchasing`) installed, **`UNITY_IAP`** define added & wired in `MonetizationManager.cs`
- [ ] Play Console In-App Product **`com.siegefront.remove_ads`** (`$0.99` Non-Consumable) created, Activated, and tested with a License Tester account

### Art, Audio & Animation Polish (Priority 2 — Commercial Polish)
- [ ] Replaced 13 placeholder WAV clips (`bgm_battle_loop` + 12 SFX) on `MANAGERS/AudioController`
- [ ] Optionally swapped the generated UI art kit (`22` fantasy UI PNGs + `3` legacy primitives + `2` TMP materials) per [UI_ASSET_REPLACEMENT_GUIDE.md](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/UI_ASSET_REPLACEMENT_GUIDE.md)
- [ ] Replaced or finalized unique Boss artwork for `SlimeQueen`, `GoblinKing`, `Necromancer`, and `BoneTitan`
- [ ] Upgraded character animations cleanly (if moving beyond procedural pivot motion clips)
- [ ] Verified in Play mode & Test Runner (`Window > General > Test Runner` — 10 EditMode + 11 PlayMode green) after any asset changes

### Device QA & Google Play Compliance (Priority 3)
- [ ] Tested real `.apk` build on physical Android phone (touch input, Landscape Left & Right notch safe-area flips, Quit & hardware Back flow, 60 FPS Profiler, save/load after force-quit)
- [ ] Built signed release `.aab` (`Build App Bundle (Google Play)` checked, `Development Build` unchecked)
- [ ] Hosted & linked **Privacy Policy URL**, completed **Data Safety**, **Ads Declaration**, and **Content Rating** in Play Console
- [ ] Uploaded `512x512` Icon, `1024x500` Feature Graphic, and Landscape `1920x1080` Screenshots
- [ ] Completed Internal/Closed Testing track and rolled out to Google Play Production!

