# Research Dossier: Dungeon Generation & Interior Spaces

## 1. System Overview
Dungeons and interior spaces in *Valheim* provide instanced, non-overland exploration challenges designed for close-quarters combat, specialized resource gathering (Surtling Cores, Iron Scrap, Crystal, Dark Cores), and lore discovery (Rune stones, Vegvisir boss pointers). The system spans five distinct architectural types tied to biome progression: **Burial Chambers** (Black Forest), **Sunken Crypts** (Swamp), **Frost Caves** (Mountain), **Infested Mines** (Mistlands), and **Charred Fortresses** (Ashlands).

Unlike contemporary sandbox survival titles that carve seamless subterranean caverns directly into the underlying terrain voxels, *Valheim* implements dungeons as **modular prefab graphs positioned in the high stratosphere**. When a player activates a dungeon entrance door, the engine teleports the character thousands of meters into the sky, isolating interior physics, acoustics, and rendering from the overland world.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Dungeon generation, room stitching, and interior routing operate across `DungeonGenerator.cs`, `DungeonDB.cs`, `Room.cs`, `RoomConnection.cs`, and `Location.cs`:

1. **The Stratospheric Instance Hack (`Character.InInterior`)**:
   - Rather than allocating virtual scene spaces or unloading the main world, Valheim places all generated dungeons between $Y = 3000\,\text{m}$ and $Y = 6000\,\text{m}$ in the sky directly above their overland map coordinates.
   - The engine identifies whether an entity is indoors through a hardcoded elevation heuristic:
     ```csharp
     public static bool InInterior(Vector3 position)
     {
         return position.y > 3000f;
     }
     ```
   - At this altitude, environmental factors are modified: rain is suppressed, ambient directional light is zeroed, and temperature is locked to interior baseline ($10^\circ\text{C}$).

2. **Grammar-Based Procedural Graph Generation (`DungeonGenerator.Generate`)**:
   - Dungeons generate deterministically from world seed and zone coordinates:
     $$\text{Seed}_{\text{dungeon}} = \text{Seed}_{\text{world}} + X_{\text{zone}} \times 4271 + Y_{\text{zone}} \times (-7187) + \dots$$
   - Generation begins at an entrance room (`m_entrance = true`).
   - The algorithm maintains an open connection queue (`m_openConnections`). For each open connection, it queries `DungeonDB.GetRooms()` for matching socket types (`RoomConnection.m_type`):
     - Calculates target position and rotation so the new room's connection socket aligns flush with the existing opening.
     - Performs oriented bounding box (OBB) collision checks against all previously placed rooms:
       $$\text{Physics.ComputePenetration}(\text{Box}_A, \vec{P}_A, \text{Rot}_A, \text{Box}_B, \vec{P}_B, \text{Rot}_B, \dots)$$
     - If collision penetration occurs or the candidate extends outside `m_zoneSize` ($64 \times 64 \times 64\,\text{m}$), the room is discarded.
     - When no valid candidate fits or maximum room count (`m_maxRooms`) is reached, the opening is sealed with a solid dead-end cap (`m_endCap = true`).

3. **Door & Spawner Population**:
   - `DungeonGenerator.m_doorTypes` populates doorways at connection seams based on roll chance (`m_doorChance`, typically $50\%$).
   - Spawners (`CreatureSpawner`, `SpawnArea`) and breakables (`MineRock5` muddy scrap piles, iron bar doors) instantiate from pre-baked child transforms on individual `Room` prefabs.

---

### Technical Limitations & Observed Behaviors

1. **Permanent Ecological Depletion (The Dead Shell Syndrome)**:
   - Once cleared of enemies, iron scrap veins, and chest loot, vanilla dungeons never respawn. Because ZDO persistence saves the destruction state of every chunk and container, cleared crypts become permanently inert, cluttering the map with useless empty structures and forcing players to travel exponentially further across oceans to find new metal veins.

2. **Rigid $64\text{m}$ Zone Boundary Clamping**:
   - Dungeons are strictly confined within a single $64 \times 64 \times 64\,\text{m}$ spatial box (`m_zoneSize`). If the stochastic generator attempts to place large multi-tier hall rooms early in the branching tree, subsequent branches quickly collide with the outer boundary. As a result, dungeons frequently truncate prematurely into tiny 3-to-5 room layouts.

