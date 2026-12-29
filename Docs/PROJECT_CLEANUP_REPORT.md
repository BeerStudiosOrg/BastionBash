# Bastion Bash — Project Cleanup, `.gitignore` Hygiene & Remote Push Audit (Phase 1)

> **Status:** Read-only Phase 1 audit complete. **0 files deleted, moved, renamed, staged, committed, or pushed.** Only this report was created (`Docs/PROJECT_CLEANUP_REPORT.md`).
> **Current Branch:** `main` (latest commit: `3aef287 fix(ui): complete Phase 2 visual & UI/UX polish and requested reverts`)
> **Current Remotes (`git remote -v`):** *(none configured)*
> **Total Tracked Files:** `2,809` | **Unity Caches Left Untouched:** `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `.utmp/`

---

## Executive Summary

| Category | Item Count | Reclaimable Size (MB) | Notes |
|---|---:|---:|---|
| **Tier 1 — Safe / Replaced** | **10** (`CLN-01`–`CLN-10`) | **25.99 MB** *(+ ~4 MB already-deleted `Docs/Screenshots/`)* | Confirmed superseded, duplicate `(2)`, or reverted Phase 2 asset; `0 GUID refs`, `0 C#/test refs` |
| **Tier 2 — Temporary / Archivable Bloat** | **8** (`CLN-11`–`CLN-18`) | **2,885.62 MB** (~2.82 GB) | Superseded builds (`2,655.02 MB`), untracked audio auditions (`97.56 MB`), QA/audit screenshots (`133.00 MB`), stale build log |
| **Tier 3 — Borderline / Needs Confirmation** | **6** (`CLN-19`–`CLN-24`) | **6.18 MB** | Default recommendation: **KEEP** unless explicitly approved |
| **Active Uncommitted Files to Commit** | **8 files** *(+ `PlayStore_Release_Kit` non-binary release assets)* | — | App icons, `Android™.asset`, `ProjectSettings/*`, `PlayStore_Release_Kit` images/copy |
| **Already-Tracked Ignored Files (`git rm --cached`)** | **1** *(tracked `.zip`)* | **7.06 MB** | `beer-studios_splash_transparent_png-sequence_1080p60.zip` *(also removed outright if `CLN-06` is approved)* |
| **Pre-Push Blockers (≥ 100 MB / Secrets)** | **0** | **0.00 MB** | **0 tracked/to-be-committed files ≥ 50 MB or ≥ 100 MB; 0 secrets/passwords found** |

> [!IMPORTANT]
> **Critical `.gitignore` gap caught:** `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.symbols.zip` (**26.77 MB**) is **NOT currently ignored** by `.gitignore` (only `*.aab` and `*.apk` were ignored). Adding `*symbols.zip` prevents accidentally committing it to Git while keeping it completely intact on disk.

---

## Section A — Cleanup Candidates

### Tier 1 — Safe / Replaced (`0 GUID refs`, `0 code/test refs`)

