# Research Dossier: Voxel Systems & Terrain Modification

## 1. System Overview
Terrain modification in *Valheim* governs surface deformation, leveling, raising, and painting. Unlike fully volumetric 3D voxel games (e.g. *Minecraft*), Valheim operates on a 2.5D heightfield mesh system coupled with a local modification layer that records additive and subtractive vertex deltas.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Terrain manipulation is governed by `Heightmap.cs`, `TerrainComp.cs`, and `TerrainModifier.cs`:
1. **Heightfield Grid (`Heightmap`)**:
   - The world is partitioned into terrain patches (typically 64x64m sectors, matching `ZoneSystem` grid boundaries).
   - Each heightmap stores a base elevation array generated deterministically from `WorldGenerator`.
2. **Modification Compiler (`TerrainComp`)**:
   - Aggregates all modifications within a zone sector into a single compact data structure stored in the sector's root ZDO. Modifications record:
     - `m_modifiedHeight`: Float array representing vertical offsets.
     - `m_modifiedPaint`: Byte array storing surface paint textures (Dirt, Cultivated, Paved, Grass).
3. **Deformation Clamping**:
   - Vanilla imposes a strict vertical limit of $\pm 8\,\text{meters}$ from the original base heightmap elevation for both digging and raising.

### Technical Limitations & Observed Behaviors
- **Lack of Native 3D Overhangs/Tunnels**: Because the vanilla engine relies on a 2.5D heightfield (a single $Y$ coordinate per $(X, Z)$ coordinate pair), digging creates open trenches rather than enclosed underground caverns or horizontal tunnels. Underground dungeons use disjointed instanced cells placed high in the sky.
- **Vertex Density Limits**: The fixed resolution of heightmap vertices produces stepped, polygonal terrain edges when raising steep walls, requiring rock pieces to mask jagged slopes.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Voxheim**](https://thunderstore.io/c/valheim/p/MathiasDecrock/Voxheim/) | *MathiasDecrock* | True Volumetric Voxel Engine | Replaces heightmaps with full 3D voxel grids, allowing horizontal tunneling, overhangs, natural caves, and underground bases. Complete engine overhaul. |
| [**HearthBelow**](https://thunderstore.io/c/valheim/p/Azumatt/HearthBelow/) | *Azumatt* | Subterranean Cave Construction | Transforms terrain beneath digging into permanent cave rooms, allowing hobbit holes and mountain tunnels. Mesh generation + terrain patch. |
| [**TerrainReset**](https://thunderstore.io/c/valheim/p/JereKuusela/Terrain_Reset/) | *JereKuusela* | Modification Pruning | Reverts `TerrainComp` deltas within selected radiuses back to pristine world generation state. Code-only tool. |
| [**HeightmapUnlimited**](https://thunderstore.io/c/valheim/p/ValheimModding/Heightmap_Unlimited/) | *Marlthon / Community* | Remove Height Clamp | Removes the $\pm 8\text{m}$ vertical digging and raising cap, enabling deep excavations. Code-only patch on `TerrainComp`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Volumetric 3D Digging & Caves** `[Covered by Voxheim / HearthBelow]`: Carving real horizontal tunnels, hollowed-out mountain redoubts, and cave shelters through volumetric mesh generation.
- **Vertical Height Clamp Expansion** `[Covered by HeightmapUnlimited]`: Bypassing the $\pm 8\text{m}$ vertical digging cap for deep quarries and towering defensive moats.
- **Terrain Delta Cleanup** `[Covered by TerrainReset]`: Resetting modified heightfield sectors to pristine seed generation to reclaim performance.

### Open Technical White Space (Unaddressed)
- **Dynamic Cave NavMesh Generation**: Generating real-time pathfinding meshes inside custom-dug 3D tunnels so wild creatures and raids can intelligently navigate and assault underground bases.
- **Underground Smoke & Ventilation Dynamics**: Simulating airflow in deep subterranean tunnels where fires risk suffocating miners unless vertical ventilation shafts are excavated.
- **Structural Ceiling Cave-Ins**: Modeling roof collapse risk when excavating wide underground caverns without placing supportive wooden or stone mine props.
- **Zero-Voxel Subterranean Tunnels**: Creating realistic horizontal mine tunnels and caverns within vanilla's 2.5D heightfield without replacing the entire terrain engine with fragile voxel voxels.

---

## 5. Architectural Blueprint: `VikingUnderground`

Full 3D voxel replacement engines (such as *Voxheim*) fundamentally rewrite Valheim's terrain serialization, ballooning world save files from 50 MB to several gigabytes and breaking vanilla world generation, terrain tools, and third-party mods.

`VikingUnderground` establishes a pragmatic, zero-bloat alternative: **Dual-Surface Inverted Tunnel Meshing** built natively on top of vanilla's `Heightmap` and `TerrainComp` architecture.

```
                  DUAL-SURFACE SUBTERRANEAN CAVERN ARCHITECTURE
                  
              Surface Ground Level (T_surface = 50m)
    ══════════════════════════╤═══════════════╤══════════════════════════
                              │ Mine Entrance │
                              │               ▼
    ░░░░░░░░░░░░░░░░░░░░░░░░░░┴───────────────┴░░░░░░░░░░░░░░░░░░░░░░░░░░
    ░░░░░░░░░░░░░░░  NATURAL SOLID ROCK OVERBURDEN  ░░░░░░░░░░░░░░░░░░░░░
    ░░░░░░░░░░░░░░░ (Invisible Terrain Hole Shader) ░░░░░░░░░░░░░░░░░░░░░
    ──────────────────┐                           ┌───────────────────────
                      │   SUBTERRANEAN CHAMBER    │
                      │                           │
                      │   [Geothermal Heat: 12C]  │
                      │   [VikingClimate Tunnel]  │
                      │                           │
    ──────────────────┘                           └───────────────────────
    ░░░░░░░░░░░░░░░░░ Excavated Floor (T_floor = 42m) ░░░░░░░░░░░░░░░░░░░░
    ══════════════════════════════════════════════════════════════════════
```

### Pillar 1: Dual-Surface Inverted Tunnel Meshing (Zero-Voxel Caves)
1. **Terrain Hole Shading**:
   - Unity's native terrain engine supports surface hole masking (culling surface pixels via `_TerrainHolesTexture` or stencil cutouts).
   - When a mine tunnel entrance piece is placed, the surface terrain polygon is made transparent, opening a seamless aperture into the earth.
2. **Ceiling Overburden Generation**:
   - Rather than storing millions of 3D voxel blocks, subterranean caverns are defined by an inverted ceiling mesh generated between the excavated floor ($Y_{\text{floor}}$) and the original surface height ($Y_{\text{surface}}$).
   - The rock ceiling uses Valheim's native stone cliff textures (`rock_3`, `stone_tile`) with procedural micro-fracture vertex displacements.
3. **Save File Fidelity**:
   - Stores only an entrance ZDO and ceiling bounds metadata. World saves remain 100% vanilla-compatible with zero binary divergence or save corruption risks.

---

### Pillar 2: Subterranean Atmosphere & Ventilation (`VikingClimate`)
1. **Geothermal Thermal Stability**:
   - Deep subterranean chambers insulated beneath $>4\text{m}$ of stone overburden are shielded from surface weather.
   - Temperature is locked to the deep earth geothermal baseline: a constant, tranquil $12.0^\circ\text{C}$ year-round.
   - During surface blizzards, freezing storms, or Ashlands heat waves, underground mines act as natural thermal sanctuaries.
2. **Mine Smoke & Air Suffocation**:
   - Vanilla smoke (`Smoke.cs`) rises until it hits a collider and dissipates.
   - Inside enclosed subterranean shafts, burning torches or campfires pool smoke along the ceiling.
   - If smoke volume fills the chamber downwards without a chimney or vertical borehole to the surface, miners suffer the `Suffocating` debuff, incentivizing realistic ventilation shaft engineering.

---

### Pillar 3: Structural Span Integrity & Cave-In Risk
1. **The Overburden Span Threshold**:
   - Excavating unsupported rock caverns wider than $6.0\text{meters}$ induces structural cave-in risk.
2. **Support Timbers & Mining Props**:
   - Placing corewood mine props, wooden arch supports, or iron-reinforced stone pillars resets the supported span radius.
   - Heavy rock tremors (caused by surface Trolls, Golems, or earthquake raid events) test prop integrity, dropping rubble chunks that must be cleared with pickaxes if supports fail.

---

### Pillar 4: Real-Time NavMesh Updates for Subterranean Raids (`VikingAI`)
1. **`NavGraphManager` Cavity Baking**:
   - When a subterranean chamber is carved, `VikingAI`'s `NavGraphManager` updates the local sector nav cells.
   - NavCells inside the tunnel are marked with `NavSurfaceFlags.Subterranean`.
2. **Subterranean Enemy Tactics**:
   - Underground raids (e.g., burrowing Spiders, Greydwarf excavators, Surtling vent surges) intelligently navigate the mine tunnels, flank around support pillars, and attempt to collapse key wooden supports to trap players.

---

## 6. Implementation Traps & Engine Invariants

1. **Camera Collision & Occlusion Culling Traps**:
   - Valheim's `GameCamera` uses spherecasts to prevent the camera from clipping through terrain. In subterranean tunnels beneath un-cut surface terrain, the camera aggressively pushes down into the player's skull.
   - *Rule*: Patch `GameCamera.CollideCamera` to ignore terrain colliders when the player is flagged inside an active `SubterraneanVolume`.
2. **Water Plane Clipping in Low-Elevation Mines**:
   - Excavating below $Y = 30.0\,\text{meters}$ encounters vanilla's global ocean plane, flooding deep tunnels with sea water regardless of whether ocean is nearby.
   - *Rule*: Subterranean chambers excavated below sea level must apply a local `WaterVolume.ExcludeZone` stencil, or require hydrological water pumps to maintain dry deep mines.
3. **ZDO Network Boundary on Cave Volumes**:
   - Never instantiate individual colliders for thousands of rubble blocks. Use a single unified compound mesh collider per cavern chamber.
