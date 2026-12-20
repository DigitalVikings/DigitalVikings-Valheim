# Valheim Research Dossier: Feather Fall, Gliders & Aerodynamic Aerial Descent

## 1. System Overview
Aerial descent and vertical mobility in Valheim are redefined in the Mistlands with the introduction of the **Feather Cape** and its underlying status effect mechanic: **Slow Fall** (`SE_Stats.m_slowFall`). Prior to this item, jumping or falling from high structures or mountains carried brutal quadratic fall damage clamped at $100$ HP (`Character.Damage(DamageText.Falling)`). The Feather Cape completely eliminates fall damage while capping terminal downward velocity to a slow, floating drift ($\approx -2.0$ m/s).

While transformative for navigating the jagged crags of the Mistlands, vanilla Slow Fall is functionally a passive parachute rather than an active flight or aerodynamic gliding system: players cannot pitch or dive forward to gain horizontal speed, wind vectors do not influence gliding trajectory, thermal updrafts from campfires or Ashlands lava vents are completely ignored, and early-to-mid-game explorers possess zero intermediate gliding gear.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Slow fall is computed inside `Character.FixedUpdate` and `SE_Stats.UpdateStatusEffect`:

1. **Terminal Velocity Capping (`m_slowFall`)**:
   - The status effect `SE_Stats` defines `public bool m_slowFall`.
   - When active, `Character.FixedUpdate` intercepts airborne velocity:
     ```csharp
     if (m_seman.HaveStatusEffect(SE_Stats.s_slowFallHash)) {
         if (m_body.linearVelocity.y < -2f) {
             m_body.linearVelocity = new Vector3(m_body.linearVelocity.x, -2f, m_body.linearVelocity.z);
         }
     }
     ```
   - Clamps downward velocity to $-2.0$ m/s while preserving horizontal XZ inertia.

2. **Zero Fall Damage Negation**:
   - In `Character.OnCollisionEnter`, ground impact damage evaluates fall distance:
     ```csharp
     if (m_seman.HaveStatusEffect(SE_Stats.s_slowFallHash)) {
         return; // Completely bypasses fall damage calculation
     }
     ```

3. **Ashlands Fire Vulnerability Penalty**:
   - In the Ashlands update, the Feather Cape received a crippling weakness: `DamageModifier.VeryWeak` ($2.0\times$) to Fire.
   - Using the cape in Ashlands turns stray cinders, lava embers, and Charred arrows into near-instant death hits.

### Technical Limitations
- **Passive Parachute vs Active Aerodynamic Gliding**: The Feather Cape does not simulate wing lift or pitch-to-speed conversion. Angling the camera downward does not initiate a steep high-speed dive, nor does pulling back convert kinetic speed into forward glide reach.
- **Atmospheric Wind Disconnection**: Gliding through a howling mountain storm behaves identically to floating in dead calm; wind vectors (`EnvMan.instance.GetWindDir()`) do not push, drift, or accelerate airborne players.
- **Ignored Thermal Updrafts**: Leaping over roaring bonfire hearths, chimney smoke plumes, or boiling Ashlands lava rivers provides zero thermal lift.
- **Late-Game Gating**: Slow fall is strictly locked behind Mistlands refined Eitr and Yggdrasil sap. Early-game explorers descending from high Mountain peaks have zero primitive wood-and-linen hang gliders or leather parachute bags.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **ValheimGlider** | [Yggdrah](https://thunderstore.io/c/valheim/p/Yggdrah/ValheimGlider/) | Tiered gliders & dive mechanics | Adds craftable gliders across tech tiers (Pelt Gliders to Dragon Wings) with dive pitch controls. | Broad standalone equipment suite; heavily custom asset driven rather than augmenting vanilla feather physics. |
| **Glider-Plus** | [WDIENAT](https://thunderstore.io/c/valheim/p/WDIENAT/GliderPlus/) | Gliding progression skill | Adds a 0–100 Gliding skill that improves turning response and reduces airborne stamina drain. | Skill extension for `ValheimGlider`; requires parent framework. |
| **Glider** | [Angellmod](https://thunderstore.io/c/valheim/p/Angellmod/Glider/) | Craftable wooden kite & launch pads | Adds an early-game wooden kite glider and launch stone pads to catapult players into flight. | Niche launch pad focus; lacks dynamic thermal lift or wind integration. |
| **ConfigurableFeatherCape** | [Betablockr](https://thunderstore.io/c/valheim/p/Betablockr/ConfigurableFeatherCape/) | Configurable feather cape stats | Exposes fall speed, jump boost multipliers, and elemental resistances to configuration. | Scalar config tool; retains flat vanilla parachute physics. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Tiered progression gliders from early game to end game (*ValheimGlider*).
- Pitch-dive and bank controls (*ValheimGlider*).
- Dedicated Gliding skill progression (*Glider-Plus*).

### Open Architectural White Space
- **Aerodynamic Lift & Pitch-Speed Conversion (`VikingLocomotion`)**:
  - Overhauling `Character.InAir` when wearing avian capes: pitching downward accelerates forward horizontal velocity up to $25$ m/s; pulling up converts airspeed into altitude glide reach.
- **Thermal Updraft Surfing**:
  - Sampling `EffectArea.Type.Heat` and `Smoke.cs` columns while gliding: passing directly over massive bonfires, blast furnaces, or Ashlands lava fissures catches a thermal updraft that boosts the player $20$m upward into the sky.
- **Storm Wind Alignment & Dynamic Drift**:
  - Integrating apparent wind vectors into glide trajectory: gliding downwind grants a $+40\%$ ground speed boost, while gliding into a headwind severely reduces forward penetration.
- **Primitive Early-Game Leather Parachutes**:
  - Craftable single-use deer hide and linen drop-canopies: allows early Mountain explorers to descend sheer cliffs safely without requiring end-game Eitr magic.
