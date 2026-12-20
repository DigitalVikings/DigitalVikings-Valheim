# Boss Rituals, Altars & Forsaken Progression in Valheim

## 1. System Overview

Progression pacing and world gating in *Valheim* are structured around slaying seven legendary entities known as the Forsaken (*Eikthyr*, *The Elder*, *Bonemass*, *Moder*, *Yagluth*, *The Queen*, and *Fader*). Summoning each Forsaken requires locating a biome-specific ancient altar via Vegvisir runestones, harvesting specific sacrificial tribute items (e.g., deer trophies, ancient seeds, withered bones, dragon eggs, goblin totems, sealbreaker fragments, bell fragments), and offering them to an `OfferingBowl`.

Slaying a Forsaken triggers three distinct structural shifts: it yields specialized trophy artifacts required to unlock the boss's active blessing ("Forsaken Power") at the world's sacrificial spawn circle; it drops unique gatekeeper keys or materials (e.g., Hard Antler for pickaxes, Swamp Key for sunken crypts, Wishbone for silver prospecting, Artisan Table tears); and it permanently activates world-wide global keys (`ZoneSystem.SetGlobalKey`) that elevate base raid tiers and introduce advanced enemy patrols into earlier biomes.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The boss ritual and progression cycle is controlled by the following components:
- **`OfferingBowl.cs`**: The altar interaction controller attached to summoning points:
  - Supports two tribute interfaces: direct hotbar inventory sacrifice (`UseItem`) or piece attachment frames (`m_useItemStands` checking `ItemStand` children).
  - Handles networked boss instantiation via `RPC_SpawnBoss(Vector3 point, bool removeItems)`.
  - Implements clearance validation via `CanSpawnBoss()`: sweeps 100 randomized ground positions within `m_spawnBossMaxDistance` (typically $40\,\text{m}$), verifying terrain height (`GetSolidHeight`) and obstacle clearance (`Physics.OverlapSphereNonAlloc`) before invoking `DelayedSpawnBoss()`.
  - Spawns the boss prefab, alerts nearby AI via `BaseAI.Alert()`, and applies `spawnBossDoneffects`.
- **`ItemStand.cs` & `Sacrificial Stones`**:
  - The stone circle at world spawn features dedicated `ItemStand` hooks keyed to each boss trophy.
  - Placing a trophy mounts the head, enables player interaction, and updates `Player.SetGuardianPower(string power)`.
- **`Player.StartGuardianPower()`**:
  - Activates the equipped Forsaken Power on a 20-minute cooldown ($1200\,\text{s}$) with a 5-minute active duration ($300\,\text{s}$).
  - Broadcasts power activation to all nearby players within 20 meters, granting them the same status effect (`SE_Eikthyr`, `SE_Elder`, `SE_Bonemass`, `SE_Moder`, `SE_Yagluth`, `SE_Queen`, `SE_Fader`).
- **`ZoneSystem.SetGlobalKey(string key)`**:
  - Persists world progression flags (e.g., `defeated_eikthyr`, `defeated_gdking`, `defeated_bonemass`).
  - These keys dynamically populate `RandEventSystem` raid pools and merchant inventory unlocks (`Trader.GetAvailableItems`).

### Technical Limitations & Observed Behaviors
1. **Binary Global Key Pollution (The Multiplayer Desync Paradox)**:
   - Defeating a boss sets a permanent world-level key (`ZoneSystem.SetGlobalKey`). In multiplayer servers, if veteran players slay late-game bosses, new players building in the Meadows are subjected to advanced Mountain and Plains raids (e.g., "You are being hunted" wolf swarms, Drake air raids) against which wooden thatch shelters have zero structural defense.
2. **20-Minute Cooldown Friction & Single-Power Lock**:
   - Players can only equip one Forsaken Power at a time. Switching powers requires physically traveling back to the central sacrificial stone circle (or placing a portal dedicated to world spawn).
   - The 5-minute buff with 20-minute cooldown incentivizes players to sit AFK in base waiting for power cooldowns before embarking on major excursions or mining sessions.
3. **Flat Static Altar Offerings**:
   - Summoning requirements are completely static. Slaying Eikthyr for the tenth time requires the exact same two deer trophies as the first time.
   - Bosses possess fixed vanilla stats without level progression or star tiers, making re-fights trivial once higher-tier armor is acquired.
4. **Abandonment & Altar Griefing**:
   - If a player summons a boss and flees or dies without engaging, the boss entity remains permanently spawned in the world simulation chunk. Multiple summons can stack dozens of bosses around a single altar, causing severe lag and ruining surrounding terrain.
