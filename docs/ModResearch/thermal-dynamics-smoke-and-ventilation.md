# Thermal Dynamics, Smoke Physics & Ventilation in Valheim

## 1. System Overview

One of *Valheim*'s signature survival architecture mechanics is physical indoor smoke generation. Unlike the majority of sandbox survival titles where fireplaces are purely aesthetic or functional craft stations, fires in Valheim emit discrete physical smoke volumes. Enclosing a campfire, hearth, or braizer inside a shelter without proper chimney ducting, sloped gables, or ventilation louvers causes smoke to pool along the ceiling, descend to player eye-level, and inflict severe suffocation damage over time via the `Smoked` debuff.

Conversely, heat and warmth operate through an entirely decoupled, primitive spatial trigger system. Being "near fire" does not evaluate radiant heat transfer, thermal convection, or wall insulation; rather, it queries whether the player's coordinate falls inside an invisible spherical trigger volume attached to the fire source. This architectural contrast produces a simulation paradox: smoke is a rich physics entity with collision and fluid buoyancy, whereas thermal warmth is an abstract geometric radius that clips through solid walls.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The smoke and heating systems are governed by the following C# classes:
- **`Smoke.cs`**: The MonoBehaviour attached to instantiated smoke puff prefabs:
  - Manages a physical `Rigidbody` with vertical buoyancy forces:
    $$\vec{F}_{\text{buoyancy}} = (\vec{v}_{\text{target}} - \vec{v}_{\text{current}}) \times (k_{\text{force}} \times \Delta t)$$
    where $\vec{v}_{\text{target}} = \text{Vector3.up} \times (1.0 - \frac{t}{\text{TTL}})$.
  - Implements a global hard cap: if `Smoke.GetTotalSmoke() > 100`, `Smoke.FadeOldest()` is called to forcibly prune aged instances.
  - Registers with `SmokeRenderer.Instance`, which groups active smoke into chunk dictionaries (`PositionToChunk`) for batch particle rendering via `ParticleSystem.Particle`.
- **`SmokeSpawner.cs`**: The periodic generator attached to fire pieces (`Fireplace`, `Smelter`):
  - Ticks on an interval ($0.5\,\text{s}$). Before spawning a `Smoke` prefab, performs a spherical collision sweep (`Physics.CheckSphere(pos, m_testRadius, m_testMask)`).
  - If the spawner is physically blocked by an overhead obstruction (e.g., roof tile placed directly on the fireplace) for $> 4\,\text{s}$, `IsBlocked()` returns true, suffocating the fire and disabling the flame.
- **`Character.UpdateSmoke(float dt)`**: Evaluates suffocation on all non-immune entities:
  - Checks every 2 seconds: `Physics.CheckSphere(GetTopPoint() + Vector3.up * 0.1f, 0.5f, s_smokeRayMask)`.
  - If a smoke collider intersects the player's head sphere, applies `SE_Smoked` (inflicting 2.0 blunt suffocation damage every second, blurred vision, and coughing).
- **`EffectArea.cs` & `Player.UpdateEnvStatusEffects(float dt)`**:
  - Campfire warmth is governed by `EffectArea.Type.WarmCozyArea` and `EffectArea.Type.Fire`.
  - Warmth is a binary check: if the player's center point is within the trigger volume radius ($r \approx 3.0\,\text{m}$ to $8.0\,\text{m}$), `m_nearFireTimer` resets to `0.0f`.
  - Cold and Freezing debuffs (`SE_Cold`, `SE_Freezing`) are cleared if `m_nearFireTimer < 0.25f` or if inside shelter with warm cozy status.

### Technical Limitations & Observed Behaviors
1. **100-Particle Global Clumping & Despawn Thrashing**:
   - The engine enforces a strict global ceiling of 100 `Smoke` instances (`m_maxGlobalSmoke = 100`).
   - In multiplayer bases with multiple hearths, braziers, and kilns firing simultaneously, new smoke puffs immediately despawn older smoke puffs throughout the entire zone. This causes smoke to prematurely vanish before it ever rises into the chimney flues, breaking natural visual accumulation.
2. **Coarse Collider Traps on Architectural Meshes**:
   - Smoke particles use coarse spherical physics colliders. Open building elements like iron cage bars, wooden lattice grates, stairs, and narrow horizontal slits register as solid blockers, trapping smoke inside rooms that are visually wide open to the outdoors.
3. **Wall-Penetrating Heat Radii (The "Through-Wall Hearth" Exploit)**:
   - Because `EffectArea` uses primitive spherical trigger bounds without line-of-sight or raycast occlusion tests, a campfire placed outside against an exterior stone wall grants full "Near Fire" warmth to players sleeping on the inside.
   - There is no thermal loss, draft conduction, or insulation calculation.
