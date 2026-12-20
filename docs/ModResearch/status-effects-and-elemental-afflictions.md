# Status Effects, Elemental Afflictions & Buff Architectures in Valheim

## 1. System Overview

Status effects in *Valheim* provide continuous buffs, debuffs, and environmental states on characters via the Status Effect Manager (`SEMan.cs`). The game leverages status effects for positive character states (e.g., `SE_Rested`, active Forsaken Powers like `SE_Eikthyr`, potion meads like `SE_MeadHealing` and `SE_FrostResist`), environmental triggers (`SE_Wet`, `SE_Cold`, `SE_Freezing`, `SE_Shelter`, `SE_Smoked`), and combat conditions (burning DoTs, poison ticks, frost slows, stagger, adrenaline).

Despite being fundamental to survival, the vanilla status effect pipeline contains architectural flaws: status effects are completely non-serialized across game sessions, meaning logging out wipes all active buffs, mead durations, and debuffs; effects do not support stacking or independent duration slices; and UI presentation is an unorganized horizontal row that clips across screen boundaries.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The status effect system is implemented through the following components:
- **`SEMan.cs`**: The status effect manager attached to every `Character` entity:
  - Maintains `List<StatusEffect> m_statusEffects` and `HashSet<int> m_statusEffectsHashSet`.
  - Adding effects via `AddStatusEffect(int nameHash, ...)`:
    - Queries `GetStatusEffect(nameHash)`. If the effect is already active, it rejects the new instance or calls `ResetTime()` if `resetTime == true`.
    - Instantiates a clone via `statusEffect.Clone()`, calls `Setup(m_character)`, and appends to the internal list.
  - Updates all active effects per frame: `UpdateStatusEffect(float dt)`.
- **`StatusEffect.cs` & `SE_Stats.cs`**:
  - `StatusEffect.cs`: The abstract base class handling lifetime (`m_ttl`, `m_time`), tick messages, and visual effect bindings (`m_startEffect`, `m_stopEffect`).
  - `SE_Stats.cs`: The core gameplay implementation defining modifiers for health/stamina/Eitr regen, damage resistances, armor modifications, attack stamina costs, carry weight, and skill bonuses.
- **`Player.Save(ZPackage pkg)`**:
  - The persistence boundary: serializes inventory, skills, appearance, recipes, and custom data.
  - **Zero Serialization of `SEMan`**: Status effects are completely omitted from the player binary save stream.

### Technical Limitations & Observed Behaviors
1. **The Logout Wipe Exploit & Penalty**:
   - Because `Player.Save` does not persist `SEMan`, logging out instantly purges every active status effect.
   - *Exploit Vector*: Players afflicted with lethal Swamp poison or Ashlands lava burns can simply press escape and log out to completely clear the damage over time without dying.
   - *Penalty Vector*: Logging out to take a break immediately deletes remaining 20-minute Rested buffs, 10-minute elemental resistance meads, and active Forsaken Powers, while preserving the Forsaken Power cooldown timer.
2. **Binary Non-Stacking Architecture**:
   - `SEMan.AddStatusEffect` checks `GetStatusEffect(nameHash) != null`. If present, it cannot stack.
   - Re-applying a poison or bleed attack merely resets the timer or is ignored; it cannot accumulate intensity slices or distinct source layers.
3. **Bloodless Entity Bleed Vulnerability**:
   - Vanilla `SE_Stats` lacks semantic validation of entity anatomy. Applying bleed status effects to skeletons, stone golems, or automatons succeeds without resistance checks unless specifically patched.
4. **Ad-Hoc UI Overflow**:
   - Active status effects render in a single horizontal strip below the minimap. In heavily buffed endgame combat (Rested + Mead + Barley Wine + Lingering Stamina + Forsaken Power + Shelter + Campfire), status icons overflow past the center of the screen, obscuring combat crosshairs.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[CompactStatusEffects](https://thunderstore.io/c/valheim/p/Marins/CompactStatusEffects/)** | *Marins* | Modern vertical HUD column layout for active buffs and debuffs with circular countdown timers and layout editor. | Client-side GUI overhaul replacing `Hud.UpdateStatusEffects`. |
| **[StatusEffectMonitor](https://thunderstore.io/c/valheim/p/abozos/StatusEffectMonitor/)** | *abozos* | Customizable readiness HUD bar displaying active vs expired survival buffs (Rested, foods, resistance meads). | Client-side status monitoring UI overlay. |
| **[ExtendedStatusEffects](https://thunderstore.io/c/valheim/p/ValkyrieMods/ExtendedStatusEffects/)** | *ValkyrieMods* | JSON-driven custom status effect creator allowing configuration of damage multipliers, stealth, and regen stats. | Dynamic status effect factory injecting new prefabs into `ObjectDB`. |
| **[LoadoutBuffs](https://thunderstore.io/c/valheim/p/Algo7/LoadoutBuffs/)** | *Algo7* | Allows players to bind custom status effect passives and stat bonuses to individual equipment loadout slots. | Custom piece/inventory extension patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Status Effect HUD Layout & Timers**: Solved by *CompactStatusEffects*, resolving icon overflow.
- **Declarative Custom Status Effect Creation**: Solved by *ExtendedStatusEffects* via JSON definitions.

### Open Technical White Space (Unaddressed)

1. **Persistent Status Effect Serialization Across Sessions**:
   - *Current State*: Logging out clears all status effects.
   - *White Space*: Non-invasive `Player.m_customData` persistence:
     - On player logout (`Player.Save` / `Player.OnDestroy`), serialize all active `StatusEffect` instances with finite durations into a namespaced JSON string under `Player.m_customData["StatusEffects_Active"]`:
       ```json
       [{"hash": 123456, "ttl": 300.0, "time": 45.2, "level": 1}]
       ```
     - On player spawn (`Player.Awake` / `Player.Setup`), deserialize and re-instantiate the effects into `SEMan` with exact remaining durations.
     - Preserves combat integrity and prevents both logout cheesing and buff loss.

2. **Multi-Slice Status Effect Architecture (`VikingLib` Standard)**:
   - *Current State*: Effects cannot stack or maintain independent tick timers.
   - *White Space*: Slice-based status management:
     - Status effects maintain a list of active `StatusEffectSlice` instances.
     - Bleed/Poison: Each weapon strike adds an independent slice with its own duration and DPS.
     - Damage Absorption Shields (`SE_Ward`): Multiple shield buffs stack additively; incoming damage is absorbed using Earliest-Deadline-First (EDF) depletion against the slice expiring soonest.

3. **Anatomical Defense & Bloodless Creature Immunity**:
   - *Current State*: Bleed and venom apply equally to living flesh and animated stone.
   - *White Space*: Semantic entity classification via `EntityDefenseRegistry`:
     - Validate creature composition before applying biological afflictions (e.g., Skeletons, Golems, and Ballistas are immune to `SE_Bleed`; Ghosts are immune to physical toxins).

4. **Synergistic Elemental Reactions**:
   - *Current State*: Elemental status effects exist completely isolated from one another.
   - *White Space*: Thermodynamic chemical reactions:
     - **Thermal Shock**: Applying Frost to a target afflicted with `SE_Burning` vaporizes the flame, clears the burning DoT, and triggers an instant shattering kinetic burst dealing $1.5\text{x}$ remaining burn damage.
     - **Superconductive Arc**: Applying Lightning damage to a target afflicted with `SE_Wet` chains electricity to all wet entities within 8 meters and triples stagger damage.
