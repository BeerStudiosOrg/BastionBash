# Siege Front — Master Technical & Game Design Document

---

## 1. Executive Summary & Project Vision

**Siege Front** is a 2D lane-based tactical auto-battler built in Unity for Android devices. Two opposing strongholds (caves) face each other across a horizontal battlefield. The player manages a regenerating battle energy pool to deploy specialized troops that automatically march, detect enemies, and engage in rock-paper-scissors tactical combat.

### Dual Production Objectives
1. **Commercial Release:** Build, polish, balance, monetize ethically, and publish a commercial-quality mobile strategy game on the Google Play Store.
2. **Portfolio-Grade Engineering:** Maintain a clean, decoupled, SOLID-compliant C# codebase designed to withstand rigorous professional studio code reviews. Whenever speed and architecture conflict, the project favors clean, scalable patterns that prevent technical debt without introducing unnecessary over-engineering.

---

## 2. Technology Stack & Target Specifications

* **Engine & Language:** Unity (2D URP / Built-in), C# (.NET Standard 2.1)
* **Input:** Unity New Input System (Touch & Keyboard support)
* **Target Platform:** Android (Google Play Store), Landscape Orientation
* **Performance Baseline:** Engineered for locked $60\text{ FPS}$ and zero combat garbage collection (GC) spikes on mid-range mobile hardware, using pre-allocated physics buffers, object pooling, and split UI canvases.
* **Data Architecture:** `ScriptableObject` asset blueprints paired with mutable runtime stat instances and asynchronous JSON persistence.

---

## 3. Core Gameplay Loop

### Battle Loop
$$\text{Passive Energy Regen} \rightarrow \text{Deploy Counter-Troops} \rightarrow \text{Automated Lane Combat} \rightarrow \text{Destroy Enemy Cave / Defeat Boss}$$

1. **Energy Management:** During active combat (`GameState.WavePlaying`), battle energy regenerates continuously at a base rate of $r = 2.5\text{ energy/s}$ up to a maximum capacity of $E_{\max} = 100$.
2. **Tactical Deployment:** Players spend energy via the bottom HUD to summon unlocked units. Players do not micromanage unit movement; strategy derives from unit selection, timing, and armor/damage countering.
3. **Shifting Win Conditions:**
   * **Standard Waves:** Victory is achieved by destroying the Enemy Cave (`OnCaveDestroyedEvent`).
   * **Boss Waves (Every 10th Wave):** When the wave spawn queue empties, the Enemy Cave sacrifices itself (`TriggerBossSacrifice`), disabling its own destruction trigger and summoning a Boss. The win condition shifts to eliminating the Boss and all active enemy minions (`activeEnemyCount` $\le 0$).

### Meta-Progression Loop
$$\text{Clear Wave} \rightarrow \text{Earn Rewards} \rightarrow \text{Unlock \& Upgrade Troops} \rightarrow \text{Conquer 40-Wave Campaign}$$

---

## 4. Software Architecture & Engineering Patterns

### 4.1 Physical Boundary: `MyLib` vs. Game Domain
To enforce the **Open-Closed Principle** and keep core utilities reusable across future projects, the codebase is physically divided into two layers:

| Layer | Namespace / Folder | Responsibility | Key Scripts |
| :--- | :--- | :--- | :--- |
| **Generic Core Library** | `MyLib.Core`, `MyLib.Events`, `MyLib.Combat` | 100% game-agnostic infrastructure. Contains zero references to troops, armor, caves, or waves. | `EventBus.cs`, `IEvent.cs`, `ObjectPool<T>.cs`, `Health.cs`, `IHealth.cs`, `IDamageable.cs`, `HealthBarUI.cs` |
| **Game Domain Layer** | Root Game Folders (`Battles`, `Troop`, `Stats`, `EnemyStateSystem`, `UI`) | Product-specific gameplay rules, RPG combat math, boss AI, and wave orchestration. | `TroopBrain.cs`, `CombatCalculator.cs`, `WaveManager.cs`, `DeploymentManager.cs`, `Stat<T>.cs`, `IBossController.cs` |