| ID | Path | Size | Reason / Replaced By | Verification Proof |
|---|---|---:|---|---|
| **`CLN-01`** | `Assets/_Assets/Sprites/Environment/fortress_player_citadel.png` (+ `.meta`) | 0.02 MB | Created in Phase 2, reverted when `PlayerCave` was restored to `fortress_goblin` (untracked) | `0 GUID refs`, `0 C#/test refs` |
| **`CLN-02`** | `Assets/_Assets/Sprites/Bosses/boss_bone_titan.png`, `boss_goblin_king.png`, `boss_necromancer.png`, `boss_slime_queen.png`, `boss_pivots.json` (+ `.meta`s) | 1.05 MB | Superseded single-image boss art; all 4 active boss prefabs use modular sprites under `Bosses/<BossName>/` | `0 GUID refs`, `0 C#/test refs` (all 4 boss prefabs verified) |
| **`CLN-03`** | `Assets/_Assets/Sprites/VFX/` — 13 unused lowercase PNGs (+ `.meta`s): `vfx_arrow.png`, `vfx_bolt.png`, `vfx_buff_aura.png`, `vfx_crater_crack.png`, `vfx_double_slash.png`, `vfx_dust_puff.png`, `vfx_goblin_dart.png`, `vfx_impact_star.png`, `vfx_rune_circle.png`, `vfx_shockwave_ring.png`, `vfx_skull_orb.png`, `vfx_slime_splat.png`, `vfx_telegraph_ring.png` | 0.16 MB | Superseded by active `VFX_*` flipbooks (`VFX_Blunt_Impact`, `VFX_Crit_Starburst`, `VFX_Spear_Lance`, etc.) & active `vfx_pierce_thrust.png` / `vfx_slash_arc.png` (kept!) | `0 GUID refs`, `0 C#/test refs`, no dynamic `vfx_` string concatenation |
| **`CLN-04`** | `Assets/_Assets/beer-studios-horizontal-color-transparent.png`, `beer-studios-icon-512x512 (2).png`, `beer-studios-mark-current-color-dark.png` (+ `.meta`s) | 0.27 MB | Duplicate `(2)` & unreferenced top-level studio logos | `0 GUID refs`, `0 C#/test refs` |
| **`CLN-05`** | `Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/` unused subfolders: `01_Logos/` (10.49 MB), `02_Icons_Favicons/` (0.33 MB), `03_Web_Optimized/` (0.34 MB), `04_Social_Media/` (0.40 MB), `05_Presentation/` (0.29 MB), `07_Source/` (0.26 MB), `08_Brand_Guidelines/` (0.25 MB), `README.md` | 12.16 MB | Imported brand-kit extras unused by the game. **Keeps `06_Animation/mp4/beer-studios_splash_1080p60.mp4` & `06_Animation/beer-studios_splash-sound.mp3` intact!** | `0` external GUID refs anywhere outside those 2 splash files |
| **`CLN-06`** | `Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/06_Animation/transparent/beer-studios_splash_transparent_png-sequence_1080p60.zip` (+ `.meta`) | 7.06 MB | Tracked raw PNG-sequence `.zip` bloat inside `Assets/` | `0 GUID refs`, `0 C#/test refs` |
| **`CLN-07`** | `Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/06_Animation/` remaining unused formats: `beer-studios_splash-sound.wav`, `editable-source/`, `gif/`, `stills/`, `transparent/beer-studios_splash_transparent_1080p60.webm`, `webm/`, and unused `mp4/` variants (`4k60`, `intro-hold`, `with-sound`, `square`, `vertical`) | 2.72 MB | Only `mp4/beer-studios_splash_1080p60.mp4` (0.14 MB) and `beer-studios_splash-sound.mp3` (0.08 MB) are used | Verified directly in `GameScene.unity` & `SiegeFrontBlueprintOverhaul.cs:1730-1731` |
| **`CLN-08`** | `Store_Assets/app_icon_512x512.png`, `Store_Assets/feature_graphic_1024x500.png`, `Store_Assets/Screenshots/` (5 PNGs) | 2.72 MB | Pre-rebrand `SIEGE FRONT` store graphics superseded by `PlayStore_Release_Kit/` | `0 GUID refs`, `0 C#/test refs` |
| **`CLN-09`** | `Store_Assets/PLAY_CONSOLE_SUBMISSION_PACK.md` | 0.01 MB | Pre-rebrand submission doc superseded by `PlayStore_Release_Kit/Store_Listing_Copy.md` | `0 refs` |
| **`CLN-10`** | Stage removal of already-deleted `Docs/Screenshots/01_main_menu.png` … `09_quit.png` (9 tracked deletions) | — *(~4 MB in working tree already removed)* | Superseded by `PlayStore_Release_Kit/Screenshots/` | Already deleted locally; `0 refs` |

### Tier 2 — Temporary / Archivable Bloat (`0 active refs`)

