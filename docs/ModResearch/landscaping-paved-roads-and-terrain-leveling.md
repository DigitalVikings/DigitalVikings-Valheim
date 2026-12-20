# Valheim Research Dossier: Landscaping, Paved Roads & Terrain Leveling

## 1. System Overview
Terraforming and road construction form the environmental engineering loop of base building in Valheim. Using the wooden Hoe and stone-paving upgrades, players reshape the world's 2.5D heightfield to construct level building foundations, carve earthen defensive moats, and connect distant longhouses with paved stone thoroughfares. The system is governed by `TerrainOp.cs`, `TerrainComp.cs`, `Heightmap.cs`, and `TerrainModifier.PaintType`.

While the terraforming tools provide remarkable architectural freedom, the underlying engine architecture suffers from acute mechanical contradictions: paved stone roads and leveled dirt paths provide **zero gameplay benefits in vanilla Valheim** (walking, sprinting, and hauling carts along paved roads yields identical velocity and stamina consumption to trudging through overgrown swampland), stone roads are bizarrely gated behind immobile workbench/stonecutter radii in the wilderness, and heightmap vertex snapping creates sharp jagged polygonal cliff tears rather than smooth earthen ramps.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Terrain operations are executed through three interconnected systems:

1. **`TerrainOp.cs` (Tool Operation Lifecycle)**:
   - When a Hoe action (Level, Raise, Smooth, Paint) is executed, a transient `TerrainOp` GameObject is instantiated.
   - In `Awake()`, `Heightmap.FindHeightmap(pos, radius, list)` locates affected sector heightmaps.
   - For each heightmap, `item.GetAndCreateTerrainCompiler().ApplyOperation(this)` commits the vertex height modification and splatmap paint delta.
   - The transient `TerrainOp` GameObject is immediately destroyed (`Destroy(gameObject)`).

2. **`TerrainComp.cs` (Modification Deltas & Splatmaps)**:
   - Stores vertex elevation offsets ($\Delta Y$) clamped to a hard maximum of $\pm 8.0$ meters from the original procedural world height.
   - Stores 4-channel terrain splatmap paint types (`TerrainModifier.PaintType`): `Dirt`, `Cultivated`, `Paved`, and `Clean/Reset`.

3. **Locomotion Disconnection (`Player.GetJogSpeedFactor` / `Player.GetRunSpeedFactor`)**:
   - Locomotion speed factors are evaluated strictly via equipped armor and skill multipliers:
     ```csharp
     protected override float GetJogSpeedFactor() {
         return 1f + GetEquipmentMovementModifier();
     }
     protected override float GetRunSpeedFactor() {
         float skill = m_skills.GetSkillFactor(Skills.SkillType.Run);
         return (1f + skill * 0.25f) * (1f + GetEquipmentMovementModifier() * 1.5f);
     }
     ```
   - **Ground paint is never sampled.** Whether a character is sprinting across polished granite roads or knee-deep heather brush, the engine applies identical speed and stamina drain rates.

4. **Cart Physics Interaction (`Vagon.cs`)**:
   - While carts suffer steep rotational friction penalties from ground slope angles and physical debris colliders (sticks, rocks), the surface paint type (`Paved`) confers zero rolling friction reduction or traction bonus.

### Technical Limitations
- **The "Useless Road" Paradox**: Players spend hundreds of hours mining stone and carving extensive highway networks across mountains and plains purely for visual aesthetics. Mechanically, running along a paved road provides zero speed bonus, zero stamina reduction, and zero cart-pulling benefit.
- **Stationary Stonecutter Radius Choke**: In vanilla, painting stone roads with the Hoe requires an active Stonecutter piece nearby. Players paving long-distance highways through the wilderness must carry iron, wood, and workbenches, leapfrogging temporary stonecutters every $20$ meters along the trail.
- **Sharp Polygonal Vertex Tears**: Valheim's terrain resolution is fixed to a discrete grid. Leveling steep mountain hillsides with a hoe causes adjacent vertices to shear vertically, creating unnatural sheer cliff tears rather than realistic sloping embankments.
- **Absence of Road Curbs & Retaining Walls**: The game lacks dedicated roadside pieces (wooden curb logs, stone gutter drains, or retaining timber cribs) to prevent mud erosion onto paved surfaces.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **SpeedyPaths** | [Nextek](https://thunderstore.io/c/valheim/p/Nextek/SpeedyPaths/) | Road and path movement speed multipliers | Detects ground surface beneath player and grants configurable jog/run speed and stamina buffs on roads and floors. | Focuses on player character movement; does not modify cart rolling resistance or path wear. |
| **Useful Paths** | [Menthus](https://thunderstore.io/c/valheim/p/Menthus/Useful_Paths/) | Movement & stamina scaling on paths | Scales walk, jog, and sprint speeds across dirt paths, paved roads, and building materials. | Script-only stat hook; lacks road degradation, visual wear, or cart physics integration. |
| **PavedRoadAnywhere** | [Daishi11](https://thunderstore.io/c/valheim/p/Daishi11/PavedRoadAnywhere/) | Removes stonecutter requirement for paving | Allows painting stone roads anywhere in the wilderness using stone directly from inventory. | Excellent ergonomics fix, but does not address road mechanics or physics. |
| **PavedRoadNoLevel** | [DeathWizsh](https://thunderstore.io/c/valheim/p/DeathWizsh/PavedRoadNoLevel/) | Decouples stone painting from terrain leveling | Allows applying paved texture onto natural slopes without flattening the ground height. | Prevents terrain destruction, but leaves road functionality strictly cosmetic. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Granting movement speed and stamina bonuses on paths and roads (*SpeedyPaths*, *Useful Paths*).
- Paving roads without requiring leapfrogging stonecutter workbenches (*PavedRoadAnywhere*).
- Surface painting without altering underlying terrain contours (*PavedRoadNoLevel*).

### Open Architectural White Space
- **Diegetic Cart Friction Reduction on Highways**:
  - Patching `Vagon.Update` to sample terrain paint: pulling a $1{,}000$kg cart along a Paved Road reduces effective cart pull mass by $60\%$, transforming overland highways into genuine high-throughput logistical arteries.
- **Desire Paths & Procedural Trail Wear**:
  - Implementing procedural path wear: repeatedly walking, sprinting, or dragging carts over the same natural grass terrain slowly wears down vegetation into worn dirt trails over time, diegetically creating "desire paths" between frequently visited base structures.
- **Smooth Earthen Ramps & Berm Tools**:
  - Adding a secondary Hoe mode ($M_2$) that interpolates height between two target points, creating perfectly smooth, continuous earthen ramps across slopes rather than stepped polygon tears.
- **Wooden Road Curbs & Drainage Ditches**:
  - Snap-point split-log borders and roadside stone ditches that prevent wild grass from encroaching onto paved stone roads during rainy weather.
- **Pack Caravans & Road-Bound NPC Navigation (`VikingAI`)**:
  - NPC traders, cart-pullers, and settlement companions gaining navigation preference (`NavMeshLink` cost reduction) along paved road paths, allowing automated logistics caravans to travel rapidly between settlements.