---

### 4.2 Event-Driven Communication (`EventBus`)
Systems do not hold brittle cross-references where events suffice. The static `EventBus` maps event struct types (`typeof(T)`) to multicast delegates (`Action<T>`). Because all events are structs implementing the marker interface `IEvent`, events are broadcast without boxing allocations.

* `GameStateChangedEvent`: Broadcast by `GameManager`; consumed by `BattleManager` (toggles energy regen), `WaveManager` (toggles wave timer), `PlayerProfileManager` (triggers save on win), and `GameEndUI` (displays Victory/Defeat panels).
* `SpawnTroopEvent`: Broadcast by `TroopButton` when clicked; consumed by `DeploymentManager`.
* `OnCaveDestroyedEvent`: Broadcast by `CaveBase` upon reaching $0\text{ HP}$ during normal waves; consumed by `GameManager`.
* `UnitSpawnedEvent` & `UnitDiedEvent`: Broadcast by `TroopBrain` and Boss controllers to maintain an accurate global population count inside `WaveManager`.

---

### 4.3 Entity Architecture (Single Responsibility Principle)
Instead of a monolithic controller, troop entities are composed of focused components on the root prefab:

1. **`TroopBrain` (Controller & Factory):**
   * Holds the read-only `TroopData` blueprint and `Health` reference.
   * Implements `IArmored` to expose `ArmorType` to attackers.
   * Instantiates mutable runtime `IntStat` and `FloatStat` objects upon pooling initialization and injects their references into sub-modules.
   * Governs high-level state transitions (`Idle` $\rightarrow$ `Moving` $\leftrightarrow$ `Attacking` $\rightarrow$ `Dead`) and returns the entity to its `TroopPool`.
2. **`TroopMovement` (Locomotion & Orientation):**
   * Translates the root transform along the X-axis using `currentMoveSpeed.Value`.
   * Flips modular multi-sprite characters cleanly by inverting the X-scale of a single parent `visualRoot` transform:
     $$\text{Scale}_x = |\text{Scale}_x| \times \text{sign}(\text{direction})$$
3. **`TroopCombat` (Targeting & Execution):**
   * Uses a pre-allocated `Collider2D[5]` buffer with `Physics2D.OverlapCircle` and `ContactFilter2D` to locate the closest `IDamageable` target without generating garbage.
   * Manages attack cooldown timers and queries `CombatCalculator` when striking `IArmored` targets.
4. **`StatusEffectManager` (Temporal Buff/Debuff Ticker):**
   * Tracks active status effects (`IModifiableStat`, `StatModifier`, `TimeRemaining`).
   * Iterates backward through active effects in `Update()`, automatically stripping expired modifiers and setting the target stat's dirty flag.

---

### 4.4 Dynamic Stat System & Shared-State Protection
`ScriptableObject` assets (`TroopData`, `BossData`) live in project memory and are shared across all instances. Storing mutable buffs inside a `ScriptableObject` would globally mutate every unit of that type and corrupt editor assets.

**The Solution:**
* `TroopData` exposes strictly read-only primitives (`int`, `float`).
* At runtime, `TroopBrain` constructs generic `Stat<T>` instances (`IntStat`, `FloatStat`) that implement `IModifiableStat`.
* **Dirty-Flag Caching:** `Stat<T>.Value` only recalculates math when a modifier is added or removed (`isDirty == true`).
* **Additive Base Scaling Formula:** To prevent exponential runaway in F2P balancing, percentage modifiers scale off the base stat rather than compounding multiplicatively:
  $$\text{Value}_{\text{final}} = \max\left(0, \text{Base} + \sum_{i} \text{Flat}_i + \text{round}\left(\text{Base} \times \sum_{j} \frac{\text{Percent}_j}{100}\right)\right)$$