| ID | Path | Size | Reason | Verification Proof |
|---|---|---:|---|---|
| **`CLN-11`** | `Builds/QA_Android/` *(gitignored)* | 1,721.02 MB | Old QA test APKs (`SiegeFront_QA.apk`, `SiegeFront_Test.apk`), logs, and IL2CPP backup folders | Gitignored; superseded by `Builds/Release/BastionBash_v1.0.1_code2.aab` |
| **`CLN-12`** | `Builds/Siegefront_BackUpThisFolder_ButDontShipItWithYourGame/` *(gitignored)* | 816.16 MB | Old pre-rebrand IL2CPP backup folder | Gitignored; superseded by `Builds/Release/` |
| **`CLN-13`** | `Builds/Siegefront.apk` *(gitignored)* | 67.59 MB | Old pre-rebrand APK build | Gitignored; superseded by v1.0.1 |
| **`CLN-14`** | `Builds/GooglePlayStore/SiegeFront.aab` *(gitignored)* | 50.03 MB | Old pre-rebrand v1.0.0 AAB | Gitignored; **does NOT touch `Builds/Release/` or `PlayStore_Release_Kit/`** |
| **`CLN-15`** | `Builds/Siege Front_BurstDebugInformation_DoNotShip/` & `Builds/Siegefront_BurstDebugInformation_DoNotShip/` *(gitignored)* | 0.24 MB | Old pre-rebrand Burst debug output | Gitignored |
| **`CLN-16`** | `Assets/_Assets/Audio/Candidates/` (+ `.meta`, 241 files incl. metas, **untracked**) | 97.56 MB | Audio audition candidates; final selected 53 clips are already in `Assets/_Assets/Audio/Final/` | `0 GUID refs`, `0 C#/test refs`, untracked |
| **`CLN-17`** | `QA_Reports/` *(gitignored)* & `build/` *(gitignored, 1 stop-build log)* | 68.17 MB | Old device/UI QA screenshots and stale build log | Gitignored; `0 refs` |
| **`CLN-18`** | `Docs/UI_UX_Audit_Screenshots/` (48 PNGs, 31.36 MB) & `Docs/UI_UX_Audit_Screenshots_After/` (51 PNGs, 33.47 MB) | 64.83 MB | One-time audit PNG captures tracked in `3aef287`; keep `Docs/UI_UX_AUDIT_REPORT.md` (60 KB) unless you want it removed too | `0 GUID refs`, `0 C#/test refs` *(recommend archiving/removing from Git if you want a lean remote clone — note they remain in local commit `3aef287` unless history is rewritten, which we will NOT do)* |

> **Protected Release Builds (NOT in any cleanup list):**
> - `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.aab` (`67.85 MB`) & `BastionBash_v1.0.1_code2.symbols.zip` (`26.77 MB`) — **KEEP on disk, IGNORE in Git**
> - `Builds/Release/` (`912.04 MB`, contains `v1.0.1_code2.aab`, symbols, IL2CPP backup) — **KEEP on disk, already ignored in Git**

### Tier 3 — Borderline / Needs Confirmation (Default Recommendation: **KEEP**)

| ID | Path | Size | Why Borderline / Recommendation |
|---|---|---:|---|
| **`CLN-19`** | `Assets/Layer Lab/2D Characters-MinimalCharacters/PSD/` (3.03 MB) & `Assets/Layer Lab/2D Characters-CasualMonsters/PSD/` (2.66 MB) | 5.69 MB | **KEEP** — source PSDs inside an actively used asset pack (27 external refs to Layer Lab PNGs). Safe to delete only if you never edit source sprites. |
| **`CLN-20`** | `Assets/Layer Lab/*/Scene/` (2 sample scenes, 0.09 MB) & `Assets/Dark fantasy - popular enemies- Free Sample/` unused sample files (0.01 MB) | 0.10 MB | **KEEP** — inside actively used packs (`BoneTitanAnimator.controller` references 5 Dark Fantasy skeleton animations). |
| **`CLN-21`** | `Store_Assets/privacy-policy.html`, `Store_Assets/privacy-policy.md`, `Store_Assets/THIRD_PARTY_LICENSES.md` | 0.02 MB | **KEEP** — legal/privacy compliance documents; confirm before deleting/moving into `PlayStore_Release_Kit/` or `Docs/`. |
| **`CLN-22`** | `Assets/Scripts/Editor/` (8 setup/QA scripts: `BalancePass2Setup.cs`, `PhotoBoothTool.cs`, `SiegeFrontBalanceLab.cs`, `SiegeFrontHearthwoodOverhaul.cs`, `SiegeFrontPlaytestHarness.cs`, `SiegeFrontScreenshotTool.cs`, `SiegeFrontVFXSetup.cs`, `SiegeFrontVisualQA.cs`) | 0.24 MB | **KEEP** — Editor-only (`Editor/` folder) menu tools with `0` runtime build impact; useful for balance labs and re-running idempotent setup. |
| **`CLN-23`** | `Builds/Bastion Bash_BurstDebugInformation_DoNotShip/` *(gitignored)* | 0.12 MB | **KEEP** — Burst debug info paired with latest v1.0.1 build. |
| **`CLN-24`** | Root planning/guide markdowns (`MANUAL_COMPLETION_GUIDE.md`, `SIEGEFRONT_IMPROVEMENT_REPORT.md`, `UI_ASSET_REPLACEMENT_GUIDE.md`, `siege_front_master_architecture_game_design_document.md`) | 0.08 MB | **KEEP** — tiny text docs, zero bloat, historical design context. |

