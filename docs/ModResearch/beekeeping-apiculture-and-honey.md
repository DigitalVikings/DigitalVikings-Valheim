# Beekeeping, Apiculture & Honey Production in Valheim

## 1. System Overview

Apiculture and honey harvesting in *Valheim* provide the foundational culinary and alchemical sweetener powering mead brewing and stamina foods (`Beehive.cs`). Players initiate beekeeping in the early game by destroying wild beehives located inside abandoned wooden shacks in the Meadows, recovering the rare *Queen Bee* item to construct domestic wooden beehives around their homestead.

A functional beehive slowly generates raw *Honey* over time, capping out at a maximum storage limit of 4 jars. Honey is an indispensable multi-tier resource: it is consumed directly for early-game stamina, simmered into Deer Stew and Wolf Skewers, baked into Honey Glazed Lox and Misthare Supreme, and boiled into unfermented Mead Bases at the cooking cauldron to brew every major healing, stamina, and resistance potion in the game.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Beekeeping mechanics are governed by the following components:
- **`Beehive.cs`**: The interactive piece managing domestic bee colonies:
  - Honey Production Timer: Ticks on a repeating interval (`UpdateBees()` every 10s).
    - Checks elapsed world time:
      $$\text{AccumulatedUnits} = \left\lfloor \frac{\Delta t_{\text{world}}}{m_{\text{secPerUnit}}} \right\rfloor$$
      where default generation time is $m_{\text{secPerUnit}} = 1200\,\text{s}$ (20 minutes / 1 world day).
    - Increments honey count up to `m_maxHoney = 4`.
  - Environmental Spatial Clearance (`HaveFreeSpace()`):
    ```csharp
    Cover.GetCoverForPoint(m_coverPoint.position, out var coverPercentage, out var _);
    return coverPercentage < m_maxCover; // m_maxCover = 0.25 (25%)
    ```
    Traces 16 spherical raycasts upward and outward from `m_coverPoint`. If more than $25\%$ of the sky dome is obstructed by roofs, walls, trees, or adjacent beehives, `HaveFreeSpace()` returns false, halting production and displaying "$piece_beehive_freespace" ("The bees need more open space").
  - Biome Gating: Validates `m_biome`: bees refuse to produce in freezing Mountains or Deep North biomes.
  - Diurnal Cycle: Bees sleep at night (`!EnvMan.IsDaylight()`), pausing honey generation.
- **`ItemDrop` (Honey)**:
  - Pressing `E` (`Extract()`) spawns up to 4 individual physical Honey pickup items ejected from `m_spawnPoint` onto the ground with randomized physics velocity.

### Technical Limitations & Observed Behaviors
1. **The Punitive 4-Jar Capacity Ceiling**:
   - Each beehive holds a maximum of only 4 honey jars (`m_maxHoney = 4`).
   - At 1 honey per in-game day, a hive completely caps out after 4 days. When players embark on long mining expeditions or ocean voyages lasting 15–30 in-game days, beehives sit full and idle for 85% of the trip, wasting massive potential yield.
2. **The 25% "Bees Need Space" Placement Obstacle**:
   - The strict $25\%$ cover check (`m_maxCover = 0.25f`) makes placing beehives aesthetically challenging. Building hives near fortress walls, under barn overhangs, or on elevated rooftops frequently fails the raycast check, forcing players to scatter beehives in an untidy cluster across open grass fields.
3. **Scatter Physics Ejection & Roof Loss**:
   - Clicking "Extract" physically instantiates honey items into the air. If beehives are mounted on sloped roofs or wooden poles, honey jars tumble off the roof, roll into water, or clip behind building foundations.
4. **Zero Colony Progression / Star Queen Breeding**:
   - Queen bees are static binary craft items. Hives never produce new queen bees, swarm into neighboring hives, or level up into higher productivity tiers.
