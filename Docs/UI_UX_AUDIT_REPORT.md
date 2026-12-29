# Bastion Bash — Complete Visual & UI/UX Audit Report (Phase 1)

> **Scope:** Visual presentation, layout, hierarchy, readability, consistency, polish, and mobile usability ONLY. Zero gameplay mechanics, combat math, stats, waves, economy, unlocks, AI, monetization logic, or save systems were modified or proposed for change.
> **Phase 1 Integrity:** Read-only audit. **0** scenes, prefabs, scripts, sprites, or project settings were edited. `git status` confirms only `Docs/UI_UX_Audit_Screenshots/` (48 screenshots) and this report were created by this audit. Console errors after full Play Mode sweep: **0**.
> **Art-Style Baseline Referenced:** [baseline_troops.png](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Docs/Reference/baseline_troops.png) & [baseline_enemies.png](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Docs/Reference/baseline_enemies.png) — bold uniform dark outlines, simple chunky chibi silhouettes, flat cel shading (base + 1 shadow/highlight band), vivid flat high-contrast shapes, zero noisy gradients or realistic textures.
> **Resolutions Audited:** `1920×1080` (16:9), `2400×1080` (20:9), `2520×1080` (21:9), plus simulated mobile notch/cutout safe area (`L=120, R=120, B=63` px).
> **Unity Version:** `6000.5.1f1` (URP 2D, `Renderer2D.asset`, `CanvasScaler` = `ScaleWithScreenSize` 1920×1080 `match=0.5`).
> **Screenshots Folder:** [Docs/UI_UX_Audit_Screenshots/](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Docs/UI_UX_Audit_Screenshots/) (48 captures).

---

## Severity Legend & Summary

| Severity | Meaning | Count |
|---|---|---:|
| **Critical** | Broken/clipped layout, unreadable overlap, severely misleading visual, or major cross-device collision | **9** |
| **Major** | Noticeable UX flaw, inconsistent visual system, poor contrast, cramped hit targets, or obvious art/UI clash | **23** |
| **Polish** | Spacing, micro-alignment, terminology consistency, texture compression, or subtle visual refinement | **12** |
| **Total** | | **44** |