---

## 5. Combat System & Damage Matrix

To preserve the purity of `MyLib.Combat.IDamageable` (which only accepts `DamageTaken(int damage)`), the **Attacker** queries whether the target implements the game-specific `IArmored` interface before applying damage:

$$\text{FinalDamage} = \max\left(1, \text{round}\left(\text{AttackDamage} \times M_{\text{DamageType}, \text{ArmorType}}\right)\right)$$

### Rock-Paper-Scissors Multiplier Matrix ($M$)

| Damage Type $\backslash$ Armor Type | Unarmored (`0`) | Light Armor (`1`) | Heavy Armor (`2`) | Tactical Role |
| :--- | :---: | :---: | :---: | :--- |
| **Blunt (`0`)** | $1.00\times$ | $0.75\times$ | $1.50\times$ | Crushes Heavy armor; evaded by agile Light units. |
| **Slashing (`1`)** | $1.50\times$ | $1.00\times$ | $0.50\times$ | Shreds unarmored swarms; deflected by Heavy plate. |
| **Piercing (`2`)** | $0.80\times$ | $1.25\times$ | $1.00\times$ | Punctures Light armor; over-penetrates Unarmored units. |

---

## 6. Unit Roster & Economy Baseline

### 6.1 Player Faction (`Man_...`)
Energy Pool: $\text{Max} = 100$, $\text{Regen} = 2.5\text{/s}$.

| Asset Name | Tactical Archetype | Cost | Max HP | Damage & Type | Armor | Range | Cooldown | Speed |
| :--- | :--- | :---: | :---: | :--- | :--- | :---: | :---: | :---: |
| `Man_Sword` | Basic Infantry | $10$ | $120$ | $20$ (Slashing) | Unarmored | $1.2$ | $1.0\text{s}$ | $2.0$ |
| `Man_Knife` | Fast Assassin | $12$ | $70$ | $25$ (Slashing) | Unarmored | $1.0$ | $0.6\text{s}$ | $3.0$ |
| `Man_Spear` | Anti-Light Melee | $15$ | $90$ | $35$ (Piercing) | Light | $1.8$ | $1.5\text{s}$ | $2.0$ |
| `Man_Bow` | Basic Ranged | $20$ | $60$ | $25$ (Piercing) | Unarmored | $6.0$ | $1.2\text{s}$ | $1.5$ |
| `Man_StoneShield` | Heavy Tank | $25$ | $350$ | $10$ (Blunt) | Heavy | $1.2$ | $2.0\text{s}$ | $1.0$ |
| `Man_Crossbow` | Anti-Armor Ranged | $25$ | $70$ | $40$ (Piercing) | Light | $5.5$ | $1.8\text{s}$ | $1.5$ |
| `Man_StoneHammer` | Heavy Bruiser | $30$ | $250$ | $45$ (Blunt) | Heavy | $1.5$ | $2.5\text{s}$ | $1.2$ |

### 6.2 Enemy Faction (Goblins, Skulls, Slimes)

| Asset Name | Tactical Archetype | Max HP | Damage & Type | Armor | Range | Cooldown | Speed |
| :--- | :--- | :---: | :--- | :--- | :---: | :---: | :---: |
| `goblin` | Weak Swarm | $40$ | $10$ (Slashing) | Unarmored | $1.0$ | $0.8\text{s}$ | $2.5$ |
| `goblin_warrior` | Basic Melee | $100$ | $20$ (Slashing) | Light | $1.2$ | $1.0\text{s}$ | $2.0$ |
| `goblin_archer` | Ranged Support | $50$ | $15$ (Piercing) | Unarmored | $5.0$ | $1.2\text{s}$ | $2.0$ |
| `skull` | Fragile Runner | $30$ | $15$ (Blunt) | Unarmored | $1.0$ | $0.8\text{s}$ | $3.5$ |
| `skull_warrior` | Anti-Armor Melee | $80$ | $30$ (Piercing) | Light | $1.2$ | $1.2\text{s}$ | $2.5$ |
| `skull_archer` | Skeleton Marksman | $40$ | $25$ (Piercing) | Light | $6.0$ | $1.5\text{s}$ | $2.0$ |
| `slime` | Basic Meat Shield | $180$ | $15$ (Blunt) | Unarmored | $1.0$ | $1.5\text{s}$ | $1.0$ |
| `stone_slime` | Heavy Tank | $300$ | $25$ (Blunt) | Heavy | $1.2$ | $2.0\text{s}$ | $0.8$ |
| `slime_king` | Elite Juggernaut | $600$ | $50$ (Blunt) | Heavy | $1.5$ | $2.5\text{s}$ | $0.8$ |