5. **No Agricultural Pollination Synergy**:
   - In baseline Valheim, beehives exist completely decoupled from crop farming (`Plant.cs`). Having 10 beehives adjacent to a carrot or barley patch provides zero growth speed bonuses, flowering benefits, or crop yield scaling.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[BeeKeeper](https://thunderstore.io/c/valheim/p/blacks7ar/BeeKeeper/)** | *blacks7ar* | Adds a dedicated "Beekeeping" skill that scales production speed, increases honey capacity, and unlocks advanced hive recipes. | Custom skill integration modifying `Beehive.UpdateBees`. |
| **[Birds And The Bees](https://thunderstore.io/c/valheim/p/TastyChickenLegs/Birds_And_The_Bees/)** | *TastyChickenLegs* | Automatically deposits harvested honey into nearby chests, customizes production speeds, and removes cover/biome restrictions. | Container routing patch on `Beehive.Extract`. |
| **[Better Beehives](https://thunderstore.io/c/valheim/p/MaxFoxGaming/Better_Beehives/)** | *MaxFoxGaming* | Hives occasionally yield new Queen Bees and Royal Jelly upon harvest, acting as natural pollinators that accelerate nearby crop growth. | Prefix/postfix patch on `Beehive.RPC_Extract` and `Plant.Update`. |
| **[ZenBeehive](https://thunderstore.io/c/valheim/p/ZenDragon/ZenBeehive/)** | *ZenDragon* | Converts beehives into standard container grids to prevent honey from dropping onto roofs, with "Hold to Take All" options. | UI container wrapper around `Beehive`. |
| **[BeehiveUtilities](https://thunderstore.io/c/valheim/p/Smallo/BeehiveUtilities/)** | *Smallo* | Granular configuration over honey storage limits, production intervals, and open-space cover checks. | Code-only patch on `Beehive` variables. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Automatic Container Extraction**: Solved by *Birds And The Bees*, routing honey directly to pantry chests.
- **Crop Pollination Synergies**: Addressed by *MaxFoxGaming/Better_Beehives*, accelerating nearby plant growth.
- **Beekeeping Skill Progression**: Solved by *blacks7ar/BeeKeeper*.
- **Container UI Extraction**: Solved by *ZenBeehive*, eliminating physics roll-off.

### Open Technical White Space (Unaddressed)

1. **Beeswax, Candles & Water-Repellent Sealants (`VikingApiculture`)**:
   - *Current State*: Beehives produce strictly edible Honey.
   - *White Space*: Multi-resource apiculture yields:
     - Hives produce both **Honey** and **Beeswax** cakes.
     - **Tallow / Wax Candles**: Long-burning indoor light sources that produce zero smoke and emit soft warm illumination.
     - **Wax Wood Sealant**: Applied via hammer to exposed exterior wooden pieces, making them 100% immune to rain decay without requiring roof coverage.

2. **Wild Swarm Aggravation & Bee Venom Traps**:
   - *Current State*: Bees passively buzz and sleep at night.
   - *White Space*: Defensive apiary hazards:
     - Hostile enemies attacking the homestead who strike or break beehives trigger an enraged swarm of angry bees.
     - Inflicts continuous poison DoT, confusion, and pathing panic on Greydwarves and Fulings, turning bee yards into organic defensive minefields.

3. **Flora-Specific Honey Terroir & Flavored Meads**:
   - *Current State*: Honey is an identical generic sugar item across all biomes.
   - *White Space*: Terroir honey varieties based on nearby flora:
     - **Thistle Honey**: Beehives planted near blue thistles yield dark medicinal honey with $+15\%$ stamina regeneration.
     - **Cloudberry Honey**: Plains apiaries yield golden amber honey that enhances Eitr capacity when brewed into meads.
     - **Jotun Puff Honey**: Mistlands hives yield glowing fungal honey with innate magic resistance properties.

4. **Meadow Meadery Taprooms & Direct Honeycomb Consumption**:
   - *Current State*: Honey is consumed as a clinical inventory click.
   - *White Space*: Direct comb chewing:
     - Eating fresh raw honeycomb provides instant stamina surge and grants the "Sweet Tooth" comfort buff, raising homestead happiness.
