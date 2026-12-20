# Research Dossier: World Generation & Biome Layouts

## 1. System Overview
World generation in *Valheim* produces a 10-kilometer radius disc world from a 10-character alphanumeric seed string. The system deterministically maps base continental elevations, mountain ridges, ocean trenches, biome transitions, river networks, vegetation density, and point-of-interest (POI) location scattering.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
World generation is split across `WorldGenerator.cs`, `ZoneSystem.cs`, and `DungeonGenerator.cs`:
1. **The Coordinate Space & World Disc**:
   - The game world is a circular disc with radius $R = 10{,}000\,\text{meters}$.
   - Coordinates beyond $10{,}000\text{m}$ trigger steep drop-offs into the edge-of-the-world void waterfall.
2. **Elevation Pipeline (`WorldGenerator.GetBaseHeight`)**:
   - Evaluates layered coherent noise (Perlin and Simplex octaves) based on world seed offsets.
   - **Continental Mask**: Large-scale low-frequency noise determines broad landmass vs. ocean distribution.
   - **Mountain Ridges**: Multiplied high-frequency ridge noise added onto landmasses when base height crosses high thresholds.
   - **Ocean Trenches**: Suppressive negative noise carving deep ocean troughs.
   - **Rim Falloff**: Distance scaling ($d = \sqrt{x^2 + y^2}$) forces terrain below sea level as $d \to 10{,}000\text{m}$.
3. **Biome Assignment (`WorldGenerator.GetBiome`)**:
   - Biome selection is derived from radial distance from center, north/south latitude, and elevation:
     - **Meadows**: Spawns near origin ($d < 2{,}000\text{m}$) in temperate lowlands.
     - **Black Forest**: Intermediate rings ($1{,}000\text{m} < d < 6{,}000\text{m}$).
     - **Swamp**: Wet lowlands near sea level ($2{,}000\text{m} < d < 8{,}000\text{m}$).
     - **Mountains**: Any landmass where elevation exceeds threshold ($\approx 0.4 \text{--} 0.5$ normalized height) outside extreme poles.
     - **Plains**: Warmer intermediate/outer rings ($3{,}000\text{m} < d < 8{,}000\text{m}$).
     - **Mistlands**: Outer rings ($6{,}000\text{m} < d < 10{,}000\text{m}$).
     - **Deep North**: Strict northern polar cap ($Y > 6{,}000\text{m}$).
     - **Ashlands**: Strict southern polar cap ($Y < -6{,}000\text{m}$, overhauled with a wide boiling ocean moat).
     - **Ocean**: Any coordinate where calculated elevation falls below sea level ($Y_{\text{height}} < 0$).
   - High-frequency Perlin noise distorts border edges to prevent perfect concentric geometric rings.
4. **River Generation**:
   - Evaluates potential flow paths between high elevations and sea level, carving narrow linear depressions into heightmap sectors.
5. **Location & POI Scattering (`ZoneSystem.GenerateLocations`)**:
   - Runs deterministically during world initialization.
   - Iterates through registered `ZoneSystem.ZoneLocation` entries (Boss altars, runestones, crypts, goblin camps).
   - Validates placement filters: target biome bitmask, min/max altitude, slope limits, center distance bounds, and minimum inter-location radius.
6. **Modular Dungeons (`DungeonGenerator`)**:
   - Procedurally snaps modular room prefabs (Crypts, Burial Chambers, Infested Mines) along connection sockets, instantiated far above the game world or at isolated coordinates.

