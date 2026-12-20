# Research Dossier: NPC Companions & Settlement AI

## 1. System Overview
Friendly and neutral NPC systems in *Valheim* encompass non-hostile humanoids (`Trader`, `Dvergr`), traveling party companions, and autonomous settlement workers capable of base maintenance, resource harvesting, hauling, and perimeter defense. While vanilla Valheim provides only static merchants and territorial neutral guards, a major segment of the modding ecosystem focuses on transforming player-built bases from empty architectural shells into inhabited, functional Viking settlements.

> **Domain Boundary**: This dossier covers friendly/neutral humanoid NPCs, party follower locomotion, door/building navigation, and settlement task scheduling. For hostile creature state machines and core NavMesh tile baking, see [**Enemy AI, Pathfinding & Combat Behavior**](../ModResearch/enemy-ai-and-combat-behavior.md). For livestock taming and paddock feeding, see [**Animal Husbandry & Domestication**](../ModResearch/animal-husbandry-and-domestication.md).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Vanilla *Valheim* contains no dedicated friendly NPC or villager controller class; instead, non-hostile characters are assembled from three disconnected components:

1. **Stationary Merchants (`Trader.cs`)**:
   - Used by `Haldor`, `Hildir`, and `BogWitch`.
   - `Trader` inherits directly from `MonoBehaviour, Hoverable, Interactable` without a `Character`, `Rigidbody`, or `BaseAI` component. Merchants cannot walk, pathfind, enter combat, or react to structural changes; they merely rotate their look-at bone toward the nearest player within `m_byeRange` ($15\,\text{m}$).

2. **Territorial Neutral Humanoids (`MonsterAI.cs` + `NpcTalk.cs`)**:
   - Used by Mistlands `Dvergr` (`Character.Faction.Dvergr`).
   - Dvergr run the standard hostile `MonsterAI` loop configured with `m_aggravatable = true` and `m_privateAreaTriggerTreshold = 4`.
   - When `PrivateArea` (a Dvergr ward) or a Dvergr structure takes player damage (`MonsterAI.OnPrivateAreaAttacked`), `m_privateAreaAttacks` increments until it exceeds `4` (or the ward is destroyed), firing `BaseAI.AggravateAllInArea(point, radius, AggravatedReason.Damage)` and permanently flipping all nearby Dvergr into hostile combat against the player.
   - `NpcTalk.cs` runs alongside `MonsterAI` as an ambient speech-bubble emitter (`Chat.instance.SetNpcText`), polling `Player.GetClosestPlayer` every $1.0\,\text{s}$ within `m_maxRange` ($15\,\text{m}$) to trigger `"Greet"`, `"Talk"`, or `"Angry"` animations and localization strings (`m_randomTalk`, `m_randomTalkInFactionBase`, `m_privateAreaAlarm`).

3. **Follower Locomotion (`BaseAI.Follow`)**:
   - The only built-in follower routine in `BaseAI` is a 10-line distance check used by tamed animals (`Tameable.Command`):
     ```csharp
     protected void Follow(GameObject go, float dt)
     {
         float dist = Vector3.Distance(go.transform.position, base.transform.position);
         bool run = dist > 10f;
         if (dist < 3f) StopMoving();
         else MoveTo(dt, go.transform.position, 0f, run);
     }
     ```

