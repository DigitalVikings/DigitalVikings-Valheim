# Meteorology, Weather Patterns & Dynamic Wind in Valheim

## 1. System Overview

Atmospheric conditions and environmental weather in *Valheim* establish low-poly Norse wilderness immersion and dictate outdoor exploration safety via the Environment Manager (`EnvMan.cs`). Weather fluctuates through distinct states: clear sunlit mornings, dense radiation fogs, coastal drizzles, howling mountain blizzards, and violent oceanic thunderstorms accompanied by heavy ocean swells and forked lightning.

Beyond visual aesthetics, weather directly couples into player survivability and physical locomotion: rain and swimming inflict the `Wet` debuff (halving health regen and reducing stamina regen by $-15\%$), blizzards inflict `Freezing` without warm fur insulation, high-gale storm waves threaten to capsize or submerge oceanic longships, and wind direction governs ship propulsion angles via square sail mechanics.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Meteorological simulation is governed by the following components:
- **`EnvMan.cs`**: The master weather controller:
  - Manages weather setups (`List<EnvSetup> m_environments`):
    - Controls fog density, sun/ambient light colors, skybox clouds, rain particle emissions, and lightning flash effects.
    - Transitions between weather setups via linear interpolation over configurable fade durations (`m_transitionDuration = 10f`).
  - Wind Simulation (`UpdateWind(long timeSec, float dt)`):
    - Synthesizes global wind direction and intensity using 4 layered 1D octaves over world time:
      ```csharp
      AddWindOctave(timeSec, 1, ref angle, ref intensity);
      AddWindOctave(timeSec, 2, ref angle, ref intensity);
      AddWindOctave(timeSec, 4, ref angle, ref intensity);
      AddWindOctave(timeSec, 8, ref angle, ref intensity);
      ```
    - Clamps wind intensity between `m_windMin` and `m_windMax` of the active `EnvSetup`.
    - Handles special overrides: edge of the world forces outward gale wind; local ships under Moder's Forsaken power lock wind forward.
- **`WaterVolume.cs` & `Ocean.cs`**:
  - Calculates dynamic ocean waves by scaling vertex displacement heights directly by `EnvMan.instance.GetWindIntensity()`.
- **`Tree.cs` & `Windmill.cs`**:
  - Sample `EnvMan.instance.GetWindForce()` to calculate vertex sway shaders on foliage and rotational torque on mechanical windmill blades.

### Technical Limitations & Observed Behaviors
1. **Global Wind Uniformity (Zero Spatial Variation)**:
   - Wind direction and intensity are calculated as a single global 2D vector $\vec{v}_{\text{wind}}$ shared across the entire 20-kilometer world map.
   - Every player, ship, foliage shader, windmill, and smoke puff on the server experiences the exact same wind at any given second. There are no regional trade winds, no mountain lee-side wind shadows, no coastal thermal sea breezes, and no localized hurricane eyes.
2. **Deterministic Weather Gating (The "Permanent Swamp Rain" Monotony)**:
   - Weather is picked from rigid biome-specific candidate lists. Biomes like the Swamp have only one default environment (`SwampRain`), subjecting players to $100\%$ permanent rain and eternal Wet status without meteorological variety.
3. **Vacuum Projectile Dynamics**:
   - Despite high-velocity hurricane winds tossing 50-ton longships across oceanic waves, arrow projectiles (`Projectile.cs`) ignore wind entirely, maintaining laser-straight trajectories through 40-knot crosswinds.
4. **Lack of Frontal Movement & Doppler Radar**:
   - Storms do not form as spatial volumetric fronts that roll across islands; rather, the entire biome abruptly cross-fades into storm settings globally. Players cannot look across the sea and see a localized storm cell approaching an island before it arrives.
