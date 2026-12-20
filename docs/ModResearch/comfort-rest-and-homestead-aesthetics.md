# Comfort, Rest & Homestead Aesthetics in Valheim

## 1. System Overview

Base building in *Valheim* is mechanically rewarded through the Comfort and Rested system (`SE_Rested.cs`). The game encourages players to construct fortified domestic living spaces containing decorative luxury furniture (beds, seating, tables, carpets, banners, hot tubs, braziers, armor stands) rather than spartan functional outposts.

Resting inside a sheltered base with a campfire accumulates the "Resting" state. After waiting for 20 continuous seconds undisturbed by enemies or harsh weather, the player receives the "Rested" status effect (`SE_Rested`). The Rested buff is the single most potent baseline enhancement in Valheim, granting $+50\%$ stamina regeneration, $+100\%$ health regeneration, $+100\%$ Eitr regeneration, and a $+50\%$ global skill experience bonus. The comfort level of the homestead directly determines how long this buff endures, extending the duration from 8 minutes at Comfort 1 up to 25+ minutes at maximum endgame luxury.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Comfort mechanics are governed by the following C# classes:
- **`SE_Rested.cs`**: The status effect deriving from `SE_Stats`:
  - Duration Formula: Base duration is $300\,\text{s}$ (5 minutes) plus $60\,\text{s}$ per comfort level above 1:
    $$\text{Duration} = 300\,\text{s} + (\text{ComfortLevel} - 1) \times 60\,\text{s}$$
  - Evaluates comfort via `CalculateComfortLevel(bool inShelter, Vector3 position)`:
    - Base comfort starts at 1. If `inShelter` is true, increments by 1.
    - Queries all pieces within a strict 10-meter radius via `Piece.GetAllComfortPiecesInRadius(position, 10f, s_tempPieces)`.
    - Sorts pieces via `PieceComfortSort(Piece x, Piece y)` by group (`m_comfortGroup`), then by value (`GetComfort()`), then by name.
    - Iterates candidates: if two pieces share the same non-zero `m_comfortGroup` (e.g., two different chairs, or a bench and a stool) or share the same prefab name (e.g., two wolf rugs), only the highest comfort piece is counted.
- **`Piece.cs`**: Contains piece metadata:
  - `m_comfort`: The integer comfort bonus provided (typically 1 to 3).
  - `m_comfortGroup`: Enum defining mutual exclusion (Beds, Seating, Tables, Rugs, Warmth, etc.). Group 0 allows multiple unique items to stack.
- **`Player.UpdateEnvStatusEffects()`**:
  - Requires `flag13` to be satisfied: not sensed by enemies, sitting or sheltered, not cold/freezing, not wet (unless near cozy area), not burning, and near fire.
  - Requires resting for 20 seconds continuously before converting `SE_Resting` into `SE_Rested`.

### Technical Limitations & Observed Behaviors
1. **The 10-Meter "Comfort Closet" Cramming Paradox**:
   - Because `Piece.GetAllComfortPiecesInRadius` queries a rigid 10-meter Euclidean sphere centered on the player's position, players are heavily incentivized to cram every luxury item in the game (throne, round table, deer rug, wolf rug, lox rug, dragon bed, hot tub, banner, armor stand) into a tiny $4 \times 4\,\text{m}$ closet directly behind or under their bed.
   - Spreading furniture organically across an architecturally realistic estate (e.g., dining hall on one side, sleeping quarters on the other, bathhouse outside) dramatically degrades the comfort score at any single location.
2. **Duration-Only Progression Scaling**:
   - Comfort level exclusively scales buff longevity ($+60\,\text{s}$ per level). It does not alter potency.
   - Sitting on a dirt floor by a crude campfire provides the exact same $+50\%$ stamina regen and $+100\%$ health regen as sleeping in a royal gilded marble palace; the only difference is the frequency with which the player must return to rest.
3. **The 20-Second AFK Friction**:
   - Acquiring the Rested buff requires standing or sitting idle for 20 real-time seconds. If an enemy alerts outside, or if smoke drifts over the player's head, the timer resets to zero, causing repetitive friction before departing on expeditions.
4. **No Functional Room Differentiation**:
   - The engine does not evaluate wall enclosures, room boundaries, or architectural themes. A throne placed directly next to an iron blast furnace in a workshop contributes the same comfort as a throne placed in a banquet hall.
