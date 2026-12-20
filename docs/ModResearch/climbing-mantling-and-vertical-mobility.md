# Valheim Research Dossier: Climbing, Mantling & Vertical Mobility

## 1. System Overview
Vertical mobility and environmental traversal in Valheim govern how players explore rugged wilderness biomes—from sheer Black Forest coastal bluffs and Mountain glacial cliffs to Mistlands jagged crags. Handled through `Character.cs`, `Player.cs`, and `CharacterController`, locomotion relies on a grounded raycast state machine that evaluates slope angles, sliding friction, stamina-gated jumping, and falling velocity damage.

Despite the mountainous topography of Norse mythology, vanilla Valheim features severely constrained vertical locomotion: characters cannot grab ledges or pull themselves up (zero mantling), any slope steeper than $38^\circ$ initiates a helpless downward slide, and scaling mountain peaks relies on an immersion-breaking exploit ("mountain-goating") where players spam jump diagonally across triangular polygon seams. The game completely lacks climbing ropes, pitons, or ledge-grabbing mechanics.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Locomotion physics are computed inside `Character.FixedUpdate` and `Player.UpdateStats`:

1. **Slope Angle & Slide Checks**:
   - The engine queries the ground normal beneath the character collider:
     $$\cos(\theta) = \hat{n}_{\text{ground}} \cdot \hat{u}_{\text{up}}$$
   - If $\theta > m_{\text{maxSlopeAngle}}$ (typically $38^\circ$ to $45^\circ$), `m_sliding` is set to `true`.
   - While sliding, forward movement inputs are overridden by gravity slope vectors, and stamina regeneration is completely halted.

2. **Jump Impulse & Stamina Gating (`Character.Jump`)**:
   - Jumping applies an instantaneous upward velocity impulse (`m_jumpForce = 8f`) and consumes $10$ stamina (`m_jumpStaminaUsage`).
   - If jumping while traversing an incline, stamina consumption increases dramatically. If stamina drops to zero, the player cannot initiate a jump, sliding down the mountain into predator-infested valleys.

3. **Binary Ledge Collision (Zero Mantling)**:
   - When a character's capsule collider contacts a horizontal ledge during a jump, the engine checks for standing space directly beneath the character's feet.
   - If the ledge is even $0.05$m higher than the character's maximum jump vertex, the character impacts the vertical wall collider and falls back down. **There is no animation, bone IK, or trigger for grabbing the ledge with hands**.

4. **Clamped Fall Damage**:
   - Falling damage scales quadratically with impact velocity but is hard-clamped at $100$ damage (`DamageText.ShowText(Falling)`). Players with late-game food pools ($>150$ HP) can survive terminal-velocity falls from the stratosphere.

### Technical Limitations
- **The "Mountain-Goat" Seam Exploit**: Because vanilla climbing lacks mechanical support, the only way to scale mountains without a pickaxe is exploiting polygon vertex seams: repeatedly tapping jump while looking sideways along terrain triangulation creases to reset ground contact frames.
- **Total Absence of Mantling or Vaulting**: Characters cannot vault over low $1$-meter stone walls or pull themselves out of water onto docks. Swimming players who encounter a wooden pier $0.1$m above the waterline are trapped in water until they drown or find a shallow ramp.
- **Zero Mountaineering Tools**: The game lacks authentic alpine exploration gear: hemp climbing ropes, iron pitons, grapples, or ice climbing axes.
- **Punitive Slope Stamina Starvation**: Running up a moderate $30^\circ$ incline drains stamina at triple the baseline rate, leaving players breathless and helpless upon encountering wolves or drakes at the crest.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Quads Parkour** | [Quads_Lab](https://thunderstore.io/c/valheim/p/Quads_Lab/Quads_Parkour/) | Full parkour locomotion suite & wall running | Adds ledge grabs, shimmying, wall runs, vaulting, rolling, and a dedicated parkour stamina bar. | High-intensity arcade mobility; feels closer to *Assassin's Creed* than deliberate Viking exploration. |
| **SmoothClimbing** | [HansenbansenTeam](https://thunderstore.io/c/valheim/p/HansenbansenTeam/SmoothClimbing/) | Free-surface climbing & ledge mantling | Implements surface climbing with hand/foot IK placements, weight shifting, and mantle transitions. | Excellent immersion; can occasionally desync when climbing fast-moving vehicles or dynamic pieces. |
| **ValheimClimbingMod** | [Rotceh999](https://thunderstore.io/c/valheim/p/Rotceh999/ValheimClimbingMod/) | Stamina-drained vertical cliff scaling | Breath of the Wild style climbing on trees, rocks, and walls with stamina drain. | Foundational climbing proof-of-concept, but suffers from animation stiffness during ledge mantle exits. |
| **SureFooted** | [Various](https://thunderstore.io/c/valheim/p/SureFooted/SureFooted/) | Slope slide mitigation & slope climbing | Increases max slope threshold up to 60° without slipping or excessive stamina drain. | Simple physics scalar patch; does not add physical hand holds or climbing equipment. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Ledge grabbing and mantling over walls (*SmoothClimbing*, *Quads Parkour*).
- Surface climbing with stamina drain (*SmoothClimbing*, *ValheimClimbingMod*).
- Reducing sliding friction on steep mountain slopes (*SureFooted*).

### Open Architectural White Space
- **Diegetic Ledge Mantling for Swimmers & Vaulting**:
  - Surgical patch in `Player.Update` enabling contextual mantling: when swimming near a dock or jumping toward an obstacle within chest height ($1.2$m), pressing Space triggers a two-handed pull-up animation, seamlessly lifting the character onto dry footing.
- **Mountaineering Ropes & Throwing Grapples**:
  - Craftable hemp climbing rope with an iron grapple hook: aiming at a high rock ledge or wooden palisade and throwing launches a physical rope down the cliff face. Interacting with the rope lets players ascend smoothly without stamina panic.
- **Ice Climbing Axes & Crampons (`VikingWeapons`)**:
  - Equipping dual iron climbing picks to scale sheer glacial ice walls in the Mountains and Deep North, consuming stamina per strike while providing stable anchoring points against blizzards.
- **Tethered Belaying for Exploration Pairs**:
  - Two players tying off to a shared climbing rope: if the lead climber slips on a mountain cliff, the anchored anchor-man catches the fall, preventing fatal slides into chasms.
