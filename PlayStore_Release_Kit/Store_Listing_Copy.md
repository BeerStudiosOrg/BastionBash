# Google Play Console Release Kit — **Bastion Bash**

Everything ready to drag-and-drop and paste in **Brave** to update `org.beerstudios.siegefront` and launch **Bastion Bash** publicly on Google Play.

> **DO NOT** change the package name (`org.beerstudios.siegefront`) and **DO NOT** create a new app listing. Update your existing `org.beerstudios.siegefront` app!

---

## Release Build Summary

- **Game Name:** `Bastion Bash`
- **Package Name:** `org.beerstudios.siegefront` *(unchanged)*
- **Version Name:** `1.0.1` *(bumped from Internal Testing `1.0.0`)*
- **Version Code:** `2` *(strictly above Internal Testing `1`)*
- **Architecture:** `ARM64` (`IL2CPP`), Min API `26`, Target API `Auto (API 36)`
- **Signed Release AAB:** `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.aab`
- **Native Debug Symbols:** `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.symbols.zip` *(upload inside Play Console release under "App bundles → native debug symbols")*
- **AdMob App ID:** `ca-app-pub-2709050600623754~9235567893`
- **AdMob Banner ID:** `ca-app-pub-2709050600623754/3412908929` *(hidden during active combat)*
- **AdMob Interstitial ID:** `ca-app-pub-2709050600623754/3360249676` *(every 3 waves, never after defeat)*
- **AdMob Rewarded ID:** `ca-app-pub-2709050600623754/1069128251` *(+30 Energy, 2x Victory Gold)*
- **UMP Consent:** Wired (`ConsentInformation.Update` → `ConsentForm.LoadAndShowConsentFormIfRequired` → `MobileAds.Initialize`)
- **Unity IAP Product ID:** `com.siegefront.remove_ads` *(exact match required — Non-consumable, USD $0.99)*

---

## 1. Main Store Listing Copy (Paste Into Grow → Store presence → Main store listing)

- **App Name** *(max 30 chars)*:
  `Bastion Bash: Medieval Tactics` *(30 chars — exact fit!)*
  *(Alternative shorter name: `Bastion Bash` — 12 chars)*

- **Short Description** *(max 80 chars)*:
  `Command chibi heroes, counter armor & bash 4 bosses across 40 waves!` *(68 chars)*

- **Full Description** *(max 4,000 chars)*:
```text
Defend your citadel and smash the enemy stronghold in Bastion Bash — a punchy, offline-friendly 40-wave medieval lane tactics game!

COMMAND YOUR CHIBI ARMY
Spend regenerating Battle Energy to deploy 7 distinct medieval heroes — from nimble Swordsmen and Knife Rogues to sturdy Stone Shield tanks, Spearmen, Bowmen, Crossbowmen, and earth-shaking Stone Hammer warriors.

MASTER THE ARMOR COUNTER TRIANGLE
Every clash rewards smart tactical picks:
• BLUNT weapons crush Heavy Armor (1.5x damage)
• SLASH blades shred No Armor foes (1.5x damage)
• PIERCE bolts punish Light Armor (1.25x damage)
Every kill refunds +2 Energy so clever counters snowball into unstoppable pushes!

CONQUER 4 CHAPTERS & 4 SHIELDED BOSSES
Battle across 40 handcrafted waves through Slime Mire, Goblin Stronghold, Necropolis Crypt, and Obsidian Citadel. Every 10th wave unleashes a multi-phase boss — Slime Queen, Goblin King, Necromancer, and the towering Bone Titan — raising color-coded shields at 66% and 33% HP that shatter only under matching damage types!

UPGRADE & EARN STAR MILESTONES
Win up to 3 stars per wave based on Citadel health and clear time, earn star milestone perks (+Gold, +Energy Recharge, +Max Energy, +Citadel HP, +Starting Energy), unlock all 7 heroes, and upgrade them to Level 10 in the Armory.

FAIR & OFFLINE-FRIENDLY
• Full 40-wave campaign playable offline — zero accounts, zero pay-to-win walls!
• Optional rewarded ads for a mid-wave +30 Energy surge or 2x Victory Gold.
• Single one-time "Remove Ads" purchase ($0.99) permanently removes banner and interstitial ads everywhere (while keeping optional rewarded boosts available).
```

- **What's New (Release Notes — `en-US`)**:
```text
Bastion Bash Public Launch (v1.0.1):
• Full rebrand to Bastion Bash with new chibi icon, title crest & polished UI
• 40 handcrafted campaign waves across 4 chapters and 4 multi-phase Boss battles
• Redesigned color-coded Boss Shield barriers, shatter VFX & clear countdown banners
• 7 unlockable heroes upgradeable to Level 10 with Star Milestone perks
• One-time Remove Ads purchase ($0.99) and optional rewarded boosts
• Google Play Billing restoration, UMP consent support & safe-area polish
```

- **Category & Tags:**
  - App or game: **Game**
  - Category: **Strategy**
  - Tags (pick up to 5): **Strategy**, **Tower defense**, **Tactical**, **Single player**, **Offline**

---

## 2. Graphic Assets (`PlayStore_Release_Kit/`)

