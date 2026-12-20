# Valheim Research Dossier: Ashlands Boiling Seas, Thermal Lava & Flametal Geophysics

## 1. System Overview
The Ashlands biome represents the harsh volcanic climax of Valheim's world progression. To reflect an environment bathed in subterranean magma and volcanic fallout, the engine introduces extreme thermodynamic environmental hazards: the **Boiling Sea** (a scalding maritime zone that destroys non-reinforced ships), **Liquid Lava Fields** (`Heightmap.GetLava`), and unstable **Flametal Ore Spires** that sink into magma pools when excavated. Managed across `Character.UpdateLava`, `WearNTear.UpdateWear`, `Heightmap.cs`, and `Ship.cs`, these mechanics impose intense temporal and environmental pressure on exploration.

However, the underlying technical execution relies on rigid binary gates: ships from earlier biomes (Karves, Longships) are immediately vaporized by boiling ocean water with zero counterplay (no cooling ice enchantments or heat shielding), Flametal spires sink permanently into magma voids (preventing salvage or mechanical stabilization), and walking on lava fields is governed by an unforgiving binary threshold that limits tactical traversal.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Ashlands thermal mechanics are partitioned across three primary classes:

1. **`Ship.cs` & The Boiling Sea**:
   - Ships entering Ashlands waters sample their biome via `Heightmap.Biome.AshLands`.
   - The engine checks the boolean flag `m_ashlandsReady`:
     - Earlier vessels (Raft, Karve, Longship) have `m_ashlandsReady = false`.
     - In Ashlands waters, `m_ashlandsDmgTimer` ticks continuous heavy thermal damage directly to the vessel's `WearNTear` component, swiftly destroying unshielded hulls in seconds.
     - Only the newly crafted **Drakkar** (`m_ashlandsReady = true`), built from ceramic plates and shield cores, can survive the scalding surf.

2. **`Character.UpdateLava(float dt)` (Thermal Lava Proximity)**:
   - When inside the Ashlands world radius (`WorldGenerator.IsAshlands`), the engine queries ground lava intensity:
     $$\text{LavaProximity} = \min\left(1.0, \, \text{SmoothStep}\left(0.1, 1.0, \, \text{Heightmap.GetLava}(\vec{x}_{\text{ground}})\right)\right)$$
   - Evaluates vertical proximity above the magma plane:
     $$\text{LavaHeightFactor} = \frac{m_{\text{lavaAirDamageHeight}} - (\vec{x}_{\text{pos}}.y - \vec{x}_{\text{ground}}.y)}{m_{\text{lavaAirDamageHeight}}}$$
   - Accumulates character heat level:
     $$\Delta \text{Heat} = \text{LavaProximity} \times dt \times m_{\text{heatBuildupBase}} \times \text{LavaHeightFactor} \times (1 - \text{HeatResist})$$
   - Exceeding the damage threshold rapidly incinerates player health unless standing on basalt bomb platforms or possessing complete fire immunity (`m_tolerateFire`).

3. **Flametal Ore Spires & Dynamic Sinking (`Destructible.cs` / `FloatingTerrain`)**:
   - Flametal pillars in magma lakes spawn as floating geological structures (`FloatingTerrain`).
   - When struck with a pickaxe, the entity triggers a sinking sequence: the pillar begins a irreversible descent into the lava, forcing players to mine as much ore as possible within a 60–90 second panic window before the node vanishes forever into the molten crust.

### Technical Limitations
- **Binary Naval Gatekeeping**: Longships with fully upgraded iron hulls cannot survive Ashlands waters even for a few seconds. The lack of modular hull upgrades (e.g., retrofitting ceramic tiles or ice-infused keel plates onto existing longships) makes the player's veteran fleet obsolete.
- **Permanent Node Loss via Sinking**: Once a Flametal spire sinks into the lava, it is gone permanently. There is no thermodynamic mechanism to cool the magma, anchor the spire with grappling winches, or dredge submerged nodes using naval cranes.
- **Sterile Lava Surface Physics**: Lava acts as an invisible damage raycast layer rather than a physical viscous fluid. Items dropped into lava instantly burn into ash, and players cannot float or paddle on cooled crusts without throwing consumable Basalt Bombs.
- **Zero Geothermal Energy Extraction**: Despite the infinite volcanic heat of the Ashlands, players cannot tap thermal vents or magma flows to power automated smelters or district steam heating.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **AshlandsTweaks** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/AshlandsTweaks/) | Configurable ash and water damage scalars | Allows tuning or disabling boiling water and ash rain damage on pieces and characters. | Scalar editor; removes environmental difficulty entirely rather than adding counter-mechanics. |
| **AntiAshDamage** | [cjayride](https://thunderstore.io/c/valheim/p/cjayride/AntiAshDamage/) | Piece and ship damage protection | Prevents boiling water from dissolving boats and structures in Ashlands. | Quality-of-life override; bypasses the Drakkar shipbuilding progression loop. |
| **BoatAdditions** | [blacks7ar](https://thunderstore.io/c/valheim/p/blacks7ar/BoatAdditions/) | Custom Ashlands-ready ship variants | Introduces multiple custom vessels with `m_ashlandsReady = true` flags enabled. | Asset additions; does not implement dynamic water cooling or hull retrofitting. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Disabling boiling water damage on vanilla ships (*AntiAshDamage*, *AshlandsTweaks*).
- Introducing alternative custom ships with Ashlands water protection (*BoatAdditions*).

### Open Architectural White Space
- **Cryomantic Water Cooling & Ice Staves (`VikingWeapons` / `VikingLib`)**:
  - Channelling Frost Magic (Staff of Frost) into boiling ocean waters: spraying freezing eitr into the bow wake creates a temporary cooled water corridor that shields standard Longships from boiling damage for $30$ seconds.
- **Thermodynamic Basalt Freezing & Spire Anchoring**:
  - Using ice arrows, frost bombs, or water buckets on sinking Flametal spires: cooling the magma at the pillar's base halts the sink countdown timer, allowing methodical mining for prepared miners.
- **Drakkar Hull Retrofitting Kits**:
  - Crafting Ceramic Hull Plating and Ashen Keel Shields at the artisan table: allowing players to retrofit their existing Longships into Ashlands-capable vessels without abandoning their beloved fleet.
- **Geothermal Forge & Magma Power**:
  - Constructing Geothermal Smelters directly adjacent to active lava pools: harnesses subterranean heat to smelt Flametal with zero charcoal consumption.
- **Basalt Roadways & Magma Bridges**:
  - Pouring water onto flowing lava streams using iron buckets to freeze permanent solid basalt bridges across lava lakes, transforming treacherous volcanic terrain into safe cart highways.