### Technical Limitations & Observed Behaviors
- **Concentric Ring Predictability**: Because biomes are heavily tied to radial distance from the origin ($0,0$), seed layouts lack natural continental variety, often creating narrow archipelago fragments or predictable concentric biome progression.
- **Micro-Biome Splotches**: Border noise distortion frequently creates tiny 10-meter single-tree biomes (e.g., a 2-meter patch of Swamp inside a Meadow) that trigger discordant music, environmental effects, and sudden high-tier mob spawns.
- **River Disconnects**: Vanilla rivers often fail to form coherent source-to-sea hydrological networks, manifesting as dead-end ditches, sea-level cuts across narrow isthmuses, or jagged heightmap steps.
- **Static World State**: Once generated, the world is static. Unexplored sectors retain their seed logic, but explored areas never naturally respawn vegetation, depleted ore deposits, or cleared dungeons without external admin interventions.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**BetterWorlds**](https://thunderstore.io/c/valheim/p/Wubarrk/BetterWorlds/) | *Wubarrk* | Total World Generation Engine | Successor to *Better Continents*. Supports custom heightmap/biome PNGs, modular noise pipelines, custom locations, route layouts, and browser-based design studio. Comprehensive engine overhaul. |
| [**Riverheim**](https://thunderstore.io/c/valheim/p/Riverheim_Dev/Riverheim/) | *Riverheim_Dev / Gurebu* | Hydrological River & Continent Overhaul | Generates massive contiguous continents with coherent, winding river networks, eliminating micro-biome fragmentation. Algorithmic overhaul of `WorldGenerator`. |
| [**Expand_World_Data**](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Data/) | *JereKuusela* | Data-Driven World Configuration | Exposes biomes, height calculation curves, vegetation tables, and location rules via extensive YAML DSL without breaking save compatibility. Configuration engine. |
| [**Upgrade_World**](https://thunderstore.io/c/valheim/p/JereKuusela/Upgrade_World/) | *JereKuusela* | Manual World Maintenance & Injection | Allows regenerating untouched sectors, forcing new location distributions into existing worlds, and resetting biomes via console commands. Administrative tool. |
| [**RegeneratingWorld**](https://thunderstore.io/c/valheim/p/jg224/RegeneratingWorld/) | *jg224* | Automated Periodic World Regeneration | Automatically regenerates depleted dungeons, camps, mined resources, and altered terrain after configurable in-game day intervals (protecting player bases). Automated persistence patch. |
| [**RegenerativeTerrain**](https://thunderstore.io/c/valheim/p/RustyMods/RegenerativeTerrain/) | *RustyMods* | Gradual Nature Reclamation | Gradually restores modified dirt, paved paths, rocks, and flora outside active workbench radiuses. Background simulation patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Custom Continents & Image Heightmaps** `[Covered by BetterWorlds]`: Ingesting 16-bit PNG heightmaps and color-coded biome maps to build handcrafted continents or replicas.
- **Hydrological River Networks** `[Covered by Riverheim]`: Simulating coherent river channels that flow from mountain lakes down to ocean deltas without dead-end ditches.
- **Data-Driven Biome & Location Rules** `[Covered by Expand_World_Data]`: Defining custom biomes, vegetation rules, and spawn tables declaratively.
- **Automated Dungeons & Resource Regeneration** `[Covered by RegeneratingWorld / RegenerativeTerrain]`: Periodic respawning of mined ore veins, cleared burial chambers, and reclaimed natural terrain over long-term server playthroughs.

### Open Technical White Space (Unaddressed)
- **Dynamic Environmental Progression (Tectonic / Seasonal Shifts)**: World events that dynamically alter geographical features over time (e.g. rising ocean water levels during catastrophic storms, seismic landslides, or creeping ash/frost corruption borders spreading across sectors).
- **Procedural Overland Trails & Trade Routes**: Algorithmic generation of dirt paths and stone bridges between major POIs and boss altars directly into the heightmap during world seed compilation.
- **Voronoi Continental Tectonics**: Eliminating concentric circular biome rings by generating organic continental tectonic plates, massive interior fjords, and contiguous biome realms.
- **Biome Transition Micro-Smoothing**: Eliminating 1-meter discordant biome splotches using cellular majority filtering on biome edge noise.

---

## 5. Architectural Blueprint: `VikingRealms`

A deterministic, high-fidelity world generation architecture designed to eliminate concentric ring predictability, generate ancient overland trade trails, and dynamically shift environmental frontiers as world bosses fall.

```
                     VIKINGREALMS ARCHITECTURAL BLUEPRINT
                     
                   [ Poisson-Disk Tectonic Voronoi ]
                   Organic Continents, Fjords & Seas
                                  │
                                  ▼
┌───────────────────────────────────────────────────────────────────┐
│                 MACRO-CONTINENTAL ELEVATION ENGINE                │
│                                                                   │
│   • Base Height: Layered Simplex octaves with fjord trenching     │
│   • Biome Assignment: Continental Voronoi cells + elevation      │
│   • Cellular Boundary Smoothing: Eliminates micro-biome splotches │
└─────────────────────────────────┬─────────────────────────────────┘
                                  │
                                  ▼
┌───────────────────────────────────────────────────────────────────┐
│               PROCEDURAL OVERLAND TRAIL GENERATOR                 │
│                                                                   │
│   A* Pathfinder connects Spawn -> Haldor -> Boss Altars:          │
│   • Carves worn dirt trails into TerrainComp surface paint        │
│   • Spawns dilapidated stone bridges at river crossings           │
│   • Scatters ancient Norse way-markers & ruined cairns            │
└─────────────────────────────────┬─────────────────────────────────┘
                                  │
                                  ▼
┌───────────────────────────────────────────────────────────────────┐
│              DYNAMIC CORRUPTION FRONTIERS (POST-BOSS)             │
│                                                                   │
│   Boss defeats trigger creeping elemental frontier shifts:       │
│   • Elder: Ancient root tendrils creep into surrounding plains    │
│   • Moder: Glacial frost lines advance down mountain river valleys│
│   • Integrates with VikingClimate & VikingFoes ambient systems   │
└───────────────────────────────────────────────────────────────────┘
```

### Pillar 1: Voronoi Continental Tectonics (Breaking Concentric Rings)
Vanilla Valheim forces biome assignments using simple radial distance bands from the origin:
$$\text{Biome} = f\left(\sqrt{x^2 + y^2}, Y_{\text{latitude}}, \text{Elevation}\right)$$
This produces predictable "doughnut ring" geography where every world seed follows the same Meadows $\to$ Black Forest $\to$ Swamp/Plains $\to$ Mistlands progression.

`VikingRealms` replaces concentric distance bands with **Tectonic Voronoi Cells**:
1. **Poisson-Disk Seed Generation**:
   - Generates 30–45 continental anchor nodes distributed across the 10km world disc using Poisson-disk sampling.
   - Each anchor node is assigned a continental theme and biome affinity (e.g. "Jotunheim Alpine Ridge", "Niflheim Mire", "Midgard Heartlands").
2. **Organic Edge Distortion**:
   - Voronoi cell boundaries are warped by multi-octave Simplex domain distortion:
     $$\vec{P}_{\text{warped}} = \vec{P} + \left(N_x(\vec{P}), N_y(\vec{P})\right) \times 400.0\text{m}$$
   - Produces deep Norwegian fjord channels, sweeping coastal peninsulas, and massive inland seas without artificial circular bands.
3. **Cellular Majority Smoothing (Eliminating Micro-Splotches)**:
   - Evaluates a 3x3 neighbor kernel across sector boundaries.
   - Any isolated biome patch smaller than $40\text{m}$ in diameter is assimilated into the dominant surrounding parent biome, preventing jarring 1-tree Swamp patches in the middle of Meadows.

---

### Pillar 2: Procedural Ancient Trails & Overgrown Trade Roads
Valheim's wilderness is completely pathless: players trek across wild brush with no evidence of prior civilization between ruined huts and boss altars.

`VikingRealms` executes a trail compilation pass during world initialization:
1. **POIs as Graph Terminals**:
   - Identifies world key locations: `StartTemple`, `Haldor`, `Hildir`, `EikthyrAltar`, `ElderAltar`, `BonemassAltar`, `ModerAltar`, `YagluthAltar`, `QueenAltar`.
2. **Topographic Least-Cost A* Pathfinding**:
   - Calculates trails between terminals using a travel-cost heuristic:
     $$\text{Cost} = \text{Distance} + 4.0 \times \text{Slope}^2 + 10.0 \times \text{IsWater}$$
   - Trails naturally weave through gentle valley passes, skirt mountain cliffs, and seek natural river fords.
3. **Surface Stamping & Ruined Bridges**:
   - Along trail paths, sets `TerrainComp.m_modifiedPaint` to worn dirt (`Dirt` or `Paved`) with fading edges.
   - Where trails intersect deep river channels ($Y_{\text{water}} - Y_{\text{ground}} > 1.5\text{m}$), instantiates ruined mossy stone bridge prefabs or stepping stone clusters.
   - Places occasional ancient runic waymarkers (`piece_sign` or stone cairns) pointing in the direction of the next ancient landmark.

---

### Pillar 3: Dynamic Boss Defeat Corruption Frontiers
In vanilla, defeating world bosses merely unlocks new raid events and powers, leaving world geography completely static.

`VikingRealms` integrates world boss defeats into active regional frontier transformations:
1. **The Regional Frontier Shift**:
   - When a world boss falls, a localized elemental corruption front spreads outward from the boss altar ($+250\text{m}$ per in-game day, capped at $2.5\text{km}$):
     - **The Elder**: Ancient roots breach surface terrain; moss and ancient trees sprout in adjacent clearings.
     - **Bonemass**: Green miasma mist and marsh water creep along lowland river deltas; leeches and draugr patrol borderlines.
     - **Moder**: Glacial frost lines advance down mountain valleys; blizzards drift into adjacent high meadows, lowering temperatures in `VikingClimate`.
2. **Player Base Preservation**:
   - Corruption fronts cleanly skirt active player base wards (`VikingWards` / `PrivateArea`) and workbench zones, leaving fortified settlements safe while transforming the surrounding wild frontier.

---

## 6. Implementation Traps & Engine Invariants

1. **Thread-Safety Invariant in `WorldGenerator`**:
   - Valheim generates heightmap sectors across multiple asynchronous Unity job / worker threads (`ZoneSystem.Generate`).
   - *Rule*: Never access Unity UnityEngine.Object references (`GameObject`, `Transform`, `MonoBehaviour`) inside `WorldGenerator.GetBaseHeight` or `GetBiome`. Use purely deterministic mathematical structs, seed hashes, and thread-safe primitive arrays.
2. **Location Placement Timeout Invariant**:
   - Overloading `ZoneSystem.GenerateLocations` with too many strict placement criteria causes infinite loops or 30-second world load hangs when trying to place 50+ locations.
   - *Rule*: Always implement an iteration cap (`attempts < 100000`) and fallback to relaxing spacing constraints if optimal terrain cannot be located.
3. **Save File Portability & Seed Invariance**:
   - Worlds shared between clients and dedicated servers must calculate identical elevations and biomes from the seed string.
   - *Rule*: All procedural generation formulas must use fixed-point arithmetic or platform-agnostic math (`System.Math`) rather than platform-dependent SIMD optimizations to prevent desynchronization between Windows clients and Linux dedicated servers.