| Asset | File | Spec |
|---|---|---|
| App Icon (`512×512`) | `app_icon_512x512.png` | 512×512 32-bit RGBA PNG, full-bleed square, true chibi Swordsman style |
| Feature Graphic (`1024×500`) | `feature_graphic_1024x500.png` | 1024×500 24-bit RGB PNG (no alpha), real `BASTION BASH` crest + true chibi clash |
| Screenshot 1 | `Screenshots/01_main_menu_bastion_bash.png` | 1920×1080 RGB PNG — Main Menu, Bastion Bash crest, Boss Shields (Order) |
| Screenshot 2 | `Screenshots/02_lane_combat.png` | 1920×1080 RGB PNG — Mid-campaign lane clash (Chapter II) |
| Screenshot 3 | `Screenshots/03_slime_queen_shield_shatter.png` | 1920×1080 RGB PNG — Slime Queen boss shield shattering mid-combat |
| Screenshot 4 | `Screenshots/04_bone_titan_boss_shield.png` | 1920×1080 RGB PNG — Wave 40 Bone Titan with orange Blunt shield & countdown |
| Screenshot 5 | `Screenshots/05_necromancer_boss_shield.png` | 1920×1080 RGB PNG — Wave 30 Necromancer with red Slashing shield |
| Screenshot 6 | `Screenshots/06_armory_upgrades.png` | 1920×1080 RGB PNG — 2-column Master-Detail Armory & Upgrades |
| Screenshot 7 | `Screenshots/07_victory_rewards.png` | 1920×1080 RGB PNG — 3-Star Victory & Rewards summary |

---

## 3. App Content & Policy Declarations (Verify All Are Green)

- **Privacy Policy URL:** `https://beerstudios.org/PrivacyPolicy/SiegeFront/`
- **Ads Declaration:** **Yes**, my app contains ads.
- **Advertising ID Declaration:** **Yes** → Purpose: **Advertising or marketing** *(Google AdMob SDK)*
- **App Access:** All functionality is available without special access / login.
- **Target Audience & Content:** Select your intended age band (recommended **13+** or **9–12 / 13+** if not opting into Families Policy; note AdMob requires child-directed compliance if selecting under 13).
- **News / Government / Health / Financial features:** **No** to all.
- **Data Safety Form Answers:**
  - Collects or shares required user data types? **Yes** *(via Google Mobile Ads SDK & Google Play Billing — zero developer accounts)*
  - Encrypted in transit? **Yes**
  - Account deletion? **No account exists** *(users clear save via Uninstall / Clear Storage)*
  - Data Types:
    - **Location → Approximate location:** Collected = Yes, Shared = Yes, Ephemeral/Optional, Purpose = Advertising or marketing, Fraud prevention
    - **Financial info → Purchase history:** Collected = Yes, Shared = No *(Google Play Billing verifies/restores `com.siegefront.remove_ads`)*, Purpose = App functionality
    - **App activity → App interactions:** Collected = Yes, Shared = Yes, Purpose = Advertising or marketing, Analytics
    - **App info & performance → Crash logs & Diagnostics:** Collected = Yes, Shared = Yes, Purpose = Analytics, App functionality
    - **Device or other IDs → Device or other IDs (Advertising ID):** Collected = Yes, Shared = Yes, Purpose = Advertising or marketing, Analytics, Fraud prevention
- **IARC Content Rating Questionnaire:**
  - Category: **Game**
  - Violence: **Yes** → Cartoon/Fantasy violence (no blood, no gore, no realistic injury)
  - Digital Purchases: **Yes** *(one-time optional `$0.99` Remove Ads purchase)*
  - User Interaction / Location Sharing / Gambling / Substances / Sexual Content: **No**

---

## 4. Five-Minute Brave Upload & Staging Checklist

1. **Upload new `.aab` first (unlocks Billing/IAP if needed):**
   - Go to **Test and release → Testing → Internal testing** (or directly to **Production** if Billing is already unlocked)
   - Upload `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.aab`
   - Attach `PlayStore_Release_Kit/BastionBash_v1.0.1_code2.symbols.zip` under native debug symbols
   - Paste Release Notes from Section 1.
2. **Create & Activate `com.siegefront.remove_ads` IAP:**
   - Go to **Monetize with Play → Products → In-app products → Create product**
   - **Product ID:** `com.siegefront.remove_ads` *(EXACT match — do NOT type `remove_ads`)*
   - **Name:** `Remove Ads`
   - **Description:** `Permanently removes banner and interstitial ads everywhere. Optional rewarded ads for +30 Energy and 2x Gold remain available.`
   - **Default Price:** `USD 0.99` *(apply auto-conversion to all countries/regions)*
   - Click **Save** → **Activate**!
3. **Update Main Store Listing to Bastion Bash:**
   - Paste App Name, Short Description, Full Description from Section 1.
   - Replace App Icon with `app_icon_512x512.png`, Feature Graphic with `feature_graphic_1024x500.png`, and upload all 7 PNGs from `Screenshots/`.
   - Click **Save**.
4. **Verify App Content & AdMob:**
   - Confirm Privacy Policy, Ads, Advertising ID, Data Safety, Content Rating, and Target Audience are all green.
   - In **Google AdMob → Privacy & messaging**, optionally publish a GDPR/EEA consent message (the game already calls UMP `ConsentInformation.Update()` safely!).
5. **Stage & Publish Production:**
   - Go to **Test and release → Production** → create release / promote `v1.0.1 (2)` → attach `symbols.zip` → check countries/regions → **Review everything** → press **Send for review / Start rollout to Production**!