### Technical Limitations & Observed Behaviors
- **Complete Absence of Door & Building Navigation**: `Pathfinding.BuildTile` collects all colliders on `m_layers` (`NavMeshCollectGeometry.PhysicsColliders`) into the static tile mesh. Closed `Door` pieces (`wood_door`, `darkwood_gate`) bake as solid impassable walls (`AreaType.NotWalkable`). Neither `Pathfinding` nor `BaseAI` recognizes `Door` components as traversable links or invokes `Door.Interact`, causing any NPC or follower inside a player house to become permanently trapped behind closed doors.
- **Follower Stacking & Doorway Body-Blocking (`BaseAI.Follow`)**: Because `BaseAI.Follow` paths every follower toward the exact `go.transform.position` and only halts at `dist < 3f` without angular formation offsets, multiple followers converge on the same point behind the player, pushing the player forward on stairs and wedging narrow hallways or dungeon corridors shut.
- **Cross-Zone Unloading & Portal Orphaning**:
  - `BaseAI.UpdateAI(float dt)` immediately aborts if `!m_nview.IsValid() || !m_nview.IsOwner()`.
  - When a player teleports through a `TeleportWorld` portal, enters a `DungeonGenerator` interior ($y > 5000\,\text{m}$), or sails across ocean sectors, distant zones unload and destroy active `GameObject` instances (`ZNetScene.RemoveObjects`). Followers cannot traverse portals or unloaded zones, and settlement workers in an unloaded base freeze completely until a client re-enters the sector and claims ZDO ownership.