### Unity Hygiene Summary
- **Orphan `.meta` files:** `0`
- **Empty folders in `Assets/`:** `0`
- **Missing `.meta` files:** `15` reported — **all 15** are inside `Assets/Plugins/Android/GoogleMobileAdsPlugin.androidlib/` and `Assets/Plugins/iOS/unity-plugin-library.xcframework/`. This is expected Unity SDK behavior (never add `.meta` files inside `.androidlib` / `.xcframework` internals).
- **Protected Folders Untouched:** `Assets/Plugins/`, `Assets/GoogleMobileAds/`, `Assets/ExternalDependencyManager/`, `Assets/TextMesh Pro/`, `Assets/Tests/`, `Assets/Resources/`, `Docs/Reference/`, `ProjectSettings/`, `Packages/`, `.git/`.

*(Note: `AssemblyInfo.cs`, `UnitEvents.cs`, and `IMonetizationServices.cs` were flagged by the raw stem script only because their filenames differ from their contained types — all 3 are **active core code** and strictly untouched!)*

---

## Section B — `.gitignore`, `.gitattributes` & Git Commit Plan

### 1. Proposed `.gitignore` Additions (Exact Diff)
Append these targeted rules to [`.gitignore`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/.gitignore) (all existing Unity/IDE/OS/tool rules remain intact):

```gitignore
# Build debug symbol archives (keep locally, never commit)
*symbols.zip

# Security, signing keys & secrets (NEVER commit)
*.keystore
*.jks
*.p12
*.pem
*.key
.env
.env.*
*secret*
*credentials*

# Local AI / agent tooling scratch folders
.agent/
.gemini/
.antigravity/
.claude/
```

*(Checked: `0` tracked files match `secret`, `credentials`, `.env`, `.keystore`, `.jks`, `.p12`, `.pem`, or `.key`.)*

