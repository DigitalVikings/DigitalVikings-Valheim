# Research Dossier: Stealth, Awareness & Sensory Perception

## 1. System Overview
Stealth and sensory perception in *Valheim* govern non-detected player infiltration, tactical ambush strikes, enemy awareness escalation, and creature alert propagation. The mechanic is designed to enable low-profile traversal across high-threat biomes (e.g. sneaking through the Plains or Mistlands at low equipment tiers), hunting skittish game (Deer, Birds), and landing high-damage stealth openers (`m_backstabBonus`, scaling from $3.0\text{x}$ on axes to $6.0\text{x}$ on knives).

Unlike dedicated immersive stealth sims (*Thief*, *Splinter Cell*) that evaluate dynamic shadow frustums, acoustic reverberation, and multi-stage investigative awareness states, vanilla Valheim operates on a simplified geometric line-of-sight and noise radius model. While lightweight and performant in open terrain, the system exhibits severe immersion breakdowns around player-constructed bases, subterranean dungeons, and multi-elevation environments.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Sensory perception, sneak mechanics, and detection logic are distributed across `Player.cs` (`UpdateStealth`), `Character.cs`, `BaseAI.cs` (`CanSeeTarget`, `CanHearTarget`), and `StealthSystem.cs`:

1. **Player Stealth Factor Kinetics (`Player.UpdateStealth`)**:
   - Evaluated on a throttled 0.5-second timer (`m_stealthFactorUpdateTimer > 0.5f`).
   - If the player is crouching (`IsCrouching()`), the target stealth factor is computed:
     $$F_{\text{stealthTarget}} = \text{Lerp}\left(0.5 + 0.5 \times L_{\text{light}},\; 0.2 + 0.4 \times L_{\text{light}},\; S_{\text{sneak}}\right)$$
     where $L_{\text{light}} = \text{StealthSystem.instance.GetLightFactor}(\vec{P}_{\text{center}})$ and $S_{\text{sneak}} \in [0, 1]$ is the Sneak skill factor.
   - If standing or running, $F_{\text{stealthTarget}} = 1.0f$.
   - The active factor smoothly transitions toward target via:
     $$F_{\text{stealth}} \leftarrow \text{MoveTowards}\left(F_{\text{stealth}},\; F_{\text{stealthTarget}},\; \frac{\Delta t}{4.0}\right)$$
   - Persisted over the network via `ZDOVars.s_stealth`.

2. **Visual Detection Geometry (`BaseAI.CanSeeTarget`)**:
   - Visual detection validates four sequential gates:
     1. Distance check: $D \le m\_\text{viewRange}$.
     2. Stealth distance gate: $D \le m\_\text{viewRange} \times F_{\text{stealth}}$.
     3. Field-of-View (FOV) cone: If unalerted, the angle between creature forward vector and target vector must be within $m\_\text{viewAngle}$ (typically $90^\circ$).
     4. Raycast obstruction: A single raycast from `m_eye.position` to target center point against `m_viewBlockMask` (`Default`, `static_solid`, `piece`, `terrain`).
     5. Mist occlusion: `ParticleMist.IsMistBlocked(eyePoint, targetCenter)` suppresses sightlines inside dense Mistlands fog unless equipped with `m_mistVision`.

3. **Acoustic Noise Radius (`BaseAI.CanHearTarget` & `Character.GetNoiseRange`)**:
   - Noise generation is omnidirectional and instant. Every physical action sets `m_noiseRange`:
     - Idle Standing: $0\,\text{m}$
     - Sneak Moving: $1\,\text{m}$
     - Walking: $4\,\text{m}$
     - Sprinting: $15\,\text{m}$
     - Melee Swing: $8\text{--}12\,\text{m}$
     - Mining / Tree Chopping: $30\text{--}40\,\text{m}$
   - In `BaseAI.CanHearTarget`, detection succeeds if:
     $$D \le m\_\text{hearRange} \quad \text{AND} \quad D < \text{target.GetNoiseRange}()$$
   - **Zero Acoustic Occlusion**: `CanHearTarget` executes zero raycasts. Sound passes through 2-meter solid stone walls, earthworks, and closed iron doors without attenuation.

4. **Ambush Multiplier & Stance Reset (`Character.Damage`)**:
   - If an enemy has not alerted (`!m_alerted`), hits inflict the weapon's `m_shared.m_backstabBonus` multiplier.
   - Once alerted, `m_alerted = true` is set globally across the entity. Alerted creatures alert nearby allies within alert radius, instantly collapsing stealth opportunities for the entire combat encounter.

---

### Technical Limitations & Observed Behaviors

1. **The Wall-Penetrating Hearing Glitch**:
   - Because `CanHearTarget` performs no physics obstruction check, creatures outside closed wooden or stone fortifications immediately detect players walking or crafting inside. A Troll outside a stone fortress hears a furnace or workbench 30 meters away through multiple solid stone walls and begins pounding the exterior masonry.

