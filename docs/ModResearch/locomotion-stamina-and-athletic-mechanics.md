# Player Locomotion, Stamina, Athletics & Movement in Valheim

## 1. System Overview

Locomotion and athletic exertion in *Valheim* define physical traversal across rugged Scandinavian terrain (`Character.cs`, `Player.cs`). Movement encompasses walking, sprinting, jumping, swimming, sneaking, slope sliding, and dodge-rolling. Each athletic action is strictly metered by a shared stamina pool, which recharges non-linearly when idle or walking, but halts completely during swimming, jumping, attacking, blocking, or carrying encumbering loads.

Stamina management operates as the fundamental constraint in both exploration and combat: draining stamina to zero while swimming triggers immediate drowning health loss; depleting stamina during combat leaves the player unable to sprint, jump, attack, or dodge-roll; and traversing steep mountain slopes drains stamina exponentially or triggers uncontrollable downhill sliding.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Locomotion and exertion are governed by the following components:
- **`Player.UpdateStats(float dt)`**: The primary per-frame stamina loop:
  - Regeneration Formula: Stamina regenerates faster as current stamina depletes:
    $$R_{\text{stamina}} = \left(R_{\text{base}} + \left(1.0 - \frac{S}{S_{\text{max}}}\right) \times R_{\text{base}} \times M_{\text{time}}\right) \times M_{\text{state}}$$
    where $M_{\text{state}} = 0.0$ if swimming, attacking, dodging, wall-running, or encumbered, and $0.8$ while actively blocking.
  - Delay Timer: Every action that consumes stamina resets `m_staminaRegenTimer = 1.0f`, enforcing a 1-second delay before regeneration begins.
- **`Character.Jump()`**: Executes vertical impulse:
  - Consumes flat stamina (`m_jumpStaminaUsage = 10f`), scaled by Jump skill level.
  - Applies vertical force $\vec{v}_{\text{jump}} = \text{Vector3.up} \times v_{\text{up}}$.
- **`Character.UpdateSwimming(float dt)`**:
  - Drains continuous stamina when moving through water ($> 1.2\,\text{m}$ depth).
  - When stamina reaches $0.0$, inflicts $5\%$ max HP drowning damage per second, preventing diving or underwater salvage.
- **`Character.UpdateGroundContact()`**:
  - Slope angle clamping: If ground incline exceeds character max slope ($45^\circ$, or $38^\circ$ on specific terrain surfaces), the character loses traction and slides downward, burning stamina during any attempt to run uphill.

### Technical Limitations & Observed Behaviors
1. **The Single-Pool Exertion Paradox**:
   - Sprinting, jumping, swimming, mining, chopping wood, swinging weapons, blocking, and dodging all consume the exact same stamina pool.
   - Running across a meadow to engage a Greydwarf leaves the player with zero stamina upon arrival, forcing awkward 5-second pauses where both combatants circle each other waiting for stamina bars to recharge.
2. **Instant Drowning & Lack of Underwater Diving**:
   - The water surface acts as a rigid 2D plane. Characters cannot dive beneath the waves to retrieve drowned metal cargo, harvest benthic shellfish, or swim into submerged caverns.
   - Running out of stamina in water triggers lethal drowning within 20 seconds, with no floating rest state or buoyancy aids.
3. **The 38-Degree Slope Slide Trap**:
   - Valheim's mountainous topography frequently generates inclines between $40^\circ$ and $60^\circ$.
   - Stepping on slopes steeper than $38^\circ$ breaks friction: the player slides backward, and jumping uphill consumes massive stamina for almost zero forward progress.
4. **"Valheim Pinkie" Hold-Sprint Fatigue**:
   - Vanilla requires continuously holding down `Left Shift` to sprint and `Left Ctrl` to sneak. Over long exploratory voyages spanning dozens of in-game days, this creates physical finger strain.