### 2. `.gitattributes` Review
[`.gitattributes`](file:///c:/Users/beer1/Desktop/Code/CSharp/Siegefront/.gitattributes) **already exists (103 lines)** and covers:
- `* text=auto`, `eol=lf` for `.cs`, `.shader`, `.json`, `.md`, `.meta`, `.unity`, `.prefab`, `.asset`, `.mat`, `.anim`, `.controller`
- `merge=unityyamlmerge` for Unity YAML assets
- `binary` for `.png`, `.wav`, `.mp3`, `.ogg`, `.mp4`, `.ttf`, `.otf`, `.dll`, `.so`, `.apk`, `.aab`, `.zip`, etc.

**Recommendation:** **No changes needed** to `.gitattributes`.

### 3. Already-Tracked Ignored Files (`git rm --cached` Candidates)
| File | Size | Action |
|---|---:|---|
| `Assets/BeerStudios-BrandKit/BeerStudios-BrandKit/06_Animation/transparent/beer-studios_splash_transparent_png-sequence_1080p60.zip` | 7.06 MB | `git rm --cached` if you keep it locally, **or** delete completely via `CLN-06` |

*(Note: `Docs/Reference/` is listed in `.gitignore` and has **0** tracked files — properly excluded from Git and kept on disk.)*

### 4. File Classification & Local Commit Plan

#### Active / Used — Stage & Commit (Commit 1: Hygiene + Active Checkpoint)
- **Config / Hygiene:**
  - `.gitignore` (updated security + `*symbols.zip` + agent folder rules)
- **Build Profile & Project Settings (verify `.asset` — zero passwords):**
  - `Assets/Settings/Build Profiles/Android™.asset` *(AAB enabled, debug symbols level 2 — paired `.meta` already tracked)*
  - `ProjectSettings/EditorSettings.asset` *(Enter Play Mode options)*
  - `ProjectSettings/ProjectSettings.asset` *(`bundleVersion: 1.0.1`, `AndroidBundleVersionCode: 2`)*
  - `ProjectSettings/TimeManager.asset` *(Unity 6 rational Fixed Timestep serialization)*
- **Active Brand / App Icon Art (paired `.meta`s already tracked):**
  - `Assets/_Assets/UI/AppIcon_Adaptive_Bg.png`
  - `Assets/_Assets/UI/AppIcon_Adaptive_Fg.png`
  - `Assets/_Assets/UI/AppIcon_Legacy.png`
- **Active Release Kit Assets (non-binary metadata & marketing art only — `.aab` and `.symbols.zip` excluded via `.gitignore`!):**
  - `PlayStore_Release_Kit/app_icon_512x512.png` (0.32 MB)
  - `PlayStore_Release_Kit/feature_graphic_1024x500.png` (0.52 MB)
  - `PlayStore_Release_Kit/Store_Listing_Copy.md` (0.01 MB)
  - `PlayStore_Release_Kit/Screenshots/01_main_menu_bastion_bash.png` … `07_victory_rewards.png` (3.38 MB)

*(Optional: If you prefer keeping `PlayStore_Release_Kit/` completely local/untracked instead of committing the images/copy, tell me and I'll exclude it from Commit 1.)*

#### Unused / Superseded — Cleanup Candidates (Commit 2: Approved Removals)
- All approved `[CLN-XX]` items that are Git-tracked (with paired `.meta` files), e.g., `CLN-02`–`CLN-10`, `CLN-18` (if approved).
- Untracked approved candidates (`CLN-01`, `CLN-16`) and gitignored build bloat (`CLN-11`–`CLN-15`, `CLN-17`) delete cleanly from disk with zero Git diff.

#### Excluded / Sensitive / Never Commit
- `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.aab` (`67.85 MB` — ignored via `*.aab`)
- `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.symbols.zip` (`26.77 MB` — **will be ignored via new `*symbols.zip` rule**)
- `Builds/` (`3.57 GB` — ignored)
- `QA_Reports/` (`68.17 MB` — ignored), `build/` (ignored via `[Bb]uild/`)
- `Assets/_Assets/Audio/Candidates/` (`97.56 MB` — untracked; **do NOT commit**)
- `Assets/_Assets/Sprites/Environment/fortress_player_citadel.png` (+ `.meta` — untracked; delete via `CLN-01`)
- `Docs/Reference/` (`0.29 MB` — ignored, protected on disk)
- `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `.utmp/`, `.uloop/`, `.vs/`, `*.csproj`, `*.slnx` (ignored)

### 5. Pre-Push Safety Check Results
- **≥ 100 MB Files (GitHub hard limit):** **0** (tracked or untracked)
- **≥ 50 MB Files:** **0 tracked** (all 5 files ≥ 50 MB are local `.aab`/`.apk` build binaries, excluded from Git)
- **Largest Git History Blobs:** `bgm_boss.wav` (`20.76 MB`), `bgm_battle_a.wav` (`18.17 MB`) — comfortably under GitHub's 50 MB warning & 100 MB limit (no Git LFS required unless you plan to grow audio further)
- **Secret / Password Scan:** **0 hits** (no API keys, tokens, private keys, or keystore passwords). Note: `ProjectSettings/ProjectSettings.asset` stores only the *local file path* `AndroidKeystoreName: C:/Users/beer1/Documents/UnityKeystoreKeys/userSiegefrontGame.keystore` (no password!) and Unity's built-in default template `ps4Passcode` string (`frAQBc8Wsa1xVPfvJcrgRYwTiizs2trQ`, unrelated to Android/Play Store).
- **Current Branch:** `main`
- **Current Remote (`git remote -v`):** *(none configured)*

### 6. Proposed Local Commit Messages
- **Commit 1:** `chore(git): harden .gitignore and commit v1.0.1 release settings & icons`
- **Commit 2:** `chore(cleanup): remove approved superseded assets and temporary bloat`

---

## HARD STOP 1 — Waiting for Your Approval

Before I modify `.gitignore`, delete any files, or create local commits, please confirm:
1. **Which `[CLN-XX]` IDs / Tiers to delete?** (e.g., *"Delete Tier 1 + Tier 2 except CLN-18"*, *"Delete Tier 1 + CLN-11–CLN-17"*, or list exact IDs)
2. **Approve the proposed `.gitignore` additions** (and keeping `.gitattributes` as-is)?
3. **Approve the local Commit 1 plan** (including whether to commit `PlayStore_Release_Kit` images/copy, or keep `PlayStore_Release_Kit/` local-only)?
