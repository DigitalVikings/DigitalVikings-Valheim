# Research Dossier: Hydrology, Water Elevation & Fluid Simulation

## 1. System Overview
Hydrology in *Valheim* governs surface water bodies, maritime oceans, rivers, and liquid buoyancy interactions (including tar pits). Rather than simulating true volumetric fluid dynamics or multi-elevation drainage basins, vanilla Valheim operates on a single, globally flat ocean plane upon which visual wave displacements are calculated.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Water rendering, collision, and buoyancy are implemented across `WaterVolume.cs`, `Floating.cs`, `Heightmap.cs`, and `LiquidType`:
1. **The Global Water Plane**:
   - The world ocean rests on a single uniform elevation baseline ($Y_{\text{water}} \approx 30.0\,\text{meters}$).
   - `WaterVolume` components are attached to terrain zone sectors (matching the $64 \times 64\,\text{m}$ grid of `ZoneSystem`).
   - Each `WaterVolume` contains a `MeshRenderer` for the water surface and a trigger collider that fires `OnTriggerEnter` when rigidbodies enter the liquid volume.
2. **Trochoidal Wave Simulation (`WaterVolume.CalcWave`)**:
   - Waves do not alter the underlying water elevation baseline; they are evaluated mathematically in real time based on global wind vectors (`s_globalWind1`, `s_globalWind2`), time, and wind intensity:
     $$Y_{\text{surface}} = Y_{\text{base}} + \sum_{i} \text{Wave}_i(\vec{x}, t, \vec{v}_{\text{wind}})$$
   - Both the GPU vertex shader and CPU buoyancy queries evaluate this same trochoidal sine summation globally across all liquid volumes.
3. **Buoyancy Mechanics (`Floating.cs`)**:
   - `Floating.CustomFixedUpdate` checks whether `HaveLiquidLevel()` is true.
   - Computes float depth: $\Delta h = Y_{\text{surface}} - Y_{\text{body}}$.
   - Applies vertical damping and upward buoyant force:
     $$\vec{F}_{\text{buoyancy}} = \text{Clamp01}\left(\frac{|\Delta h|}{d_{\text{force}}}\right) \times F_{\text{max}} \times m_{\text{body}} \times \hat{y}$$
4. **Tar Pits as Independent Liquid Volumes**:
   - Vanilla supports discrete liquid types via the `LiquidType` enum (`Water`, `Tar`). Tar pits instantiate localized, self-contained `WaterVolume` instances configured with `LiquidType.Tar`, high drag coefficients, and negative vertical offsets.

