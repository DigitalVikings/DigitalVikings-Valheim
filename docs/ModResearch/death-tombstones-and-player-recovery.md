# Death, Gravestones, Tombstones & Player Recovery in Valheim

## 1. System Overview

The death loop in *Valheim* forms the core consequence engine for exploration failure. Upon taking lethal damage, a player's character model ragdolls, all active food status effects and temporary buffs are wiped, an aggregate skill drain penalty is deducted from every progression channel, and the entire inventory contents are offloaded into a persistent physics-enabled `TombStone` container spawned at the coordinate of death. The player respawns stripped at their claimed bed (or the central sacrificial stones if unbonded), initiating the "corpse run" recovery loop.

This mechanic bridges survival inventory risk with high friction logistics: recovering gear from dangerous biomes (e.g., Plains death squitos, Mountain freezing conditions without warm gear, or Mistlands crags) often necessitates crafting intermediate recovery kits or corpse-running under extreme peril.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The death and recovery mechanics are orchestrated by the following C# components:
- **`Player.OnDeath()`**: The terminal execution method called when lethal damage reduces health to $\le 0.0$:
  - Sets networked state flag `ZDOVars.s_dead = true` and broadcasts `RPC_OnDeath`.
  - Increments categorical death telemetry via `PlayerStatType` (`DeathByEnemyHit`, `DeathByFall`, `DeathByTree`, `DeathByAshlandsLava`).
  - Calls `UnequipAllItems()` and instantiates the `m_tombstone` prefab via `CreateTombStone()`.
  - Wipes current food entries via `m_foods.Clear()`.
  - Applies flat 5% total skill point loss via `m_skills.OnDeath()`.
  - Clears all status effects via `m_seman.RemoveAllStatusEffects()`.
  - Places a permanent minimap pin (`Minimap.PinType.Death`) with the world day label (`$hud_mapday`).
  - Initiates a 10-second respawn timer (`Game.instance.RequestRespawn(10f, afterDeath: true)`).
- **`TombStone.cs`**: The container MonoBehaviour managing the physical grave:
  - Inherits from `Container`, `Hoverable`, and `Interactable`.
  - Spawns with upward linear velocity (`m_spawnUpVel = 5f`) and clamps to ground or water surface via `Floating` component (`BeenFloating()`).
  - Implements position safety checks in `PositionCheck()`: if the tombstone is pushed more than 4 meters away from its spawn point, or falls below terrain (`pos.y < groundHeight - 1f`), it forcibly resets its position.
  - Interacting with the tombstone (`Interact()`) checks `EasyFitInInventory()`. If free inventory slots and carrying capacity exceed grave contents, it executes `TakeAll()`, plays `m_pickupEffects`, awards the player the "Corpse Run" buff (`m_lootStatusEffect`), and despawns the tombstone ZNetView (`m_nview.Destroy()`).
- **`SE_CorpseRun.cs` & `SE_DeathSick.cs`**:
  - `SE_CorpseRun`: Granted upon looting a tombstone. Grants +150 max carry weight, +25% jump/run stamina reduction, +10 HP/s health regeneration, and high physical damage mitigation for 50 seconds to facilitate escaping.
  - `SE_DeathSick`: Prevents skill drain penalties from recurring if the player dies again within 600 seconds (10 minutes) of their previous death.

### Technical Limitations & Observed Behaviors
1. **The "Naked Freeze" Trap**:
   - Because all equipment is stripped into the tombstone upon death, respawning without cold-resistance armor in a Mountain biome or without stamina foods in hostile biomes creates immediate death loops where players freeze or starve before reaching their grave.
2. **EasyFit Weight & Volume Failures**:
   - `EasyFitInInventory` tests both slot count and weight (`GetTotalWeight() + grave.GetTotalWeight() > GetMaxCarryWeight()`). Because the player respawns with base 300 max carry weight (Megingjord unequipped in the grave), recovering a full inventory often fails the weight check, forcing the player to open the grave as an external container under active enemy fire.
3. **Physics Clipping & Stratospheric Dungeon Disconnects**:
   - If a player dies inside an interior dungeon, their tombstone spawns at stratospheric coordinates ($Y \approx 5000\,\text{m}$). If the dungeon room mesh clips or bugs out, the tombstone can free-fall through the void, becoming unrecoverable without console commands.
4. **All-or-Nothing Skill Loss**:
   - Native `m_skills.OnDeath()` applies an indiscriminate percentage reduction across every single skill, regardless of which skill was being utilized at time of death (e.g., dying from fall damage drains Bow, Spear, Swim, and Elemental Magic equally).
