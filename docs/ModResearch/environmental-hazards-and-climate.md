# Research Dossier: Environmental Hazards, Weather & Microclimates

## 1. System Overview
Environmental hazards in *Valheim* govern survival exposure outside fortified shelters. The system models dynamic weather patterns, precipitation, darkness, ambient biome cold, high-altitude freezing, indoor smoke accumulation, and biome-specific cataclysms. Unlike hardcore survival titles (*The Long Dark*, *Green Hell*) that emphasize survival by continuous metabolic attrition, vanilla Valheim enforces environmental survival primarily through stamina/health regeneration penalties and tick-damage debuffs designed to encourage preparation rather than panic.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Environmental state is evaluated across `EnvMan.cs`, `Player.cs` (`UpdateEnvStatusEffects`, `UpdateCover`), `Cover.cs`, `Smoke.cs`, and individual status effects (`SE_Cold`, `SE_Wet`, `SE_Frost`):
1. **Weather & Environment Transitions (`EnvMan`)**:
   - `EnvMan.m_environments`: Registered weather profiles (Clear, Rain, Thunderstorm, Snow, Ashrain, Mist) per biome.
   - Interpolates global skybox, fog density, light color, and wind direction over transition intervals.
2. **Exposure & Shelter Calculation (`Cover` & `Player.InShelter`)**:
   - Evaluated via `Cover.GetCoverForPoint`, executing spherical raycasts outward from the player character center point against world piece colliders.
   - **Shelter Threshold**: `Player.InShelter()` strictly requires **`m_coverPercentage >= 0.8f` ($80\%$) AND `m_underRoof == true`**. Failing either condition classifies the player as unsheltered.
3. **Binary Environmental Status Effects**:
   - **Wet (`SE_Wet`)**: Applied instantly when contacting water or standing in un-sheltered rain. Reduces stamina regen by $-15\%$ and health regen by $-33\%$.
   - **Cold (`SE_Cold`)**: Triggers during nighttime or inside cold biomes (Black Forest night, Mountain, Swamp). Reduces health regen by $-50\%$ and stamina regen by $-25\%$.
   - **Freezing (`SE_Frost` / `SE_Freezing`)**: Triggers at Mountain altitudes or in Deep North without frost resistance or active fire. Inflicts continuous ticking damage and negates health regeneration.
4. **Smoke & Choking (`Smoke`, `SmokeSpawner`)**:
   - Fireplaces emit physical `Smoke` GameObjects equipped with a `Rigidbody` and spherical collision volume.
   - **Porous Surface Traps**: Vanilla smoke collides with all structural pieces indiscriminately. Porous meshes such as iron grates (`iron_floor`, `iron_grate`) or wooden crossbeams possess solid collision boxes, trapping smoke beneath them rather than allowing it to pass through freely.
   - If smoke pools down to player head height inside unventilated ceilings, the player receives the `Smoked` debuff, suffering periodic choking damage.