3. **Loading Screen Teleportation Disconnect**:
   - Entering a dungeon forces a fade-to-black loading transition that unanchors the player from the overland world. Tamed wolves, boars, or carts cannot follow players across the portal boundary, completely severing companion utility during interior dungeon expeditions.

4. **Absence of Kinetic Traps & Puzzle Mechanics**:
   - Vanilla dungeons contain static stationary hazards (e.g. poison puffers, fire jets) but feature zero dynamic pressure plates, collapsing floors, floodable water reservoirs, or puzzle gates. Overcoming crypts is purely a repetitive DPS check against iron bar doors.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Venture Location Reset**](https://thunderstore.io/c/valheim/p/VentureValheim/Venture_Location_Reset/) | *VentureValheim* | Automated Dungeon & POI Resetter | Automatically respawns monsters, spawners, and resource nodes inside cleared dungeons based on in-game day intervals, with safety checks for player base pieces. Code-only patch. |
| [**DungeonReset**](https://thunderstore.io/c/valheim/p/Tekla/DungeonReset/) | *Tekla* | Targeted Interval Resets | Provides manual console commands and configurable real-time intervals to regenerate interior dungeon monsters and scrap piles. Code-only patch. |
| [**DungeonMaps**](https://thunderstore.io/c/valheim/p/OverDrive/DungeonMaps/) | *OverDrive* | Real-Time Interior Cartography | Dynamically maps crypts, burial chambers, and frost caves room-by-room on the HUD minimap and full map based on player exploration. Code-only UI patch. |
| [**Max Dungeon Rooms**](https://thunderstore.io/c/valheim/p/Digitalroot/Max_Dungeon_Rooms/) | *Digitalroot* | Sprawling Layout Scaler | Uncaps minimum and maximum room limits and expands zone boundaries, allowing sprawling multi-level labyrinth generation. Code-only generation transpiler. |
| [**Dungeon Creation Kit**](https://thunderstore.io/c/valheim/p/MoonTower/Dungeon_Creation_Kit/) | *MoonTower* | Custom Room Kit Framework | Framework enabling modders to construct, register, and inject custom room prefabs and themes into `DungeonDB`. Prefab asset framework. |
| [**Upgrade World**](https://thunderstore.io/c/valheim/p/JereKuusela/Upgrade_World/) | *JereKuusela* | Master World & Dungeon Operations | World-management toolkit capable of regenerating, resetting, or updating all dungeons, crypts, and locations across a live server seed on demand. Code-only engine. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Periodic Dungeon Regeneration** `[Covered by Venture Location Reset / DungeonReset]`: Revitalizing cleared dungeons by re-populating monsters, chest loot, and ore veins over in-game days.
- **Interior Minimap Cartography** `[Covered by DungeonMaps]`: Providing topological HUD feedback of explored corridors.
- **Expanded Labyrinth Density** `[Covered by Max Dungeon Rooms]`: Overriding vanilla room caps to create massive mega-dungeons.

---

### Open Technical White Space (Unaddressed)

#### 1. Seamless Non-Instanced Caverns (`VikingUnderground` Bridge)
- *Concept*: Completely eliminating the $Y > 3000\,\text{m}$ teleportation loading screen by carving physical underground entrances into the terrain heightfield (`Heightmap.cs`).
- *Mechanism*:
  - Replace the black loading portal with an inverted cave threshold mesh.
  - Generates seamless cavern layouts directly beneath mountain peaks or coastal cliffs, allowing carts, pack animals, and `VikingAI` companion followers to walk seamlessly into subterranean mines.

#### 2. Dynamic Ecological Hazard Cycling
- *Concept*: Cleared dungeons should not merely reset to their original state; they should suffer **ecological succession**:
  - *Phase 1 (Original)*: Draugr and Skeleton garrison.
  - *Phase 2 (Abandoned)*: 10 in-game days after clearance, cave spiders, bats, and toxic slime fungi colonize the corridors.
  - *Phase 3 (Infested)*: If left unvisited for 30 days, wandering Factions (e.g. Exile Marauders from `VikingFactions` or Greydwarf covens) establish a fortified subterranean bandit den, installing barricades, campfires, and alarm bells.

#### 3. Kinetic Pressure Plates & Flooding Crypt Siphons
- *Concept*: Introducing physics traps:
  - Stepping on loose stone flagstones triggers ceiling dart traps or falling spike boulders.
  - Lowering subterranean water levels in Sunken Crypts by activating ancient drainage siphons, revealing submerged treasure chests.