2. **Absence of Staged Suspicion (Binary Alert Flip)**:
   - Vanilla AI possesses only two awareness states: `Unaware` ($0$) and `Fully Alerted` ($1$).
   - There is no intermediary "Suspicious" or "Investigating" stage. The instant a line-of-sight raycast grazes the player's collision volume for a single frame, the enemy immediately acquires full combat lock-on, draws weapons, and initiates pathfinding.

3. **Global Light Sampling vs. Directional Shadows**:
   - `StealthSystem.GetLightFactor` queries ambient diurnal sky illumination and general point light proximity, but does not cast shadow rays. A player crouching in pitch-black shadow behind a solid pillar directly next to a torch is treated as having $L_{\text{light}} \approx 1.0f$, eliminating tactical shadow play.

4. **Linear Stamina Drain While Stationary**:
   - In vanilla, crouching while stationary drains 0 stamina, but moving in sneak mode drains stamina continuously regardless of speed or terrain slope, incentivizing awkward "inchworm" crouching pauses during long infiltrations.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**SecondaryAttacks**](https://thunderstore.io/c/valheim/p/sighsorry/SecondaryAttacks/) | *sighsorry* | Sneak Ambush Stance | Adds charged ambush strikes from stealth, scaling backstab windows and aggro reset radii based on Sneak skill. Code-only combat patch. |
| [**SNEAKer**](https://thunderstore.io/c/valheim/p/blacks7ar/SNEAKer/) | *blacks7ar* | Sneak Locomotion Velocity | Scales crouching walk speed directly with Sneak skill progression to reduce infiltration friction. Code-only patch. |
| [**Sneaky Viking**](https://thunderstore.io/c/valheim/p/Brutaliaa/Sneaky_Viking/) | *Brutaliaa* | Acoustic Noise Attenuation | Dynamically reduces movement noise radius based on character Sneak skill level. Code-only patch. |
| [**Valheim Stealth Opportunity**](https://thunderstore.io/c/valheim/p/Tchernobill/Valheim_Stealth_Opportunity/) | *Tchernobill* | Stealth Compendium & Training | Adds telemetry tracking in Hugin's Compendium to indicate when the player is in an active XP-yielding stealth position. Code-only UI patch. |
| [**NoStaminaSneak**](https://thunderstore.io/c/valheim/p/MrPurple6411/NoStaminaSneak/) | *MrPurple6411* | Stamina Cost Removal | Completely zeroes out stamina drain while moving in sneak mode. Code-only patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Sneak Locomotion Velocity** `[Covered by SNEAKer]`: Eliminating the crawling penalty at high Sneak skill levels.
- **Skill-Based Noise Scaling** `[Covered by Sneaky Viking]`: Scaling player footstep noise radii downward with skill progression.
- **Ambush Stance Priming** `[Covered by SecondaryAttacks]`: Primed melee ambush strikes that deliver specialized burst damage from stealth.

---

### Open Technical White Space (Unaddressed)

#### 1. Acoustic Structural Occlusion (`VikingPerception`)
- *Concept*: Introducing physics raycast acoustic attenuation through building pieces, doors, and terrain berms.
- *Mechanism*:
  - In `BaseAI.CanHearTarget`, before returning `true`, cast an acoustic probe raycast between target noise source and creature ear position.
  - Apply material attenuation penalties:
    - **Open Air / Foliage**: $0\,\text{dB}$ loss (100% transmission).
    - **Closed Wood Door / Thatch Wall**: $-6\,\text{dB}$ (reduces effective noise distance by 50%).
    - **Solid Stone / Core Wood / Ashstone Wall**: $-18\,\text{dB}$ (reduces effective noise distance by 85%).
    - **Underground Crypt / Dungeon Entrance**: $-24\,\text{dB}$ (complete acoustic isolation).
  - *Result*: Completely prevents exterior trolls and greydwarfs from becoming alerted by routine indoor footsteps and crafting behind closed fortress gates.

#### 2. Three-Stage Graduated Awareness Engine (`VikingAI` Sensory Bridge)
- *Concept*: Replacing the instant binary alert toggle with a continuous suspicion accumulator:
  $$\text{Awareness} \in [0.0, 1.0]$$
- *State Pipeline*:
  1. **Unaware ($[0.0, 0.35)$)**: Creature follows standard idle grazing or patrol routes.
  2. **Suspicious ($[0.35, 0.75)$)**: Creature pauses, turns head toward the detected sound or fleeting silhouette (`AIMethodDelegates.LookAt`), and enters an investigative wandering state.
  3. **Alerted ($[0.75, 1.0]$)**: Visual or acoustic confirmation triggers full combat stance, war cries, and pack alert propagation.
- *Advantage*: Introduces tactical tension where players who briefly enter a peripheral sightline can dive behind cover to let the creature's suspicion decay back to zero.

#### 3. Diversionary Decoys & Pebble Tosses
- *Concept*: Allowing players to throw stones, pinecones, or unlit torches to create artificial noise sources at target locations, drawing suspicious guards away from fortress gates or burial chamber corridors.