- **No Utility / Work-Task Abstraction**: `MonsterAI` only supports four hardcoded behaviors: `Combat`, `Follow`, `ConsumeItem` (eating dropped `ItemDrop` food on the ground), and `IdleMovement`. It has no state machine hooks or interaction primitives for opening `Container` inventories, feeding `Smelter` / `Fireplace` fuel slots, harvesting mature `Plant` / `Pickable` entities, or repairing `WearNTear` pieces.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**OfflineCompanions**](https://thunderstore.io/c/valheim/p/ProfMags/OfflineCompanions/) & [**Offline Companions Reborn**](https://thunderstore.io/c/valheim/p/Maddhattr/Offline_Companions_Reborn/) | *ProfMags* / *Maddhattr* | Custom `CompanionAI` & Party System | Replaces `MonsterAI` with a custom `CompanionAI` subclass of `BaseAI`. Implements radial formation slots around the player, full `Humanoid` equipment/food inventories, cart hauling, resource gathering, and base smelting/kiln fueling. Custom AI + ZDO persistence. |
| [**VikingColonies**](https://thunderstore.io/c/valheim/p/DaAlmyte/VikingColonies/) | *DaAlmyte* | *MineColonies*-Style Settlement Automation | Introduces a Town Hall and specialized job huts (builder, lumberjack, farmer, forager, guard). Settlers claim beds and execute autonomous job loops within colony bounds. Asset expansion (new prefabs/pieces) + Custom AI. |
| [**Innangard**](https://thunderstore.io/c/valheim/p/Yololo/Innangard/) | *Yololo* | Multi-Trade Village & Caravan Economy | Recruitable villagers with 12 distinct trades (smith, cook, fisherman, builder, guard, etc.), storage sorting, agricultural field management, and inter-village road/caravan logistics. Asset + Custom AI system. |
| [**HearthAndVillage**](https://thunderstore.io/c/valheim/p/TXC/HearthAndVillage/) | *TXC* | Organic Housing Detection & Lineage | Detects player-built houses to spawn villagers that work, defend in formation, explore biomes, maintain mood states, and raise offspring with inherited traits. Code + Custom NPC prefabs. |
| [**VillageCompanion**](https://thunderstore.io/c/valheim/p/Jay_Walk_King/VillageCompanion/) | *Jay_Walk_King* | Patrol Route & Grid-Zone Tasking | Provides recruitable Viking NPCs controlled via painted work-grid zones (hauling, farming, husbandry) and up to 64-point / 100m guard patrol routes. Custom UI + Custom AI. |
| [**BaseAssistant**](https://thunderstore.io/c/valheim/p/Singularity_Dot/BaseAssistant/) | *Singularity_Dot* | Single-Entity Logistics Dvergr | Spawns an autonomous Dvergr assistant that paths between chests, kilns, and damaged structures to repair `WearNTear`, refuel `Smelter`s, and sweep ground `ItemDrop`s into sorted `Container`s. Lightweight NPC + Task AI. |
| [**OdinHorse**](https://thunderstore.io/c/valheim/p/OdinPlus/OdinHorse/) | *OdinPlus* | Mount & Follower Wait/Follow Patches | Patches `BaseAI.Follow` and `MonsterAI.UpdateAI` to refine mount following distances, wait states, and saddle inventories. Asset expansion + Harmony patches. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Simulated Co-op Party Companions** `[Covered by OfflineCompanions]`: Hireable `Player`-like humanoids with full armor/weapon paperdolls, food consumption, and formation spacing.
- **Dedicated Colony Building & Job Huts** `[Covered by VikingColonies / Innangard]`: Structured settlement progression driven by specialized workplace buildings and trade assignments.
- **Automated Base Sweeping & Smelter Refueling** `[Covered by BaseAssistant]`: Autonomous NPC pathing between containers and production stations inside a loaded base.
- **User-Defined Patrol Waypoints & Work Grids** `[Covered by VillageCompanion]`: Explicit spatial zoning for guard paths and agricultural harvesting.

### Open Technical White Space (Unaddressed)

1. **First-Class NavMesh Door Traversal & Automatic Door Closing (`Pathfinding` + `Door` Integration)**:
   - Currently, NPC mods either get stuck on player doors, teleport through walls when `m_stuckTimer` expires, or leave doors permanently open to hostile mobs.
   - **Solution**: During `Pathfinding.BuildTile`, scan `Door` components within `includedWorldBounds` and inject bidirectional `NavMeshLinkData` across the doorway threshold (or mark the door collider's `NavMeshBuildMarkup` as walkable for `AgentType.Humanoid` when tamed/friendly). Coupled with a proximity check in `BaseAI.MoveTo`, friendly humanoids automatically invoke `Door.Open` when approaching within $2.0\,\text{m}$ and close the door behind them once distance exceeds $2.5\,\text{m}$.
2. **Deterministic Catch-Up Simulation for Unloaded Base Sectors (`ZDO` Time-Delta Engine)**:
   - Every existing settlement mod suffers from Unity's active-zone constraint: as soon as the player leaves the base ($>128\,\text{m}$), `ZNetScene` destroys the NPC `GameObject`s and all village harvesting, smelting, and guarding halts until the player returns.
   - **Solution**: Mirroring how vanilla `Smelter.UpdateSmelter` and `BaseAI.GetWorldTimeDelta()` compute elapsed `ZNet.instance.GetTime()` ticks stored in `ZDOVars.s_worldTimeHash`, settlement NPCs can store their assigned job station and tool tier on their `ZDO`. When the sector reloads (`Awake` / `Start`), a catch-up solver computes $\Delta t = t_{\text{now}} - t_{\text{lastUnload}}$ and deterministically processes fuel consumption, crop replanting, and chest deposits across the unloaded interval without background CPU overhead.
3. **Dynamic Formation Ring & Yield-on-Approach Steering (`BaseAI.Follow` Replacement)**:
   - Replacing the hardcoded $3.0\,\text{m}$ point-convergence in `BaseAI.Follow` with deterministic polar formation slots $(r_k, \theta_k)$ relative to `Player.GetMoveDir()`.
   - Adding a **Yield-on-Approach** rule: when the player walks toward a stationary follower within $1.8\,\text{m}$ (`Vector3.Dot(player.GetMoveDir(), toFollower) > 0.5f`), the follower steps laterally perpendicular to the player's velocity vector (`Vector3.Cross(Vector3.up, player.GetMoveDir())`), completely eliminating doorway and staircase trapping.
4. **Zero-Asset Settlement Role Assignment via Existing Furniture & Tools**:
   - Rather than requiring dozens of custom "Job Hut" prefabs that bloat `ObjectDB` and break saves on uninstall, settlement roles can bind declaratively to vanilla beds (`Bed`) and tool chests (`piece_chest_wood`): assigning an NPC to a bed and placing a Cultivator, Wood Axe, Hammer, or Weapon inside the adjacent chest dynamically switches their utility AI state machine (Farmer, Lumberjack, Builder/Repairer, or Guard) with $100\%$ save-file portability.
