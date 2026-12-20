# Research Dossier: Animal Husbandry & Domestication

## 1. System Overview
Animal husbandry and domestication in *Valheim* provide automated resource generation (meat, leather, feathers), companion combat allies, and heavy mount transit. The system encompasses passive wild taming, proximity-based feeding, reproduction density thresholds, and inherited star progression.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Domestication is split across four core components: `Tameable.cs`, `Procreation.cs`, `Growup.cs`, and `MonsterAI.cs` / `BaseAI.cs`:

1. **The Spawn-Point Anchor Trap (`BaseAI.IdleMovement`)**:
   ```csharp
   // BaseAI.IdleMovement
   if (!this.m_character.IsTamed() && !this.HuntPlayer()) {
       targetPos = this.m_spawnPoint; // untamed creatures always roam toward their natural spawn origin!
   } else {
       targetPos = this.transform.position;
   }
   this.RandomMovement(dt, targetPos, true);
   ```
   During the entire 30-minute taming process, an untamed animal's idle pathing center point is hardcoded to its original wild `m_spawnPoint`. When lured into a pen away from its spawn location, the animal spends the entire taming period relentlessly running into the pen wall facing home, failing to pathfind to food dropped behind it.

2. **The Fragile Taming Clock (`Tameable.TamingUpdate`)**:
   - `m_tamingTime`: Total seconds required to reach 100% tame state (typically 1800s, ~30 min).
   - `m_fedDuration`: Duration in seconds that one food item sustains the creature (typically 300s, 5 min).
   - Taming progress evaluates every 3 seconds:
     ```csharp
     if (this.IsHungry()) return;
     if (this.m_monsterAI.IsAlerted()) return;
     this.DecreaseRemainingTime(3f);
     ```
   - If the creature detects the player or an enemy within view/hear range, `IsAlerted()` becomes true and taming halts completely. The lowest-risk player strategy degenerates into digging a 4-meter pit with a hoe, dropping food stacks, and crouching AFK for 30 minutes.

3. **Reproduction & The 3D Euclidean Breeding Chute (`Procreation.Procreate`)**:
   - Evaluates nearby population counts via `SpawnSystem.GetNrOfInstances`:
     ```csharp
     int count = SpawnSystem.GetNrOfInstances(
         this.m_myPrefab, this.transform.position, this.m_totalCheckRange, false, false
     );
     if (count >= this.m_maxCreatures) return;
     ```
   - Because `m_totalCheckRange` ($r \approx 10\,\text{m}$) uses a 3D spherical distance query ($d = \sqrt{\Delta x^2 + \Delta y^2 + \Delta z^2}$), players elevate breeding pairs on high beams. Newborns drop $>10\,\text{m}$ down into a collection pit. The parents detect $0$ nearby offspring and breed indefinitely, clustering hundreds of entities and causing server-wide physics and network desync.

