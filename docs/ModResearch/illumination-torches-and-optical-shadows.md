# Illumination, Torches, Shadows & Optical Stealth in Valheim

## 1. System Overview

Lighting and optical illumination in *Valheim* define atmospheric mood, nocturnal visibility, and base habitation aesthetics (`LightLod.cs`, `Fireplace.cs`). The game leverages a variety of light-emitting building pieces: standing wood torches, iron sconces, green/blue dvergr lanterns, standing fire braziers, hearths, wall sconces, and personal illumination items (e.g., the equippable hand-held wooden Torch and the *Dvergr Circlet* headlamp).

Beyond lighting dark interiors, illumination couples directly into survival and stealth mechanics: unlit domestic living spaces lose comfort at night, pitch darkness in crypts and caves blinds players to pit hazards, and the stealth system (`Player.UpdateStealth`) continuously samples ambient light values to calculate player visibility factors against creature detection cones.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Lighting and shadow optimization are managed by the following components:
- **`LightLod.cs`**: The performance controller attached to dynamic light sources:
  - Manages a global registry of active point lights (`HashSet<LightLod> m_lights`).
  - Implements distance-based Level-of-Detail (LOD) via `UpdateLoop()`:
    - Point light range is clamped by `m_lightDistance = 40f`. Beyond 40 meters, light range fades to 0.0 and disables the Unity `Light` component.
    - Real-time shadows are clamped by `m_shadowDistance = 20f`. Beyond 20 meters, soft shadows are disabled (`LightShadows.None`) to save fill-rate performance.
  - Sorts lights by Euclidean camera distance: `m_sortedLights.Sort(...)` and enforces global caps (`m_lightLimit`, `m_shadowLimit`).
- **`Fireplace.cs`**:
  - Manages fuel depletion on torches and braziers: burns resin, coal, or wood at a constant rate (`m_secPerFuel = 1000f` seconds per fuel unit), extinguishing the flame and light component when fuel reaches zero.
- **`Player.UpdateStealth(float dt)`**:
  - Samples the local illumination level at the player's position, modifying `m_stealthFactor` (0.0 = completely hidden in pitch dark, 1.0 = fully exposed in bright sunlight).
- **`DvergrCirclet`**:
  - Attached headlamp casting a forward cone spotlight (`Spot` light type) with a fixed warm-yellow color and narrow beam angle.

### Technical Limitations & Observed Behaviors
1. **The 50-Torch GPU Draw-Call Bottleneck**:
   - In player-built settlements, each torch and sconce contains an active point light. Because Unity's forward rendering pipeline calculates separate pixel shading passes per dynamic light affecting a mesh, placing 40–80 torches in a great hall causes catastrophic GPU draw-call spikes and frame drops.
2. **Punitive Manual Refueling Chore**:
   - Torches hold only 4–6 units of resin. In a large homestead with 60 perimeter torches and sconces, refueling requires running around the base every few hours clicking on dozens of individual fixtures, turning base maintenance into tedious busywork.
3. **Severe Shadow Stepping & Light LOD Pop-In**:
   - The 20-meter shadow cutoff (`m_shadowDistance`) causes jarring shadow pop-in as players sprint through halls, with room shadows suddenly snapping into existence.
4. **Lack of Occlusion-Based Optical Stealth**:
   - Creature sensory perception (`BaseAI.CanSeeTarget`) tests line-of-sight and ambient brightness scalar, but does not calculate dynamic shadow volumes. Standing in the deep pitch-black shadow cast behind a massive wooden pillar still registers as illuminated if the ambient room light is high.
5. **Rigid Amber Tint & Lack of Spectral Variety**:
   - Most vanilla light sources share identical warm orange/yellow point light spectrums. Outside late-game Dvergr lanterns, players cannot dye torch flames, customize lantern glass colors, or build colored beacon signals.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[LightTweaks](https://thunderstore.io/c/valheim/p/coemt/LightTweaks/)** | *coemt* | Granular control over intensity, range, and flickering of placed lights, allowing wood placement and shadow toggles to boost FPS. | Harmony patch intercepting `LightLod` and `Fireplace` parameters. |
| **[BetterLighting](https://thunderstore.io/c/valheim/p/Iteravio/BetterLighting/)** | *Iteravio* | Doubles range and brightness of placed torches, lanterns, and candles, smoothing out distracting flame flicker. | Prefab modifier expanding `Light.range` on building pieces. |
| **[ImprovedDvergerCirclet](https://thunderstore.io/c/valheim/p/RandyKnapp/ImprovedDvergerCirclet/)** | *RandyKnapp* | Overhauls the Dvergr headlamp with clean white light spectrum, adjustable beam angles, and expanded radiance pools. | Custom item script overriding light properties. |
| **[FlashLight](https://thunderstore.io/c/valheim/p/valheimsquad/FlashLight/)** | *valheimsquad* | Craftable directional torch with adjustable lumens, wide flood beams, and toggleable contact shadows. | Custom equippable utility item. |
| **[ValheimVisuals](https://thunderstore.io/c/valheim/p/AFK/ValheimVisuals/)** | *AFK* | Advanced graphical overhaul adding screen-space indirect lighting, contact shadows, and particle illumination. | Shader and post-processing pipeline injection. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Torch Intensity & Range Doubling**: Solved by *BetterLighting*, reducing the need to spam torches.
- **FPS Shadow Optimization**: Addressed by *LightTweaks*, allowing players to suppress costly dynamic shadow passes.
- **Dvergr Circlet Color/Beam Customization**: Solved by *RandyKnapp/ImprovedDvergerCirclet*.

### Open Technical White Space (Unaddressed)

1. **Lightweight Clustered Lighting / Baked Luminescence (`VikingIllumination`)**:
   - *Current State*: Every single torch executes an independent Unity point light.
   - *White Space*: Clustered base lighting:
     - Merge multiple adjacent torches within 5 meters into a single consolidated virtual point light with averaged intensity, cutting GPU draw passes by up to $70\%$ in large halls while preserving visual flame particles.

2. **Automated Ward-Fueled Illumination Networks (`VikingWards` Integration)**:
   - *Current State*: Every torch requires manual resin refueling.
   - *White Space*: Ward-powered eternal lamps:
     - Torches placed inside an active Ward radius draw power directly from the Ward's magical core or central fuel hopper, never extinguishing as long as the Ward stands.

3. **Volumetric Shadow Occlusion for Stealth (`VikingAI` Sensory Integration)**:
   - *Current State*: Stealth checks only ambient light level at player coordinates.
   - *White Space*: Cast shadow stealth checks:
     - If the player stands inside the penumbra/umbra cast by a solid building piece or large boulder, apply an optical stealth multiplier ($M_{\text{shadow}} = 0.2\text{x}$), allowing rogues to hide behind pillars in brightly lit halls.

4. **Alchemical Pyrotechnic Color Infusions**:
   - *Current State*: Fireplaces have static flame colors.
   - *White Space*: Reagent flame tinting:
     - Tossing mineral dusts into campfires or braziers permanently tints the flame: Copper turns flames emerald green, Sulfur turns flames violet, Salt turns flames bright white, and Guck turns flames sickly teal.
     - Creates distinct architectural moods and customizable maritime lighthouse signals.
