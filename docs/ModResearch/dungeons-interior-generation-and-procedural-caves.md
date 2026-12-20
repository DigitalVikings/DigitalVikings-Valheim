# Valheim Research Dossier: Dungeons, Interior Generation & Subterranean Caves

## 1. System Overview
Subterranean exploration forms a pillar of Valheim's progression loop—from Black Forest Burial Chambers and Sunken Crypts to Mountain Frost Caves and Mistlands Infested Mines. Rather than carving real-time voxels or subterranean terrain geometry into the heightmap, Valheim resolves dungeons by generating instanced interior pocket-dimensions located thousands of meters high in the sky or deep below the world origin ($Y \approx 5{,}000$). When a player interacts with a crypt entrance door, the engine teleports their character into a self-contained procedural room graph managed by `DungeonGenerator.cs`, `Room.cs`, and `DungeonDB.cs`.

While this instancing architecture cleverly sidesteps Unity terrain deformation limitations, it introduces severe structural limitations: rigid bounding boxes ($64 \times 64 \times 64$m zones) that choke sprawling labyrinths, permanently sterile dungeons that never respawn resources or guardians after initial clearance, lack of vertical multi-floor depth, and static room themes that prevent dynamic biome transitions.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Interior generation in Valheim is driven by four primary classes:

1. **`DungeonGenerator.cs`**:
   - **Procedural Room Expansion**: Operates via socket attachment: starts at an entrance room (`FindStartRoom()`) and maintains a queue of open doorways (`m_openConnections`). For each open connection, the generator queries `DungeonDB` for matching room prefabs sharing compatible connection types (`RoomConnection.m_type`), testing spatial overlap via `Physics.ComputePenetration` against already placed rooms (`m_placedRooms`).
   - **Clamping & Zone Bounds**: Placement is bounded by `m_zoneSize` (default $64 \times 64 \times 64$m). Any candidate room protruding outside `IsInsideDungeon` is rejected. If collisions or boundary breaches persist, the connection is sealed with an endcap (`m_endCap = true`).
   - **Algorithms**: Supports three layout schemes:
     - `Algorithm.Dungeon`: Standard branched socket graph for crypts and caves.
     - `Algorithm.CampGrid`: Orthogonal grid layout for surface camps (Fuling villages).
     - `Algorithm.CampRadial`: Concentric radial ring placement for circular clearings.

2. **Room Graph & Socket Matching (`Room.cs` & `RoomConnection.cs`)**:
   - Each room is an authored prefab encapsulating static geometry, collision boxes, prop spawners, enemy spawners (`SpawnArea`), and connection sockets (`RoomConnection`).
   - Sockets define local position, facing rotation, connection tag (e.g., `"crypt"`, `"cave_narrow"`), and `m_placeOrder` weighting.

3. **Serialization & World State (`ZDOVars.s_rooms`)**:
   - In `DungeonGenerator.Save()`, the placed room graph (room hashes, positions, rotations) is serialized as a binary blob into the parent location's ZDO (`ZDOVars.s_rooms`).
   - On subsequent visits, `DungeonGenerator.Load()` reads the byte array and re-instantiates identical room meshes asynchronously (`LoadRoomPrefabsAsync`).

4. **Resource & Enemy Inhabitation**:
   - Props, yellow mushrooms, ore veins (Muddy Scrap Piles), and enemy spawners (`SpawnArea.cs`) are placed as child GameObjects during initial generation.
   - Once killed or mined, their state is written to the ZDO. Vanilla Valheim includes **zero respawn logic** for dungeon interiors; once cleared, a dungeon remains forever vacant.