### Technical Limitations & Observed Behaviors
- **Absence of Multi-Elevation Water**: Because the ocean is a single flat plane, natural bodies of water cannot exist at higher elevations. Mountain tarns, elevated lakes, and highland springs are physically impossible in the unmodded engine.
- **Trough Rivers (Ditches at Sea Level)**: All vanilla rivers are not flowing streams, but rather sea-level sea channels carved completely through landmasses down to $Y = 30$. They do not flow downhill, have no current or gradient, and cannot originate from inland mountain sources.
- **The Gelatin Cube / Pickaxe Breach Failure**: In localized liquid prefabs (such as vanilla tar pits or modded lake boxes), water exists as a rigid, static geometric volume. Excavating a trench into the side of an elevated water body does not cause water to pour out or drain down the slope; the liquid remains suspended in mid-air along its original bounding box.
- **Uniform Wave Penetration**: Because `CalcWave` evaluates globally, 3-meter ocean storm swells artificially manifest inside tiny creeks, mountain puddles, and sheltered harbors, clipping through docks and riverbanks.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Tarn**](https://thunderstore.io/c/valheim/p/BetterWorlds/BetterWorlds/) *(integrated in BetterWorlds)* | *Raven Iron, NomadicWar, Wubarrk* | Discrete Basin Water Volumes | Places localized `WaterVolume` prefabs with custom surface heights into pre-carved heightmap basins during world gen. Allows elevated lakes and waterfalls, but uses rigid static water meshes that do not dynamically drain when excavated. Prefab injection + world gen integration. |
| [**BuildWater**](https://thunderstore.io/c/valheim/p/AGA7ON/BuildWater/) | *AGA7ON* | Buildable Water Pieces | Allows players to manually place water blocks/tiles with trigger colliders at arbitrary heights. Functional for custom ponds, but static and non-fluid. Piece extension. |
| [**Riverheim**](https://thunderstore.io/c/valheim/p/Riverheim_Dev/Riverheim/) | *Riverheim_Dev / Gurebu* | Procedural River Network Generation | Carves realistic, winding river networks and contiguous continental landmasses into the heightfield. Still bounded to vanilla sea-level elevation ($Y=30$). Algorithmic overhaul of `WorldGenerator`. |
| [**Undertow**](https://valheim.hexium.gg/mods/RavenIronStudios/Undertow) | *RavenIronStudios* | Directional Oceanic Currents | Injects 2D velocity vectors into ocean sectors that apply lateral drift forces to vessels and swimmers. Does not alter water elevation or fluid dynamics. Code-only patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Static Elevated Basins** `[Covered by Tarn / BetterWorlds]`: Pre-placed mountain lakes and waterfalls using discrete localized `WaterVolume` trigger boxes.
- **Hydrological River Carving** `[Covered by Riverheim]`: Sinuous, branching river beds routed realistically across continental terrain down to sea level.
- **Directional Current Drift** `[Covered by Undertow]`: Applying vector forces to rigidbodies inside open water zones.

---

### Open Technical White Space: The Pragmatic 2.5D Hydrology Engine

Rather than attempting an un-performant Navier-Stokes full 3D fluid simulation or relying on brittle static gelatin cubes, a performant and grounded hydrology engine can be achieved through **three pragmatic architectural pillars**:

```
                 WATER-CONNECTED CELLULAR SMOOTHING
                 
   Basin Cell A (W_A = 50m)      Sill / Lip B (T_B = 45m)      Downslope C (T_C = 30m)
            │                               │                             │
            ▼                               ▼                             ▼
   ┌──────────────────┐           ┌──────────────────┐           ┌──────────────────┐
   │ ~~~~~~~~~~~~~~~~ │           │                  │           │                  │
   │ Water H = 50m    │ ──FLOW──► │ Water crosses    │ ──FLOW──► │ Water descends   │
   │                  │           │ sill (50m > 45m) │           │ to ocean/lake    │
   ├──────────────────┤           ├──────────────────┤           ├──────────────────┤
   │ Terrain T_A = 35m│           │ Terrain T_B = 45m│           │ Terrain T_C = 30m│
   └──────────────────┘           └──────────────────┘           └──────────────────┘
            │                               ▲
            ▼                               │
   [ Water drains in A ] ────────► [ Once W_A <= T_B (45m) ]
                                   CONNECTION SEVERED!
                                   Smoothing halts automatically;
                                   Lake stabilizes at lip level.
```

#### 1. Sparse Dual-Layer Heightfield (`WaterHeightmap`)
Instead of allocating memory across every world sector, the engine exploits ocean uniformity:
* **The Sparse Sector Default**: Over $60\%$ of the world is standard ocean. Sectors with purely sea-level ocean maintain `WaterHeightmap = null` and evaluate the default constant $Y = 30.0$.
* **Inland Sector Allocation**: Only sectors that intersect elevated terrain basins, mountain tarns, or rivers allocate a local $64 \times 64$ float array `WaterHeightmap`.
* **Depth & Clamping**: Liquid depth is evaluated as $\Delta h = Y_{\text{water}} - Y_{\text{ground}}$. Where $\Delta h \le 0$, water is culled.

#### 2. Water-Connected Cellular Smoothing (Decentralized Drainage)
Rather than a complex global rim search or heavy partial differential equations, drainage and stabilization operate via **local water-connected neighbor smoothing**:
* **The Inter-Cell Sill Threshold**:
  For any two adjacent grid cells $i$ and $j$, the terrain barrier between them is defined by the sill height:
  $$S_{ij} = \max(T_i, T_j)$$
* **The Water-Connected Condition**:
  Two adjacent cells are considered **water-connected** if and only if liquid is high enough to cross the sill:
  $$\max(W_i, W_j) > S_{ij}$$
* **Automatic Drainage Cutoff**:
  1. When a player digs a trench into a basin rim with a pickaxe, the sill height drops ($S_{ij} \to S_{ij}^{\text{new}}$).
  2. Because $W_i > S_{ij}^{\text{new}}$, the water-connected condition is met, and smoothing/flux propagates water across the sill down the trench.
  3. As water drains out of the basin, the basin water level $W_i$ drops.
  4. The moment $W_i$ falls to the new lip elevation ($W_i \le S_{ij}^{\text{new}}$), **the water connection is automatically severed**.
  5. Neighbor smoothing across the boundary halts instantly. Internal smoothing within the basin continues until the entire lake stabilizes at a flat equilibrium equal to the new trench lip height.
* **Key Advantage**: Completely decentralized. No global polygon perimeter tracing, no complex basin loop detection, and zero fragile state machines. Each cell only queries its 4 direct orthogonal neighbors.

#### 3. Strict Wave Isolation (Cutting Complexity)
By decoupling wave simulation between the ocean and inland waters:
* **Ocean Only ($Y = 30$)**: Retains full dynamic trochoidal storm waves (`WaterVolume.CalcWave`), preserving naval combat and sailing challenges.
* **Lakes & Tarns**: Completely **flat water meshes** with subtle micro-ripple normal maps (mirroring tranquil alpine lakes). Zero CPU wave math is evaluated for buoyancy or physics.
* **Rivers**: **Sloped static meshes** where the normal map scrolls UVs along the downhill gradient:
  $$\vec{v}_{\text{flow}} = -\nabla Y_{\text{water}} = -\left(\frac{\partial Y_{\text{water}}}{\partial x}, \frac{\partial Y_{\text{water}}}{\partial z}\right)$$
  Producing realistic rushing water currents down river channels without requiring complex fluid particle simulations.
