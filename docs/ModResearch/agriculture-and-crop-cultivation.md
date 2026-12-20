# Research Dossier: Agriculture & Crop Cultivation

## 1. System Overview
Agriculture in *Valheim* provides renewable sources of base vegetables, fiber, and domesticated animal feed across different biome progression tiers. The system governs seed planting, physical space validation, environmental suitability, and deterministic growth timelines.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Crop mechanics are implemented primarily in `Plant.cs` alongside `Pickable.cs` and `Cultivator` actions (`Player.UpdatePlacement`):
1. **Growth Cycle**:
   - `Plant.m_growTime` defines the base growth duration in game seconds (typically 4000–5000s, ~1.5–2 in-game days), randomized by `Plant.m_growTimeMax`.
   - On expiration of the timer (evaluated periodically in `Plant.UpdateHealth`), the plant destroys itself and instantiates its mature prefab (`Plant.m_grownPrefab`), usually a `Pickable` component.
2. **Environmental & Spatial Validation**:
   - `Plant.HaveRoof()`: Performs vertical raycasts to ensure open sky exposure (blocked by roof pieces).
   - `Plant.HaveGrowSpace()`: Evaluates spherical overlap collisions (`Physics.OverlapSphere`) against `Plant.m_growRadius` (typically 0.8–1.5m). Any overlapping plant or obstruction flags the plant as unhealthy, halting growth.
   - `Plant.m_biome`: Bitmask restricting which biomes allow the crop to grow:
     - **Meadows**: Supports Carrots, Turnips, Onions, and basic trees.
     - **Black Forest**: Natural habitat for wild Carrot flowers; supports cultivated Carrots, Turnips, and Onions.
     - **Swamp**: Natural habitat for wild Turnip flowers; supports cultivated Turnips.
     - **Plains**: Exclusive habitat required for Barley and Flax cultivation; also supports Carrots, Turnips, and Onions.
     - **Mistlands**: Exclusive habitat required for Magecap and Jotun Puffs.
     - **Ashlands**: Exclusive habitat required for Fiddlehead and Vineberry.