---

## 7. Boss State Machine Architecture

All four campaign bosses share a unified, pure C# State Machine architecture (`IState`) and implement `IBossController` and `IArmored`.

* **Decoupled Movement (`BossMoveState`):** Operates solely on `IBossController`. It marches the boss down the lane, ticks down `AbilityCooldown`, and transitions by calling the **Factory Method** `boss.GetSpecialAbilityState()`, remaining blind to the specific boss identity.
* **Callback-Driven Coroutines:** Special states lock the boss in place and trigger visual routines, passing mechanical execution methods as `System.Action` callbacks so designers can tune animation durations without breaking combat timing.

### Boss Roster & Encounter Mechanics

| Wave | Boss Name | HP | Speed | Armor | Cooldown | Signature Mechanics & States |
| :---: | :--- | :---: | :---: | :--- | :---: | :--- |
| **10** | **Slime Queen** | $1500$ | $1.5$ | Light | $12.0\text{s}$ | **`BossJumpState`:** Procedural 4-phase squash-and-stretch leap coroutine (`EaseOut` ascent, `EaseIn` slam). Deals $50$ AoE damage ($r = 3.5$). **On Death:** Bursts into $10$ small slimes arranged radially ($\Delta\theta = 36^\circ$). |
| **20** | **Goblin King** | $1200$ | $2.0$ | Heavy | $10.0\text{s}$ | **`BossHornState`:** Sounds a warhorn for $1.5\text{s}$, spawning $3$ staggered Goblin Runners ahead of him and applying a $+30\%$ movement speed `StatModifier` for $4\text{s}$ ($r = 5.0$) to all nearby allies via `StatusEffectManager`. |
| **30** | **Necromancer** | $1000$ | $1.0$ | Unarmored | $15.0\text{s}$ | **`BossSummonState`:** Channels dark magic for $2.0\text{s}$, pulling $4$ Skeletons from the `TroopPool` in a defensive circle ($r = 2.0$, $\Delta\theta = 90^\circ$) around himself. |
| **40** | **Bone Titan** | $3000$ | $0.8$ | Heavy | $8.0\text{s}$ | **`BossTitanStrikeState`:** Toggles a boolean flag (`useStompNext`) inside `GetSpecialAbilityState()` to alternate between a circular AoE **Stomp** ($80\text{ dmg}$, $r = 4.0$) and a forward rectangular **Cleave** ($120\text{ dmg}$, $3 \times 2\text{ box}$). |

---

## 8. Scene Hierarchy, UI Architecture & Asset Tooling

### 8.1 Mobile Canvas Split
To prevent Unity from dirtying and rebuilding the entire UI mesh every frame as energy regenerates, the UI is divided across two separate canvases:
* **`Static_Canvas`:** Houses `DeploymentUI` (dynamically instantiates `TroopButton` prefabs at start based on `PlayerProfileManager.GetUnlockedTroops()`) and `GameEndUI` (`VictoryPanel`, `DefeatPanel`). Only redraws on interaction or wave completion.
* **`Dynamic_Canvas`:** Isolates `EnergyUI` (continuous horizontal `fillBar` and `TextMeshProUGUI` counter).

