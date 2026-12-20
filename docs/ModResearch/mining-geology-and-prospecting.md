# Research Dossier: Mining, Geology & Prospecting

## 1. System Overview
Mining in *Valheim* serves as the fundamental industrial gateway separating primitive survival eras (Wood/Stone) from metallurgical progression tiers (Bronze $\rightarrow$ Iron $\rightarrow$ Silver $\rightarrow$ Black Metal $\rightarrow$ Flametal). The mechanic governs world ore vein extraction, mineral drop economics, pickaxe tool degradation, and subterranean prospecting. 

Unlike voxel-based sandbox games (*Minecraft*) where mining involves breaking uniform $1 \times 1\,\text{m}$ cubic blocks, *Valheim* simulates mining through discrete multi-collider geological mesh clusters (`MineRock5.cs`), destructible single-mesh boulders (`MineRock.cs`, `Destructible.cs`), and terrain displacement deltas (`TerrainComp.cs`). This hybrid approach creates unique physical behaviors, such as structural support collapse, but introduces persistent mechanical and computational bottlenecks during large-scale excavations.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Mining and prospecting operate across `MineRock5.cs`, `Destructible.cs`, `Beacon.cs`, `SE_Finder.cs`, and `Pickaxe` item profiles:

1. **Multi-Chunk HitArea Clustering (`MineRock5.cs`)**:
   - Complex geological formations (Copper deposits in the Black Forest, Giant Muddy Scrap Piles in the Mistlands) are instantiated as `MineRock5` composite GameObjects containing dozens of child colliders (typically 60–120 individual hit areas).
   - Each hit area is tracked as an internal struct:
     ```csharp
     private class HitArea {
         public Collider m_collider;
         public MeshRenderer m_meshRenderer;
         public float m_health;
         public BoundData m_bound;
         public bool m_supported;
     }
     ```
   - All hit areas share a combined dynamic mesh (`CombineInstance`) generated via `UpdateMesh()`. When a chunk is destroyed, its mesh geometry is stripped, and drops are spawned via `ItemDrop.OnCreateNew(drop, hitPoint)`.

2. **Structural Support & Cluster Collapse (`MineRock5.CheckSupport`)**:
   - `MineRock5` implements an iterative physics support loop (`UpdateSupport()`):
     - Every 10 seconds, it iterates through active chunks and checks for overlap with terrain or supporting colliders:
       $$num = \text{Physics.OverlapBoxNonAlloc}(\vec{P} + \text{bound.pos}, \text{bound.size}, \text{colliders}, \text{bound.rot}, \text{rayMask})$$
     - It runs up to 3 support propagation iterations. If a chunk has no connection to the ground layer (`LayerMask.NameToLayer("terrain")`) or to another supported chunk, it is marked `m_supported = false`.
   - In `CheckSupport()`, unsupported chunks suffer structural collapse damage, cascading until all floating chunks shatter simultaneously:
     $$\text{hitData.m\_hitType} = \text{HitData.HitType.Structural}$$

3. **Tool Tier Gates & Hardness Clamping**:
   - Every deposit defines a minimum tool tier (`m_minToolTier`):
     - Antler Pickaxe: Tier 0 (can mine Stone, Copper, Tin).
     - Bronze Pickaxe: Tier 1 (can mine Iron in Sunken Crypts).
     - Iron Pickaxe: Tier 2 (can mine Silver in Mountains).
     - Black Metal Pickaxe: Tier 3 (can mine Petrified Bone in Mistlands).
   - If `hit.m_toolTier < m_minToolTier`, damage is zeroed out, and a localized warning string is displayed (`$msg_tooltooweak`). There is no partial damage, chipping, or progressive wear.

4. **Prospecting & Proximity Pinging (`Beacon.cs` & `SE_Finder.cs`)**:
   - Buried mineral veins (Silver veins, Muddy scrap mounds) instantiate a `Beacon` component with a detection radius (typically $m\_\text{range} = 20\,\text{m}$).
   - The Wishbone status effect (`SE_Finder`) polls `Beacon.FindClosestBeaconInRange` every 1.0 second.
   - Pings emit sound and visual wave particles at an interval inversely proportional to distance:
     $$\Delta t_{\text{ping}} = \text{Lerp}(m\_\text{closeFrequency},\; m\_\text{distantFrequency},\; \text{Clamp01}(D / m\_\text{range}))$$
     where $m\_\text{closeFrequency} = 1.0\,\text{s}$ and $m\_\text{distantFrequency} = 5.0\,\text{s}$.

---

### Technical Limitations & Observed Behaviors

1. **The Floating Copper Chunk Failure**:
   - While `MineRock5` theoretically supports explosive collapse when a vein is completely undermined, the algorithm requires *zero* collider overlaps with terrain.
   - Because Valheim's terrain modification is clamped to $\pm 8\,\text{m}$ from the natural baseline, the bottom-most chunks of large copper veins frequently clip below the maximum dig limit. As a result, floating chunks remain suspended in mid-air because an inaccessible chunk 8 meters down is still touching terrain. Players are forced to excavate massive circular craters to trigger collapse.