### Technical Limitations & Observed Behaviors
- **Gridless Collision Clumping**: Manual placement without snapping leads to spatial overlap penalties, forcing conservative spacing and tedious manual grid eyeballing.
- **Strict Biome Hardcoding**: High-tier crops (Barley, Flax, Mistlands flora) wilt instantly outside their native biomes without microclimate or soil enrichment alternatives.
- **Discrete Growth State**: Growth lacks visual progression stages; crops switch instantaneously from seedling prefab to fully harvestable prefab upon timer completion.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**PlantEverything**](https://thunderstore.io/c/valheim/p/Advize/PlantEverything/) | *Advize* | Crop & Flora Unlocking | Adds missing flora/berry/tree seeds and configurable biome restriction bypasses. Code + Config patch. |
| [**FarmGrid**](https://thunderstore.io/c/valheim/p/NexusFarms/FarmGrid/) | *NexusFarms* | Placement Snapping | Generates dynamic visual grid nodes matching exact plant collision radiuses during placement. Code-only patch. |
| [**MassFarming**](https://thunderstore.io/c/valheim/p/k942/MassFarming/) | *k942* | Batch Planting & Harvest | Allows grid planting (e.g., 3x3 / 5x5) and radial area harvest with a single interaction. Code-only patch. |
| [**CropReplication**](https://thunderstore.io/c/valheim/p/TastyChickenLegs/CropReplication/) | *TastyChickenLegs* | Automatic Seed Yield | Configures harvested crops to automatically drop replant seeds directly. Code-only patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Virtual Planting Grids** `[Covered by FarmGrid]`: Visual snapping nodes that enforce minimum `m_growRadius` intervals, eliminating wasted area and overlap failure.
- **Batch Planting & Harvesting** `[Covered by MassFarming]`: Multi-seed area planting and radial harvest sweeps to reduce repetitive physical interactions.
- **Wild Flora Domestication** `[Covered by PlantEverything]`: Enabling berry bushes, mushrooms, and thistle cultivation via cultivator recipes.

### Open Technical White Space (Unaddressed)
- **Active Soil & Hydration Mechanics**: Replacing static binary growth timers with dynamic soil quality, moisture levels (rainfall vs. manual watering), and compost/fertilizer enrichment.
- **Microclimate Enclosures & Greenhouses**: Allowing high-tier crops (e.g., Barley, Mistlands fungi) to grow outside their native biomes if sheltered inside climate-controlled structures (e.g. heated glass greenhouses or insulated rooms).
- **Multi-Stage Visual Growth**: Introducing interpolated scaling or intermediate seedling meshes during `Plant.m_growTime` progression rather than a single sudden prefab swap.
- **Perennial Berry & Vine Harvesting**: Transforming berry bushes and vineberries into perennial crops that persist across harvests rather than requiring complete uprooting and replanting.
- **Automated Settlement Farm Work**: Enabling `VikingAI` companion villagers to tend crops, manage composters, and collect harvest into root cellars.

---

## 5. Architectural Blueprint: `VikingCultivation`

A high-performance, systemic agricultural overhaul for Valheim requires no external 3D modeling assets, executing entirely through vanilla asset transmutation, mathematical growth kinetics, and deep cross-library integration with `VikingClimate` and `VikingAI`.

```
                    VIKINGCULTIVATION SYSTEM ARCHITECTURE
                    
     [ VikingClimate ]                               [ VikingAI ]
    Dwelling Thermal Graph                      Affordance & Work Pipeline
   (Temp >= 16C & Roofed)                      (Farmer Role & Seed Hauling)
            │                                               │
            ▼                                               ▼
┌───────────────────────┐                       ┌───────────────────────┐
│ Greenhouse Micro-     │                       │ Smart Farm Work       │
│ climate Transmutation │                       │ Affordances           │
└───────────┬───────────┘                       └───────────┬───────────┘
            │                                               │
            ▼                                               ▼
┌───────────────────────────────────────────────────────────────────────┐
│                     PLANT PHYSIOLOGY ENGINE                           │
│                                                                       │
│   R_growth = R_base × M_soil × M_moisture × M_thermal × M_spacing     │
│                                                                       │
│   • Multi-stage transform scaling: S(t) = Lerp(0.25, 1.0, progress)   │
│   • Perennial harvesting: Plants yield fruit without uprooting       │
│   • Continuous soil fertility: NPK depletion & compost restoration   │
└───────────────────────────────────────────────────────────────────────┘
```

### Pillar 1: Dynamic Soil Fertility & Moisture Kinetics
Vanilla plants operate on a flat `Plant.m_growTime` timer that ticks down uniformly regardless of soil conditions. `VikingCultivation` establishes a continuous growth rate equation evaluated at 0.2 Hz:

$$R_{\text{growth}} = R_{\text{base}} \times M_{\text{soil}} \times M_{\text{moisture}} \times M_{\text{thermal}} \times M_{\text{spacing}}$$

1. **Moisture Multiplier ($M_{\text{moisture}}$)**:
   - Soil moisture accumulates during rain and storm weather events ($+0.05/\text{min}$) or manual watering via water buckets/can pieces.
   - Moisture decays during clear sun ($ -0.02/\text{min}$).
   - Optimal moisture band $[0.40, 0.85]$ yields $M_{\text{moisture}} = 1.25\text{x}$.
   - Severe drought ($<0.15$) halts growth ($M_{\text{moisture}} = 0.10\text{x}$); flooding ($>0.95$ in non-swamp flora) causes root rot warnings.
2. **Soil Fertility Multiplier ($M_{\text{soil}}$)**:
   - Every harvest depletes soil nutrients ($ -0.15$ per harvest within 1.5m radius).
   - Unfertilized, depleted soil falls to $M_{\text{soil}} = 0.50\text{x}$.
   - Applying compost (decayed food, bones, ash, muck) restores fertility up to $1.50\text{x}$ growth velocity.
3. **Spacing Factor ($M_{\text{spacing}}$)**:
   - Replaces vanilla's binary death penalty (`Plant.HaveGrowSpace() == false` $\to$ instant kill/unhealthy halt) with an asymptotic density curve:
     $$M_{\text{spacing}} = \max\left(0.10, 1.0 - 0.40 \times \left(\frac{N_{\text{neighbors}}}{N_{\text{max}}}\right)^2\right)$$
   - Tightly packed crops still grow, but yield fewer harvest items and mature substantially slower, rewarding spacious rows without unforgiving binary destruction.

---

### Pillar 2: Greenhouse Thermodynamics & Biome Transmutation
In vanilla, high-tier crops (Barley, Flax in Plains; Magecap in Mistlands; Fiddlehead in Ashlands) are strictly bound to their native biomes via `Plant.m_biome`.

By integrating with `VikingClimate`'s `ThermalGraphManager`:
1. **Dwelling Enclosure Validation**:
   - `ThermalGraphManager.Instance.IsPlayerSheltered` and `PieceThermalNode.UnderRoof` detect enclosed agricultural structures.
2. **Thermal Requirement**:
   - If ambient structure temperature is maintained at $T_{\text{structure}} \ge 18.0^\circ\text{C}$ (via nearby hearths, stone ovens, or radiator pipes):
   - The cold penalty for Plains and Ashlands crops in the Meadows or Mountain biomes is fully suppressed.
3. **Skylight & Illumination Transmutation**:
   - Vanilla `Plant.HaveRoof()` checks vertical raycasts against all colliders.
   - `VikingCultivation` patches `Plant.HaveRoof`: if the overhead roof piece is a glass window piece (`piece_glasswindow`, `crystal_floor`, or darkwood lattice), or if an active Dvergr lantern / Surtling lamp is positioned within 3.5m, the plant receives required photosynthesis while enjoying full convective thermal shelter.
   - Result: Players can construct functional, beautiful botanical greenhouses in freezing Mountain peaks or foggy Meadows.

---

### Pillar 3: Zero-Asset Visual Interpolation & Perennial Agriculture
1. **Continuous Visual Growth Scaling**:
   - Vanilla plants remain small static sapling meshes until the instant of maturation, popping abruptly into fully grown pickables.
   - `VikingCultivation` intercepts `Plant.Update`:
     $$\vec{S}(t) = \vec{S}_{\text{mature}} \times \left(0.25 + 0.75 \times \sqrt{\frac{t_{\text{elapsed}}}{t_{\text{total}}}}\right)$$
   - The plant visually flourishes and expands smoothly over in-game days.
2. **Perennial Harvesting (Berry Bushes & Vineberries)**:
   - Vanilla berry bushes destroy themselves or require wild discovery.
   - Perennial plants transition to a `PostHarvestDormant` state:
     - Retains physical plant structure and armature.
     - Spawns fruit visual nodes every 3 in-game days without destroying the root plant.
     - Harvesting is performed with a simple [E] interaction, leaving the bush intact for next season.

---

### Pillar 4: Settlement Farm Work & Companion Affordances (`VikingAI`)
1. **`FarmPlotAffordance`**:
   - Registered with `AffordanceRegistry` in `VikingAI`.
   - Tags cultivated ground patches, compost bins, and crop rows as interactive work nodes.
2. **The Farmer NPC Role (`NpcRoleFlags.Laborer`)**:
   - Companion NPCs or Wayfarers assigned to agriculture:
     1. Identify seed storage containers in the settlement.
     2. Path to tilled soil plots with available space.
     3. Plant seasonal crops according to designated crop markers.
     4. Collect mature pickables and deposit vegetables into granary or kitchen chests.
     5. Haul kitchen scraps and spoiled food to compost bins.

---

## 6. Implementation Traps & Engine Invariants

1. **The `Plant.UpdateHealth` Frame-Drop Trap**:
   - In vanilla, `Plant.UpdateHealth` runs every few seconds per plant, each executing `Physics.OverlapSphere` across the world.
   - In farms with 500+ crops, simultaneous spherical physics queries cause 15–30 ms frame spikes.
   - *Rule*: Never call `Physics.OverlapSphere` in per-plant updates. Register active crops in a spatial partition grid (`SpatialCropGrid`) or stagger updates uniformly across frame ticks using `(GetInstanceID() + Time.frameCount) % 60 == 0`.
2. **ZDO Serialization Bounds on Soil Nutrients**:
   - Storing floating-point fertility for every soil point across massive bases bloats ZNet traffic.
   - *Rule*: Quantize soil moisture and NPK into a single 16-bit integer packed in the plant's own ZDO (`zdo.Set("VC_Soil", packedShort)`), avoiding custom network entities.
3. **Perennial Pickable Desynchronization**:
   - Resetting `Pickable.m_picked` directly without updating `ZDOVars.s_picked` causes client/server desynchronization where the host sees fruit but clients see bare branches.
   - *Rule*: Always invoke `Pickable.SetPicked(false)` through standard RPCs or modify `zdo.Set(ZDOVars.s_picked, false)` followed by `zdo.Set(ZDOVars.s_pickedTime, 0L)`.
