# Environmental Destruction, Falling Trees & Kinetic Collisions in Valheim

## 1. System Overview

Environmental physics and kinetic destruction in *Valheim* provide emergent realism and visceral hazard during forest harvesting (`TreeBase.cs`, `TreeLog.cs`). While most survival sandboxes reduce tree chopping to a static health bar that despawns into inventory items, trees in Valheim are simulated rigidbodies. When felled, a tree trunk snaps at its base, tilts along its center-of-mass, and falls with accelerating gravitational force.

As a heavy timber trunk crashes down a mountain slope, it functions as a live physical projectile (`IProjectile`): rolling logs crush anything in their path, dealing devastating crushing damage (`PlayerStatType.DeathByTree`) to players, enemies, and structures. Logs crashing into other standing trees deal kinetic shockwave damage, frequently triggering spectacular chain-reaction domino collapses across entire hillsides.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Tree destruction and kinetic physics are managed by the following components:
- **`TreeBase.cs`**: The standing tree controller:
  - Tracks wood HP and axe tier requirements (`m_minToolTier`).
  - On zero health (`RPC_Damage`): Instantiates the falling `m_logPrefab` Rigidbody, orienting the tip direction based on axe hit normal, slope gradient, and ambient wind vector (`EnvMan.instance.GetWindForce()`).
- **`TreeLog.cs`**: The physics log controller:
  - Inherits from `MonoBehaviour`, `IDestructible`, and `IProjectile`.
  - Rigidbody Physics:
    - High mass ($500\,\text{kg}$ to $2,000\,\text{kg}$) with dynamic rolling friction.
    - Slices into smaller logs on secondary destruction (`m_subLogPrefab`).
  - Kinetic Collision Damage:
    - When moving with linear velocity $v > 2.0\,\text{m/s}$, colliding with a character deals blunt crushing damage proportional to kinetic energy ($E_k \propto m v^2$).
    - Dedicated Player Telemetry: Tracks player mortality via `PlayerStatType.DeathByTree`, further broken down by tree variant (`DeathByTreeFir`, `DeathByTreeBirch`, `DeathByTreeOak`).
  - Deep North Snow Drag:
    - Implements `UpdateSnow()`: In deep snow, log mass increases by up to $10\text{x}$ (`m_snowMaxWeightMultiplier`) and angular damping increases, simulating logs bogging down in snowbanks.

### Technical Limitations & Observed Behaviors
1. **The "Fine Wood Tree Bowling" Progression Cheese**:
   - Because falling beech logs deal unmitigated blunt damage that ignores `m_minToolTier`, players can fell cheap beech trees and roll their trunks into stubborn Birch or Oak trees. This allows players to harvest Fine Wood in the first 10 minutes of a playthrough without crafting a Bronze Axe.
2. **Per-Log Physics Desync & CPU Ragdoll Hitching**:
   - Rolling logs use active Unity `Rigidbody` solvers with continuous collision detection.
   - In dense forests where 10+ trees collapse simultaneously, intersecting colliders and micro-bouncing cause heavy CPU main-thread physics hitches and desync across multiplayer peers.
3. **Floating Log Glitches on Uneven Meshes**:
   - Logs that land horizontally across steep rocks or tree stumps often become permanently suspended in mid-air with zero support, defying gravity due to edge-collider friction locks.
4. **Permanent Stump Decay Absence**:
   - Tree stumps remain permanently rooted in the world terrain until manually dug or chopped with an axe. Players who fail to clear stumps leave ugly, unregenerating clear-cut wastelands that never reforest naturally.
5. **No Directional Felling Wedges**:
   - Players cannot control the felling direction with precision wedges (undercutting). Trees fall with semi-random rotational torques, often crushing the lumberjack or rolling backward into newly built wooden homes.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Lumberjack](https://thunderstore.io/c/valheim/p/Buttergeland/LumberjackByBazzak81/)** | *Buttergeland* | Streamlines wood harvesting by auto-breaking logs and stumps into raw wood pieces in a single swing after the tree falls. | Harmony postfix on `TreeLog.RPC_Damage`. |
| **[Lumberjacking](https://thunderstore.io/c/valheim/p/Smoothbrain/Lumberjacking/)** | *Smoothbrain* | Adds a dedicated RPG Lumberjacking skill that improves chopping speed, wood yields, and log damage reduction as it levels. | Custom skill provider hooking into `WoodCutting`. |
| **[LumberCamp](https://thunderstore.io/c/valheim/p/LumberCamp/LumberCamp/)** | *LumberCamp* | Spawns a friendly Dvergr lumberjack NPC that automatically fells trees, splits logs, and clears stumps around a work camp. | AI worker script managing environmental discovery. |
| **[TreesReborn](https://thunderstore.io/c/valheim/p/ImmernDar/TreesRebornImmernDar/)** | *ImmernDar* | Automatically replants saplings when stumps are destroyed, preventing deforestation around bases. | Harmony hook on `TreeBase.DestroyStump`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Instant Log & Stump Breaking**: Solved by *LumberjackByBazzak81*.
- **Lumberjacking Skill Progression**: Solved by *Smoothbrain/Lumberjacking*.
- **Automatic Reforestation**: Addressed by *TreesReborn*.

### Open Technical White Space (Unaddressed)

1. **Directional Felling Wedges (The Master Lumberjack)**:
   - *Current State*: Trees fall with semi-random tip directions.
   - *White Space*: Notch-cutting mechanics:
     - Chopping the front face creates a directional face notch; chopping the rear executes the back-cut.
     - The tree falls with $100\%$ precision along the notch azimuth, allowing forestry specialists to cleanly fell massive oaks away from homestead walls or roll them directly into water chutes.

2. **Flume Log Driving & Water River Transport (`VikingForestry`)**:
   - *Current State*: Logs roll down hills and stop dead at lake shores.
   - *White Space*: River log driving:
     - Logs dropped into river currents float downstream with water velocity vectors.
     - Players can fell trees high up in the Black Forest mountains, roll logs into a mountain stream, and catch them at a sea-level sawmill boom in their coastal fjord settlement.

3. **Stump Ecological Rot & Mushroom Mycelium Spores**:
   - *Current State*: Stumps sit as inert wood blocks indefinitely.
   - *White Space*: Biological decomposition:
     - Abandoned tree stumps rot over 5 in-game days, sprouting wild culinary mushrooms (Yellow Mushrooms, Chanterelles, or Blue Berries).
     - Decaying stumps soften and disintegrate into fertile soil, accelerating natural sapling germination.

4. **Kinetic Siege Battering Rams & Tree Log Defense Chutes**:
   - *Current State*: Falling trees are an incidental logging hazard.
   - *White Space*: Defensive kinetic fortifications:
     - Heavy log roll traps mounted on palisade battlements.
     - Releasing a pin rolls three massive core-wood logs down a steep fortress ramp into attacking Troll hordes, dealing massive crushing damage and bowling them off cliff edges.