### 8.2 Spatial & Physics Layout
* **Camera:** Orthographic Size $= 5.0$
* **Player Cave:** Position $(-8, -2)$, `BoxCollider2D` $(2 \times 4)$, Spawn Point at $(-6.5, -2)$
* **Enemy Cave:** Position $(8, -2)$, `BoxCollider2D` $(2 \times 4)$, Spawn Point at $(6.5, -2)$

### 8.3 Custom Editor Pipeline (`PhotoBoothTool.cs`)
Because the 2D character assets are modular skeletal hierarchies (separate sprites for head, body, limbs, weapons), a custom Unity Editor window (`Tools/Photo Booth`) renders posed prefabs through an orthographic camera into a 32-bit `RenderTextureFormat.ARGB32` buffer and exports transparent PNGs directly to `Assets/Sprites/UI_Portraits` for zero-overhead UI button icons.

---

## 9. Persistence & Save System

* **`PlayerData`:** Serializable data transfer object storing `wavesCleared` and `List<string> unlockedTroopNames`.
* **`SaveManager`:** Serializes `PlayerData` to `Application.persistentDataPath/save.json` using asynchronous file I/O (`File.WriteAllTextAsync`) to prevent main-thread frame hitching when saving at wave end.
* **`PlayerProfileManager`:** Subscribes to `GameState.WaveWin`, increments campaign progress, cross-references saved troop strings against the master `List<TroopData>` database, and persists changes.

---

## 10. Production Roadmap & Milestone Ledger

### Milestone 1: Foundation Stabilization (COMPLETED)
* [x] Decoupled `EventBus` and generic `ObjectPool<T>` implementation.
* [x] Refactored monolithic `Troop.cs` into `TroopBrain`, `TroopMovement`, `TroopCombat`, and `StatusEffectManager`.
* [x] Built generic `Stat<T>` (`IntStat`, `FloatStat`) and `IModifiableStat` with dirty-flag caching.
* [x] Implemented `CombatCalculator` and `IArmored` to preserve `MyLib` domain isolation.
* [x] Designed and coded all 4 Boss State Machines (`SlimeQueen`, `GoblinKing`, `Necromancer`, `BoneTitan`) and `BossData` blueprints.
* [x] Upgraded `WaveManager` with non-destructive runtime sorting, global enemy population tracking, and boss wave win-condition shifting.
* [x] Built `PhotoBoothTool` editor utility and configured modular entity prefabs.

### Milestone 2: UI/UX & Core Loop Polish (ACTIVE)
* [ ] Complete `Dynamic_Canvas` and `EnergyUI` setup in `GameScene`.
* [ ] Wire `Static_Canvas` (`DeploymentUI` and `TroopButton` prefabs with generated portraits).
* [ ] Resolve troop stacking/overlapping in lane combat (Y-axis depth sorting & slight spawn offset jitter).
* [ ] Hook up `Animator` state transitions (Idle, Move, Attack, Death) to `TroopBrain`.
* [ ] Connect `CaveBase.TriggerBossSacrifice` into `WaveManager` boss spawning sequence.

### Milestone 3: Combat Juice, VFX & Audio (UPCOMING)
* [ ] Add hit-flash shaders/tint routines, floating damage numbers, and pooled death particle effects.
* [ ] Build an event-driven `AudioManager` for weapon impacts, UI clicks, warhorns, and background music.

### Milestone 4: Meta-Progression, Economy & Campaign Content (UPCOMING)
* [ ] Author all 40 `WaveData` ScriptableObject assets with squad pacing.
* [ ] Build between-wave Upgrade/Unlock UI screen and reward currency loop.

### Milestone 5: Ethical Monetization & Google Play Release (UPCOMING)
* [ ] Integrate Google Mobile Ads (Banner, Interstitial, Rewarded Energy/Reward boost) & $\$1$ Remove Ads IAP.
* [ ] Device profiling, compliance checklist, store listing assets, and Google Play release build.