5. **Doorway Threshold Rest State Stutter**:
   - Walking across a doorway threshold where shelter flickers on and off causes `SE_Resting` to rapidly mount and unmount, creating audio clicking and HUD icon spam.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Comfort Tweaks](https://thunderstore.io/c/valheim/p/Smoothbrain/Comfort_Tweaks/)** | *Smoothbrain* | Deeply configurable comfort multipliers (health, stamina, Eitr, XP gain), removal of roof requirements, resting potions, and nearby comfort HUD lists. | Harmony patch intercepting `SE_Rested` calculations and UI rendering. |
| **[LiveComfort](https://thunderstore.io/c/valheim/p/grogui/LiveComfort/)** | *grogui* | Real-time comfort calculation eliminating placement delays, instant shelter triggering under roofs, and doorway rest flicker smoothing. | Client-side optimization patch on `SE_Rested` and shelter raycasts. |
| **[ComfortHelper](https://thunderstore.io/c/valheim/p/koendertjh/ComfortHelper/)** | *koendertjh* | Categorized Comfort build tab showing active vs overridden furniture, checklist of missing pieces, and `/comfort` inspection command. | Custom GUI window and piece registry inspection. |
| **[InstantRest](https://thunderstore.io/c/valheim/p/zopthemop/InstantRest/)** | *zopthemop* | Bypasses the 20-second resting delay, granting the Rested buff the instant the player sits down in a comfortable zone. | Prefix patch shortening `Player.m_restingTimer`. |
| **[Comfortable](https://thunderstore.io/c/valheim/p/Crystal/Comfortable/)** | *Crystal* | Configurable radii for comfort search (expanding beyond 10 meters) and customizable base/per-level duration scaling. | Code-only patch on `SE_Rested.c_ComfortRadius`. |
| **[ComfortViewReforged](https://thunderstore.io/c/valheim/p/AugusDogus/ComfortViewReforged/)** | *AugusDogus* | Renders 3D colored wireframe spheres showing exact comfort coverage radii for all placed base furniture. | In-game debug gizmo overlay renderer. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Instant Resting Delay Removal**: Solved by *InstantRest* and *LiveComfort*, eliminating the 20-second wait.
- **Radius Customization**: Addressed by *Crystal/Comfortable*, allowing admins to expand comfort reach to 20+ meters.
- **Furniture UI Audit & Override Detection**: Solved by *ComfortHelper*, clarifying which items conflict in the same group.

### Open Technical White Space (Unaddressed)

1. **Cellular Enclosure & Whole-House Comfort Propagation (`RestedRites` Integration)**:
   - *Current State*: Comfort is evaluated within a rigid 10-meter sphere, forcing "comfort closets".
   - *White Space*: Whole-building comfort sharing:
     - When inside a fully enclosed structure (`InShelter() == true`), aggregate all comfort pieces located anywhere inside the connected building piece graph (`WearNTear` continuous structure).
     - Players can design multi-wing manors: placing a grand feasting table in the great hall, a throne in the receiving room, and a master bed in the loft distributes comfort across the entire home without radius cramming.

2. **Qualitative Rested Buff Specialization (The "Homestead Aura")**:
   - *Current State*: Rested buff provides identical numerical bonuses regardless of how comfort was acquired.
   - *White Space*: Archetype-specialized comfort bonuses using `VikingLib`'s `CharacterStatManager`:
     - **Skald's Hearth (High Banners & Instruments)**: Rested buff grants $+15\%$ Eitr regeneration and $+25\%$ faster stamina recovery.
     - **Warrior's Hall (Armor Stands & Trophies)**: Rested buff grants $+10\%$ physical damage mitigation and $+10\%$ stagger threshold.
     - **Artisan's Quarters (Tools & Fine Tables)**: Rested buff grants $-20\%$ stamina use during mining, woodcutting, and building.

3. **Homestead Cleanliness, Lighting & Decay Deterioration**:
   - *Current State*: Furniture provides maximum comfort even if covered in thick dust, situated in pitch darkness, or water-damaged to 50% health.
   - *White Space*: Environmental comfort modifiers:
     - Water-damaged furniture (rain-exposed pieces below 50% HP) loses comfort bonuses until repaired with a hammer.
     - Unlit rooms at night inflict a $-2$ comfort penalty, rewarding players for keeping sconces and hearth fires fueled.

4. **Diegetic Rest Activities & Household Mini-Interactions**:
   - *Current State*: Resting consists of standing completely motionless or pressing 'X' to sit.
   - *White Space*: Active homestead rituals:
     - Drinking mead at a banquet table with clan members applies an instant comfort surge.
     - Resting near a playing Skald companion (`VikingAI`) accelerates rested timer progression and grants unique morale audio lines.
