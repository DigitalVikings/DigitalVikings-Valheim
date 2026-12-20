# Valheim Research Dossier: Sleep, Dreams, Nightmares & Nocturnal Rest

## 1. System Overview
Sleep in Valheim serves as the primary time-skipping mechanism to bypass the perilous, freezing darkness of the Scandinavian night. Managed through `Bed.cs`, `Game.UpdateSleeping()`, `EnvMan.SkipToMorning()`, and `DreamData`, sleeping fast-forwards world time to 06:00 sunrise, advances smelting and fermentation timers, resets the cold affliction, and refreshes the player's Rested comfort buff (`SE_Rested`).

Despite its atmospheric immersion, the sleeping loop contains several notorious systemic flaws: a 100% multiplayer consensus deadlock where a single wandering or AFK player completely blocks the night skip for the entire server, static dream text vignettes that provide zero mechanical consequence, an inflexible spawn-point binding system where resting as a guest overwrites your permanent home, and an total absence of portable wilderness bedrolls, shipboard bunks, or mythological nightmares (*Mara* spirits).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Sleep and bed mechanics are driven by three subsystems:

1. **`Bed.cs` (Preconditions & Spawn Ownership)**:
   - **Precondition Gating**: Interacting with a bed executes five sequential validation checks:
     - `CheckExposure`: Validates `underRoof = true` and `coverPercentage >= 0.8f` via `Cover.GetCoverForPoint`.
     - `CheckFire`: Requires an active `EffectArea.Type.Heat` source within radius.
     - `CheckWet`: Blocks sleep if the player carries the `Wet` status effect (`$msg_bedwet`).
     - `CheckEnemies`: Blocks sleep if `player.IsSensed()` within `m_monsterCheckRadius` ($20$m).
     - `EnvMan.CanSleep`: Validates that current time is evening (`IsAfternoon`) or night (`IsNight`).
   - **Spawn Overwrite**: Interacting with an unowned or alternate bed immediately overwrites the player's global respawn coordinates:
     ```csharp
     Game.instance.GetPlayerProfile().SetCustomSpawnPoint(GetSpawnPoint());
     ```
     There is no mechanism to sleep as a temporary guest without erasing one's primary base spawn point.

2. **`Game.UpdateSleeping()` & Consensus Deadlock**:
   - The dedicated server evaluates sleeping in `Game.UpdateSleeping`:
     ```csharp
     if (EverybodyIsTryingToSleep() && !(ZNet.instance.GetTimeSeconds() - m_lastSleepTime < 10.0)) {
         EnvMan.instance.SkipToMorning();
         m_sleeping = true;
         ZRoutedRpc.instance.InvokeRoutedRPC(0L, "SleepStart");
     }
     ```
   - `EverybodyIsTryingToSleep()` checks the connected player list. **If a single player is sailing, mining in a crypt, or AFK, the server-wide sleep skip is completely paralyzed.**

3. **`DreamData` & Vignettes**:
   - During the sleep blackout, the engine selects a randomized text string from `DreamData` matching defeated boss milestones (eikthyr, elder, bonemass).
   - Dreams are purely static UI text strings; they apply zero status effects, skill modifiers, or mechanical omens.

### Technical Limitations
- **Multiplayer 100% Consensus Deadlock**: On a server with 5–10 players, coordinating simultaneous sleep is virtually impossible without external voice chat. Solo explorers venturing at sea permanently block builders back at base from skipping the night.
- **Forced Spawn Point Destruction**: Players visiting an allied settlement or a forward outpost cannot rest to warm up without destroying their home spawn point, leading to accidental spawns at distant bases after death.
- **Sterile Dream System Without Gameplay Consequence**: In Norse mythology and Old Norse sagas, dreams (*draumar*) were potent prophetic omens. In Valheim, dreams are non-interactive strings on a black screen.
- **Absence of Wilderness Bivouacs or Bedrolls**: When exploring remote mountains or plains, players cannot throw down a fur bedroll beside an open campfire; they are forced to construct a full wooden hut with walls and a roof just to pass the bed exposure check.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **BetterSleepBruh** | [Vapok](https://thunderstore.io/c/valheim/p/Vapok/BetterSleepBruh/) | Dynamic time acceleration based on sleepers | Accelerates world time proportionally to the percentage of resting players rather than a binary skip. | Solves consensus deadlock with smooth time scaling; does not touch dreams, bedrolls, or nightmares. |
| **Let Me Sleep!** | [Blockheim](https://thunderstore.io/c/valheim/p/Blockheim/LetMeSleep/) | Percentage-based sleep threshold | Skips night if a configurable ratio of players (e.g. 50%) are in bed. | Server-side consensus fix; sudden black-screen transitions can be jarring for active outdoor players. |
| **JustSleep** | [shudnal](https://thunderstore.io/c/valheim/p/shudnal/JustSleep/) | Sleep by fireplaces & unowned beds | Allows resting in unowned beds or beside fires without overwriting custom spawn points. | Excellent QoL improvement for guest resting, but lacks nightmare encounters or dream buffs. |
| **NightTerrors** | [jasonuithol](https://thunderstore.io/c/valheim/p/jasonuithol/NightTerrors/) | Nightmare survival scenarios | Randomly teleports sleeping players to hazardous wilderness locations stripped of gear to survive until dawn. | High-intensity survival challenge; highly disruptive for casual longhouse builders. |
| **ItWasAllADream** | [ItWasAllADream](https://thunderstore.io/c/valheim/p/ItWasAllADream/ItWasAllADream/) | Wave defense nightmares | Spawns a horde invasion when sleeping that ends when morning comes. | Gamified combat encounter rather than diegetic Norse dream omens. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Resolving the 100% multiplayer consensus deadlock (*BetterSleepBruh*, *Let Me Sleep!*).
- Sleeping in unowned beds without resetting home spawn (*JustSleep*).
- Combat nightmare invasion events (*NightTerrors*, *ItWasAllADream*).

### Open Architectural White Space
- **Prophetic Norse Dreams & Daily Omens (*Draumar*)**:
  - Overhauling `DreamData` to grant mechanical omens upon waking:
    - *Dream of the Wolf*: $+10\%$ parry bonus against wild beasts for the day.
    - *Dream of the Raven*: $+15\%$ cartography exploration radius.
    - *Dream of the Deep*: $+20\%$ ocean sailing wind alignment.
- **The Night-Mare (*Mara*) & Restless Nightmares**:
  - Sleeping in low-comfort rooms ($<4$ comfort) or adjacent to Draugr/Skeleton trophy totems rolls a chance of a *Night-Mare* visitation: waking up with a "Restless Slumber" debuff ($-15\%$ stamina recovery for 5 minutes) unless ward charms are active.
- **Portable Wilderness Bedrolls & Canvas Bivouacs**:
  - Craftable fur bedroll that can be rolled out directly beside a campfire: allows a single night's sleep in the wilderness without altering the player's permanent home spawn point.
- **Guest Bed Etiquette (Separate "Sleep" vs "Set Spawn" Actions)**:
  - Splitting bed interaction into two distinct radial options: $E$ to Sleep (temporary rest), Shift+$E$ to Claim Spawn Point, preventing accidental overwriting when resting at clan member longhouses.
- **Shipboard Hammocks & Bunks**:
  - Adding snap-point canvas bunks below deck on Longships, allowing sailors to sleep through sea storms while anchored.