5. **Single Active Death Pin**:
   - While vanilla retains previous death pins, the minimap only dynamically updates the most recent grave coordinate; dying repeatedly during a recovery expedition can clutter the map with multiple identical death markers without indication of which contains primary endgame gear.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Gravekeeper](https://thunderstore.io/c/valheim/p/mtnewton/Gravekeeper/)** | *mtnewton* | Configurable inventory retention on death (keep hotbar, equipped armor, or specific item types) with overflow grave handling. | Code-only Harmony patch intercepting `Player.CreateTombStone` and `UnequipAllItems`. |
| **[Afterdeath](https://thunderstore.io/c/valheim/p/Smoothbrain/Afterdeath/)** | *Smoothbrain* | Transforms the player into a floating wisp upon death; flying to the tombstone automatically revives the character and re-equips items. | Bespoke player state machine manipulating movement controllers and death sequences. |
| **[DeathTweaks](https://thunderstore.io/c/valheim/p/Muindor/DeathTweaks/)** | *Muindor* | Granular rule engine controlling item retention, food persistence, skill loss percentages, and tombstone spawning rules. | Configuration engine patching `Player.OnDeath` and `Skills.OnDeath`. |
| **[DeathPenalty](https://thunderstore.io/c/valheim/p/Crystal/DeathPenalty/)** | *Crystal* | Fine-tuned mathematical control over skill drainage, corpse-run duration, and recovery bonuses. | Code-only mathematical patches targeting skill reduction curves. |
| **[CheatDeath](https://thunderstore.io/c/valheim/p/shudnal/CheatDeath/)** | *shudnal* | Prevents fatal damage once every configurable interval, setting HP to a threshold and granting temporary invulnerability. | Prefix patch on `Character.Damage` / `Player.OnDeath`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Inventory Retention & Slot Protection**: Implemented by *Gravekeeper* and *DeathTweaks*, enabling hotbar and equipped armor preservation across death.
- **Alternative Respawns & Wisp Travel**: Solved by *Afterdeath*, replacing the walking corpse-run loop with ethereal flight.
- **Cheat-Death / Last Stand Safeguards**: Implemented by *shudnal/CheatDeath* and *VikingLib*'s `ProcCooldownManager`, intercepting terminal damage hits.

### Open Technical White Space (Unaddressed)

1. **Contextual & Relevant Skill Drainage**:
   - *Current State*: Vanilla drains 5% from all skills indiscriminately.
   - *White Space*: A decoupled death penalty engine integrated with `VikingLib`'s `SkillEvents`:
     - Skills only degrade if they failed in the situation (e.g., dying to a creature hit reduces `Block` or current weapon skill, drowning reduces `Swim`, falling reduces `Jump`).
     - Irrelevant skills (e.g., Woodcutting or Fishing when slain by Moder) remain untouched.
   - *Implementation*: Code-only patch subscribing to `SkillEvents.OnDeathPenalty`, inspecting `m_lastHit` and filtering which skill channels receive deductions.

2. **Grave Beacons & Diegetic Recovery Waypoints**:
   - *Current State*: Tombstones emit a generic yellow light pillar that vanishes at distance, relying entirely on 2D UI minimap icons.
   - *White Space*: A diegetic beacon system:
     - High-value tombstones (containing metal ores, boss items, or fully upgraded gear) project a skyward Valkyrie aurora or thunder strike visible across the horizon.
     - Raven scouts (Hugin/Munin) circle above the grave location, audible from 100 meters away, guiding players through dense Mistlands fog or blizzards.

3. **Grave Robbers & Dynamic Scavenger Defense**:
   - *Current State*: Tombstones are immune to creature damage and completely ignored by monsters; enemies walk past the tombstone without interaction.
   - *White Space*: Integration with `VikingAI` and `VikingFactions`:
     - Hostile scavengers (Greydwarf Shamans, Skeletons, Fulings) investigate abandoned tombstones.
     - If left uncollected for multiple world days, local humanoids construct rudimentary wooden totems or barricades around the grave, claiming the deceased Viking's weapons.
     - Players must defeat or sneak past the scavengers to reclaim their possessions.

4. **Temporary Emergency Gear Synthesis (The "Ancestral Kit")**:
   - *Current State*: Players must maintain backup equipment chests manually in their base to avoid naked corpse runs.
   - *White Space*: Zero-item declarative bed buff:
     - Upon respawning, players receive an ethereal, temporary "Ancestral Shroud" status effect that provides baseline cold resistance and minimal armor ($5.0$) for 15 minutes, expiring immediately upon looting the tombstone.
     - Eliminates the binary frustration of freezing to death while running back to a mountain tombstone without modifying persistent inventory items.