5. **Rigid Encumbrance Cliff**:
   - Carrying $300.1$ units of weight instantly halts stamina regeneration and imposes continuous stamina drain on movement, completely immobilizing the player if stamina reaches zero.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[SwimmingReworked](https://thunderstore.io/c/valheim/p/Dzk/SwimmingReworked/)** | *Dzk* | Overhauls swimming: removes instant drowning, adds floating stamina rest, underwater diving via CTRL, and an oxygen meter. | Harmony patch intercepting `Character.UpdateSwimming` and camera clipping. |
| **[Combat Stamina Mod](https://thunderstore.io/c/valheim/p/V2/Combat_Stamina_Mod/)** | *V2* | Splits stamina into two distinct pools: Green Bar for combat/tools, Yellow Bar for athletic movement (sprint/jump/swim). | Custom GUI HUD bar and dual-pool resource manager. |
| **[SureFooted](https://thunderstore.io/c/valheim/p/Hex_Viking/SureFooted/)** | *Hex_Viking* | Increases steep slope traction, allowing players to brace and climb slopes up to 60° without endless sliding. | Prefix patch modifying `Character.m_maxSlope`. |
| **[ToggleMovementMod](https://thunderstore.io/c/valheim/p/GetOffMyLawn/ToggleMovementMod/)** | *GetOffMyLawn* | Toggleable sprint and sneak keys, directional camera auto-run, and stamina threshold safeguards. | Input listener patch intercepting `Player.SetMoveDir`. |
| **[StaminaExtended](https://thunderstore.io/c/valheim/p/shudnal/StaminaExtended/)** | *shudnal* | Granular configuration over linear regeneration, surface-dependent friction speeds, and athletic costs. | Code-only patch on `Player.UpdateStats`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Underwater Diving & Oxygen**: Solved by *SwimmingReworked* and *VikingsDoSwim*, unlocking subterranean aquatic exploration.
- **Dual Combat/Athletic Stamina Bars**: Solved by *Combat Stamina Mod*, decoupling running from weapon swinging.
- **Steep Incline Traction**: Solved by *SureFooted*, eliminating slope slide frustrations.
- **Sprint Toggle Ergonomics**: Solved by *ToggleMovementMod*.

### Open Technical White Space (Unaddressed)

1. **Parkour Mantling, Ledge Grabbing & Wall Scrambling (`VikingLocomotion`)**:
   - *Current State*: Jumping against a 2-meter chest-high stone ledge causes the player to bump head-on and slide back down.
   - *White Space*: Contextual ledge mantling:
     - Detect vertical obstacle lip via forward raycasts at chest height ($1.2\,\text{m}$ to $2.0\,\text{m}$).
     - If player jumps while pressing forward against a climbable ledge, trigger a smooth root-motion hoist animation, pulling the character onto the roof or palisade walkway.
     - Revolutionizes base defense, fortress traversal, and mountain crag navigation.

2. **Athletic Momentum, Skidding & Sprint Turning Inertia**:
   - *Current State*: Player changes direction instantaneously at $90^\circ$ angles with zero momentum decay.
   - *White Space*: Physical running momentum:
     - High-speed sprinting builds kinetic inertia.
     - Sharp $180^\circ$ turns trigger a brief dirt-skidding friction frame, rewarding smooth rhythmic pathing through dense forests.

3. **Graduated Exhaustion & Diegetic Audio Cues**:
   - *Current State*: Stamina depletion is indicated only by a flashing 2D UI bar.
   - *White Space*: Diegetic sensory feedback:
     - Stamina $< 20\%$: Character emits heavy audible breathing and gasping sounds; camera FOV subtly compresses ($0.95\text{x}$) to simulate tunnel vision.
     - Drowning: Screen pulses blue with heartbeat audio and water splash choking effects before health damage ticks.

4. **Surface-Dependent Locomotion & Road Velocity Bonuses**:
   - *Current State*: Walking on paved stone roads provides the exact same movement speed as trudging through knee-deep swamp sludge or deep snow.
   - *White Space*: Material terrain friction matrix:
     - Paved stone roads (`StoneFloor`, `PavedRoad`): $+15\%$ sprint speed, $-20\%$ run stamina drain, incentivizing road construction between settlements.
     - Deep Mountain snow without snowshoes: $-30\%$ speed, $+25\%$ stamina use.
     - Swamp muck: $-20\%$ speed unless jumping across elevated tree roots.
