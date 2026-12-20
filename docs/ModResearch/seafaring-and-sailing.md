# Research Dossier: Seafaring & Sailing

## 1. System Overview
Maritime travel in *Valheim* provides long-distance logistics, ore transportation across water boundaries, and access to non-contiguous biomes. The system governs vessel movement, wind alignment, wave buoyancy, and water-based creature encounters. The core progression moves through four distinct craft: the crude Raft, the agile Karve, the cargo-heavy Longship, and the late-game Ashlands Drakkar.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Sailing and water interactions are implemented primarily across `Ship.cs`, `ShipControlls.cs`, `Floating.cs`, and `WaterVolume.cs`:

1. **Propulsion Model (`Ship.UpdateSail`)**:
   - `Ship.m_speed` transitions through 4 discrete states: `Stop`, `Slow` (Paddling, $5\,\text{m/s}$ forward/reverse), `Half` (Partial Sail), and `Full` (Full Sail).
   - Wind propulsion scales with the cosine of the angle between ship forward vector and wind direction:
     $$\text{WindFactor} = \max\left(0, \cos(\theta_{\text{ship}} - \theta_{\text{wind}})\right)$$
   - A hardcoded **$90^\circ$ deadzone** ($45^\circ$ to either side of the prow) exists where sail force drops to zero, requiring paddling or tacking.
   - Wind force applies a direct linear force at the sail attachment transform:
     $$\vec{F}_{\text{sail}} = \vec{v}_{\text{forward}} \times \text{WindForce} \times \text{SailSize}$$

2. **Buoyancy & Waves (`Floating.cs`)**:
   - `WaterVolume` calculates surface elevation based on global wind intensity and storm parameters.
   - `Floating.cs` evaluates multiple sample points on the hull collider (`m_samplePoints`) to apply vertical buoyancy forces and tilt moments:
     $$\vec{F}_{\text{buoyancy}} = \rho_{\text{water}} \times V_{\text{submerged}} \times \vec{g}$$

3. **Steering & Drift**:
   - Rudder rotation applies torque around the vertical axis (`m_angularVelocity`).
   - Lateral water resistance is simulated by calculating sideways slip velocity ($\vec{v}_{\text{side}}$) and damping it with an arbitrary drag coefficient (`m_sidewayDamping = 0.95f`).

### Technical Limitations & Observed Behaviors
- **Wind Dependency & Headwind Traversal**: Due to the sharp falloff in forward propulsion inside the deadzone and high lateral drift, tacking into a headwind yields low ground speed relative to straight-line sailing, often incentivizing players to idle or rely on the Moder Forsaken Power (`SE_Moder`).
- **Single-Actor Control**: `ShipControlls` only supports a single interacting character. Other passengers attach to sit points without interaction verbs or influence over ship velocity.
- **Encounter Sparsity**: Ocean spawns are limited to `Serpent` and `Leviathan`, both operating on basic trigger conditions without dynamic wave or wind interactions.
- **Damage Constraints**: Hull damage occurs primarily through direct collisions with seabed/rocks (`Ship.OnCollisionEnter`) or creature melee attacks. Wave height generates visual displacement but does not introduce swamping, water accumulation, or structural bending stress.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**Undertow**](https://valheim.hexium.gg/mods/RavenIronStudios/Undertow) | *RavenIronStudios* | Water Currents | Injects directional velocity vectors into Ocean biomes, influencing vessel drift. Code-only patch. |
| [**SailTrim**](https://valheim.hexium.gg/mods/Max/SailTrim) | *Max* | Manual Sail Trimming | Adds manual sail rotation controls via hotkeys, replacing automatic alignment. Code-only patch. |
| [**Oarsmen**](https://valheim.hexium.gg/mods/bruceirons-team/Oarsmen) | *bruceirons-team* | Passenger Rowing | Hooks bench sitting points to apply forward force when occupants hold forward input. Code-only patch. |
| [**LongshipUpgrades**](https://valheim.hexium.gg/mods/shudnal/LongshipUpgrades) | *shudnal* | Ship Modifications | Adds piece attachment points, containers, and lanterns to vanilla ship prefabs. Prefab extension. |
| [**ValheimRAFT**](https://thunderstore.io/c/valheim/p/zolantris/ValheimRAFT/) | *zolantris* | Custom Modular Ships | Allows building arbitrary pieces onto a custom floating base prefab. Highly invasive; introduces custom assets and custom physics controllers. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Proposed System: `VikingSails` (Aerodynamic Tacking, Hull Swamping & Crew Synergy)

```
                            ┌────────────────────────────────────────┐
                            │        Ocean Physics & Wind Vector     │
                            │  (EnvMan.m_windDir, WaterVolume Waves) │
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│ Vanilla Ship Instance │ ─────────► │ Continuous Polar     │ ─────────► │ Rigidbody Forces      │
│  (Raft, Karve, Long)  │            │ Aerodynamic Solver   │            │ (Lift, Drag, Drift)   │
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   Crew Rowing &      │
                                     │   Swamping Mechanics │
                                     │ (ZDO Bilge Water Kg) │
                                     └──────────────────────┘
```

#### 1. Continuous Polar Keel Aerodynamics (True Tacking)
Instead of zero propulsion inside the $90^\circ$ deadzone, implement true airfoil lift/drag physics on the sail:
- Decompose wind into apparent wind velocity relative to vessel speed:
  $$\vec{v}_{\text{apparent}} = \vec{v}_{\text{wind}} - \vec{v}_{\text{ship}}$$
- Calculate lift force perpendicular to apparent wind and drag parallel to it:
  $$F_{\text{lift}} = \frac{1}{2} \rho_{\text{air}} C_L(\alpha) A_{\text{sail}} v_{\text{apparent}}^2$$
- In combination with the keel's high lateral hydrodynamic resistance, sailing close-hauled ($40^\circ\text{--}50^\circ$ off the wind) generates net forward thrust:
  $$F_{\text{forward}} = F_{\text{lift}} \sin(\beta) - F_{\text{drag}} \cos(\beta)$$
- Enables rewarding zig-zag tacking navigation across channels without relying on cheat commands or waiting for wind shifts.

#### 2. Dynamic Hull Swamping & Bilge Pumping
High storm waves crashing over low freeboards should introduce maritime tension:
- During severe Ocean storms (`EnvMan.instance.GetWindIntensity() > 0.7f`), crashing wave crests that exceed freeboard height add water mass to the vessel:
  $$\Delta M_{\text{water}} = \text{WaveHeight} \times \text{FreeboardExceed} \times \Delta t$$
- Persisted in the ship's ZDO: `ship.m_nview.GetZDO().SetFloat("VS_BilgeWater", waterKg)`.
- Added mass lowers ship waterline and dampens acceleration, eventually causing waterlogging if left un-bailed.
- Passengers can interact with the deck (`[E] Bail Water`) to drain bilge water with a wooden bucket.

#### 3. Passenger Rowing & Companion Automation (`VikingAI` Bridge)
- Hook passenger seats (`Chair` / `ShipControlls` bench attach points):
  - Each rowing player or `VikingAI` companion sitting at an oar contributes $+1.5\,\text{m/s}$ of paddle thrust during `Slow` propulsion or calm waters.
  - Companions assigned the follower role automatically man oars when the player takes the rudder, creating a coordinated longship crew.
