# Research Dossier: Fishing, Aquatic Ecology & Angling Mechanics

## 1. System Overview
Fishing in *Valheim* serves as a specialized subsistence, cooking, and trophy preparation subsystem that bridges terrestrial foraging and maritime exploration. The mechanic supplies raw fish materials required for mid-to-late tier stamina and health foods (e.g., Fish Wraps, Breaded Fish) and ornamental mountable fish trophies. Unlike static resource harvesting (such as berry picking or wood chopping), fishing operates as an active physics-driven minigame combining projectile bobber trajectory, reactive AI attraction, stamina management, and tension-based reeling.

Originally introduced as a rudimentary minigame requiring the vendor-purchased Fishing Rod and generic Fishing Bait from Haldor, the Mistlands update (patch 0.212.7) overhauled the system into an expansive multi-tier progression loop. This rework introduced 12 distinct fish species, specialized biome-specific baits, 5 discrete fish quality/size tiers, fish jumping dynamics, and the Angler Hat utility headgear.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The angling and aquatic lifecycle is governed across `Fish.cs`, `FishingFloat.cs`, `LineConnect.cs`, `ItemDrop.ItemData`, and `WaterVolume.cs`:

1. **Projectile Casting & Bobber Physics (`FishingFloat.cs`)**:
   - The fishing rod acts as a ranged weapon firing a `FishingFloat` projectile instance with an assigned bait item (`ammo.m_dropPrefab.name`).
   - `FishingFloat` implements `IProjectile` and `Floating.cs`, querying `WaterVolume.GetWaterSurface` to settle on the dynamic wave crest.
   - An elastic line renderer (`LineConnect.cs`) renders the taut line between the player's rod tip transform (`_RodTop`) and the floating bobber.
   - Initial line length is determined at splashdown:
     $$L_{\text{line}} = \|\vec{P}_{\text{rod}} - \vec{P}_{\text{bobber}}\|$$

2. **Aquatic Creature Simulation & Attraction (`Fish.cs`)**:
   - Fish operate as standalone `MonoBehaviour` instances (`IMonoUpdater`) with simple waypoint navigation constrained to liquid boundaries:
     $$Y_{\text{waypoint}} = Y_{\text{surface}} - \text{Random.Range}(m\_\text{minDepth}, m\_\text{maxDepth})$$
   - When a `FishingFloat` is in water within `m_swimRange` (typically 20m), nearby fish evaluate bait compatibility via `Fish.m_baits`:
     ```csharp
     public class BaitSetting {
         public ItemDrop m_bait;
         [Range(0f, 1f)] public float m_chance;
     }
     ```
   - If compatible, the fish assigns the bobber as its navigation target. Upon arriving within bite range, it invokes the network RPC `RPC_Nibble`, tugging the bobber downward via an instantaneous impulse force:
     $$\vec{F}_{\text{nibble}} = \vec{v}_{\text{down}} \times m\_\text{nibbleForce}$$

3. **Hooking Window & Reeling Mechanics (`FishingFloat.FixedUpdate`)**:
   - The player must right-click (Block key) within a tight 0.5-second nibble window (`Time.time - m_nibbleTime < 0.5f`) while the bobber is submerged.
   - Hooking attaches the fish instance to `FishingFloat.m_nview` via `ZDOVars.s_sessionCatchID`.
   - Reeling shortens line length ($L_{\text{line}} \leftarrow L_{\text{line}} - v_{\text{pull}} \times \Delta t$), applying a spring force to drag the fish toward the player:
     $$\vec{F}_{\text{pull}} = (\vec{P}_{\text{rod}} - \vec{P}_{\text{fish}}).normalized \times m\_\text{moveForce}$$

4. **Stamina Drain Kinetics**:
   - Holding a hooked fish continuously drains stamina:
     $$\text{Drain}_{\text{passive}} = \text{Lerp}(m\_\text{hookedStaminaPerSec}, m\_\text{hookedStaminaPerSecMaxSkill}, S_{\text{fishing}}) \times \Delta t$$
   - Actively reeling drains additional stamina scaled by fish base resistance, distance, and fish size quality tier ($Q \in [1, 5]$):
     $$\text{Drain}_{\text{active}} = \left(m\_\text{pullStaminaUse} + \text{Fish.GetStaminaUse}() \times Q\right) \times \text{SkillFactor} \times \Delta t$$
   - During escape thrashing (`Fish.IsEscaping()`), stamina cost doubles (`m_escapeStaminaUse = 2.0f`). If player stamina reaches 0, the line snaps instantly (`Message("$msg_fishing_lost")`), and the bait is consumed.

5. **Size Scaling & Drop Multiplication**:
   - Fish spawn with discrete quality levels 1 to 5 (`ItemDrop.m_itemData.m_quality`).
   - Fish scale visually based on quality:
     $$\text{Scale}(Q) = 1.0 + (Q - 1) \times 0.25$$
   - Higher quality fish yield multiplicatively more `Raw Fish` items upon harvest:
     $$\text{Yield} = \text{StackSize} \times Q$$
   - Quality 5 specimens grant rare auxiliary materials (e.g. Amber Pearls, Coins, Gems) via `Fish.m_extraDrops`.

---

### Technical Limitations & Observed Behaviors

