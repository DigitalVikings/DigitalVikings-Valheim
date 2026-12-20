# Valheim Research Dossier: Farming, Cultivation, Crops & Agricultural Ecology

## 1. System Overview
Agrarian cultivation in Valheim serves as the primary pipeline for sustaining late-game food production, potion brewing, and beast husbandry. Managed through `Plant.cs`, `Pickable.cs`, and `TerrainOp.cs`, the farming cycle involves clearing ground with a Hoe, tilling soil into cultivated earth with a Cultivator, planting individual crop seeds (Carrots, Turnips, Onions, Barley, Flax, Jotun Puffs, Magecap), and waiting for real-time growth timers to elapse.

While the agricultural loop provides a rewarding cadence of homestead management, the underlying implementation is notoriously tedious and mechanically shallow: planting and harvesting large fields requires hundreds of individual point-and-click interactions, spacing checks enforce strict mathematical clearance radii that punish slight placement misalignment with crop death, and the ecosystem completely lacks ecological depth—featuring zero soil nutrient depletion, organic fertilization (manure, compost), irrigation physics, weed encroachment, or crop rotation.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Agricultural mechanics are governed across three systems:

1. **`Plant.cs` (Growth Lifecycle & Spatial Checks)**:
   - **SlowUpdate Polling**: Plants inherit from `SlowUpdate` and poll health state once every $10$ seconds (`SUpdate`).
   - **Growth Time Interpolation**: Seeds calculate maturation duration deterministically from their stable entity seed (`m_seed`):
     $$\text{GrowTime} = \text{Lerp}(m_{\text{growTime}}, m_{\text{growTimeMax}}, \text{Random}(\text{seed}))$$
     Typically ranging between $4{,}000$ and $5{,}000$ seconds (approx. 1 hour).
   - **Spatial Clearance Spheres**: To grow into `Status.Healthy`, `HaveGrowSpace()` executes `Physics.OverlapSphereNonAlloc` within `m_growRadius` (typically $1.0$m) using `m_spaceMask`. If any solid piece, rock, or adjacent plant overlaps this sphere, the crop transitions to `Status.NoSpace` and its growth timer halts completely.
   - **Roof Raycasts**: `HaveRoof()` fires a vertical raycast $100$m upward against solid colliders; hitting any obstacle marks the plant as `Status.NoSun`.
   - **Maturation & Replacement**: Upon timer completion, `Grow()` instantiates the harvestable prefab from `m_grownPrefabs` (which attaches a `Pickable` component) and destroys the `Plant` GameObject.

2. **`TerrainOp.cs` & Cultivated Earth**:
   - The Cultivator modifies the terrain vertex splatmap, setting the surface paint to cultivated soil. Crops check `m_needCultivatedGround` against the local heightmap paint byte.

3. **`Pickable.cs` (Harvesting)**:
   - When interacted with via $E$, `Pickable.Interact` ejects $1$ to $3$ vegetable/grain units and destroys the plant mesh.

### Technical Limitations
- **Severe Input Repetitive Strain (Click-Fest)**: Cultivating a field sufficient to feed a dedicated server clan requires planting 150 to 300 crops per harvest. In vanilla, every single seed requires an individual mouse click, and every harvest requires an individual press of $E$.
- **Binary Spatial Penalties**: Placing a seed $0.95$m from an adjacent turnip instead of the required $1.0$m causes the plant to turn into an unhealthy, permanently stunted grey seedling (`Status.NoSpace`), leading to high placement anxiety without in-game visual snapping aids.
- **Sterile Soil & Lack of Ecological Feedback**: Crops can be planted continuously on the exact same patch of dirt for thousands of in-game days without soil exhaustion. There are no soil fertility values, compost bins, animal manure fertilization, or crop rotation bonuses.
- **Absence of Dedicated Harvesting Implements**: Valheim lacks historical harvesting tools such as scythes or sickles; players harvest wheat and flax either by plucking stalks one by one or by swinging iron sledgehammers and atgeirs to trigger blunt AoE piece-destruction.
- **Zero Agrarian Settlement Automation**: Tamed settlement thralls and companions cannot till, plant, or harvest fields, forcing players to perform repetitive manual field labor.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **PlantEasily** | [Advize](https://thunderstore.io/c/valheim/p/Advize/PlantEasily/) | Grid-snapped mass planting & harvest | Enables row/column grid planting with configurable spacing, bulk harvesting, and auto-replanting. | Pure user-interface and placement automation; does not add soil ecology, tools, or crop dynamics. |
| **MassFarming** | [Xeio / k942](https://thunderstore.io/c/valheim/p/k942/MassFarming/) | Hotkey area-of-effect planting & harvesting | Holding Shift plants a 5x5 grid and vacuums all mature pickables in a configurable radius. | Treats farming as an arcade bulk-vacuum; eliminates physical interaction and immersion. |
| **Groundwork** | [sighsorry](https://thunderstore.io/c/valheim/p/sighsorry/Groundwork/) | Placement previews & Farming skill | Adds visual holographic planting previews, expanded tool ranges, and a dedicated Farming skill. | Focuses on tool utility and placement ergonomics rather than soil degradation or agricultural tools. |
| **Ultimate Farming** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/UltimateFarming/) | Massive 100x100 bulk grid cultivation | Industrial-scale cultivation with extreme speed tweaks and biome-restriction overrides. | Completely breaks biome progression balance by permitting Plains barley in the Meadows. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Solving manual click fatigue through grid snapping and bulk area planting (*PlantEasily*, *MassFarming*).
- Radius-based bulk harvesting of mature pickables (*MassFarming*, *PlantEasily*).
- Visual holographic placement guides (*Groundwork*).

### Open Architectural White Space
- **Diegetic Agricultural Tools (Scythes & Ox-Drawn Plows)**:
  - Introducing a dedicated two-handed iron **Scythe** (`VikingWeapons`): executing a wide horizontal sweep instantly harvests all mature grain/vegetable crops in a $3$m arc without damaging immature plants or requiring menu hacks.
  - Tamed Lox / Ox plowing harnesses: hitching a lox to an iron plow to till wide $4$m swathes of cultivated soil in continuous paths.
- **Soil Fertility & Organic Composting**:
  - Introducing soil fertility metrics into `TerrainOp`: repeatedly growing the same crop monoculture depletes soil nutrients, reducing yield by $50\%$.
  - Building compost bins and spreading animal manure from tamed boars/lox to restore soil fertility and accelerate growth cycles by $+25\%$.
- **Irrigation Channels & Coastal Flood Weirs**:
  - Digging shallow water trenches adjacent to fields to keep crops irrigated: well-watered fields resist drought and frost snaps, granting bonus yields.
- **Autonomous Settlement Farmers (`VikingAI`)**:
  - Assigning settlement thralls or companions to agrarian work roles: NPCs autonomously retrieve seeds from farm chests, till empty soil patches, water crops, and deposit harvested bounties into root cellars.
- **Avian Pests & Scarecrow Totems**:
  - Flocks of gulls and crows landing in untended barley fields to peck at seeds; crafting carved wooden scarecrows or Odin ward poles to frighten birds away.
