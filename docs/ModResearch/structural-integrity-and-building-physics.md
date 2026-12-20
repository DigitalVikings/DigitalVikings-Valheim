# Research Dossier: Structural Integrity & Building Physics

## 1. System Overview
Structural integrity in *Valheim* regulates building piece stability, imposing architectural limits on vertical height, cantilever overhangs, and roof spans without full rigid-body physics simulation. The system governs support transmission through connected pieces down to terrain foundations.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Building stability is governed by `WearNTear.cs` and `Piece.cs`:
1. **Support Propagation**:
   - `WearNTear.m_support`: A floating-point value evaluated recursively across connected piece colliders via `WearNTear.UpdateSupport`.
   - **Grounding**: Pieces directly touching the terrain heightmap or solid rocks receive maximum support ($1.0$ or $m\_maxSupport$).
   - **Material Loss Factors**: Each piece material defines a maximum support value and a loss factor per meter or piece step (Wood $\approx 16\text{m}$, Core Wood $\approx 24\text{m}$, Stone high base/poor lateral span, Iron/Wood-Iron $\approx 50\text{m}$).
2. **Color Representation & Failure**:
   - Stability maps visually from Blue (Foundation) $\rightarrow$ Green $\rightarrow$ Yellow $\rightarrow$ Orange $\rightarrow$ Red (Critical).
   - If a piece receives $0$ support from its neighbors, it takes self-damage until structural collapse occurs.