5. **No Wind-Chill Thermodynamic Coupling**:
   - Wind intensity does not alter thermal heat loss. Standing exposed on an ocean beach during a 40-knot freezing blizzard drains body heat at the exact same rate as standing in dead calm air.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[ElementalStorms](https://thunderstore.io/c/valheim/p/Ruijven/ElementalStorms/)** | *Ruijven* | Boss-progression tied elemental storm events featuring 2x wind speeds, wind shear effects, structural damage to exposed builds, and Gale Exposure debuffs. | Custom weather event system patching `EnvMan` and `WearNTear`. |
| **[TheFloods](https://thunderstore.io/c/valheim/p/EchoesOfBunglas/TheFloods/)** | *EchoesOfBunglas* | Massive environmental overhaul adding daily ocean tides, storm surges, flash floods, droughts, forked ground lightning, and earthquakes. | Low-level heightmap and water volume displacement manipulation. |
| **[WildWeather](https://thunderstore.io/c/valheim/p/SirJose/WildWeather/)** | *SirJose* | Rare severe weather phenomena including meadow blizzards, multi-biome thunderstorms, and ground lightning strikes with visual telegraphs. | Event injector expanding `EnvMan.m_environments`. |
| **[NjordWeatherService](https://thunderstore.io/c/valheim/p/EZB/NjordWeatherService/)** | *EZB* | In-game meteorological forecasting tool for navigators displaying multi-day weather outlooks and wind vectors per biome. | Predictive UI widget sampling deterministic `EnvMan` octave seeds. |
| **[WorldControl](https://thunderstore.io/c/valheim/p/DezzyCode/WorldControl/)** | *DezzyCode* | Admin command suite allowing manual override of wind direction, wind intensity, rain damage, and weather types. | Code-only console control patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Severe Weather Events & Ground Lightning**: Solved by *WildWeather* and *ElementalStorms*.
- **Tides & Storm Surge Flooding**: Addressed by *TheFloods*, adding dynamic water height modulation.
- **Predictive Weather Forecast UI**: Solved by *NjordWeatherService*, enabling strategic voyage planning.

### Open Technical White Space (Unaddressed)

1. **Spatialized 2D Perlin Wind Fields (`VikingClimate` Integration)**:
   - *Current State*: Single global wind vector shared across the entire world.
   - *White Space*: Coordinate-dependent vector field $\vec{W}(x, z, t)$:
     $$\vec{W}(x, z, t) = \vec{W}_{\text{macro}}(t) + \vec{\nabla} \text{Perlin}\left(\frac{x}{L}, \frac{z}{L}, \omega t\right)$$
     - Sailors encounter localized wind currents: navigating through a narrow fjord channel channels accelerated venturi winds; sailing in the lee of a massive mountain peak provides a calm wind shadow shelter.

2. **Wind-Driven Ballistic Deflection**:
   - *Current State*: Arrows and thrown spears fly in an atmospheric vacuum.
   - *White Space*: Crosswind aerodynamic drag on projectiles:
     $$\vec{a}_{\text{wind}} = \frac{1}{2} C_d \rho A \|\vec{v}_{\text{wind}} - \vec{v}_{\text{projectile}}\| (\vec{v}_{\text{wind}} - \vec{v}_{\text{projectile}})$$
     Archers shooting during a sea squall or gale must lead targets and compensate for lateral wind drift, heightening the tactical skill ceiling of ranged combat.

3. **Thermodynamic Wind-Chill & Convective Cooling**:
   - *Current State*: Wind speed has zero effect on character temperature.
   - *White Space*: Convective heat loss scaling:
     - High wind intensity amplifies Cold and Freezing severity.
     - Standing in sheltered lee zones behind stone palisades cuts convective cooling, making physical windbreak walls a vital defensive construction during blizzards.

4. **Volumetric Distant Storm Fronts on Horizon**:
   - *Current State*: Weather fades in globally across the current player chunk.
   - *White Space*: Horizon-rendered storm billows:
     - Distant storm cells render as dark, brooding volumetric cloud masses and horizon flashes on the skybox, allowing sailors to spot hurricanes 5 kilometers away and decide whether to circumnavigate or ride the storm.