### Technical Limitations & Observed Behaviors
- **Binary On/Off State Thresholds**: Environmental exposure operates as digital booleans (`IsCold`, `IsFreezing`, `IsWet`) rather than continuous thermodynamic gradients. Stepping one meter across a Mountain biome boundary instantly activates freezing damage.
- **Instant Thermal Equalization**: Armor frost resistance is a binary immunity flag (`m_resistances.m_frost = Resist`); players experience no gradual heat loss or hypothermia progression.
- **Global Flat Sea Level**: Valheim's ocean is rendered and simulated on a single, uniform global plane (`WaterVolume`). Localized water elevation differences (such as mountain lakes, cascading streams, flash floods, or storm surges) cannot exist natively without conflicting with the global water level.
- **Punishing Disasters vs Player Agency**: When weather events introduce destructive or incapacitating elements, player agency collapses into binary choices: either wait indoors idle or immediately leave the area.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architectural Quality & Practical Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**VikingClimate**](../../VikingSurvival/README.md) | *Local / Project* | Thermodynamic Conduction Engine | Continuous body warmth ($T_{\text{body}}$), 16-point Poisson microclimate blending, diurnal sun curves, wind chill, gear insulation registry, and 8-tier hypothermia/hyperthermia status progression. High mechanical fidelity; non-punitive. |
| [**Seasonality**](https://thunderstore.io/c/valheim/p/RustyMods/Seasonality/) | *RustyMods* | Visual & Environmental Seasons | Focuses on atmospheric variety, seasonal color palettes, falling autumn leaves, and daylight progression rather than punishing survival debuffs. Highly immersive, stable. |
| [**Seasons**](https://thunderstore.io/c/valheim/p/shudnal/Seasons/) | *shudnal* | Seasonal Climate Overhaul | Complete four-season cycle altering biome temperatures, plant growth, water freezing into walkable ice sheets, and visual textures. Technically ambitious, highly mature. |
| [**YoureCold**](https://thunderstore.io/c/valheim/p/EchoesOfBunglas/YoureCold/) | *EchoesOfBunglas* | Stepped Body-Temperature Meter | Part of *Scavengers Survival Series*. Tracks a body warmth gauge influenced by swimming, wetness, fires, and gear insulation. Functional, though UI can feel intrusive. |
| [**Enigmas Realistic Smoke Rework**](https://thunderstore.io/c/valheim/p/Enigma_Prime/Enigmas_Realistic_Smoke_Rework/) | *Enigma_Prime* | Aerodynamic Smoke Dispersion | Tweaks smoke buoyancy and wind reaction. Struggles with porous meshes (iron grates) without explicit collider ignore filters. |
| [**WetAndCold**](https://thunderstore.io/c/valheim/p/Marlthon/WetAndCold/) | *Marlthon* | Sensory Immersion Cues | Adds condensation breath emitters, shivering animations, and rain drops on camera. Aesthetic-only; zero gameplay friction. |
| [**WildWeather**](https://thunderstore.io/c/valheim/p/SirJose/WildWeather/) | *SirJose* | Synchronized Weather Events | Forces severe lowland blizzards and localized ground lightning. Scripted and intrusive; lowland freezing clashes with biome identity. |
| [**NaturalDisasters**](https://thunderstore.io/c/valheim/p/FLmOds/NaturalDisasters/) | *FLmOds* | Scripted Cataclysms | Injects earthquakes, tsunamis, tornadoes, and meteor showers. Arcadey and disruptive to Valheim's grounded tone; unpreventable base destruction creates player grief. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Continuous Thermodynamic Conduction** `[Covered by VikingClimate]`: Replacing binary freezing with continuous core body temperature ($T_{\text{body}}$) adhering to Newton's law of cooling against ambient temperatures.
- **Spatial Microclimate Blending** `[Covered by VikingClimate]`: 16-point Poisson-disc ambient temperature sampling around the player, smoothing out abrupt temperature cliffs at biome borders, diurnal solar heat, and altitude lapse rates.
- **Atmospheric & Aesthetic Seasonality** `[Covered by Seasonality / Seasons]`: Introducing non-punitive weather diversity, varied light curves, autumn mists, and visual seasonal cycles that enrich the world without obstructing player activity.
- **Hypothermia Sensory Immersion** `[Covered by WetAndCold / VikingClimate]`: Cold breath condensation particles, shivering animations, and screen frost vignettes.

---

### Technical Reality Check: The Diminishing Returns of Climate Overhauls

A critical evaluation of the remaining conceptual design space reveals steep diminishing returns or fundamental architectural barriers:

#### 1. The Global Sea Level Barrier (Hydrology & Storm Surges)
- *Concept*: Dynamic ocean storm surges, tidal inundation of coastal docks, flash flooding, or downhill river flow.
- *Technical Bottleneck*: Valheim's ocean plane is a single, globally flat entity rendered at a fixed vertical coordinate. Simulating local water level changes requires either overriding the global water height (which floods the entire world simultaneously) or injecting fake local water trigger colliders that do not interact with ship physics or buoyant objects. The concept is deeply entwined with voxel engine and world-generation rewrites, and current community attempts remain fragile.

#### 2. The Penalty Trap (Devastating Storms & Extreme Hazards)
- *Concept*: Whiteout blizzards, hyperthermic heatwaves, or destructive natural disasters (lightning strikes, tornadoes).
- *Game Design Failure*: Devastating weather removes player agency. If a blizzard or heatwave makes traveling impossible, the player's only recourse is to sit indoors idling or portal away until the event passes. This introduces downtime that detracts from core exploration and building loops rather than creating engaging gameplay challenges.

#### 3. Over-Engineered Architecture (Lofts & Convective Airflows)
- *Concept*: Simulating warm air rising into second-story lofts, masonry heat retention (thermal mass batteries), and chimney suction drafts.
- *Diminishing Returns*: In actual gameplay, players spend minimal time standing still inside their bedchambers observing ambient thermometers. *VikingClimate* already captures the essential survival fantasy—being warm and sheltered near a crackling hearth with realistic wind/wetness penalties. Further thermodynamic micro-simulation consumes CPU budget for virtually imperceptible immersion gains.

#### 4. Micro-Management Chores (Drying Racks & Environmental Footwear)
- *Concept*: Dedicated furniture for drying clothes or swapping boots for specific terrain (snowshoes, crampons).
- *Inventory Friction*: Adding situational footwear or clothing maintenance adds inventory clutter without meaningful strategic decisions, running counter to Valheim's streamlined equipment philosophy.

---

### The Viable Open White Space: Subtle Atmospheric Storytelling

Rather than escalating survival punishment or building complex fluid simulations, the most effective remaining space in environmental design is **non-punitive atmospheric richness and contrast**:

- **Gentle Weather Contrast**: Expanding calm, picturesque weather profiles (e.g. golden morning mists, warm sun showers, clear starry nights with heightened aurora borealis) that reward exploration and contrast with harsh storms.
- **Sensory Audio Ambience**: Deepening the soundscape during mild weather (gentle breeze through forest leaves, distant thunder rumbles that do not strike player structures, muffled rain patter against wooden roofs while sheltered).
- **Porous Piece Smoke Penetration**: A targeted, lightweight physics patch that tags iron grates (`iron_grate`, `iron_floor`) to ignore collision with `Smoke` particles, allowing authentic, functional chimney flue grates without smoke pooling beneath them.