### Quick Highlights
- **No leftover `"Siege Front"` / `"SiegeFront"` user-facing strings** were found in `GameScene.unity`, `Assets/Prefabs/UI/*.prefab`, or runtime UI strings (only internal C# comments, assembly/shader names, `PlayerPrefs` key, and IAP product ID — untouched).
- **Verified Working (No Defect):** `EnergyPanel/FillBar` actually tracks `currentEnergy / MaxEnergy` accurately (verified via pixel sampling: 11.9% at 15/100, 19.4% at 22/100, 22.0% at 29/120, 52.2% at 65/120, 74.6% at 91/120, 96.3% at 120/120 in [48_energy_bar_120_of_120.png](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/Docs/UI_UX_Audit_Screenshots/48_energy_bar_120_of_120.png)). Its visual issue is solely the 9-slice bar frame shape (`[UI-01]`).
- **Top 5 Highest-Impact Fixes:** `[UI-01]` (pinched spear-tip 9-slice bars across the entire game), `[UI-02]` (wood-grain scratch arcs cutting through header text), `[UI-03]` (`StarPerkUnlockedBanner` clipping off-screen & `VictoryNextUnlockTeaser` overlapping the AdMob banner on 21:9 + notch), `[UI-04]` (`Ad not ready` toast blocking troop cards with default font/flat box above Pause/Quit/Victory), `[UI-05]` (`BASTION BASH` subtitle clipped by `ChapterRibbon` on 21:9 + notch).

---

## 1. Cross-Cutting Visual System & Shared Assets

### `[UI-01]` Pinched "Spear-Tip" End Caps on Every Progress & Health Bar
- **Severity:** `Critical`
- **Screen / Aspect / State:** Global (Main Menu `CampBarBg`, Star Milestones `ProgressBg`, Armory `LevelBarBg`, Combat HUD `PlayerHpPanel`, `EnemyHpPanel`, `BossHpBanner`, `BossShieldHudRow`, `WaveProgressStrip`, `EnergyPanel/FillBg`) across all aspect ratios.
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `05_main_menu_wave40_boss_ch4_3star.png`, `12_popup_star_milestones.png`, `15_armory_unlocked_upgradeable.png`, `17_armory_max_level.png`, `20_hud_ch1_2cards_early.png`, `24_hud_ch4_boss40_shield_active.png`, `48_energy_bar_120_of_120.png`
- **Exact Object / Asset / Script:**
  - `Assets/_Assets/Sprites/UI/ui_bar_frame.png` (`192×64`, 9-slice border `(30, 14, 30, 14)`)
  - `Assets/_Assets/Sprites/UI/ui_bar_inner_mask.png` (`192×64`, 9-slice border `(30, 14, 30, 14)`, `comp=Compressed`)
- **What's Wrong:** The source PNGs are smooth rounded capsules whose corner radius is ~32px vertically, but the vertical 9-slice borders are set to only `14px`. On every `26–38px`-tall bar, Unity compresses the curve vertically while keeping the horizontal border `30px` wide, distorting every bar end into a sharp oval/spear-tip bevel. In addition, `ui_bar_inner_mask.png` uses texture compression, introducing faint stair-stepping along curved edges.
- **Proposed Visual Fix:** Re-slice both `ui_bar_frame.png` and `ui_bar_inner_mask.png` with clean rounded-capsule borders (or increase `pixelsPerUnitMultiplier` to match the true `32px` radius, e.g., `border=(32, 32, 32, 32)` with `ppum = 64 / barHeight`, or redraw a crisp `192×64` capsule at `Uncompressed` matching the 4px espresso outline style). Verify all 9 bars render true semicircular pill ends with zero corner bleed or tapering.

### `[UI-02]` Harsh White Curved Scratches Baked Into All Header Ribbons Slash Through Text
- **Severity:** `Critical`
- **Screen / Aspect / State:** Global (`ChapterRibbon`, `ShopHeader`, `AlertBanner`, `BossIntroBanner`, `VictoryHeader`, `DefeatHeader`, `PauseHeader`, `StarMilestonesPopup/HeaderRibbon`, `RemoveAdsPopup/Header`, `QuitHeader`, `HowToPlayHeader`, `FirstShieldCardOverlay/Card/Header`).
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `15_armory_unlocked_upgradeable.png`, `20_hud_ch1_2cards_early.png`, `21_hud_ch2_4cards_mid_clash.png`, `27_hud_boss_intro_banner.png`, `33_modal_victory_3star_troop_unlock.png`
- **Exact Object / Asset / Script:**
  - `Assets/_Assets/Sprites/UI/ui_header_ribbon.png`
  - `Assets/_Assets/Sprites/UI/ui_header_ribbon_gold.png`
  - `Assets/_Assets/Sprites/UI/ui_header_ribbon_crimson.png`
- **What's Wrong:** Four thin, high-contrast pale curved "wood grain" arcs are drawn directly across the center text band of all three ribbon sprites. They visually slash straight through titles like `ARMORY & UPGRADES`, `SLIME MIRE – WAVE 3`, `BONE TITAN APPEARS!`, and `VICTORY!`, breaking crisp cartoon clarity and reducing legibility.
- **Proposed Visual Fix:** Replace the center scratch arcs with a clean flat-cel wood/crimson fill (base color + 1 subtle darker bottom band + 1 clean thin top highlight strip), keeping the crisp espresso outline and gold rivets — matching the flat cel-shading rule in `Docs/Reference/`.

### `[UI-03]` 9-Slice Border Overflow on Small Pills, Badges, Scrollbar Handle & Node Trail Line
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu, Armory, Combat HUD.
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `02_main_menu_wave10_boss_ch1.png`, `15_armory_unlocked_upgradeable.png`, `20_hud_ch1_2cards_early.png`, `23_hud_ch3_7cards_late.png`
- **Exact Object / Asset / Script:**
  - `WaveSelectorCard/WaveNode_0..8` (`36×36` using `ui_pill_badge`, border `(36,16,36,16)` -> `72 > 36`)
  - `WaveSelectorCard/NodeTrailLine` (`540×10` using `ui_bar_frame`, border `(30,14,30,14)` -> `28 > 10`)
  - `WaveTitleRow/BossWaveBadge` (`126×44` using `ui_header_ribbon_crimson`, border `(76,20,76,20)` -> `152 > 126`)
  - `UpgradeShopPanel/UnitInspector/LevelBadge` (`130×54` using `ui_header_ribbon`, border `(76,20,76,20)` -> `152 > 130`, gold rivets nearly collide with `"LV 10"` & `"LOCKED"`)
  - `UpgradeShopPanel/RosterWell/Scrollbar/Handle` (width `12px` using `ui_btn_gold`, border `(36,36,36,32)` -> `72 > 12`!)
  - `Assets/Prefabs/UI/TroopButton.prefab` -> `LevelBadge` (`44×22` using `ui_header_ribbon`, border `76×20`), `CostBadge` (`64×32` using `ui_pill_badge`, border `36×16`), `DamageSocket` (`40×40` using `ui_circle_btn_obsidian`, border `32×32`)
  - `Assets/Prefabs/UI/UpgradeShopCard.prefab` -> `CostBadge` (`68×34` using `ui_pill_obsidian_gold`, border `36×16`)
- **What's Wrong:** When a 9-sliced sprite's summed borders exceed the RectTransform width/height, Unity shrinks the borders asymmetrically, squishing rounded corners into sharp rectangles or pushing corner studs into text labels.
- **Proposed Visual Fix:** Use appropriately sized sprites / `pixelsPerUnitMultiplier` (e.g., `ui_circle.png` + crisp outline or dedicated small pill sprite for `WaveNode_0..8`; `ui_rounded_rect.png` for `NodeTrailLine` and scrollbar handle; widen `LevelBadge` to `≥158px` or remove side rivets on small badges; use a rivet-free dark pill for `TroopButton/LevelBadge` and `BossWaveBadge`).

### `[UI-04]` Inconsistent UI Texture Compression & Max-Size Cap Settings
- **Severity:** `Polish`
- **Screen / Aspect / State:** Global UI texture assets.
- **Screenshots:** `24_hud_ch4_boss40_shield_active.png`, `48_energy_bar_120_of_120.png`
- **Exact Object / Asset / Script:** `Assets/_Assets/Sprites/UI/*.png.meta`
  - `Compressed` while peers are `Uncompressed`: `ui_bar_inner_mask.png`, `ui_circle.png`, `ui_dmg_badge_pill.png`, `ui_rounded_rect.png`, `ui_shield_pulse_border.png`, `ui_solid_white.png`
  - Low `maxTextureSize`: `icon_pause.png` (`128`), `icon_arrow_right.png` (`256`), `icon_help.png` (`256`), `icon_sound_on.png` (`256`), `icon_sound_off.png` (`256`), `ui_circle_btn_obsidian.png` (`256`), `ui_pill_obsidian_gold.png` (`256`) (rest are `2048`).
- **What's Wrong:** Mixed compression causes subtle blocky artifacts on thin rounded outlines/masks (most noticeable on `ui_bar_inner_mask` and `ui_shield_pulse_border`), and inconsistent `maxTextureSize` risks softness on high-DPI displays if icons ever render larger.
- **Proposed Visual Fix:** Standardize small crisp UI chrome/masks (`ui_bar_inner_mask`, `ui_dmg_badge_pill`, `ui_shield_pulse_border`, `ui_rounded_rect`, `ui_circle`, `ui_solid_white`) to `Uncompressed` and align icon `maxTextureSize` (e.g., `256` or `512` uniformly, or pack into a UI `SpriteAtlas`).

### `[UI-05]` Fragmented Typography Materials & Mixed Font Weights (`Nunito-Bold` vs `Nunito-ExtraBold`)
- **Severity:** `Polish`
- **Screen / Aspect / State:** Global (`GameScene.unity` + `Assets/Prefabs/UI/*.prefab`).
- **Screenshots:** `10_popup_howtoplay_slide3.png`, `15_armory_unlocked_upgradeable.png`, `29_hud_first_shield_tutorial.png`
- **Exact Object / Asset / Script:**
  - `LilitaOne-Regular SDF` uses **4 different materials** across 125 instances (`SiegeFront_Heading_Mat` 77×, default `LilitaOne-Regular SDF Material` 21×, `SiegeFront_Label_Mat` 15×, `SiegeFront_Parchment_Mat` 9×, `SiegeFront_GoldBtn_Mat` 3×).
  - `Nunito-ExtraBold SDF` (30× across 2 materials) is mixed with `Nunito-Bold SDF` (3×): `FirstShieldCardOverlay/Card/BodyText`, `Slide_BossShields/Caption`, `UnitInspector/WeakVsBox/WeakTxt`.
  - Default `TMP_Settings.defaultFontAsset` (`LiberationSans`) is used by `MonetizationManager.EnsureToastVisual()`.
  - `DamageTypeBadge` prefabs have `fontSize = 36` with `enableAutoSizing = true (9–16)` (harmless at runtime, noisy in Inspector/prefab preview). `StrongVsBox/StrongTxt` has `fontSize = 23` with `max = 18`.
- **What's Wrong:** Mixed weights in sibling elements (e.g. `StrongVsBox` ExtraBold vs `WeakVsBox` Bold; `HowToPlay` Slide 4 `Nunito-Bold` 20px vs Slides 1/3/5 `Nunito-ExtraBold` 28–30px) create uneven visual hierarchy.
- **Proposed Visual Fix:** Consolidate body text to `Nunito-ExtraBold SDF` (or reserve `Nunito-Bold` strictly for secondary captions across every screen), replace `LiberationSans` in `MonetizationManager` with the project's `LilitaOne`/`Nunito-ExtraBold` asset, and align `fontSize` defaults to `fontSizeMax` on auto-sized TMP elements.

### `[UI-06]` Inconsistent Damage-Type & Armor Terminology Across Screens
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu ScoutWell, How To Play (Slides 2 vs 4), Defeat Tactical Intel, Armory.
- **Screenshots:** `02_main_menu_wave10_boss_ch1.png`, `03_main_menu_wave20_boss_ch2.png`, `08_popup_howtoplay_slide1.png`, `10_popup_howtoplay_slide3.png`, `35_modal_defeat_normal.png`
- **Exact Object / Asset / Script:**
  - `Assets/Scripts/Battles/CampaignBalance.cs`: `DamageTypeLabel` returns `"Slash"` / `"Pierce"` / `"Blunt"`, while `DamageTypeBadgeUI.FullBadgeLabel` returns `"SLASHING"` / `"PIERCING"` / `"BLUNT"`, and `ShieldTypeFullName` returns `"Slashing"` / `"Piercing"` / `"Blunt"`.
  - `BuildScoutWellCaption` outputs `"None"` / `"Light"` / `"Heavy"`, while `ArmorTypeLabel` outputs `"No Armor"` / `"Light Armor"` / `"Heavy Armor"`.
  - `Slide_BossShields/Caption` in `GameScene.unity` uses British spelling **`"colour"`**, while every other screen uses American spelling **`"ARMOR"`**.
- **What's Wrong:** The **exact same card/box** contradicts itself — e.g., on Defeat (`35_modal_defeat_normal.png`), the red pill reads `SLASHING` right beside `"Weak to SLASH"`. On Main Menu Wave 20 (`03_main_menu_wave20_boss_ch2.png`), the pill says `SLASHING` while the armor line reads `3 None · 2 Light` and the boss line reads `(Heavy Armor → BLUNT)`.
- **Proposed Visual Fix:** Standardize on one canonical set everywhere (e.g., `BLUNT` / `SLASH` / `PIERCE` or `BLUNT` / `SLASHING` / `PIERCING` — if `SLASH`/`PIERCE`, pills get cleaner shorter labels too; and `No Armor` / `Light Armor` / `Heavy Armor` + American `"color"`).

---

## 2. Splash Intro & Transitions

### `[UI-07]` Splash Intro Lacks Subtle Skip Hint & Letterboxes on Ultra-Wide Phones
- **Severity:** `Polish`
- **Screen / Aspect / State:** Launch Splash (`SplashIntroOverlay`) at 16:9 / 20:9 / 21:9. *(Note: live MP4 frame could not be captured because Editor Play Mode completed past the intro before the first screenshot call; finding is from scene/script inspection.)*
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SplashIntroOverlay`, `Assets/Scripts/UI/SplashIntroController.cs`
- **What's Wrong:** `SplashIntroController` gates tap-to-skip at 50% playback (`minSkipProgress = 0.50f`), but renders zero visual cue when skip becomes available. Also `videoAspectFitter.aspectMode = FitInParent` shows solid black pillarbox bars on 20:9 / 21:9 devices unless the clip's edge color matches the overlay background.
- **Proposed Visual Fix:** Optionally fade in a subtle low-opacity `"Tap to skip"` caption (using `Nunito-ExtraBold`) once `CanSkip` becomes true, and confirm the overlay backdrop color matches the intro video's outer edge color so ultra-wide phones blend seamlessly.

---

## 3. Main Menu (All Waves, Boss Waves & Chapters)

### `[UI-08]` `BASTION BASH` Crest Subtitle Clipped by `ChapterRibbon` on 21:9 + Notch
- **Severity:** `Critical`
- **Screen / Aspect / State:** Main Menu, Wave 10 — **2520×1080 (21:9) with notch safe area** (`L=120, R=120, B=63`).
- **Screenshots:** `46_main_menu_w10_21x9_notch.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/MainMenuPanel/GameTitleBanner` (`anchoredPos=(0, -88)`, `size=512×200`) vs `WaveSelectorCard/ChapterRibbon`.
- **What's Wrong:** Because `MainMenuPanel` shrinks inside `SafeArea` (minus the bottom 63px gesture bar), the top-anchored `GameTitleBanner` shifts closer to the center-anchored `WaveSelectorCard`, causing `ChapterRibbon` to physically clip off the bottom half of the `"MEDIEVAL CITADEL STRATEGY"` subtitle plaque.
- **Proposed Visual Fix:** Slightly reduce `GameTitleBanner` height or nudge its Y anchor upward (e.g., `-72` or shrink `512×200` → `468×182`) and/or nudge `WaveSelectorCard` down slightly, OR place `GameTitleBanner` + `WaveSelectorCard` inside a responsive vertical group / safe top-margin formula so there is always ≥14px clearance even on 21:9 with bottom inset.

### `[UI-09]` `ScoutWell` Enemy Count Labels Collide With Sprites & Crowd `COUNTER:`
- **Severity:** `Critical`
- **Screen / Aspect / State:** Main Menu (all waves with 3 distinct enemy types, especially Waves 10, 15, 20, 30, 40).
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `02_main_menu_wave10_boss_ch1.png`, `03_main_menu_wave20_boss_ch2.png`, `04_main_menu_wave30_boss_ch3.png`, `05_main_menu_wave40_boss_ch4_3star.png`, `06_main_menu_wave15_3star_ch2.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/MainMenuPanel/WaveSelectorCard/ScoutWell` (`FoeThumb_0..2/FoeCount_0..2`, `CounterLbl`), `Assets/Scripts/UI/MainMenuUI.cs` (`RefreshVisualScoutRows`).
- **What's Wrong:**
  1. White `×2` / `×3` / `×6` counts float directly on top of the lower-right corner of the enemy sprites with no badge backing pill, cluttering the sprite silhouettes.
  2. The 3rd enemy thumb's count (`×1` / `×2` / `×3`) ends only **~4px** from the word **`COUNTER:`**, visually smashing both halves of the scout row together.
  3. On waves with >3 distinct enemy types (e.g., Wave 40 in `05_main_menu_wave40_boss_ch4_3star.png`: icons show `×2, ×2, ×1` = 5 foes, while `ARMOR:` below says `3 None · 2 Light · 3 Heavy` = 8 foes), there is no `"+3"` overflow indicator, making the counts look contradictory.
- **Proposed Visual Fix:** Add tiny dark-espresso pill badges behind `FoeCount_0..2` below/overlapping each icon bottom-right, tighten `FoeThumb` spacing slightly (or add a thin vertical gold divider between the `FOES:` group and `COUNTER:` with ≥20px gap), and show a compact `"+N"` chip when more than 3 enemy types exist in the wave.

### `[UI-10]` Asymmetric `BossShieldScoutCard` Crowds the Enemy Cave & Leaves Left Empty
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu on Boss Waves (10, 20, 30, 40) — most tight at 16:9.
- **Screenshots:** `02_main_menu_wave10_boss_ch1.png`, `03_main_menu_wave20_boss_ch2.png`, `04_main_menu_wave30_boss_ch3.png`, `05_main_menu_wave40_boss_ch4_3star.png`, `37_main_menu_w10_16x9_notch.png`
- **Exact Object / Asset / Script:** `Assets/Scripts/UI/MainMenuUI.cs` (`EnsureBossShieldScoutPanel`, `anchoredPosition = (540f, 38f)`, `sizeDelta = 304×152`).
- **What's Wrong:** The floating side card sits asymmetrically on the right side of the lane (`x=1348–1652` at 16:9), leaving the entire left lane empty and placing it awkwardly close to the enemy stronghold sprite. Its `BOSS SHIELDS (ORDER)` heading is flat un-outlined red text, and `if (px > 246f) break;` can silently drop a 4th matching troop without indication.
- **Proposed Visual Fix:** Either give the card a slightly larger breathing margin away from the right cave and add subtle visual parity (e.g., matching `ui_panel_hud` header strip or `ui_card_frame_gold` border like `WaveSelectorCard` + espresso divider under the title), and align its horizontal position relative to `WaveSelectorCard`'s right edge with a consistent `24px` gutter across 16:9 / 20:9 / 21:9.

### `[UI-11]` `BATTLE WAVE` / `BOSS WAVE` Button Text Visually Off-Center
- **Severity:** `Polish`
- **Screen / Aspect / State:** Main Menu (all waves).
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `02_main_menu_wave10_boss_ch1.png`, `05_main_menu_wave40_boss_ch4_3star.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/MainMenuPanel/BattleBtn` (`Label` & crossed-swords icon).
- **What's Wrong:** The crossed-swords icon is anchored near the far left while the label sits centered inside the full button width, leaving a small left gap (~40px from swords) and a huge empty right gap (~110px to border).
- **Proposed Visual Fix:** Place the icon + label in a centered `HorizontalLayoutGroup` (`spacing = 14px`) inside `BattleBtn` so the combined icon+text lockup is optically centered.

### `[UI-12]` `RemoveAdsBtn` Container Style Clashes With Neighboring Top-Right Utility Buttons
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu top-right cluster.
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `02_main_menu_wave10_boss_ch1.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/MainMenuPanel/RemoveAdsBtn` (`ui_btn_gold_square` + `icon_no_ads.png`) vs `MenuSoundBtn` & `HowToPlayBtn` (`ui_circle_btn_obsidian`).
- **What's Wrong:** `?` and Sound share dark obsidian slate buttons, while `No-Ads` uses a bright saturated gold square housing a red-slashed circle over tiny `"AD"` text. It looks louder than the game crest's trim and visually breaks the utility toolbar family; `"AD"` is also cramped behind the thick diagonal red slash at mobile scale.
- **Proposed Visual Fix:** Match the `ui_circle_btn_obsidian` frame (with a thin gold trim ring if highlighting the store action) or keep gold only as a subtle badge tint, and simplify the red-crossed `"AD"` mark with a thinner slash and cleaner contrast inside the circle.

### `[UI-13]` `ARMORY & UPGRADES` Green Upgrade Arrow Badge Crowds `BATTLE` / `BOSS WAVE` Button
- **Severity:** `Polish`
- **Screen / Aspect / State:** Main Menu whenever any upgrade or early unlock is affordable.
- **Screenshots:** `02_main_menu_wave10_boss_ch1.png`, `04_main_menu_wave30_boss_ch3.png`, `05_main_menu_wave40_boss_ch4_3star.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/MainMenuPanel/ArmoryShopBtn` (`armoryUpgradeBadge`).
- **What's Wrong:** The green arrow sticks up above the top-right corner of `ArmoryShopBtn` and nearly touches the bottom lip of `BattleBtn` above it.
- **Proposed Visual Fix:** Increase vertical gap between `BattleBtn` and `ArmoryShopBtn` by ~8–10px (or anchor the upgrade arrow slightly right-outward on `ArmoryShopBtn`'s right cap) so it never touches the button above.

### `[UI-14]` Tiny Crest Subtitle & Dark Silhouette Blobs on `NextUnlockTeaser`
- **Severity:** `Polish`
- **Screen / Aspect / State:** Main Menu (all states) & Victory teaser pill.
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `02_main_menu_wave10_boss_ch1.png`, `06_main_menu_wave15_3star_ch2.png`
- **Exact Object / Asset / Script:** `Assets/_Assets/Sprites/UI/ui_logo_crest.png`, `MainMenuUI.cs` (`RefreshNextUnlockTeaser`), `GameEndUI.cs` (`EnsureVictoryTeaser`).
- **What's Wrong:**
  - `"MEDIEVAL CITADEL STRATEGY"` in `ui_logo_crest.png` renders at ~11–12px effective height — hard to read on phones.
  - Locked troop silhouettes rendered as flat `#261A14` black blobs at `32×32` (Spear in `02`, Crossbow in `06`, Stone Shield in `33`) lose all weapon/silhouette readability and look like smudges.
- **Proposed Visual Fix:** Enlarge the subtitle plaque & letter size in `ui_logo_crest.png` (or shorten subtitle), and tint locked teaser icons as a soft cool slate-brown silhouette with slight brightness (~`#4A423A`) or a tiny lock-tinted mini-portrait frame so the chibi helmet/weapon shape remains legible.

### `[UI-15]` `BOSS: <Name> (Armor → Counter)` Text Uses Soft Low-Contrast Colors on Warm Parchment
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu on Boss Waves (10, 20, 30, 40) & Defeat Tactical Intel (`36`).
- **Screenshots:** `02_main_menu_wave10_boss_ch1.png`, `03_main_menu_wave20_boss_ch2.png`, `04_main_menu_wave30_boss_ch3.png`, `05_main_menu_wave40_boss_ch4_3star.png`, `36_modal_defeat_shield_held.png`
- **Exact Object / Asset / Script:** `WaveSelectorCard/ScoutWell/ScoutReport` (`SiegeFront_Parchment_Mat`), `CampaignBalance.cs` (`DamageTypeHexColorOnLight`), `DefeatPanel/TacticalIntelBox/DefeatTipText`.
- **What's Wrong:** Colored inline keywords (`PIERCE` blue, `BLUNT` orange) inside `ScoutReport` and `DefeatTipText` look washed out / pastel-soft against warm cream parchment (`#F0E3C7`), especially `BLUNT` (`#A8550A` rendered thin without outline on `SiegeFront_Parchment_Mat`).
- **Proposed Visual Fix:** Darken light-surface semantic text slightly for WCAG contrast (`≥4.5:1`), e.g., Blunt `#8A4100`, Pierce `#13486E`, Slash `#8F1D17`, and ensure `ScoutReport` uses `Nunito-ExtraBold` consistently.

---

## 4. Main Menu Popups & Modals

### `[UI-16]` `NextUnlockTeaser` Peeks Out Behind `HowToPlayPanel` & `StarMilestonesPopup`
- **Severity:** `Critical`
- **Screen / Aspect / State:** How To Play carousel (all 5 slides) & Star Milestones popup.
- **Screenshots:** `07_popup_howtoplay_slide0.png`, `08_popup_howtoplay_slide1.png`, `09_popup_howtoplay_slide2.png`, `10_popup_howtoplay_slide3.png`, `11_popup_howtoplay_slide4.png`, `12_popup_star_milestones.png`, `47_star_milestones_21x9_notch.png`
- **Exact Object / Asset / Script:** `MainMenuUI.cs` (`EnsureNextUnlockTeaser`, `OnStarPillClicked`), `HowToPlayUI.cs` (`Open`).
- **What's Wrong:**
  - When `HowToPlayUI.Open()` is triggered directly (outside `MainMenuUI.OnHowToPlayClicked`), `NextUnlockTeaser` stays visible and peeks out awkwardly clipped below `HowToPlayPanel`.
  - When `StarMilestonesPopup` opens, `NextUnlockTeaser` always stays active underneath it, visually dangling off the bottom edge of the centered card (`12`, `47`).
- **Proposed Visual Fix:** Hide `NextUnlockTeaser` whenever *any* menu modal opens (or let `MainMenuPanel` manage teaser visibility inside `HandleGameStateChanged` / modal open-close hooks, including `StarMilestonesPopup` and `RemoveAdsPopup`).

### `[UI-17]` `HowToPlay` Slide 4 (`BOSS SHIELDS`) Visual Style Breaks From Slides 1, 2, 3 & 5
- **Severity:** `Major`
- **Screen / Aspect / State:** How To Play carousel — Slide 4 (`4 / 5`).
- **Screenshots:** `07_popup_howtoplay_slide0.png`, `08_popup_howtoplay_slide1.png`, `09_popup_howtoplay_slide2.png`, `10_popup_howtoplay_slide3.png`, `11_popup_howtoplay_slide4.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/HowToPlayPanel/SlideStage/Slide_BossShields` vs `Slide_0_Deploy`, `Slide_1_Counters`, `Slide_2_Bosses`, `Slide_3_Upgrade`.
- **What's Wrong:**
  - Slides 1, 2, 3, and 5 use **dark slate `ui_panel_hud` cards**, **ALL-CAPS `Nunito-ExtraBold` 28–30px captions**, and short labels (`BLUNT`, `SLASH`, `PIERCE`).
  - Slide 4 (`Slide_BossShields`) uses **pale cream `ui_card_frame` rows**, **sentence-case `Nunito-Bold` 20px caption**, **`"colour"` (British)**, **`PIERCING`/`SLASHING`**, and has massive empty right space inside each horizontal row.
- **Proposed Visual Fix:** Restyle `Slide_BossShields` to match the dark slate cards / bold uppercase `Nunito-ExtraBold` caption hierarchy (or keep cream cards only if tightened and centered with matching font size), fix `"colour"` → `"color"`, and equalize row widths so the right halves aren't bare.

### `[UI-18]` `HowToPlay` Tiny Un-Outlined Pagination Dots (`28×28` Tap Target) & Raw `< / >` Text
- **Severity:** `Major`
- **Screen / Aspect / State:** How To Play carousel (all 5 slides).
- **Screenshots:** `07_popup_howtoplay_slide0.png` through `11_popup_howtoplay_slide4.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/HowToPlayPanel/StepDot_0..4` (`28×28` `Button`), `PrevSlideBtn/Label` (`"< PREV"`), `NextSlideBtn/Label` (`"NEXT >"`), `SlideStage` flow triangles.
- **What's Wrong:**
  1. `StepDot_0..4` are `28×28`px — **well under comfortable mobile thumb tap targets** (recommended `≥48–60px` at 1080p) — and have **no dark outline**, looking flat and disconnected from the chunky dark-outlined UI kit.
  2. `< PREV` when disabled on Slide 1 looks pale washed grey with bright white outlined text (low distinction between disabled and active).
  3. Flow triangles (`▶`) in Slides 1–3 use thin outlined strokes rather than chunky cel-shaded arrows matching the button style.
  4. `SlideStage` (`1040px`) sits only `10px` from the left/right edges of `HowToPlayPanel` (`1060px`), leaving noticeably tighter side margins than top/bottom.
- **Proposed Visual Fix:** Add chunky espresso outlines to `StepDot_0..4` and enlarge each button's hit-area RectTransform to `52×52` (keeping dot graphic `20–24px` inside), dim disabled `< PREV` label alpha (`~55%`), swap thin ASCII `<`/`>` and stroke triangles for chunky rounded arrow icons, and pad `SlideStage` horizontally to `~996–1004px`.

### `[UI-19]` `HowToPlay` Slide 3 (`CRUSH BOSSES`) Tight Label & Mismatched Crown Icon
- **Severity:** `Polish`
- **Screen / Aspect / State:** How To Play carousel — Slide 3 (`3 / 5`).
- **Screenshots:** `09_popup_howtoplay_slide2.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/HowToPlayPanel/SlideStage/Slide_2_Bosses/BossCard/Lbl`, `KeepCard`.
- **What's Wrong:** `"WAVE 10 • 20 • 30 • 40"` nearly touches both side edges of the dark `BossCard` (`280px` wide). `KeepCard` says `"DESTROY GATE TO WIN"` but displays a yellow **crown** icon rather than a gate/fortress icon.
- **Proposed Visual Fix:** Widen `BossCard` slightly (e.g. `324px`) or tighten font size/spacing (`20–21px`), and swap the crown icon on `KeepCard` for a stronghold/broken-shield icon (or re-label to `"VICTORY!"`).

### `[UI-20]` `StarMilestonesPopup` Close `X` Collides With Corner Stud & Header Ribbon
- **Severity:** `Major`
- **Screen / Aspect / State:** Star Milestones popup (all aspect ratios).
- **Screenshots:** `12_popup_star_milestones.png`, `47_star_milestones_21x9_notch.png`
- **Exact Object / Asset / Script:** `MainMenuUI.cs` (`EnsureStarMilestonesPopup`, `closeBtnGo` at `(-24, -24)`, `size=58×58`, `HeaderRibbon` `size=490×74`, `ThresholdNotches`).
- **What's Wrong:**
  1. `CloseBtn` (`58×58`) is positioned right over the top-right corner border and **clips the corner stud & brushes the dark wood header ribbon** — inconsistent with `HowToPlayPanel` and `UpgradeShopPanel`, where the red `X` sits cleanly inside the top-right padding.
  2. `STAR MILESTONES  24 / 120` sits tightly between the ribbon's gold studs (`490px` wide).
  3. `ThresholdNotches` (`sizeDelta = (4, 4)` with `Outline`) extend past the rounded bar fill vertically when viewed against the pinched frame.
  4. `StarMilestonesPopup` uses a flat hardcoded **`0.78` alpha** dark overlay instead of the shared `0.60` `ModalScrim`, AND is parented to `Static_Canvas` directly without an inner `SafeArea` container.
- **Proposed Visual Fix:** Inset `CloseBtn` inside the card (`(-44, -44)` or `(-36, -36)` with `64×64` hit target, widen `Card` slightly or narrow `HeaderRibbon` cleanly), widen `HeaderRibbon` to `520px`, trim notch height strictly inside the bar mask, unify backdrop scrim opacity (`0.60`), and wrap `Card` in a `SafeAreaFitter` container.

### `[UI-21]` `RemoveAdsPopup` Missing Close `X` Button & Background Clutter Peek
- **Severity:** `Major`
- **Screen / Aspect / State:** Remove Ads modal (`16:9`).
- **Screenshots:** `13_popup_remove_ads.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/RemoveAdsPopup`, `ModalScrim`.
- **What's Wrong:** Unlike `HowToPlayPanel`, `StarMilestonesPopup`, and `UpgradeShopPanel`, `RemoveAdsPopup` has no top-right `X` close button (only `LATER`). Also, because `ModalScrim` is `0.60` alpha and `RemoveAdsPopup` is smaller than `WaveSelectorCard`, the bright green `Armory` arrow and `BattleBtn` corners create noisy clutter right behind the dialog's outline.
- **Proposed Visual Fix:** Add a consistent top-right red `X` close button (or confirm `LATER` matches design intent) and slightly deepen `ModalScrim` alpha to `0.68–0.72` (consistent across every modal) to separate dialogs cleanly from the Main Menu card.

### `[UI-22]` Double-Stacked Scrim & Peeking `PausePanel` Behind `QuitConfirmOverlay`
- **Severity:** `Major`
- **Screen / Aspect / State:** Quit Confirmation modal (both from Main Menu and from Pause).
- **Screenshots:** `14_popup_quit_menu.png`, `31_modal_quit_paused.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/QuitConfirmOverlay` + `UI/Static_Canvas/SafeArea/ModalScrim` (`watchedPanels` includes `QuitConfirmOverlay`).
- **What's Wrong:**
  - `ModalScrim` watches `QuitConfirmOverlay`, AND `QuitConfirmOverlay` has its **own** full-screen dark Image — stacking two dark scrims on top of each other (making the background nearly pitch black in `14` & `31`, noticeably darker than `RemoveAdsPopup` and `HowToPlayPanel`).
  - When opened from Pause (`31_modal_quit_paused.png`), `PausePanel` stays visible right behind `QuitPanel`, with `RESUME` peeking out directly behind `"LEAVE BATTLEFIELD?"` and `EXIT GAME` peeking behind the bottom border.
- **Proposed Visual Fix:** Remove `QuitConfirmOverlay` from `ModalScrim.watchedPanels` (or use transparent hit-blocker on `QuitConfirmOverlay` so only `ModalScrim` renders **one** unified scrim), and temporarily hide `PausePanel` (or raise `QuitConfirmOverlay`'s own backdrop alpha cleanly) while `QuitPanel` is open.

---

## 5. Armory & Upgrades (Master-Detail View)

### `[UI-23]` Left Roster Scroll View Hides 7th Troop (`Stone Hammer`) With No Fade Cue & Squished Scrollbar
- **Severity:** `Critical`
- **Screen / Aspect / State:** Armory & Upgrades (16:9 and 20:9).
- **Screenshots:** `15_armory_unlocked_upgradeable.png`, `16_armory_unlocked_unaffordable.png`, `17_armory_max_level.png`, `18_armory_locked_affordable.png`, `19_armory_locked_unaffordable.png`, `39_armory_20x9.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/UpgradeShopPanel/RosterWell/ScrollView` & `Scrollbar/Handle`.
- **What's Wrong:** Only 6 of 7 troops fit visibly (`Sword`, `Knife`, `Bow`, `Stone Shield`, `Spear`, `Crossbow`); **`Stone Hammer` is completely hidden below the viewport fold** with zero bottom fade gradient (`Assets/_Assets/Sprites/UI/ui_scroll_fade.png` already exists in the project unused!), zero peek of the 7th card's top border, and a `12px`-wide scrollbar whose `Handle` stretches `ui_btn_gold` (`border=(36,36,36,32)`).
- **Proposed Visual Fix:** Add a soft bottom `ui_scroll_fade.png` overlay (hidden when scrolled to the bottom) and either slightly reduce card vertical height (`196` → `176–180px`) so the top edge of `Stone Hammer` peeks into view, signaling scrollability — plus replace the scrollbar handle sprite with a slim rivet-free `ui_rounded_rect.png`.

### `[UI-24]` Inspector Disabled Action Button Looks Active & `MAXED` Label Is Off-Center
- **Severity:** `Major`
- **Screen / Aspect / State:** Armory & Upgrades — Unaffordable (`16`), Max Level (`17`), Locked Unaffordable (`19`).
- **Screenshots:** `16_armory_unlocked_unaffordable.png`, `17_armory_max_level.png`, `19_armory_locked_unaffordable.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/UpgradeShopPanel/UnitInspector/InspectorActionBtn`, `actionCoinIcon`, `actionButtonText`, `Assets/Scripts/UI/UpgradeShopUI.cs` (`RefreshSelectionAndInspector`).
- **What's Wrong:**
  1. When **`MAXED`** (`17_armory_max_level.png`), `actionCoinIcon.enabled = false` hides the coin graphic, **but the label's horizontal offset stays shifted left**, making `"MAXED"` visibly off-center inside the button.
  2. On affordable **`UPGRADE 90`** / **`UNLOCK EARLY 1100`** (`15`, `18`), the gold coin floats far to the right edge of the button instead of grouped neatly with the price.
  3. Disabled buttons (`UPGRADE 585`, `UNLOCK EARLY 3200`) display bright full-contrast white text and a full-saturation bright gold coin icon on a dark slate 3D button — making them look like active dark buttons rather than clearly disabled/unaffordable.
- **Proposed Visual Fix:** Group label + coin inside a centered `HorizontalLayoutGroup` so hiding the coin auto-centers `"MAXED"` perfectly and keeps `[coin] 90` balanced. For unaffordable states, reduce coin saturation/alpha (`~0.45`) and tint label to soft cool grey (`#C8CFD6`) or use a flatter muted button style.

### `[UI-25]` Locked-but-Affordable Roster Card Shows Same Green Upgrade Arrow as Upgrades
- **Severity:** `Major`
- **Screen / Aspect / State:** Armory & Upgrades — Locked + Affordable Early Unlock (`Spear` in `18`).
- **Screenshots:** `18_armory_locked_affordable.png`
- **Exact Object / Asset / Script:** `Assets/Prefabs/UI/UpgradeShopCard.prefab` -> `UpgradeBadge`, `LockOverlay`; `Assets/Scripts/UI/UpgradeShopCardUI.cs`.
- **What's Wrong:** An affordable locked card displays the exact same green upward arrow badge in the top-left corner as an affordable level upgrade, and its small padlock icon sits cramped right over the bottom-left card border with low contrast against warm beige parchment.
- **Proposed Visual Fix:** Use a gold unlock icon/badge (or amber star/key tint) on affordable locked cards to visually distinguish **"Unlock Early"** from **"Level Up"**, and give `LockOverlay` a clean dark espresso backing circle tucked cleanly inside the card corner (not straddling the outer frame).

### `[UI-26]` Mismatched Tag/Box Shapes & Weak Contrast on `MAX` / Arrow Delta in Inspector
- **Severity:** `Major`
- **Screen / Aspect / State:** Armory & Upgrades — Unit Inspector (`15`–`19`).
- **Screenshots:** `15_armory_unlocked_upgradeable.png`, `16_armory_unlocked_unaffordable.png`, `17_armory_max_level.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/UpgradeShopPanel/UnitInspector`: `RangePill` (`ui_pill_obsidian_gold`), `InspectorDmgBadge` (`ui_dmg_badge_pill`), `ArmorTag` (`ui_card_frame`), `StrongVsBox` (`ui_pill_badge`), `WeakVsBox` (`ui_card_frame`), `HpStat`, `DmgStat`, `UpgradeShopCardUI/LevelText`.
- **What's Wrong:**
  - Top metadata row mixes **3 distinct container shapes** (`MELEE` dark beveled pill, `SLASHING` red capsule, `No Armor` rectangular card frame).
  - Matchup row right below pairs a **rounded capsule** (`StrongVsBox`) with a **sharp rectangular card** (`WeakVsBox`), plus mismatched font weights (`ExtraBold` vs `Bold`).
  - `HP: 112 → 122 (+10)` uses a thin, tiny unicode `→` that looks frail next to bold `LilitaOne`/`Nunito-ExtraBold` numerals.
  - On `UpgradeShopCard` (`17`), `"MAX"` text (`#9C6006`) is noticeably softer/lower contrast on cream parchment than `"Lv.6"` (`#332117`).
- **Proposed Visual Fix:** Unify `ArmorTag`, `StrongVsBox`, and `WeakVsBox` to one consistent pill sprite (`ui_pill_badge`) with matching `Nunito-ExtraBold` font weight and equal heights; replace `→` with a bolder right-arrow icon or slightly larger `<size>` tag; deepen `"MAX"` badge contrast (e.g., `#7A4600` inside a subtle gold tint well).

### `[UI-27]` Unused Legacy `DmgTag` Object Under `UnitInspector` & Missing Stars Pill Parity
- **Severity:** `Polish`
- **Screen / Aspect / State:** Armory & Upgrades.
- **Screenshots:** `15_armory_unlocked_upgradeable.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/UpgradeShopPanel/UnitInspector/DmgTag` (disabled at runtime when `inspectorDamageBadge` is present), `VictoryStats` & `DefeatStats` (`col=#00000000 rect=10×10`).
- **What's Wrong:** Dead legacy objects (`DmgTag`, `VictoryStats`, `DefeatStats`) remain serialized in `GameScene.unity` and still receive text updates.
- **Proposed Visual Fix:** Optional cleanup — safely leave inactive or remove once confirmed unreferenced by tests, reducing scene hierarchy clutter.

---

## 6. In-Game Combat HUD & Battlefield (All 4 Chapters)

### `[UI-28]` `Ad not ready` Notice Toast Covers Troop Dock & Uses Default Font/Plain Rectangle
- **Severity:** `Critical`
- **Screen / Aspect / State:** Combat HUD (and persists above Pause, Quit, Victory modals until timer expires!).
- **Screenshots:** `28_hud_ad_notice_toast.png`, `29_hud_first_shield_tutorial.png`, `30_modal_pause.png`, `31_modal_quit_paused.png`, `32_modal_victory_1star.png`
- **Exact Object / Asset / Script:** `Assets/Scripts/Monetization/MonetizationManager.cs` (`EnsureToastVisual`, `sortingOrder = 950`, `anchoredPosition = (0f, 132f)`).
- **What's Wrong:**
  1. The toast spawns directly across the middle of the **7-card Troop Deployment Dock** (`y = 132px`), blocking player taps and hiding troop portraits during combat.
  2. It uses an **untextured flat dark rectangle** (`Image` with no sprite) and **`TMP_Settings.defaultFontAsset` (`LiberationSans`)**, visually clashing against every other Hearthwood element.
  3. Because its canvas sits at `sortingOrder = 950`, it renders **on top of Pause, Quit, First Shield Tutorial, and Victory modals**!
- **Proposed Visual Fix:** Move the toast above the lane center-bottom gap or below `TimerParPill` (e.g., upper-mid screen clear of both the HUD and deployment cards, `y ≈ 260–310` or top-below-controls), style it with `ui_pill_obsidian_gold` + `LilitaOne` / `Nunito-ExtraBold`, lower its `sortingOrder` below modal overlays (or dismiss on state change/pause).

### `[UI-29]` Bone Titan Boss Shield Bubble Clips Axe Blade & Feet Outside Circle
- **Severity:** `Critical`
- **Screen / Aspect / State:** Wave 40 Boss Fight — Boss Color Shield active (16:9, 20:9, 21:9).
- **Screenshots:** `24_hud_ch4_boss40_shield_active.png`, `25_hud_boss_shield_countdown.png`, `26_hud_shield_reminder_banner.png`, `42_hud_boss40_7cards_20x9.png`, `43_hud_boss40_7cards_21x9.png`
- **Exact Object / Asset / Script:** `Assets/Prefabs/Enemy/Boss/BoneTitan.prefab` -> `BossColorShield` (`shellOffset`, `shellScale`).
- **What's Wrong:** The circular barrier shell is too small / offset too high for Bone Titan's wide silhouette — his giant crimson-edged axe head pokes straight out the left edge of the bubble, and his lower bone feet protrude at the bottom rim.
- **Proposed Visual Fix:** Increase Bone Titan's `shellScale` (and re-center `shellOffset` slightly left/down to enclose the axe and feet cleanly, plus inspect Slime Queen, Goblin King, and Necromancer shells for the same fit during Phase 2!).

### `[UI-30]` Player Citadel Uses Recolored `fortress_goblin` Sprite (Identical to Chapter II Enemy Stronghold!)
- **Severity:** `Major`
- **Screen / Aspect / State:** Battlefield (especially Chapter II Waves 11–20!).
- **Screenshots:** `21_hud_ch2_4cards_mid_clash.png`, `22_hud_ch2_damage_popups.png`
- **Exact Object / Asset / Script:** `ENVIRONMENT/PlayerCave/fortress_goblin` vs `ENVIRONMENT/EnemyCave/fortress_goblin` (Chapter II).
- **What's Wrong:** On Chapter II, both sides of the battlefield render the **exact same wooden palisade sprite**, merely tinted cool green-grey (player) vs warm tan (enemy). In addition, the player citadel sits cropped off the left screen edge and looks desaturated compared to the vibrant chibi player troops.
- **Proposed Visual Fix:** Create or assign a distinct **Player Citadel** sprite (warm stone keep + blue/gold banner matching the UI palette & `baseline_troops.png` bold outline + flat cel-shading style) so the player immediately owns a recognizable medieval fortress separate from the Goblin Stronghold.

### `[UI-31]` Large Empty Foreground Strip, Stretched Road Dashes & Flat Triangle Pines
- **Severity:** `Major`
- **Screen / Aspect / State:** Main Menu & Combat Battlefield across all 4 chapters and aspect ratios.
- **Screenshots:** `01_main_menu_wave1_fresh.png`, `04_main_menu_wave30_boss_ch3.png`, `05_main_menu_wave40_boss_ch4_3star.png`, `20_hud_ch1_2cards_early.png`, `23_hud_ch3_7cards_late.png`, `43_hud_boss40_7cards_21x9.png`
- **Exact Object / Asset / Script:** `ENVIRONMENT/Background/*` (`SkyAndField`, `BattleLaneRoad`, `env_lane_decal_tracks`, `MidHillsPines`), `Assets/Scripts/VFX/BattlefieldThemeController.cs`.
- **What's Wrong:**
  1. The bottom ~25% of the screen (`SkyAndField` below the road) is a bare, flat teal-green slab with only 2 small rocks and 2 tufts.
  2. `env_lane_decal_tracks` renders as 3 flat rectangular dash rows with abrupt square ends repeating across the road.
  3. `MidHillsPines` uses bare sharp geometric triangles that clash with the soft organic clouds and rounded hills.
  4. In **Chapter III (Necropolis Night)** (`04`, `23`) and **Chapter IV (Obsidian Dusk)** (`05`, `24`), the dirt road barely darkens/tints, staying bright sunny beige-tan under a midnight-violet / ember-crimson sky!
- **Proposed Visual Fix:** Tint `BattleLaneRoad` + edge decals per chapter in `BattlefieldThemeController` (cool slate-violet dirt in Ch. III, warm ash-brown in Ch. IV), soften `env_lane_decal_tracks` into organic tapered ruts, enrich the lower foreground subtly (subtle darker cel-shaded ground band / tufts matching `baseline_enemies.png`), and replace raw triangle pines with rounded chunky cartoon trees/silhouettes.

### `[UI-32]` `TroopButton` Microscopic Nameplate, Crowded `Lv.` Badge, Bolt Overlap & Head-Slicing Charge Wipe
- **Severity:** `Major`
- **Screen / Aspect / State:** Combat HUD Deployment Dock (2, 4, and 7 cards).
- **Screenshots:** `20_hud_ch1_2cards_early.png`, `21_hud_ch2_4cards_mid_clash.png`, `23_hud_ch3_7cards_late.png`, `24_hud_ch4_boss40_shield_active.png`
- **Exact Object / Asset / Script:** `Assets/Prefabs/UI/TroopButton.prefab` (`NameText`, `LevelBadge`, `CostBadge`, `EnergyChargeWipe`, `ShieldPulseOutline`).
- **What's Wrong:**
  1. `NameText` (`autoSize 9–13.5px`) is tiny and `"Stone Hammer"` literally touches the left edge of `Lv.8` (`23`, `24`).
  2. `EnergyChargeWipe` cuts horizontally straight across the **middle of the troop's face/eyes** during charging (`21` Stone Shield, `23` Crossbow & Stone Hammer).
  3. `CostBadge`'s yellow bolt icon slightly overlaps the left dark outline edge of the cyan pill (`20`–`24`).
  4. `ShieldPulseOutline` on adjacent counter cards (`Bow` + `Spear` in `24`) visually touches/merges between cards, creating a busy neon-cyan wall.
- **Proposed Visual Fix:** Shrink/reposition `LevelBadge` as a compact pill above the nameplate (or corner pip), move `NameText` to full width (`autoSize 11–14.5px`, dark crisp backing bar), adjust `EnergyChargeWipe` to either fill a sleek bottom/rim progress bar (or keep subtle `35%` alpha veil with crisp white portrait edge so faces stay clear), nudge `BoltIcon` `+4px` inward, and increase `DeploymentMenu` horizontal `spacing` slightly (`4–6px`) so adjacent `ShieldPulseOutline` glows breathe cleanly.

### `[UI-33]` Low-Contrast Resisted/Overpen Floating Combat Popups Over Sunset/Night Hills
- **Severity:** `Major`
- **Screen / Aspect / State:** Combat HUD — floating damage numbers across chapters.
- **Screenshots:** `22_hud_ch2_damage_popups.png`
- **Exact Object / Asset / Script:** `Assets/Scripts/VFX/DamagePopupManager.cs` (`isOverpen` `#9AA8B8`, `isResisted` `#B8BEC4`, `isPlayerHit` `#FF7A72`).
- **What's Wrong:** Against Chapter II's violet-grey mountains (`22`), resisted (`12`) and overpen (`18`) popups look dull and muddy, blending into the backdrop. By contrast, crit (`84!`), normal (`42`), and `BLOCKED` pop with crisp white/gold contrast.
- **Proposed Visual Fix:** Lighten muted resisted/overpen fills slightly (e.g., `#D0D8E2` / `#C6D4E3` with a slightly thicker espresso outline on `outlinedMaterial`) so they stay subordinate to crits yet read effortlessly over all 4 chapter skies/mountains.

### `[UI-34]` `ShieldReminderBanner` Icon Straddles Left Pill Border & Negative Rect Label
- **Severity:** `Major`
- **Screen / Aspect / State:** Combat HUD — Boss Shield Reminder Banner.
- **Screenshots:** `26_hud_shield_reminder_banner.png`, `27_hud_boss_intro_banner.png`, `28_hud_ad_notice_toast.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/BattleHUD/ShieldReminderBanner/ReminderBadge` (`36×36`, child `Label` has **`rect = -6×32`!**).
- **What's Wrong:** The circular orange hammer icon (`ReminderBadge`) sits right on top of the rounded left cap/border edge of the banner pill instead of comfortably inset inside it, and its hidden `Label` RectTransform has a negative width (`-6px`).
- **Proposed Visual Fix:** Shift `ReminderBadge` inward (`+12px` X) with matching left padding on `ReminderText`, enlarge the icon circle cleanly inside the pill height, and fix the `ReminderBadge/Label` rect/offsets (or deactivate cleanly via `iconOnly`).

### `[UI-35]` Top HUD Micro-Alignment: `SpeedBtn` vs `PauseBtn` Heights, Star Ticks & Skull Edge Padding
- **Severity:** `Polish`
- **Screen / Aspect / State:** Combat HUD top bar across all waves and aspect ratios.
- **Screenshots:** `20_hud_ch1_2cards_early.png`, `24_hud_ch4_boss40_shield_active.png`, `44_hud_boss40_7cards_21x9_notch.png`
- **Exact Object / Asset / Script:**
  - `WaveControlsPanel/SpeedBtn` (`76×56`) vs `PauseBtn` (`62×62`) — mismatched heights side by side.
  - `PlayerHpPanel/HpBarBg/StarThresholdTicks` — ticks poke below the bottom frame border and tiny star icons hover slightly disconnected above the top bar border.
  - `EnemyHpPanel` skull icon & `BossHpBanner` skull icon hug the right inner panel padding closely.
  - `WaveProgressStrip` (`26px` tall) crowds `FOES LEFT 14` white text right against the top/bottom bar borders.
- **Proposed Visual Fix:** Match `SpeedBtn` height to `PauseBtn` (`76×62` or `76×60` & `60×60`), clip vertical star threshold ticks inside the bar frame height with star icons cleanly docked on the rim, nudge right-side skull icons `-6px` inward, and bump `WaveProgressStrip` height to `30px` for breathable vertical padding.

### `[UI-36]` `EnergyPanel` Sits on Lower-Order `Dynamic_Canvas` (`sortOrder=5`) Than `Static_Canvas` (`10`)
- **Severity:** `Polish`
- **Screen / Aspect / State:** Combat HUD, Pause, Victory, Defeat, First Shield Tutorial.
- **Screenshots:** `29_hud_first_shield_tutorial.png`, `30_modal_pause.png`, `45_first_shield_21x9_notch.png`
- **Exact Object / Asset / Script:** `UI/Dynamic_Canvas` (`sortOrder=5`) containing `EnergyPanel` vs `UI/Static_Canvas` (`sortOrder=10`) containing `DeploymentMenu`, `BattleHUD`, `ModalScrim`.
- **What's Wrong:** Works currently for dimming (since `ModalScrim` at `10` dims `EnergyPanel` at `5`), which is good — however if `EnergyPanel` surge VFX pop upward (`EnergyUI.TriggerEnergySurgeVFX`), particles/floating `+30` text could render *behind* `Static_Canvas` elements like `BattleHUD` or overlays if they ever overlap.
- **Proposed Visual Fix:** Keep in mind when adjusting surge popups (or clamp/test surge VFX clearance); optionally note canvas layering convention cleanly so `EnergySurgePopup` stays clearly visible in front of world units and HUD edges.

### `[UI-37]` `FirstShieldCardOverlay` Missing `SafeArea` & Uses Mixed-Case `"Got it"` Button
- **Severity:** `Major`
- **Screen / Aspect / State:** Combat HUD — First Boss Shield Tutorial popup (`29`, `45`).
- **Screenshots:** `29_hud_first_shield_tutorial.png`, `45_first_shield_21x9_notch.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/FirstShieldCardOverlay/Card/GotItBtn/Label` (`"Got it"`).
- **What's Wrong:**
  - Every other CTA button in the entire game uses **ALL CAPS** (`NEXT >`, `PLAY!`, `RESUME`, `RETRY WAVE`, `STAY`, `QUIT GAME`, `LATER`, `UPGRADE`); `"Got it"` breaks button copy consistency.
  - `FirstShieldCardOverlay` sits directly under `Static_Canvas` with no `SafeAreaFitter` child wrapper.
  - `BodyText` uses `Nunito-Bold` while peer popups use `Nunito-ExtraBold`.
- **Proposed Visual Fix:** Change `"Got it"` → `"GOT IT"`, wrap `Card` in a `SafeAreaFitter` container, switch `BodyText` to `Nunito-ExtraBold`, and unify scrim alpha (`0.68`) with all other modals.

---

## 7. Pause Modal

### `[UI-38]` `PausePanel` Mismatched Slider Fill Colors, Ambiguous `SOUND: ON` Color & Background Shield Pill Peek
- **Severity:** `Major`
- **Screen / Aspect / State:** Pause modal (`16:9`).
- **Screenshots:** `30_modal_pause.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/PausePanel/AudioWell` (`MusicVolumeRow/Slider`, `SfxVolumeRow/Slider`, `PauseSoundBtn`).
- **What's Wrong:**
  1. `MUSIC` fill is **blue** while `SFX` fill is **green** — inconsistent semantic colors for two parallel audio sliders.
  2. `SOUND: ON` uses `ui_btn_slate` (the same slate color family as `EXIT GAME`), with no speaker icon to mirror the Main Menu sound button.
  3. The world-space stalemate countdown pill (`"Break the shield! 4s"`) peeks awkwardly out from behind the right side of `PausePanel`, clipping `"PIERCING"` to `"ERCING"`.
- **Proposed Visual Fix:** Use one unified slider fill color (e.g., vibrant emerald green or sky blue for both `MUSIC` and `SFX`, with dark espresso thumb outline), add a small speaker icon to `SOUND: ON / OFF` (or style `ON` with subtle emerald/cobalt accent), and hide/dim world-space `ShieldCountdownCanvas` while `GameState.WavePaused` (just visual visibility).

---

## 8. Victory & Defeat Modals

### `[UI-39]` `StarPerkUnlockedBanner` Clipped Off Top Edge & `VictoryNextUnlockTeaser` Overlaps AdMob Banner (21:9 + Notch)
- **Severity:** `Critical`
- **Screen / Aspect / State:** Victory Modal with Troop Unlock and/or Star Perk Unlocked — **16:9, 20:9, and critically 21:9 + notch**.
- **Screenshots:** `33_modal_victory_3star_troop_unlock.png`, `34_modal_victory_perk_unlocked.png`, `41_victory_unlock_20x9.png` *(plus exact `measure_rects` telemetry below)*.
- **Exact Object / Asset / Script:**
  - `GameEndUI.cs` (`EnsureVictoryPerkBanner`: `anchoredPosition = (0, 78)`, `size = 610×64`)
  - `GameEndUI.cs` (`RefreshVictoryPerkAndTeaser`: `anchoredPosition = hasTroopUnlock ? (0, -388) : (0, -12)`, `size = 396×52`)
  - `UI/Static_Canvas/SafeArea/AdBannerBar`
- **Measured Collision Proof (2520×1080, SafeArea `L=120, R=120, B=63`):**
  - **`StarPerkUnlockedBanner`:** `screenRect = [x:911–1609, y:1046–1119]` → **CLIPPED 39px OFF THE TOP OF THE 1080px SCREEN!**
  - **`VictoryNextUnlockTeaser`:** `screenRect = [x:1033–1487, y:118–177]` vs **`AdBannerBar`:** `screenRect = [x:870–1650, y:84–155]` → **37px VERTICAL OVERLAP!** A live AdMob banner physically covers the bottom ~70% of the `"Next Troop: ..."` pill!
  - Even at `16:9` (`33`, `34`) and `20:9` (`41`), `VictoryNextUnlockTeaser` hangs awkwardly **outside** the bottom of `VictoryPanel` floating in empty green space.
- **Proposed Visual Fix:** Move `StarPerkUnlockedBanner` **inside** `VictoryPanel` (or directly below the stars / compact badge between `VictoryHeader` and `VictorySummaryCard` so it never exceeds `VictoryPanel`'s bounds), and place `VictoryNextUnlockTeaser` **inside** `VictoryPanel` (slightly compacting vertical padding on `VictorySummaryCard` / buttons) so zero elements ever hang outside the card or touch `AdBannerBar`.

### `[UI-40]` `VictoryPanel` Empty Summary Void, Left-Aligned Spotlight Card & Tight Stat Chip Labels
- **Severity:** `Major`
- **Screen / Aspect / State:** Victory Modal (`1-star`, `3-star + troop unlock`, `perk unlocked`).
- **Screenshots:** `32_modal_victory_1star.png`, `33_modal_victory_3star_troop_unlock.png`, `34_modal_victory_perk_unlocked.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/GameEndPanels/VictoryPanel`: `VictorySummaryCard`, `UnlockSpotlightCard/UnlockText`, `VictoryArmoryBadge`, `VictoryStatChips/Chip_*`.
- **What's Wrong:**
  1. On a repeat 1-star clear (`32`), `VictoryBonusChips` is empty, leaving the lower half of `VictorySummaryCard` as a huge blank gold rectangle.
  2. `UnlockSpotlightCard` (`33`, `34`) left-aligns `"NEW TROOP: BOW!"` inside a wide `560px` card, leaving the entire right half empty.
  3. `victoryArmoryBadge` (green up arrow) sits awkwardly **inside** the blue `ARMORY` button's right edge, hugging the button border instead of sitting cleanly at the top-right corner like Main Menu's badge.
  4. On `VictoryStatChips`, the `"SLAIN"` / `"DEPLOYED"` / `"LOST"` / `"TIME"` captions (`13px`) hug the top curved border of the pill, and `TIME` (`0:06 / 0:30`) shrinks dramatically relative to the other 3 numeric values.
- **Proposed Visual Fix:** Vertically center `WAVE X CLEARED!` + `+GOLD` when bonus chips are empty (or show a subtle `"BEST: X★"` / `"PAR: 0:30"` chip), center the portrait + `"NEW TROOP: ..."` lockup inside `UnlockSpotlightCard`, anchor `victoryArmoryBadge` cleanly on the outer top-right corner of `ARMORY`, and increase stat chip height slightly (`62` → `68px`) with balanced `12–13px` top/bottom padding.

### `[UI-41]` `DefeatPanel` Missing Coin Icon Next to Consolation Gold & Misaligned `TACTICAL INTEL` Header
- **Severity:** `Major`
- **Screen / Aspect / State:** Defeat Modal (normal & shield-held).
- **Screenshots:** `35_modal_defeat_normal.png`, `36_modal_defeat_shield_held.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/GameEndPanels/DefeatPanel`: `DefeatSummary`, `TacticalIntelBox/IntelHeader`.
- **What's Wrong:**
  1. `"WAVE 10 FAILED • +35"` omits the **gold coin icon** next to `+35` (every other gold value in the game includes a coin icon, making `+35` ambiguous).
  2. `TACTICAL INTEL` header inside `TacticalIntelBox` is left-offset at an awkward horizontal coordinate (`~1/5` from left edge), neither left-aligned to the badge edge nor centered across the box.
- **Proposed Visual Fix:** Add a crisp inline `icon_gold_coin` next to `+35` (matching `VictorySummaryCard` coin styling), and center `TACTICAL INTEL` horizontally across `TacticalIntelBox` (or align flush left with `DefeatCounterBadge`'s left edge).

### `[UI-42]` `DefeatPanel` Armory Glow Is Invisible Against Warm Cream Parchment
- **Severity:** `Major`
- **Screen / Aspect / State:** Defeat Modal when the player can afford an upgrade or unlock.
- **Screenshots:** `35_modal_defeat_normal.png`, `36_modal_defeat_shield_held.png`
- **Exact Object / Asset / Script:** `UI/Static_Canvas/SafeArea/GameEndPanels/DefeatPanel/ArmoryGlow` (`262×94` using `ui_card_glow.png`, `color=#FFD94CE6`) behind `DefeatShopBtn` (`236×68`).
- **What's Wrong:** Live inspection confirmed `ArmoryGlow.activeSelf == true` and `alpha = 0.90`! Yet it is completely invisible in both `35` and `36`, because `ui_card_glow.png`'s soft pale-yellow alpha halo fades within its `48px` border and only extends `13px` past the dark button outline against `#F5E8CE` cream parchment (near-zero contrast!).
- **Proposed Visual Fix:** Replace the invisible pale halo with a crisp pulsing golden outer rim (`ui_shield_pulse_border` tinted `#F7B928`, or matching the green upgrade arrow badge on `ARMORY` as used on Main Menu & Victory so the affordance is unmistakable and consistent across all 3 screens!).

### `[UI-43]` Cross-Screen Button Tap Target Audit (`StepDot_0..4` Under Mobile Minimum)
- **Severity:** `Polish`
- **Screen / Aspect / State:** Global interactive controls (`1920×1080`).
- **Exact Object / Asset / Script:** Scene-wide button audit.
- **What's Wrong:** Nearly all primary buttons are comfortable (`62–92px` tall). Exceptions below `60px` at 1080p:
  - `HowToPlayPanel/StepDot_0..4`: **`28×28px`** (**too small — covered in `[UI-18]`**)
  - `PausePanel/AudioWell/PauseSoundBtn`: `404×52px` (usable wide, slightly slim)
  - `PausePanel/PauseQuitBtn`: `268×52px` (usable wide, slightly slim)
  - `BattleHUD/EnergyBoostAdBtn`: `182×56px`
  - `BattleHUD/WaveControlsPanel/SpeedBtn`: `76×56px` (paired with `62×62` Pause — covered in `[UI-35]`)
  - `VictoryPanel/VictoryShopBtn` & `VictoryMenuBtn`: `236×58px` (note `Defeat` equivalents are taller at `236×68px`!)
- **Proposed Visual Fix:** Match Victory secondary button heights to Defeat (`58` → `64–66px` if space allows after `[UI-39]`), widen `EnergyBoostAdBtn` hit padding slightly, and bring `SpeedBtn` to `76×62px`.

### `[UI-44]` Multi-Aspect Check Summary (`20:9` & `21:9`)
- **Severity:** `Polish` (non-blocking observation; critical clippings tracked under `[UI-08]` & `[UI-39]`)
- **Screen / Aspect / State:** `2400×1080` & `2520×1080` with notch safe area.
- **Screenshots:** `38_main_menu_wave10_20x9.png`, `39_armory_20x9.png`, `40_howtoplay_shields_20x9.png`, `41_victory_unlock_20x9.png`, `42_hud_boss40_7cards_20x9.png`, `43_hud_boss40_7cards_21x9.png`, `44_hud_boss40_7cards_21x9_notch.png`, `45_first_shield_21x9_notch.png`, `46_main_menu_w10_21x9_notch.png`, `47_star_milestones_21x9_notch.png`
- **What's Working Well:** `SafeAreaFitter` properly pushes `BattleHUD`, `EnergyPanel`, `DeploymentMenu`, and `MainMenuPanel` top pills inward away from 120px side cutouts and 63px bottom gesture bars. `UpgradeShopPanel` scales cleanly across 16:9, 20:9, and 21:9.
- **Noted Gap / Minor Polish:** On 21:9 (`43`, `44`), `EnergyPanel` (left) and `DeploymentMenu` (right) drift very far apart, leaving a wide bare slab in the center; slightly tightening `SafeArea` horizontal padding isn't needed, but adding visual richness to the lower foreground (`[UI-31]`) makes that gap feel intentional and grounded.

---

## Complete Screenshot Index (48 Captures)

| Range | Screens Covered |
|---|---|
| `01`–`06` | Main Menu across Wave 1 fresh, Boss Waves 10 / 20 / 30 / 40 (3-star), Regular Wave 15 (3-star) across all 4 chapters |
| `07`–`11` | How To Play Carousel — all 5 slides (`DEPLOY TROOPS`, `COUNTER ARMOR`, `CRUSH BOSSES`, `BOSS SHIELDS`, `EARN & UPGRADE`) |
| `12`–`14` | Star Milestones Popup (24/120), Remove Ads Popup, Quit Confirmation Popup (Menu) |
| `15`–`19` | Armory & Upgrades — Unlocked Upgradeable, Unaffordable, Max Lv.10, Locked Affordable, Locked Unaffordable |
| `20`–`23` | Combat HUD — Ch. I (2 cards), Ch. II (4 cards + clash), Ch. II damage popups, Ch. III (7 cards) |
| `24`–`29` | Ch. IV Boss 40 + Shield active, Stalemate Countdown, Shield Reminder Banner, Boss Intro Banner, Ad Notice Toast, First Shield Tutorial |
| `30`–`31` | Pause Modal, Quit Confirmation (from Pause) |
| `32`–`36` | Victory (1-star, 3-star + Troop Unlock, Star Perk Unlocked), Defeat (normal, shield held) |
| `37`–`47` | 16:9 + notch, 20:9 (`2400×1080`), and 21:9 (`2520×1080`) + notch verification captures |
| `48` | `EnergyPanel` 120/120 verification capture (`96.3%` pixel-verified fill) |

---

## Next Step — Waiting for Your Approval

**Phase 1 is complete and stopped.** No files inside `Assets/` or `ProjectSettings/` were modified.

Please tell me **which `[UI-XX]` issue IDs** you approve for **Phase 2** (e.g., *"Fix all Critical + Major"*, *"Fix UI-01 through UI-10"*, or *"Fix all"*), and I will apply **only** those fixes, re-capture before/after screenshots (16:9 & 20:9), and run EditMode/PlayMode tests to verify.
