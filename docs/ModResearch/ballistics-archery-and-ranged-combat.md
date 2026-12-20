# Research Dossier: Ballistics, Archery & Ranged Combat

## 1. System Overview
Ranged combat and projectile ballistics in *Valheim* provide stand-off engagement capability against wildlife, flying enemies (Drakes, Deathsquitos), and high-threat boss entities. The system governs bow draw kinetics, crosshair dispersion accuracy, projectile gravity drop, arrow ammunition types, and damage composition. Ranged weapons progress through distinct material rungs: the Crude Bow $\rightarrow$ Finewood Bow $\rightarrow$ Huntsman Bow $\rightarrow$ Draugr Fang $\rightarrow$ Spinesnap $\rightarrow$ Ash Fang, alongside arbalest crossbows introduced in the Mistlands.

Unlike hitscan shooters or simplified arcade combat, Valheim simulates physical projectiles with travel time and gravity drop curves. However, the system simplifies atmospheric physics into an idealized vacuum: wind vectors, air density, and terminal velocity drag have zero influence on arrow trajectory, leaving archery heavily reliant on static crosshair elevation adjustments.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Archery and projectile trajectories are governed across `Attack.cs` (`FireProjectileBurst`), `Projectile.cs`, `ItemDrop.ItemData`, and `Player.cs`:

1. **Draw Kinetics & Accuracy Scaling (`Attack.FireProjectileBurst`)**:
   - Bow attacks implement variable draw duration (`m_bowDraw = true`):
     $$\text{DrawProgress} \in [0.0, 1.0]$$
   - Draw duration scales with Bows skill ($S_{\text{bows}} \in [0, 1]$):
     $$\Delta t_{\text{draw}} = \text{Lerp}(m\_\text{drawDurationMin},\; m\_\text{drawDurationMax},\; 1.0 - S_{\text{bows}})$$
   - Projectile launch velocity scales non-linearly with draw progress via `m_drawVelocityCurve`:
     $$v_{\text{launch}} = \text{Lerp}(m\_\text{projectileVelMin},\; m\_\text{projectileVel},\; \text{Curve}(\text{DrawProgress}))$$
   - Crosshair angular dispersion cone ($m\_\text{projectileAccuracy}$) tightens with draw progress:
     $$\theta_{\text{spread}} = \text{Lerp}(m\_\text{projectileAccuracyMin},\; m\_\text{projectileAccuracy},\; \sqrt{\text{DrawProgress}})$$

2. **Projectile Ballistics & Gravity Integration (`Projectile.FixedUpdate`)**:
   - `Projectile` integrates linear physics per frame:
     $$\vec{P}_{t+\Delta t} = \vec{P}_t + \vec{v}_t \times \Delta t$$
     $$\vec{v}_{t+\Delta t} = \vec{v}_t + \vec{g} \times m\_\text{gravity} \times \Delta t - \vec{v}_t \times m\_\text{drag} \times \Delta t$$
   - **Zero Wind Influence**: Although Valheim features dynamic global wind (`EnvMan.instance.GetWindDir()` and `GetWindIntensity()`), `Projectile.FixedUpdate` does not query wind vectors. Arrows maintain complete trajectory immunity to howling ocean gales and mountain blizzards.

3. **Damage Composition & Ammo Stacking**:
   - Ranged damage combines weapon base damage and ammunition damage additively:
     $$\text{TotalDamage} = \text{BowDamage} + \text{AmmoDamage}$$
   - Elementally infused arrows (Fire, Frost, Poison, Needle, Carapace) apply elemental damage types and trigger status effects (`m_statusEffectHash`).
   - Damage applies with **zero kinetic dropoff**: an arrow striking an enemy at 120 meters inflicts identical damage to a point-blank strike at 1 meter.

---

### Technical Limitations & Observed Behaviors

1. **Atmospheric Vacuum Simulation (Wind Immunity)**:
   - Arrows fly in a complete vacuum regardless of environmental weather. A player shooting through a severe thunderstorm gale experiences zero lateral wind drift, eliminating atmospheric consideration from long-range marksmanship.

2. **Inventory Logistics Contention**:
   - Arrows exist as discrete inventory items taking standard $8 \times 4$ inventory slots. Carrying multiple tactical arrow types (e.g. Wood for hunting, Frost for drakes, Needle for heavy armor, Fire for abominations) consumes 4–6 precious inventory slots, creating constant friction with loot logistics.

