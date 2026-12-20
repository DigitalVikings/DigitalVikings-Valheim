# Traps, Defenses & Automated Siegecraft in Valheim

## 1. System Overview

Perimeter security and stationary defense in *Valheim* provide automated and passive countermeasures against hostile base raids (`RandEventSystem`) and wildlife incursions. Defensive building options span sharp wooden stake walls (`SharpStakes`), core wood stakes, iron stake spikes, bear traps, and the automated mechanical Blackmetal Ballista (`Turret.cs`) introduced in the Mistlands.

Unlike static palisade walls that merely absorb kinetic impacts, automated siegecraft actively engages hostile invaders: ballistas scan a forward arc, acquire targets, rotate toward them, and loose high-velocity wooden or blackmetal bolts that impale targets with massive pierce and stagger damage. However, vanilla defenses suffer from infamous design flaws: unconfigured ballistas target friendly players and tamed pets by default, stakes take reciprocal damage and shatter after a few impacts, and reloading requires constant manual attendance.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Automated defense and trap mechanics are governed by the following components:
- **`Turret.cs`**: The controller attached to the Ballista prefab:
  - Scanning & Targeting:
    - Scans a horizontal arc (`m_horizontalAngle = 25f`, total $50^\circ$ sweep) and vertical pitch (`m_verticalAngle = 20f`) out to `m_viewDistance = 10f` (extendible to 20m).
    - Hardcoded Friendly-Fire Defaults:
      ```csharp
      public bool m_targetPlayers = true;
      public bool m_targetTamed = true;
      public bool m_targetEnemies = true;
      ```
      An unconfigured ballista fires indiscriminately at the player who placed it, clan mates, and tamed boars or wolves walking into its arc.
    - Trophy Configuration Lock: Mounting a monster trophy restricts targeting *exclusively* to that specific species (`TrophyTarget`). Targeting multiple enemy types requires building multiple separate ballistas.
  - Ammunition & Firing:
    - Houses up to 20 bolts (`m_maxAmmo = 20`).
    - Predictive Aiming: Evaluates target velocity via `m_predictionModifier` and leads the shot before spawning the bolt projectile.
- **`SharpStakes.cs` & `WearNTear.cs`**:
  - Passive stakes inflict pierce damage when an entity's collider overlaps their volume.
  - Reciprocal Damage Attrition: Every impact inflicts damage back onto the stake piece. A pack of Greydwarves or a single Brute rapidly shatters stake lines, leaving gaps in perimeter defenses unless continuously repaired.

### Technical Limitations & Observed Behaviors
1. **The "Friendly Fire Death Trap" Dilemma**:
   - Vanilla ballistas shoot players on sight unless a trophy is attached.
   - Mounting a trophy locks the ballista to a single monster species (e.g., Fuling trophy only shoots Fulings). If a raid contains a mix of Fulings, Shamans, and Berserkers, the ballista completely ignores the Berserker smashing into the wall.
2. **Punitive Ammunition Capacity (20-Shot Depletion)**:
   - A single 20-bolt magazine is exhausted in less than 40 seconds during a major base raid. Once depleted, the ballista sits inert until the player physically navigates to the machine under fire and manually loads bolts.
3. **Severe Vertical Incline Blindness**:
   - `m_verticalAngle = 20f` clamps pitch severely. Ballistas mounted atop castle battlements or defensive watchtowers cannot pitch downwards to hit trolls or wolves bashing the foundations directly beneath them.
4. **Self-Destructing Passive Stake Lines**:
   - Stake walls possess low base health ($200\,\text{HP}$). Monsters walking into stakes deal full damage to the stake, causing entire spike fields to self-destruct within minutes of an attack.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Smart Ballista](https://thunderstore.io/c/valheim/p/DraugrForgedGaming/Smart_Ballista/)** | *DraugrForgedGaming* | Disables friendly fire on players and tamed creatures, adds multi-ammo support (arrows/bolts), and provides infinite ammo toggles. | Harmony prefix/postfix on `Turret.IsValidTarget`. |
| **[Better Ballistas](https://thunderstore.io/c/valheim/p/Neobotics/Better_Ballistas/)** | *Neobotics* | Configurable firing arcs (up to 180°), detection range, scan speed, and multi-trophy targeting slots. | UI extension and targeting logic patch on `Turret`. |
| **[Turrets Redo](https://thunderstore.io/c/valheim/p/MrGay/Turrets_Redo/)** | *MrGay* | Modular improvements to lead shots, projectile speed, turn rate, view distance, and independent safety toggles. | Performance and kinematics patch on `Turret.FixedUpdate`. |
| **[Turrets Go Brrrrrr](https://thunderstore.io/c/valheim/p/No_clue_inc/Turrets_Go_Brrrrrr/)** | *No_clue_inc* | Highly configurable damage scaling, attack speeds, magazine sizes, and early-game craft costs. | Configuration engine wrapping `Turret` fields. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Friendly Fire Suppression**: Solved by *Smart Ballista* and *Turrets Redo*, preventing ballistas from murdering their creators.
- **Wider Firing Arcs & Range**: Addressed by *Better Ballistas*, unlocking $180^\circ$ sweeps and multi-trophy loading.

### Open Technical White Space (Unaddressed)

1. **Autonomous Ammo Routing from Linked Base Hoppers (`VikingWards` Integration)**:
   - *Current State*: Ballistas require manual player reload every 20 shots.
   - *White Space*: Ward-channeled pneumatic replenishment:
     - When situated within an active Ward territory (`VikingWards`), ballistas automatically pull bolts from designated ammo hoppers or nearby chests without player intervention.
     - Enables true automated fortress siege defense during prolonged late-game raids.

2. **Kinetic Mechanical Traps (Pit Traps, Falling Portcullises & Boulders)**:
   - *Current State*: Defense pieces are limited to passive spikes and ballistas.
   - *White Space*: Dynamic mechanical traps:
     - **False Floor Pit Trap**: Thatch trapdoors that drop heavy enemies into spiked pits when stepped on.
     - **Falling Portcullis**: Iron grid gates that drop upon tripwire trigger, severing enemy advance columns.
     - **Rolling Stone Chutes**: Lever-operated ramps dropping log rolls and boulders down mountain switchbacks into attacking mobs.

3. **Faction-Aware Automated Targeting (`VikingFactions` Integration)**:
   - *Current State*: Target selection relies on static single-trophy mounting.
   - *White Space*: Reputation-driven target filtering:
     - Turrets query the master `FactionManager`: any entity categorized as `Hostile` to the builder's faction is automatically acquired as a valid target.
     - Neutral visiting trade caravans or allied companion NPCs (`VikingAI`) pass freely without drawing ballista fire.

4. **Multi-Elevation Steep Depression Pitch & Gimbal Mounts**:
   - *Current State*: Fixed $20^\circ$ pitch prevents shooting downward from battlements.
   - *White Space*: Gimballed machicolation mounts:
     - Special machicolation overhanging piece allowing ballistas to depress pitch up to $-85^\circ$, targeting siege enemies hammering directly on the gatehouse foundations below.