4. **Primitive Command System (`Tameable.Interact` & `Tameable.Command`)**:
   - Interaction is a binary toggle between `Follow` (setting player as `MonsterAI.m_targetCreature`) and `Stay` (setting current position as `BaseAI.m_patrolPoint`).
   - Boars have `m_commandable = false` hardcoded on their prefab, entirely barring them from follow/stay commands.
   - Following pets possess no defensive stances; they attack any enemy entering their 20m `m_viewRange`, pursuing targets indefinitely into tar pits, deep water, or high-tier biomes.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**AllTameable**](https://thunderstore.io/c/valheim/p/Marlthon/AllTameable/) | *Marlthon* | Universal Taming & Breeding | Injects `Tameable` and `Procreation` onto arbitrary creature prefabs via config. Breaks lore and animations by allowing taming of Trolls, Blobs, or bosses. Component injection. |
| [**AutoFeed**](https://thunderstore.io/c/valheim/p/Audentity/AutoFeed/) | *Audentity* | Container Feeding Hook | Pulls food directly from nearby storage chests into creature bellies. Convenient, but eliminates tactile physical interaction. Code-only patch. |
| [**TameMate**](https://thunderstore.io/c/valheim/p/MitsurugiCM/TameMate/) | *MitsurugiCM* | Companion Radial Stance Wheel | Introduces ARK-style radial command wheels, squad formations, and pet leveling. Comprehensive, but adds heavy UI overlays and stat bloat. UI + Custom AI. |
| [**TameCraft**](https://thunderstore.io/c/valheim/p/momos3939/TameCraft/) | *momos3939* | Accelerated Husbandry Rates | Adjusts taming timers, gestation periods, and petting affection bonuses via configuration. Config tweak. |
| [**BreedingUpgrades**](https://thunderstore.io/c/valheim/p/GoldenJude/BreedingUpgrades/) | *GoldenJude* | Star Mutation & Server Sync | Adds probabilistic star mutation chances (default 5%) to bred offspring and syncs breeding caps. Code-only patch. |
| [**PetManager**](https://thunderstore.io/c/valheim/p/KGvalheim/PetManager/) | *KGvalheim* | Companion Teleportation & UI | Provides visual tracking, companion teleportation on portal use, and floating health bars for pets. UI + Code patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Container Feed Pulling** `[Covered by AutoFeed]`: Allowing livestock to consume nutrition from nearby containers.
- **Companion Teleportation** `[Covered by PetManager]`: Porting tamed companions through world portals.
- **Genetic Star Inheritance** `[Covered by BreedingUpgrades]`: Higher-tier star progression across generations.

---

### Open Technical White Space: The VikingHusbandry Architecture

Rather than adding invasive new prefabs, bloated UI wheels, or passive AFK exploits, the domestication system can be transformed into an active, tactile, and 100% save-reversible survival loop through **three architectural pillars**:

```
                     ZERO-INVASIVE HUSBANDRY ENGINE
                     
       [ Active Rodeo Subdual ]               [ Zero-Asset Trough ]
                 │                                      │
       Parry Stagger / Stealth                 Shift+[E] on piece_chest_wood
                 │                                      │
       Mount / Rodeo Struggle                  Writes "VH_IsTrough" ZDO
       Drains 10 Stamina/sec                            │
                 │                             20m Scent Pathing (Ignores Fences)
       Persistent Subdual Progress                      │
                 │                             Horizontal Cylinder Anti-Chute Cap
       Downed State (20s)                               │
                 │                                      ▼
       Hotbar Force-Feeding ────────────► [ 4-State Companion Stances ]
       Instant 100% Tamed                   Follow/Stay x Aggressive/Passive
```

#### 1. Active Rodeo Subdual & Downed Force-Feeding
Replaces 30-minute AFK pit-crouching with active, skill-based subdual:
* **Grapple Initiation**:
  - Wild creatures cannot be grappled during an active charge.
  - The player creates a grapple window by **parrying an incoming attack** (breaking the creature's stagger bar via `Character.IsStaggering()`) or by **sneaking from stealth** (`!BaseAI.IsAlerted()`).
  - Staggered/unalerted creatures display the prompt: `[E] Subdue`.
* **The Mounted Rodeo Struggle**:
  - The player mounts the beast's back using native `Sadle` attachment points.
  - The creature thrashes: runs erratically and plays its native attack/rearing animation.
  - Player stamina drains at **$10\,\text{stamina/sec}$**.
  - **Persistent Subdual Progress**: Subdual progress accumulates steadily on the creature's ZDO (`"VH_Subdual"`, $0.0 \to 1.0$). If the player runs out of stamina or releases, they are bucked off and take $5$ blunt damage, but **the creature retains its accumulated progress**, allowing the player to recover stamina and re-engage.
* **The Downed State & Hotbar Force-Feeding**:
  - Upon reaching $1.0$ subdual progress, the beast collapses into an exhausted **Downed State** for $20\,\text{seconds}$ (`Downed [Creature] - Feed to tame`).
  - Aiming at the downed beast and pressing an active hotbar key (1-8) with acceptable food (`MonsterAI.m_consumeItems`) feeds the creature directly.
  - Each item reduces remaining taming time by $m\_fedDuration$ ($300\,\text{s}$). If the active stack contains enough food to cover the remaining time ($\lceil \text{GetRemainingTime}() / m\_fedDuration \rceil$, typically 6 food items from full wild state), the creature is **instantly 100% tamed** in a single encounter.

#### 2. Zero-Asset Feeding Trough & Anti-Chute Paddock Infrastructure
Eliminates dropped-item terrain clipping and server-lagging breeding chutes while remaining 100% save-file portable:
* **Chest-to-Trough Conversion**:
  - Any standard wooden chest (`piece_chest_wood`) can be toggled into a Feeding Trough via **`Shift + E`** (`InteractAlt`).
  - Writes a lightweight ZDO integer: `zdo.Set("VH_IsTrough".GetStableHashCode(), 1)`.
  - Hover text dynamically updates to `"Feeding Trough (Contains: X Food)"`.
  - **Save-Reversibility Invariant**: Because the underlying prefab is native `piece_chest_wood`, uninstalling the mod causes the piece to revert to an ordinary chest with all contents intact, producing zero missing prefab or world-save errors.
* **20m Scent Pathing**:
  - When hungry (`Tameable.IsHungry()`), creatures scan a configurable $20\,\text{m}$ radius for either ground items or designated Troughs holding food in `m_consumeItems`.
  - Scent queries ignore line-of-sight obstruction, allowing animals to locate food stored in troughs through fences. Upon reaching the trough ($< 2.5\,\text{m}$), 1 item is consumed directly from the container inventory.
* **Horizontal Cylinder Anti-Chute Paddock Capping**:
  - `Procreation.Procreate` density queries are patched to evaluate a **2D horizontal cylinder** rather than a 3D sphere:
    $$d_{\text{horizontal}} = \sqrt{(x_1 - x_2)^2 + (z_1 - z_2)^2} \le R_{\text{paddock}}$$
  - If a Trough exists nearby, procreation counts all creatures within the Trough's horizontal territory, **completely ignoring vertical elevation ($\Delta y$)**.
  - Offspring dropping down 10-meter chutes remain within the horizontal radius, immediately capping the parents above and eliminating infinite chute exploits.

#### 3. Tactical 4-State Companion Stances & Boar Commandability
Solves suicidal companion AI and species discrimination without HUD clutter:
* **Boar Commandability**: Patches `m_commandable = true` on Boar prefabs, allowing them to be commanded and led between paddocks.
* **4-State Single-Target Cycle (`E`)**:
  Pressing `E` cycles through four clear behavioral states displayed via native center-screen HUD banners:
  1. **Follow (Aggressive)**: Vanilla follow mode; attacks any hostile target in view.
  2. **Follow (Passive / Heel)**: Escort mode; stays within $4\,\text{m}$ of the player. Ignores wild enemies unprovoked; retaliates only if directly struck, never pursuing beyond $4\,\text{m}$.
  3. **Stay (Guard Area)**: Anchored to current coordinate; attacks enemies entering patrol radius ($15\,\text{m}$), but strictly leashes back to the guard post once targets flee or die.
  4. **Stay (Passive / Pen)**: Domestic pen mode; anchored to current coordinate. Ignores enemies passing outside walls, preventing domestic livestock from battering fences down.