3. **Hitbox Foliage Clipping (`m_rayRadius`)**:
   - Vanilla arrows execute raycast checks with a generous spherical radius ($m\_\text{rayRadius} = 0.1\,\text{m}$). While designed to prevent projectiles from slipping between thin target colliders, this thick collision envelope causes arrows to clip prematurely on invisible leaf colliders, grass geometry, and window frames when shooting from fortified arrow slits.

4. **Stamina Lock on Sustained Aim**:
   - Holding a fully drawn bow continuously drains player stamina at a rapid rate (`m_drawStaminaDrain`). Once stamina depletes, the bow fires automatically. Players cannot patiently wait in ambush for an approaching creature to step into a clearing.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**BetterArchery**](https://thunderstore.io/c/valheim/p/ishid4/BetterArchery/) | *ishid4* | Definitive Archery Overhaul | Introduces dedicated leather quiver slots, hotkey arrow swapping, retrievable arrows from targets/ground, and camera zoom while aiming. Asset + Harmony patch. |
| [**Vikings Archer**](https://thunderstore.io/c/valheim/p/Radamanto/Vikings_Archer/) | *Radamanto* | Class Expansion & Ability Staves | Adds tiered archer armors, specialized elemental arrows, quivers with weight-reduction properties, and special abilities (Multishot, Barrage). Asset-heavy expansion. |
| [**Quads Quiver**](https://thunderstore.io/c/valheim/p/Quads_Lab/Quads_Quiver/) | *Quads_Lab* | Visual Back Quivers & Retrieval | Renders visual quivers on the player's back with dynamic arrow models, enabling retrieval of embedded arrows from terrain and mob carcasses. Asset + code patch. |
| [**BowTrajectory**](https://thunderstore.io/c/valheim/p/ModdedWolf/BowTrajectory/) | *ModdedWolf* | Parabolic Trajectory Line UI | Renders a predictive flight path arc in front of the player while drawing a bow to visualize gravity drop. Client-side visual patch. |
| [**ProjectileTweaks**](https://thunderstore.io/c/valheim/p/Searica/ProjectileTweaks/) | *Searica* | Ballistic Physics Configuration | Provides comprehensive configuration for projectile velocity, gravity multipliers, collision masks, and spread angles across all ranged weapons. Configuration patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Quiver Systems & Ammo Management** `[Covered by BetterArchery / Quads Quiver]`: Providing dedicated quiver slots to remove arrow clutter from main inventory.
- **Arrow Retrieval from Carcasses** `[Covered by BetterArchery / Quads Quiver]`: Reclaiming undamaged arrows from fallen enemies and terrain.
- **Predictive Arc Trajectory Visualization** `[Covered by BowTrajectory]`: Rendering gravity arcs for novice archers.

---

### Open Technical White Space (Unaddressed)

#### 1. Dynamic Wind Deflection & Crosswind Ballistics (`VikingBallistics`)
- *Concept*: Integrating Valheim's dynamic wind system (`EnvMan`) directly into projectile physics.
- *Mechanism*:
  - In `Projectile.FixedUpdate`, evaluate local wind velocity:
    $$\vec{v}_{\text{wind}} = \text{EnvMan.instance.GetWindDir}() \times \text{EnvMan.instance.GetWindIntensity}() \times 20.0\,\text{m/s}$$
  - Calculate crosswind vector perpendicular to arrow velocity:
    $$\vec{F}_{\text{crosswind}} = \left(\vec{v}_{\text{wind}} - (\vec{v}_{\text{wind}} \cdot \hat{v}_{\text{arrow}})\hat{v}_{\text{arrow}}\right) \times C_{\text{drag}} \times \Delta t$$
  - Arrows fired across wide oceanic straits or mountain passes drift laterally in heavy winds, requiring skilled archers to observe blowing grass and weather particles to lead shots.

#### 2. Kinetic Energy Dropoff & Armor Penetration (`VikingLib` Bridge)
- *Concept*: Scaling arrow damage and armor penetration with terminal impact velocity rather than flat static damage.
- *Mechanism*:
  - Heavy bodkin arrows maintain high momentum over long flight paths, penetrating stone armor.
  - Light flight arrows travel rapidly but shed kinetic energy quickly, excelling at medium-range skirmishing but deflecting off heavy troll hide at extreme range.

#### 3. Breath-Holding & Ambush Draw Rest
- *Concept*: Eliminating the sudden forced release when holding a drawn bow.
- *Mechanism*:
  - Holding a drawn bow transitions from full stamina drain to a minor holding cost ($ -75\%$ drain) while crouched or leaning against a fortified piece (`Piece` cover check).
  - Enables authentic sniper/ambush setups where an archer waits patiently in a tree platform or arrow slit for target alignment.