### Technical Limitations
- **Hard 64m Bounding Box Choke**: The $64 \times 64 \times 64$m zone footprint severely restricts dungeon complexity. Dungeons cannot generate massive vertical descents, multi-tier deep descents, or expansive multi-kilometer underworlds.
- **Permanent Interior Sterility**: Vanilla dungeons are strictly disposable single-visit content. After players extract the Surtling Cores or Iron scrap, the entire underground instance remains a dead, static ghost town with no repopulation mechanics.
- **Monolithic Single-Theme Partitions**: Room themes (`Room.Theme.Crypt`, `SunkenCrypt`, `Cave`) are mutually exclusive bitmasks. A Frost Cave cannot organically breach into an ancient Sunken Crypt, nor can deep subterranean fissures connect across different biomes.
- **Absence of Subterranean Environmental Hazards**: Dungeon interiors lack dynamic physics: cave-ins, rising water levels, toxic gas pockets, or structural collapses are non-existent.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **DungeonReset** | [Tekla](https://thunderstore.io/c/valheim/p/Tekla/DungeonReset/) | Periodic interior wipe & regeneration | Wipes `ZDOVars.s_rooms` and interior ZDOs on a timer, cleanly respawning mobs, chests, and spawners. | Destructive reset loop; can wipe player corpses or dropped items if left inside during a reset cycle. |
| **Venture Location Reset** | [VentureValheim](https://thunderstore.io/c/valheim/p/VentureValheim/Venture_Location_Reset/) | Timed location and dungeon respawning | Automatically resets dungeons based on in-game days; includes safety checks to prevent resetting player-built pieces or tombstones. | Primarily a server management utility; does not introduce new room graphs, verticality, or hazard mechanics. |
| **Dungeon Splitter** | [JereKuusela](https://thunderstore.io/c/valheim/p/JereKuusela/Dungeon_Splitter/) | Instance zoning isolation optimization | Splits dungeon instances across separate spatial sectors to prevent ZDO network saturation in modded worlds. | Pure optimization infrastructure; does not touch gameplay, generation algorithms, or aesthetics. |
| **ValheimResetNow** | [Leslie](https://thunderstore.io/c/valheim/p/Leslie/ValheimResetNow/) | Trophy-activated dungeon altar reset | Adds miniature boss altars at dungeon entrances, allowing players to spend monster trophies to trigger on-demand dungeon resets. | Excellent diegetic sink for trophies, but relies on standard vanilla room layouts and mob tables. |
| **Dungeon Creation Kit** | [MoonTower](https://thunderstore.io/c/valheim/p/MoonTower/Dungeon_Creation_Kit/) | Custom multi-level room prefabs | Enables community authors to build custom dungeon sets and complex rooms. | Authoring toolkit rather than an autonomous dynamic generator overhaul. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Timed and trophy-activated repopulation of cleared dungeons (*DungeonReset*, *Venture Location Reset*, *ValheimResetNow*).
- Network optimization separating dungeon instances from main world zones (*Dungeon Splitter*).
- Custom authored room asset creation (*Dungeon Creation Kit*).

### Open Architectural White Space
- **Vertical Multi-Tier "Descent" Architecture**:
  - Expanding `m_zoneSize` to $64 \times 512 \times 64$m, introducing vertical shaft rooms (deep elevator pits, winding spiral stone stairs, minecart drops) that descend through 3–5 distinct subterranean depth strata, with mob difficulty and resource tiers scaling with negative elevation.
- **Dynamic Cave Hazards & Destructible Obstacles**:
  - Integrating `WearNTear` rubble ceilings: mining an ore vein or explosive fire damage can trigger localized ceiling cave-ins that crush enemies and temporarily seal doorways with excavatable boulders.
  - Subterranean rising tides: crypts located near coastal ocean biomes where lower chambers slowly flood with water during exterior storms, requiring players to clear rooms before drowning.
- **Subterranean Biome Hybridization**:
  - Allowing `DungeonGenerator.m_availableRooms` to blend room themes when a dungeon entrance is placed near biome borders: a Black Forest Burial Chamber transitioning into an infested Mistlands root tunnel or an underground volcanic lava tube.
- **Diegetic Infestation & Reoccupation Events (`VikingFoes` / `VikingAI`)**:
  - Instead of instantaneous binary resets, cleared crypts slowly accumulate wandering nomadic factions (e.g., Greydwarf shamans moving into abandoned skeletons' graves, or Cultist covens nesting in cleared troll caves), establishing active patrol outposts underground.