5. **Non-Serialized Active Buffs on Logout**:
   - Because vanilla status effects are not serialized across sessions, logging out while an active Forsaken Power is running wipes the remaining duration while leaving the cooldown timer intact.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[BossRules](https://thunderstore.io/c/valheim/p/sighsorry/BossRules/)** | *sighsorry* | Altar hover inspection, radial Forsaken Power swapping, boss despawning on abandonment, and duplicate summon blocking. | Harmony patches wrapping `OfferingBowl`, `Player`, and `BaseAI`. |
| **[Forsaken Ascension](https://thunderstore.io/c/valheim/p/ChasingPolys/Forsaken_Ascension/)** | *ChasingPolys* | Multi-star boss scaling with progressive move-sets, enhanced tribute tiers, and permanent passive stat rewards. | Stat scaling engine modifying boss health, damage pools, and attack AI trees. |
| **[CustomizeAltars](https://thunderstore.io/c/valheim/p/Huntardys/CustomizeAltars/)** | *Huntardys* | JSON-driven altar customization engine allowing admins to alter tribute items, stack counts, and spawned boss prefabs. | Configuration patch on `OfferingBowl.UseItem` and `Interact`. |
| **[ForsakenShrines](https://thunderstore.io/c/valheim/p/DeathMonger/ForsakenShrines/)** | *DeathMonger* | Hammer-buildable homestead shrines allowing players to mount boss trophies and rotate Forsaken Powers inside bases. | Custom piece prefabs with cloned sacrificial stone interaction scripts. |
| **[ForsakenPowersPlus](https://thunderstore.io/c/valheim/p/TastyChickenLegs/ForsakenPowersPlus/)** | *TastyChickenLegs* | Configurable cooldowns, durations, multi-power cycling, and conversion of Forsaken Powers into persistent passives. | Harmony patch intercepting `Player.StartGuardianPower`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Base-Side Forsaken Power Shrines**: Solved by *ForsakenShrines* and *BossRules*, removing the logistical friction of sailing back to world spawn.
- **Tribute Configuration & Altar Swapping**: Solved by *CustomizeAltars*, allowing custom tribute items for modded bosses.
- **Difficulty Scaling & Star Bosses**: Solved by *Forsaken Ascension*, giving bosses scaling health and attack mechanics.

### Open Technical White Space (Unaddressed)

1. **Player-Scoped Progression & Localized Raid Scaling**:
   - *Current State*: Global keys apply server-wide, causing veteran boss victories to punish beginner bases.
   - *White Space*: Player-keyed raid thresholds:
     - Shift raid eligibility in `RandEventSystem.HaveGlobalKeys` from global `ZoneSystem` flags to the specific player profiles currently inside the base perimeter (`Player.m_uniqueKeys`).
     - Novice players in Meadows only experience Greydwarf raids, while veteran players in their stone fortresses face Black Forest or Plains raids, resolving multiplayer server toxicity without disabling progression.

2. **Ritual Consecration & Environment Sacrifice Mechanics**:
   - *Current State*: Summoning consists solely of clicking the bowl with a stack of items.
   - *White Space*: Diegetic ritual execution:
     - Sacrifices must occur under specific cosmic or environmental alignments (e.g., Eikthyr summoned during thunderstorms; Moder summoned during heavy mountain blizzards; Yagluth under a blood-red moon eclipse).
     - Ritual requires lighting peripheral altar braziers in a timed pattern, with failure spawning enraged elite guardian adds before the boss manifests.

3. **Hybrid Passive/Active Forsaken Power Progression**:
   - *Current State*: Forsaken Powers are binary 5-minute active buttons.
   - *White Space*: Two-tiered blessing framework using `VikingLib`'s `CharacterStatManager`:
     - **Innate Passive (Always Active)**: Defeating a boss grants a permanent mild passive affinity (e.g., Eikthyr grants $+5\%$ run speed; Elder grants $+10\%$ wood cutting; Bonemass grants $+5$ base armor).
     - **Active Burst (Empowered Mode)**: Activating the power consumes a stamina or Eitr surge, tripling the passive effect for 60 seconds with dynamic visual auras.

4. **Multi-Player Ritual Attunement & Boss Synergy**:
   - *Current State*: Only one player interacts with the bowl; other players stand around waiting for the boss to spawn.
   - *White Space*: Cooperative altar channeling:
     - Multiple players channel the altar simultaneously, contributing tribute items or health/stamina to reduce the boss's opening rage meter or imbue the party with an introductory combat blessing.