1. **Exorbitant Stamina Attrition vs. Ground Drag Exploit**:
   - Because reeling stamina scales multiplicatively with distance and quality ($Q \times \text{Distance}$), landing a Quality 4 or 5 Tuna or Pike at 25m requires over 250 stamina, exceeding unbuffed character capacity.
   - *The Ground Drag Exploit*: Players bypass reeling entirely by turning around and sprinting away from the shore, physically dragging the hooked fish onto dry land via line geometry without triggering `FishingFloat.FixedUpdate` active reeling stamina costs.

2. **Absence of Passive Harvesting / Aquatic Trapping**:
   - Vanilla provides no passive netting, fish traps, tidal weirs, or trotlines. Every fish must be actively hooked and reeled individually via manual player interaction, creating heavy time sinks for culinary preparation.

3. **Static Shallow Spawning & Stranding**:
   - `Fish.ConsiderJump` evaluates wave height and shoreline proximity. Fish frequently jump onto low-angle shorelines, beaching themselves permanently where players can walk up and press `[E]` to pick them up without using a rod or bait.

4. **Disconnected Biome Bait Hardcoding**:
   - Biome bait requirements are hardcoded to specific vendor-crafted items (e.g., Mossy Bait for Swamp, Cold Bait for Mountain caves, Sticky Bait for Mistlands). Fishing without the exact matching bait yields a 0% bite rate (`$msg_fishing_wrongbait`), preventing adaptive survival fishing in unfamiliar biomes.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Valheim Deep Waters**](https://thunderstore.io/c/valheim/p/TrippyMods/Valheim_Deep_Waters/) | *TrippyMods* | Massive Fishing Overhaul | Adds dozens of custom fish, tiered fishing rods, lures, weights, tackle boxes, and dynamic line tension physics. Asset-heavy expansion; introduces custom prefabs and items. |
| [**SomethingFishy**](https://thunderstore.io/c/valheim/p/Creco/SomethingFishy/) | *Creco* | Active Timing Ring Minigame | Replaces vanilla button-holding stamina drain with a Dredge-inspired precision timing ring minigame. Code-only Harmony patch. |
| [**ArcadeFishing**](https://thunderstore.io/c/valheim/p/ArcadeRoom/ArcadeFishing/) | *ArcadeRoom* | Line Tension UI & Angler Journal | Injects a tension gauge meter to prevent line snapping and tracks caught species and personal best records in an Angler's Logbook. Code-only patch + custom uGUI canvas. |
| [**FishingBonus**](https://thunderstore.io/c/valheim/p/Azumatt/FishingBonus/) | *Azumatt* | Declarative Drop Table Engine | Allows server owners to customize fish harvest yields, auxiliary drop tables, and XP multipliers via external YAML configuration. Configuration engine. |
| [**FishermansFixes**](https://thunderstore.io/c/valheim/p/dannanboi/FishermansFixes/) | *dannanboi* | Bait & Progression Tuning | Provides granular configuration for bait crafting costs, fishing rod recipes, and reeling stamina consumption rates. Configuration patch. |
| [**BetterFishing**](https://thunderstore.io/c/valheim/p/Kam1goroshi/BetterFishing/) | *Kam1goroshi* | Progression & Skill Rebalancing | Overhauls fishing skill progression curves, catch XP rates, and reeling stamina curves. Code-only patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Tension Minigames & QTEs** `[Covered by SomethingFishy / ArcadeFishing]`: Replacing passive stamina attrition with interactive timing rings and line tension meters.
- **Custom Tackle & Rod Progression** `[Covered by Valheim Deep Waters]`: Adding craftable wooden, bronze, iron, and black metal rods with varying cast ranges and line strengths.
- **Custom Drop Tables** `[Covered by FishingBonus]`: Configuring species drop tables to yield treasure, raw materials, or alchemical ingredients.

---

### Open Technical White Space (Unaddressed)

#### 1. Passive Shoreline Weirs & Tidal Fish Traps (`VikingEcology`)
- *Concept*: Placing wooden stake weirs, basket traps, or stone tidal pens in intertidal zones to passively funnel and trap swimming fish during high tide.
- *Mechanism*:
  - A craftable `FishTrap` piece (SoftWood, Vines) registered with `PieceRegistry`.
  - Queries `Fish.Instances` within a 10m radius during tidal ebbs (`WaterVolume.CalcWave`). If a fish enters the trap interior trigger volume, it is restrained into a passive holding state.
  - Generates small periodic fish harvests over in-game days without active rod interaction, integrating into settlement logistics.

#### 2. Dynamic Ecological Migration & Schooling Vectors
- *Concept*: Replacing random individual fish waypoints with coherent schooling algorithms (Boids model) that respond to ocean currents, weather, and time of day.
- *Mechanism*:
  - Apply Reynolds' schooling forces (Separation, Alignment, Cohesion) across local fish groups.
  - Severe ocean storms (`EnvMan.instance.GetWindIntensity() > 0.7f`) drive schooling fish from open ocean into sheltered fjords and river mouths, rewarding players who fish during rough weather.

#### 3. Zero-Asset Salvage Baiting & Fluid Food Lures
- *Concept*: Eliminating the strict vendor-bait lock by allowing players to craft adaptive baits from organic kitchen scraps, butchered entrails, and insect remains directly at crafting stations.
- *Implementation*:
  - Map vanilla items (e.g., Raw Meat, Neck Tail, Blueberries, Chitin) into bait compatibility tags via `Fish.m_baits`.
  - Stored in player inventory without requiring vendor progression, enabling self-sufficient wilderness survival.
