# Valheim Research Dossier: Mining, Geological Veins & Subterranean Excavation

## 1. System Overview
Subterranean mineral extraction and metallurgy represent the primary progression gating mechanism in Valheim. Each metallurgical technological epoch—from Meadows Stone and Black Forest Copper/Tin (Bronze) to Swamp Scrap Iron, Mountain Silver, Plains Black Metal, and Ashlands Flametal—requires players to physically locate, excavate, and haul raw ore veins back to smelters. Handled through `MineRock5.cs`, `Destructible.cs`, `TerrainOp.cs`, and `Heightmap.cs`, mining integrates dynamic voxel-like multi-mesh fracturing, structural integrity support simulations, and pickaxe tool-tier gating.

Despite providing a distinct sense of tangible physical labor, the mining loop suffers from notorious technical quirks and gameplay friction: the infamous "floating copper deposit" bug (where subterranean veins remain suspended in mid-air due to raycast collision flaws in support calculations), a 2.5D heightmap engine constraint that makes true horizontal tunneling impossible, excessive manual trenching slogs, and a rigid binary metal-teleport ban that forces hours of routine maritime hauling.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Mineral deposits and geological excavations are governed by three primary systems:

1. **`MineRock5.cs` (Segmented Multi-Part Deposits)**:
   - **Segmented Hit Areas**: Large veins (such as Black Forest copper mounds) are divided into dozens of discrete child colliders (`HitArea`). Each area tracks individual health, mesh filters, and base scales.
   - **Dynamic Mesh Combining**: To maintain rendering performance, `MineRock5` combines active hit area meshes at runtime using `CombineInstance` into a single compound mesh on `m_meshFilter`.
   - **Compressed Network Serialization**: The health array of all hit areas is compressed into a Base64 binary byte stream stored in `ZDOVars.s_health`, syncing fracture states across clients.
   - **Structural Integrity & "Popping"**: Every 5 to 10 seconds, `CheckSupport()` iterates through all hit areas. `UpdateSupport()` fires `Physics.OverlapBoxNonAlloc` queries. If an area detects contact with the terrain layer (`m_groundLayer`) or another supported rock segment, it is marked as supported. If an area becomes completely unsupported in mid-air, it suffers catastrophic collapse:
     ```csharp
     hitData.m_damage.m_damage = m_health;
     hitData.m_toolTier = 100;
     hitData.m_hitType = HitData.HitType.Structural;
     DamageArea(i, hitData);
     ```

2. **2.5D Terrain Heightmap Limits (`Heightmap.cs` / `TerrainOp.cs`)**:
   - Valheim's terrain is modeled as a heightmap elevation grid $Y = f(X, Z)$.
   - Striking the ground with a pickaxe invokes a terrain modification that pulls vertex heights downward. Because the engine cannot model multiple $Y$ coordinates for the same $(X, Z)$ coordinate, **true horizontal tunneling, underground adits, or hollow caverns into mountain faces are structurally impossible** within the terrain mesh.

3. **Ore Detection & Hidden Veins (`Beacon.cs`)**:
   - Subterranean Silver veins and buried muddy scrap piles are detected using the Wishbone accessory (`Beacon`), which emits radial audio-visual ping pulses that accelerate in frequency as proximity to the hidden ore node increases.

4. **Metal Teleportation Ban (`ItemDrop.ItemData.m_shared.m_teleportable`)**:
   - Raw ores and refined metal bars possess `m_teleportable = false`. Attempting to step through a portal while carrying unrefined ores prevents transit (`$msg_cantteleport`).