4. **Static Room Heat Blindness**:
   - A massive stone great hall with a roaring bonfire at one end remains warm only within an 8-meter sphere around the hearth; the rest of the enclosed room is treated as freezing/cold unless littered with redundant campfires or standing braziers.
   - Buildings do not trap ambient heat or establish internal room temperatures.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Smoke Collision](https://thunderstore.io/c/valheim/p/JereKuusela/Smoke_Collision/)** | *JereKuusela* | Makes smoke ignore open architectural pieces (iron grates, cages, stairs, lattice) and allows customization of smoke size, buoyancy, and fade timers. | Harmony patch altering layer collision masks and Rigidbody solver parameters on `Smoke`. |
| **[Enigmas Realistic Smoke Rework](https://thunderstore.io/c/valheim/p/Enigma_Prime/Enigmas_Realistic_Smoke_Rework/)** | *Enigma_Prime* | Increases smoke particle caps, refines upward buoyancy drift, and adds dynamic wind and rain interaction to smoke paths. | Transpiler/postfix patch modifying `Smoke.CustomUpdate` physics forces. |
| **[ValheimInfiniteFire](https://thunderstore.io/c/valheim/p/MidnightMods/ValheimInfiniteFire/)** | *MidnightMods* | Piece-by-piece smoke suppression engine allowing server admins to disable smoke spawning entirely per prefab to save FPS. | Prefix patch on `SmokeSpawner.Spawn`. |
| **[BetterFog](https://thunderstore.io/c/valheim/p/JevMods/BetterFog/)** | *JevMods* | Independent opacity and rendering controls for world fog, Mistlands mist, and indoor smoke volume rendering. | Shader parameter and alpha tuning patch on `SmokeRenderer`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Iron Grate & Stair Smoke Permeability**: Solved by *Smoke Collision*, enabling functional flue vents through iron mesh and sloped rafters.
- **Selective Smoke Suppression**: Solved by *ValheimInfiniteFire* and *NoSmokeStayLit*, allowing players to eliminate smoke lag entirely.
- **Wind-Influenced Smoke Drift**: Partially addressed by *Enigmas Realistic Smoke Rework*, linking smoke velocity to ambient wind direction.

### Open Technical White Space (Unaddressed)

1. **Cellular Room Enclosure & Thermal Ambient Warming (`VikingThermals`)**:
   - *Current State*: Warmth exists solely within a static spherical radius from each flame source.
   - *White Space*: A volume-fill indoor thermal simulation:
     - When a fireplace burns inside a structure with high shelter coverage (`InShelter() == true`), treat the entire enclosed building cavity as a thermal zone.
     - The fire pumps thermal energy ($Q_{\text{in}}$) into the room volume. Walls (wood vs stone vs darkwood) retain thermal energy with distinct insulation coefficients:
       $$\frac{dT_{\text{room}}}{dt} = \frac{Q_{\text{fire}} - U_{\text{wall}} A (T_{\text{room}} - T_{\text{outside}})}{C_{\text{air}} V}$$
     - A properly enclosed hall with a single central hearth gradually warms the entire structure, eliminating the need to place artificial campfires every 6 meters.

2. **Chimney Draft Dynamics & Pressure Differential (The Stack Effect)**:
   - *Current State*: Smoke rises with fixed artificial vertical force regardless of chimney shape.
   - *White Space*: Physical stack-effect acceleration:
     - Detect tall vertical chimney shafts using raycast columns.
     - Taller chimneys generate stronger upward suction (draft velocity $\vec{v}_{\text{draft}} \propto \sqrt{\Delta h \times \Delta T}$), actively drawing smoke out of lower living spaces and pulling fresh air into the hearth.
     - Down-drafts during high-gale windstorms can push smoke back into poorly capped chimneys, rewarding proper chimney cowl and louvre construction.

3. **Thermal Wall Occlusion & Window Line-of-Sight**:
   - *Current State*: Campfire heat passes freely through 2-meter solid stone walls.
   - *White Space*: Physics raycast occlusion for `EffectArea.Type.Fire`:
     - Test direct line-of-sight from the player to the fire centroid.
     - If occluded by a solid wall without an open aperture, suppress "Near Fire" status unless the room itself has reached ambient thermal equilibrium.

4. **Diegetic Smoke Soot & Structural Fire Staining**:
   - *Current State*: Smoke passes over timber and stone without leaving visual traces.
   - *White Space*: Procedural soot deposition:
     - Track persistent smoke contact counters on building piece ZDOs.
     - Wood and stone ceilings situated directly above unventilated fires darken over time with black carbon soot shaders, creating visual history in longhouses and indicating poor airflow to the builder.
