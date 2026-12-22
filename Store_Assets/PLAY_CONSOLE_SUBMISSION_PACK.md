# Google Play Console Submission Pack — Siege Front

Ready-to-paste copy, configuration values, Data Safety answers, Advertising ID answers, IARC rating answers, and IAP settings for **Siege Front** (`org.beerstudios.siegefront`, Version `1.0.0` / Code `1`) by **Beer Studios**.

---

## 1. Main Store Listing

- **App Name** *(max 30 chars)*:  
  `Siege Front` *(11 chars)*

- **Short Description** *(max 80 chars)*:  
  `Command medieval troops, counter armor & conquer 40 waves!` *(58 chars)*

- **Full Description** *(max 4,000 chars)*:
```text
Defend your citadel and crush the enemy stronghold in Siege Front — a tactical 40-wave medieval lane strategy game!

COMMAND YOUR SIEGE ARMY
Spend regenerating Battle Energy to deploy 7 distinct unit classes — from nimble Swordsmen and Knife Assassins to heavy Stone Shield tanks, Spearmen, Bowmen, Crossbowmen, and earth-shaking Stone Hammer champions.

MASTER THE COUNTER SYSTEM
Every clash rewards smart counters:
• BLUNT weapons shatter Heavy Armor (1.5x damage)
• SLASH blades shred Unarmored foes (1.5x damage)
• PIERCE bolts punish Light Armor (1.25x damage)
Every kill refunds +2 Energy, turning defensive stands into unstoppable counter-pushes!

CONQUER 4 CHAPTERS & 4 BOSSES
Fight across 40 handcrafted waves through Slime Mire, Goblin Crags, Cursed Crypt, and Obsidian Citadel. Every 10th wave unleashes an iconic boss — Slime Queen, Goblin King, Necromancer, and the Bone Titan — with escalating mechanics and bonus rewards.

UPGRADE IN THE ARMORY
Earn Gold from victories and star ratings (up to 3 stars per wave based on Citadel health), unlock troops early or at milestone waves, and level up your roster up to Level 10 (+12% HP & DMG per level).

FAIR MONETIZATION
• Full 40-wave campaign playable offline!
• Optional Rewarded Ads for a mid-wave +30 Energy surge or 2x Victory Gold.
• Single one-time "Remove Ads" purchase ($0.99) permanently removes banner and interstitial ads.
```

- **What's New (Release Notes — v1.0.0)**:
```text
Launch Release (v1.0.0):
• 40 campaign waves across 4 chapters with 4 multi-phase Boss battles
• 7 unlockable and upgradeable medieval troops (Levels 1–10)
• Damage vs. Armor tactical counter system & Field Manual reference
• Offline campaign save progress, 1x/2x battle speed, and responsive safe-area layout
• Optional Remove Ads upgrade ($0.99) and rewarded bonus boosts
```

- **App Category & Tags**:
  - **App or game:** Game
  - **Category:** Strategy
  - **Tags (choose up to 5):** Strategy, Tower defense, Tactical, Single player, Offline

---

## 2. Graphic Assets Checklist (`Store_Assets/`)

| Asset | File Path | Spec Check |
|---|---|---|
| App Icon (`512x512`) | `Store_Assets/app_icon_512x512.png` | 512x512 32-bit RGBA PNG (317.0 KB, dedicated Siege Front emblem — no studio logo) |
| Feature Graphic (`1024x500`) | `Store_Assets/feature_graphic_1024x500.png` | 1024x500 24-bit RGB PNG (no alpha, center clear for Play button) |
| Screenshot 1 — Lane Battles | `Store_Assets/Screenshots/01_epic_lane_battles.png` | 1920x1080 24-bit RGB PNG (0.38 MB) |
| Screenshot 2 — Boss Encounters | `Store_Assets/Screenshots/02_boss_encounters.png` | 1920x1080 24-bit RGB PNG (0.39 MB) |
| Screenshot 3 — Upgrade Shop | `Store_Assets/Screenshots/03_upgrade_your_army.png` | 1920x1080 24-bit RGB PNG (0.33 MB) |
| Screenshot 4 — 40-Wave Campaign | `Store_Assets/Screenshots/04_command_40_waves.png` | 1920x1080 24-bit RGB PNG (0.28 MB, shows updated Beer Studios badge) |
| Screenshot 5 — Victory Summary | `Store_Assets/Screenshots/05_claim_victory.png` | 1920x1080 24-bit RGB PNG (0.25 MB) |

