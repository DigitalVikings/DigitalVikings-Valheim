# Melee Combat Mechanics, Stagger, Parrying & Hitboxes in Valheim

## 1. System Overview

Melee combat forms the bedrock of martial interaction in *Valheim*. Armed with axes, swords, clubs, polearms, spears, knives, and shields, players engage hostile adversaries in real-time third-person combat. Mechanics combine stamina-metered weapon swinging, directional positioning, multi-step attack animation chains, timed parrying, and poise/stagger interruption windows.

Despite its responsive physics and impactful sound feedback, Valheim’s melee engine contains severe geometric flaws: elevation disconnects when fighting on inclines (the infamous "slope combat" bug where horizontal swings whiff over enemies below the player), rigid animation commitments that lock character rotation, binary 250ms parry windows that scale poorly with high-difficulty world modifiers, and multi-target damage penalties that dilute weapon strikes across low-threat grass and debris.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Melee combat is driven by the following C# classes:
- **`Attack.cs`**: Governs weapon swing execution, animation timing, stamina deduction, and hit detection:
  - `GetMeleeAttackDir(out Transform originJoint, out Vector3 attackDir)`: Samples player forward direction and camera aim direction, then clamps vertical rotation by `m_maxYAngle`:
    $$\vec{v}_{\text{aim}} = \text{RotateTowards}(\vec{v}_{\text{forward}}, \vec{v}_{\text{camera}}, \theta_{\text{maxYAngle}})$$
  - `DoMeleeAttack()`: Sweeps multiple spherical casts (`Physics.SphereCastNonAlloc`) across an arc (`m_attackAngle`, step $4^\circ$) originating from `originJoint.position + Vector3.up * m_attackHeight`.
  - Cleave / Multi-Target Split: In vanilla, if a swing contacts multiple targets, total damage is split among all hit colliders unless `m_multiHit` is enabled on the weapon.
- **`Humanoid.BlockAttack(HitData hit, Character attacker)`**:
  - Validates blocker facing: must face incoming hit direction ($\vec{d}_{\text{hit}} \cdot \vec{d}_{\text{forward}} \le 0$).
  - Timed Parry Check:
    $$\text{IsParry} = (\text{TimedBlockBonus} > 1.0) \land (\text{m\_blockTimer} \ge 0) \land (\text{m\_blockTimer} < 0.25\,\text{s})$$
  - If timed within 250ms, block power is multiplied by `m_shared.m_timedBlockBonus` (typically $1.5\text{x}$ to $2.5\text{x}$ on bucklers and round shields).
  - Stagger Threshold: Applies `AddStaggerDamage(staggerDmg)`. If cumulative stagger exceeds character limit, the blocker enters a vulnerable stagger state; if parry succeeds and blocker does not stagger, `attacker.Stagger(-hit.m_dir)` is invoked.

### Technical Limitations & Observed Behaviors
1. **The Incline "Slope Combat" Disconnect**:
   - Because `Attack.GetMeleeAttackDir` clamps pitch by `m_maxYAngle` (often clamped to $20^\circ$ or $0^\circ$ on specific weapons), players cannot angle weapon swings downwards along steep slopes.
   - When facing wolves, drakes, or greydwarves situated on mountainsides or ravines, weapon spherecasts fly directly above the target’s bounding box, resulting in complete whiffs despite aiming crosshairs directly at the creature.
2. **Debris & Grass Cleave Splitting**:
   - Vanilla damage splitting divides weapon damage by the total number of hit entities. Striking a Troll while the weapon's outer spherecast clips a small bush or wooden fence post halves the damage dealt to the Troll.
3. **Rigid Animation Turning Lock**:
   - Starting a melee attack locks the character's facing direction. Players cannot adjust their aim mid-swing to track dodging or circling targets, favoring static kiting over fluid directional fencing.
4. **Binary Difficulty Scaling vs Parry Capacity**:
   - On "Hard" or "Very Hard" world settings, enemy damage scales up to $+100\%$ ($2.0\text{x}$), but shield block armor and parry multipliers remain unchanged.
   - As a result, mid-game shields become mathematically incapable of parrying standard attacks without triggering instant blocker stagger, rendering parrying obsolete on high difficulties.