2. **Mesh Regeneration & CPU Micro-Stutter**:
   - Each time a single chunk breaks, `MineRock5.UpdateMesh()` re-combines all remaining active child colliders via `CombineInstance` on the main Unity thread. In deposits with 100+ chunks, repeated pickaxe strikes cause recurring 5–15 ms main thread frame spikes.

3. **Absence of Geological Strata & Directional Fracturing**:
   - Mineral deposits spawn randomly as static prefab stamps without geological context. Striking a vein at its structural weak point deals the exact same damage as striking a thick central mass. There is no directional shearing, cleaving, or chisel mechanics.

4. **Wishbone Blindness (Lack of Elevation Telemetry)**:
   - `SE_Finder` evaluates 2D horizontal distance:
     $$D = \text{Utils.DistanceXZ}(\vec{P}_{\text{player}}, \vec{P}_{\text{beacon}})$$
   - It provides no vertical depth indicator. A player on a sheer mountain cliff cannot distinguish between a silver vein 5 meters directly below their feet and one located 20 meters down at the base of the precipice.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Veinmine**](https://thunderstore.io/c/valheim/p/WiseHorror/Veinmine/) | *WiseHorror* | Recursive Vein Mining | Automatically cascades pickaxe strikes across all contiguous chunks when holding a key (default `Left Alt`), scaling stamina and pickaxe durability proportionally. Code-only Harmony patch. |
| [**VeinMining**](https://thunderstore.io/c/valheim/p/BranchOfYore/VeinMining/) | *BranchOfYore* | Multi-Deposit Vein Breaker | Supports breaking entire stone and metal deposits (including Black Marble and Grausten) with shared progress indicators and cooperative mining. Code-only patch + Jötunn dependency. |
| [**ValheimVeinMining**](https://thunderstore.io/c/valheim/p/Robgob/ValheimVeinMining/) | *Robgob* | Instant Cluster Cleaving | Destroys complete ore veins or fellable trees in a single powered strike. Code-only patch with prefab name filtering. |
| [**MiningProgression**](https://thunderstore.io/c/valheim/p/BranchOfYore/MiningProgression/) | *BranchOfYore* | Dedicated Mining Skill | Adds a custom Mining skill that increases mining damage, scales ore yields, and reduces tool durability loss. Code-only skill extension. |
| [**Lookout**](https://thunderstore.io/c/valheim/p/dsoltyka/Lookout/) | *dsoltyka* | Prospecting & World Scanning | Scans loaded sector data to reveal and pin subterranean ore veins, crypts, and breakables directly on the map. Code-only utility patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Batch Cluster Cleaving** `[Covered by Veinmine / VeinMining]`: Eliminating the manual multi-hour crater excavation of copper deposits by auto-propagating pickaxe damage.
- **Skill Progression & Yield Scaling** `[Covered by MiningProgression / VikingLib]`: Linking mining frequency to a progression channel that rewards skilled miners with extra yield and lower stamina drain.
- **Minimap Prospecting Overlays** `[Covered by Lookout]`: Highlighting subterranean ore locations on the large map.

---

### Open Technical White Space (Unaddressed)

#### 1. Directional Shear Fracturing & Chisel Mechanics (`VikingGeology`)
- *Concept*: Replacing tedious pickaxe attrition with physics-driven shear fracturing.
- *Mechanism*:
  - Track impact angle and strike vector relative to the deposit's surface normal.
  - Striking along natural geological fault lines (defined by local mesh vertex normals) applies a $2.5\text{x}$ damage multiplier.
  - Hitting a fracture line 3 consecutive times shears off the entire flanking slab rather than chipping away individual small hit areas, rewarding observant players with rapid extraction.

#### 2. Subterranean Mine Props & Structural Cave-Ins (`VikingIntegrity` Bridge)
- *Concept*: Introducing authentic mining risk where excavating deeply under stone roofs without placing wooden mine props (`mine_beam`, `mine_strut`) causes progressive structural strain creaks and catastrophic falling rock collapses.
- *Mechanism*:
  - Connect with `VikingClimate` and `VikingAI`:
    - Deep shafts accumulate toxic carbon monoxide or smoke if torch fires are placed without ventilation.
    - Sound of mining strikes propagates through stone strata to attract subterranean horrors (Cave Trolls, Broodlings).

#### 3. 3D Elevation-Aware Geological Prospecting
- *Concept*: Enhancing the Wishbone / `SE_Finder` with vertical pitch audio feedback and depth triangulation.
- *Implementation*:
  - Modulate the pitch of `m_pingEffectNear` based on $\Delta Y = Y_{\text{beacon}} - Y_{\text{player}}$:
    - High-frequency chime: Ore is within 2 meters below the surface.
    - Low-frequency subterranean drone: Ore is deeply buried ($>8\,\text{m}$ down), signaling that excavation requires a trenching approach.