---

## 3. Privacy Policy URL
Upload `Store_Assets/privacy-policy.html` *(or `privacy-policy.md`)* to your website (for example `https://beerstudios.org/siege-front/privacy-policy.html` or GitHub Pages) and update `support@beerstudios.org` to your monitored studio contact email before pasting the live HTTPS URL into Play Console > **App content > Privacy policy**.

---

## 4. Advertising ID Declaration
- **Does your app use advertising ID?** **Yes**
- **Reason(s) for use:** **Advertising or marketing** *(Google Mobile Ads / AdMob banner, interstitial, and rewarded video SDKs; `user-messaging-platform` / `play-services-ads`)*

---

## 5. Data Safety Form Answers

1. **Does your app collect or share any of the required user data types?**  
   **Yes** *(via Google Mobile Ads SDK & Google Play Billing — zero developer-hosted user accounts)*
2. **Is all of the user data collected by your app encrypted in transit?**  
   **Yes**
3. **Do you provide a way for users to request that their data be deleted?**  
   No account exists, so choose **"No"** *(if asked about account deletion)* and note that users can delete local save data directly via app uninstall / Clear Storage and reset AAID via Android Settings.
4. **Data Types to Declare:**
   - **Location > Approximate location:**  
     Collected = Yes, Shared = Yes *(AdMob IP-derived coarse region)*, Ephemeral/Optional per consent, Purpose: Advertising or marketing, Fraud prevention & compliance.
   - **Financial info > Purchase history:**  
     Collected = Yes, Shared = No *(processed via Google Play Billing / Unity IAP to verify & restore `com.siegefront.remove_ads`)*, Purpose: App functionality.
   - **App activity > App interactions:**  
     Collected = Yes, Shared = Yes *(AdMob impressions/clicks/rewarded completions)*, Purpose: Advertising or marketing, Analytics.
   - **App info and performance > Crash logs & Diagnostics:**  
     Collected = Yes, Shared = Yes *(Google Mobile Ads SDK diagnostics/performance)*, Purpose: Analytics, App functionality.
   - **Device or other IDs:**  
     Collected = Yes, Shared = Yes *(Advertising ID / App Set ID for AdMob)*, Purpose: Advertising or marketing, Analytics, Fraud prevention.

---

## 6. IARC Content Rating Questionnaire Answers

- **Category:** Game
- **Violence:** Does the game contain depicted violence? **Yes** → Animated/Cartoon/Fantasy violence (characters swing swords/hammers and fire arrows/bolts at fantasy slimes, goblins, and skeletons without gore or graphic injury). Blood/Gore: **No**. Sexual content / Nudity: **No**. Profanity / Hate Speech: **No**.
- **Controlled Substances / Gambling:** **No**
- **User Interaction / Shares User Location / Digital Purchases:**
  - Can users interact/communicate with each other? **No**
  - Shares personal location? **No**
  - Allows purchasing digital goods? **Yes** *(Optional $0.99 Remove Ads non-consumable IAP)*
  - *(Expected rating: **ESRB Everyone / E10+**, **PEGI 7**, **USK 6**, **IARC 7+**)*

---

## 7. Play Console In-App Product Setup (`Monetize > Products > In-app products`)

Create a **Single managed / One-time product** matching the code & `CatalogProvider` definition in `Assets/Scripts/Monetization/MonetizationManager.cs`:

- **Product ID:** `com.siegefront.remove_ads` *(exact match required)*
- **Product Type:** One-time / Non-consumable
- **Name:** `Remove Ads`
- **Description:** `Permanently removes banner and interstitial advertisements across all waves and menus. Optional rewarded ads remain available.`
- **Default Price:** `$0.99 USD` *(auto-convert regional prices)*
- **Status:** **Active** *(must be Activated in Play Console for closed testing / production purchases to resolve `PurchaseRemoveAds()`)*