### Technical Limitations
- **The "Floating Ore" Support Paradox**: When players excavate beneath a copper deposit to trigger a structural collapse, large chunks of ore frequently remain floating in mid-air. This occurs because `UpdateSupport()` evaluates bounding box colliders (`OverlapBoxNonAlloc`) using an arbitrary $3$-iteration limit (`m_supportIterations = 3`), where microscopic overlaps with invisible underground terrain mesh vertices fool the algorithm into marking the floating rock as "grounded".
- **The 30-Minute Trenching Slog**: Because copper veins extend deep underground in a dome shape, players must spend over half their mining time excavating thousands of units of dirt with a pickaxe just to expose the bottom edges of the rock, burning through pickaxe durability on worthless soil.
- **Strict 2.5D Surface Digging**: Players cannot construct true underground mines or shafts; every mining operation is forced into an open-pit strip mine that leaves massive, unsightly scars across the landscape.
- **Binary Ore Transport Friction**: While intended to incentivize nautical trade, the non-teleportable rule creates an extreme polarity: players either spend hours slowly steering a heavily laden boat across explored waters, or install crude mod overrides that instantly allow all ores through portals, eliminating logistical gameplay entirely.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Veinmine** | [WiseHorror / TempFixed](https://thunderstore.io/c/valheim/p/TempFixed/Veinmine_Updated/) | One-hit mass vein destruction | Holding a modifier key (Alt) mines the entire ore vein in a single strike, consuming proportional durability. | Solves excavation tedium; however, instant one-click deletion completely eliminates the physical tactile mining fantasy. |
| **ValheimVeinMining** | [Robgob](https://thunderstore.io/c/valheim/p/Robgob/ValheimVeinMining/) | Scaled vein mining with skill scaling | Breaks entire ore deposits with one blow; radius scales with Pickaxes skill level. | Arcade-style bulk destruction; bypasses structural integrity and support collapse mechanics. |
| **VeinMining** | [BranchOfYore](https://thunderstore.io/c/valheim/p/BranchOfYore/VeinMining/) | Cooperative networked vein mining | Adds shared mining progress bars, multiplayer synchronization, and support for Ashlands Grausten/Black Marble. | Refined multiplayer implementation, but maintains instant multi-block popping rather than realistic excavation tools. |
| **UnrestrictedPortals** | [xAfflicted](https://thunderstore.io/c/valheim/p/xAfflicted/UnrestrictedPortals/) | Removes metal portal transit restrictions | Allows taking raw ores, metals, and dragon eggs through standard portals. | Completely removes the maritime trade and cart logistics pillar of the game. |
| **MineRockExplode** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/MineRockExplode/) | Fixes floating rock support calculations | Forces all unsupported floating mine rock pieces to instantly collapse when severed from ground. | Surgical bugfix for vanilla support loops, but does not add geological prospecting or mining infrastructure. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Instant one-strike vein destruction to bypass excavation grind (*Veinmine*, *VeinMining*).
- Allowing metal transport through portals (*UnrestrictedPortals*).
- Fixing floating rock calculation stalls (*MineRockExplode*).

### Open Architectural White Space
- **Diegetic Explosive Mining & Mining Powder**:
  - Introducing sulfur, charcoal, and saltpeter mining charges: drilling a blast hole into heavy copper or iron veins, lighting a slow fuse, and detonating a directional blast that shatters all adjacent rock hit areas in a cloud of dust.
- **Geological Prospecting & Core Sampling**:
  - Introducing a Prospector's Geologist Hammer: tapping exposed surface boulders reveals veins beneath the surface within a $20$m radius (displaying faint mineral streaks in the dirt), eliminating blind digging.
- **Surgical Support Graph Fix for Instant Vein Collapse**:
  - Overhauling `MineRock5.UpdateSupport` to perform a rigorous Flood-Fill Breadth-First Search (BFS) directly to the terrain vertex mesh: the instant the last ground-touching anchor segment is severed, all remaining 50 hit areas immediately cascade into a simultaneous kinetic collapse.
- **Graduated Portal Weight Degradation (Instead of Binary Ban)**:
  - Allowing metals through upgraded portals (e.g., using `XpandedPortal` / `VikingLib`) at a proportional Eitr or stamina cost, or requiring an intermediate refining step (smelting into ingots or stamping into trade coins) before teleportation is permitted.
- **Mining Carts, Winches & Pulley Systems**:
  - Deployable wooden mine tracks and hand-cranked cable winches to hoist heavy ore carts up steep quarry slopes, replacing awkward player jumping and stamina starvation.