5. **Combo Chain Reset on Whiff**:
   - Missed swings reset combo progression, preventing players from strategically buffering third-hit finisher attacks before closing distance.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Slope Combat Assistance](https://thunderstore.io/c/valheim/p/Digitalroot/Slope_Combat_Assistance/)** | *Digitalroot* | Removes pitch angle clamping on melee attacks, allowing players to swing up and down along terrain inclines. | Harmony prefix/postfix on `Attack.GetMeleeAttackDir`. |
| **[PPR (Perfect Parry & Reflect)](https://thunderstore.io/c/valheim/p/LJS/PPR/)** | *LJS* | Adds skill-based tiered parry windows, active damage reflection, and ranged projectile deflection counters. | Harmony patch intercepting `Humanoid.BlockAttack` and `Projectile.FixedUpdate`. |
| **[ParryAndDodgeConfig](https://thunderstore.io/c/valheim/p/Spazz/ParryAndDodgeConfig/)** | *Spazz* | Configurable parry window timing ($10\,\text{ms}$ to $2000\,\text{ms}$) and dodge roll invulnerability frame duration. | Harmony patch on `Humanoid.BlockAttack` timing checks. |
| **[Parry Rebalanced for Very Hard](https://thunderstore.io/c/valheim/p/ScottDark/Parry_Rebalanced_for_Very_Hard/)** | *ScottDark* | Dynamically offsets incoming damage scaling during parry calculations on Hard/Very Hard difficulty presets. | Harmony patch modifying `HitData` before block armor subtraction. |
| **[ParryStrike](https://thunderstore.io/c/valheim/p/narukami/ParryStrike/)** | *narukami* | Allows timed offensive weapon attacks to parry incoming strikes, enabling weapon clashes without shields. | Custom combat trigger hooking `Attack.DoMeleeAttack` into block resolution. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Slope Angle Pitch Uncapping**: Solved by *Digitalroot/Slope Combat Assistance*, allowing downward vertical swings.
- **Configurable Parry Window Duration**: Solved by *ParryAndDodgeConfig*, accommodating varying player reflexes and latency.
- **Difficulty-Scaled Block Parity**: Addressed by *ScottDark*, restoring parry utility on hardcore difficulty presets.

### Open Technical White Space (Unaddressed)

1. **Intelligent Destructible Filtering in Cleave Splitting (`VikingLib` Integration)**:
   - *Current State*: Clipping grass or a sapling splits attack damage across all targets equally.
   - *White Space*: Primary target prioritization in `DamagePipeline` Phase 2 (`AttackerModifiers`):
     - Filter struck colliders: full damage is delivered to character entities (`Character`); inanimate foliage and minor destructibles receive incidental damage without stealing the attack's primary kinetic force.

2. **Directional Momentum & Dynamic Facing Tracking**:
   - *Current State*: Character direction is 100% locked during the wind-up and release frames.
   - *White Space*: Partial yaw correction:
     - Allow up to $30^\circ/\text{s}$ camera-aligned yaw rotation during the wind-up phase, enabling fluid tracking of flanking wolves without completely eliminating wind-up commitment.

3. **Graduated Parry Precision Tiers (Flash Parries vs Guard Counters)**:
   - *Current State*: Binary parry: either inside $250\,\text{ms}$ (full parry bonus and counter stagger) or outside (flat block).
   - *White Space*: Two-tiered graduated parry engine:
     - **Frame-Perfect Flash Parry ($< 100\,\text{ms}$)**: Consumes zero stamina, reflects $30\%$ damage, and extends enemy stagger duration by $+1.0\,\text{s}$.
     - **Standard Timed Block ($100 - 300\,\text{ms}$)**: Standard vanilla parry bonus.
     - **Imperfect Late Block ($> 300\,\text{ms}$)**: Standard passive block armor.

4. **Weapon Clashing & Mutual Stagger**:
   - *Current State*: Two characters swinging simultaneously simply trade damage.
   - *White Space*: Weapon blade collision:
     - When two melee spherecasts intersect during active release frames, trigger a blade clash spark effect: both attacks cancel out, both combatants suffer minor pushback, and no health is drained, creating high-intensity martial dueling.