### Technical Limitations & Observed Behaviors
- **Distance/Hop-Count Model**: Vanilla stability does not simulate real Newtonian forces (compression, tension, torque, or arch load distribution). It functions as a geometric graph distance metric from the nearest grounded point.
- **Asymmetric Support Snapping**: Floating point rounding in mesh boundary overlaps can cause pieces to link to unintended neighbors, leading to unexpected collapses.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Fysik**](https://thunderstore.io/c/valheim/p/MathiasDecrock/Fysik/) | *MathiasDecrock* | Realistic Structural Overhaul | Replaces vanilla distance-decay with genuine structural mechanics: compression arches, truss rigidity, cantilever bending, and pre-collapse cracking. Complete physics reimplementation. |
| [**AzuWearNTearPatches**](https://thunderstore.io/c/valheim/p/Azumatt/AzuWearNTearPatches/) | *Azumatt* | Stability & Wear Configuration | Exposes granular material support constants, weather wear toggles, and optional complete stability bypass. Code-only patch. |
| [**Infinity Hammer**](https://thunderstore.io/c/valheim/p/JereKuusela/Infinity_Hammer/) | *JereKuusela* | Advanced Building Controls | Allows precise piece scaling, unrestricted placement, and support override modes for creative builds. Code-only tool. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Authentic Masonry & Arch Physics** `[Covered by Fysik]`: Compressive load-bearing arches, rigid trusses, and cantilever strain modeling where structural geometry matters.
- **Configurable Structural Bounds & Bypass** `[Covered by AzuWearNTearPatches / Infinity Hammer]`: Disabling integrity checks or tuning per-material loss constants for unrestricted creative construction.

### Open Technical White Space (Unaddressed)
- **Progressive Structural Warning Cues**: Creaking audio cues, visible dust particles, and wood splintering effects under near-critical loads before sudden collapse in vanilla-adjacent setups.
- **Foundation Settling & Dynamic Load**: Earth shifting under heavy stone keeps or seismic tremors during troll/boss attacks damaging structural foundations.
- **True Arch & Keystoned Compression Vaulting**: Recognizing geometric masonry arches where opposing diagonal forces meet at a keystone, boosting lateral load-bearing without requiring hidden iron poles.
- **Building Debris Physics & Collateral Damage**: Collapsing high-elevation roofs and stone walls dealing blunt falling debris damage to creatures and lower floor pieces instead of harmlessly disappearing in a puff of smoke.

---

## 5. Architectural Blueprint: `VikingIntegrity`

A grounded structural overhaul that enhances Valheim's building system with authentic mechanical feedback, keystoned arch compression, and tactile collapse physics while preserving vanilla compatibility and performance.

```
                    VIKINGINTEGRITY ARCHITECTURAL BLUEPRINT
                    
                    Apex Keystone Piece (Compression Lock)
                                   ▲
                                  ╱ ╲
     26° / 45° Beam Left         ╱   ╲        26° / 45° Beam Right
     (Downward / Inward Thrust) ╱     ╲       (Downward / Inward Thrust)
                               ╱       ╲
                              ╱         ╲
                             ▼           ▼
                      Left Pillar     Right Pillar
                     (Vertical Load) (Vertical Load)
                            │               │
                            ▼               ▼
                      ═════════════════════════ Ground Foundation
                      
    • Structural Acoustic Feedback: Creaking timbers at support < 0.15
    • Pre-Collapse Warning: Spalling rock dust & splinter particles
    • Falling Debris Physics: Collapsing stone deals falling impact damage
```

### Pillar 1: Progressive Structural Warning & Acoustic Telegraphy
Vanilla buildings collapse silently: a red piece takes periodic ticks of self-damage until it abruptly vanishes in a cloud of dust. Builders have zero auditory or visual cues to realize an arch or cantilever is failing.

`VikingIntegrity` introduces multi-stage physical telegraphy:
1. **Auditory Strain Cues**:
   - Pieces whose support falls into the critical zone ($\text{Support} \le 0.15$) trigger directional audio cues (`sfx_wood_break`, `sfx_stone_hit`, deep timber groan loops).
   - Frequency increases as support approaches the collapse threshold, alerting players inside the base that a structural node is buckling.
2. **Spalling Particle FX**:
   - 3 to 6 seconds before structural failure, the piece spawns localized particle bursts:
     - Wood: Splinter ejections and sawdust drips.
     - Stone / Marble: Mortar dust trails and crumbling stone grit pebbles.
   - Allows builders to place emergency braces or retreat before catastrophic roof collapse.

---

### Pillar 2: Geometric Keystoned Compression Vaulting
Vanilla's recursive hop-count algorithm evaluates support strictly as a distance decay function from the ground. This penalizes barrel vaults, gothic arches, and stone domes because the crown/keystone is at the maximum distance from foundation columns, turning red and collapsing even though compressive physics in reality locks arches together.

1. **The Opposing Thrust Vector Evaluator**:
   - When a piece connects to two or more opposing structural neighbors whose vertical inclinations slope downward in opposite directions ($\vec{v}_{\text{left}} \cdot \vec{v}_{\text{right}} \le -0.60$):
   - The piece is recognized as an **Apex Keystone**.
2. **Compressive Rigidity Bonus**:
   - Compressive forces mutually reinforce:
     $$\text{Support}_{\text{keystone}} = \min(1.0, (\text{Support}_{\text{left}} + \text{Support}_{\text{right}}) \times 0.75)$$
   - Allows expansive, cathedral-like vaulted ceilings, stone bridges, and round Roman domes without ugly internal scaffolding or vertical iron poles ruining the interior aesthetic.

---

### Pillar 3: Dynamic Debris & Collateral Damage
When a piece collapses in vanilla, its resources drop as pickable items, but the falling mass deals zero damage to players, enemies, or lower floors.

1. **Debris Collision Kinetic Impact**:
   - When a high-elevation piece ($Y \ge Y_{\text{ground}} + 3.0\text{m}$) collapses, `VikingIntegrity` spawns a temporary falling physical debris projectile.
   - Kinetic damage scales with piece mass and fall height:
     $$D_{\text{blunt}} = M_{\text{piece}} \times \sqrt{2 \times g \times \Delta h}$$
   - Heavy stone blocks falling through wooden floors smash through ceiling planks, creating realistic structural chain-reaction collapses.
2. **Tactical Siege Exploitation**:
   - Players can bait large bosses or troll raids beneath precariously engineered stone arches, firing arrows into key support timbers to collapse hundreds of tons of masonry onto invaders.

---

## 6. Implementation Traps & Engine Invariants

1. **The `WearNTear.UpdateSupport` Infinite Cascade Trap**:
   - Recursively recalculating support on every neighbor connection can trigger recursive call stack overflows or massive $O(N^2)$ frame-time freezes during large base dismantles.
   - *Rule*: Never evaluate support cascades synchronously inside `WearNTear.OnDestroy`. Queue dirty pieces in a rate-limited FIFO work buffer (`StructuralUpdateQueue`) processed over multiple frames capped at 4 ms per tick.
2. **ZNetView Floating Debris Exploits**:
   - Creating networked game objects for every piece of falling rubble creates network entity flooding that exceeds `ZDOMan` capacity.
   - *Rule*: Falling debris projectiles must remain **purely local visual and damage proxies** (no `ZNetView`), applying damage via standard `HitData` to local pieces.
3. **Terrain Modification Support Invalidation**:
   - When a player uses a pickaxe beneath a foundation stone, vanilla fails to immediately update connected roof pieces until an adjacent piece is struck or placed.
   - *Rule*: Hook `TerrainModifier.TriggerTerrainMods` to broadcast a structural grounding update to all grounded pieces within the modified radius.
