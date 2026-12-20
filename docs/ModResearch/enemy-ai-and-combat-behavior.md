# Research Dossier: Enemy AI, Pathfinding & Combat Behavior

## 1. System Overview
Enemy AI and pathfinding in *Valheim* govern runtime navigation mesh generation, creature perception, state transitions, and combat execution (`Pathfinding.cs`, `BaseAI.cs`, `MonsterAI.cs`). Because Valheim worlds are procedurally generated from a heightfield and dynamically modified at runtime via terrain deformation (`TerrainComp`) and player construction (`Piece`), the game cannot use pre-baked static navigation meshes; instead, it relies on an on-demand tile-baking pipeline coupled to individual per-creature state machines.

> **Domain Boundary**: This dossier covers runtime NavMesh tile generation (`Pathfinding`), locomotion (`BaseAI`), and hostile combat behavior (`MonsterAI`). For base siege event triggers and structural damage math, see [**Raids & Base Defense**](../ModResearch/raids-and-base-defense.md). For livestock taming and breeding, see [**Animal Husbandry & Domestication**](../ModResearch/animal-husbandry-and-domestication.md). For friendly companions, villagers, and settlement task AI, see [**NPC Companions & Settlement AI**](../ModResearch/npc-companions-and-settlement-ai.md).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure

1. **Dynamic Tile-Based NavMesh Engine (`Pathfinding.cs`)**:
   - **Tile Grid & Lifecycle**: The world is partitioned into $32 \times 32\,\text{m}$ horizontal tiles (`m_tileSize = 32f`, vertical bounds $6000\,\text{m}$) indexed by `Vector3Int(tileX, tileZ, (int)agentType)` in `m_tiles`.
   - **Poke & Lazy Baking**: When a creature queries a path (`GetPath`), `PokeArea` stamps `m_pokeTime = Time.time` on the $3 \times 3$ tile neighborhood around both the origin and destination. `Pathfinding.Update()` ticks every $0.1\,\text{s}$ and triggers at most **one** asynchronous `NavMeshBuilder.UpdateNavMeshDataAsync` operation at a time for the single most stale tile where `m_pokeTime - m_buildTime > m_updateInterval` ($5.0\,\text{s}$). Unpoked tiles expire and are destroyed after `m_tileTimeout = 30f`.
   - **Hardcoded Agent Profiles (`Pathfinding.SetupAgents`)**: Valheim registers 13 discrete `AgentType` profiles with fixed step-climb (`agentClimb`), radius (`agentRadius`), and slope (`agentSlope = 85f`) thresholds:
     - `Humanoid` / `HumanoidNoSwim` / `HumanoidAvoidWater`: Height $1.8\,\text{m}$, Climb $0.3\,\text{m}$, Radius $0.4\,\text{m}$, Slope $85^\circ$.
     - `HumanoidBig` / `GoblinBruteSize` / `HorseSize`: Height $2.5\text{–}3.5\,\text{m}$, Climb $0.3\,\text{m}$, Radius $0.5\text{–}0.8\,\text{m}$.
     - `TrollSize` / `Abomination` / `SeekerQueen` / `HugeSize`: Height $5.0\text{–}10.0\,\text{m}$, Climb $0.6\,\text{m}$, Radius $1.0\text{–}2.0\,\text{m}$.
   - **Tile Boundary Stitching (`RebuildLinks` & `ConnectAlongEdge`)**: Because each $32 \times 32\,\text{m}$ `NavMeshData` instance is baked in isolation, adjacent tiles are connected along their north and east edges at $1.0\,\text{m}$ intervals (`m_linkWidth = 1f`) using `NavMesh.AddLink` (`NavMeshLinkData` with `costModifier = m_linkCost = 10f`, `area = AreaType.Jump`).
   - **Path Calculation & Corner Smoothing (`GetPath` & `CleanPath`)**:
     - Endpoints are snapped to the NavMesh via `SnapToNavMesh` (probing radii $1.5\,\text{m} \to 3\,\text{m} \to 6\,\text{m} \to 12\,\text{m}$ for the origin, and $1.0\,\text{m}$ for the destination when `havePath == true`).
     - After `NavMesh.CalculatePath`, `CleanPath` performs greedy line-of-sight string-pulling (`FindNextNode` via `NavMesh.Raycast`) and inserts $33\%$ Subdivision bevel points around interior corners.

2. **Locomotion & Path Throttling (`BaseAI.cs`)**:
   - **No `NavMeshAgent` Steering**: Creatures do **not** use Unity's `NavMeshAgent` component for movement or local obstacle avoidance. Instead, `BaseAI` queries `Pathfinding.instance.GetPath` into a `List<Vector3> m_path` and drives `Character.SetMoveDir` directly toward `m_path[0]`.
   - **Hardcoded Repath Throttle (`BaseAI.FindPath`)**:
     ```csharp
     float elapsed = Time.time - m_lastFindPathTime;
     if (elapsed < 1f) return m_lastFindPathResult;
     if (Vector3.Distance(target, m_lastFindPathTarget) < 1f && elapsed < 5f) return m_lastFindPathResult;
     ```
     Each creature can recalculate its path at most once per $1.0\,\text{s}$ when the target moves $>1.0\,\text{m}$, or once per $5.0\,\text{s}$ if the target moves $<1.0\,\text{m}$.
   - **Turn-Before-Move Dampening (`BaseAI.MoveTowards`)**: When `m_smoothMovement` is enabled, forward velocity is scaled by $1 - \text{Clamp01}(\theta / m\_moveMinAngle)$, forcing creatures with small `m_moveMinAngle` ($10^\circ$) to decelerate sharply whenever turning toward a new waypoint.

3. **Combat State Machine & Target Selection (`MonsterAI.cs`)**:
   - **Target Acquisition (`UpdateTarget`)**: Evaluates every $2.0\,\text{s}$ when a player is within $50\,\text{m}$ (or every $6.0\,\text{s}$ otherwise). `BaseAI.FindClosestEnemy` selects the nearest hostile `Character` by raw 3D Euclidean distance within `m_viewRange` ($50\,\text{m}$) / `m_viewAngle` ($90^\circ$ when unalerted) or `m_hearRange`.
   - **Two Distinct Circling Loops**:
     - *Periodic Target Circling (`m_circleTargetInterval` / `m_circleTargetDuration`)*: When `m_pauseTimer > m_circleTargetInterval`, `MonsterAI.UpdateAI` aborts attack pursuit entirely and calls `RandomMovementArroundPoint(dt, targetPos, m_circleTargetDistance, IsAlerted())` for `m_circleTargetDuration` seconds.
     - *Cooldown Circling (`m_circulateWhileCharging`)*: While waiting for `m_aiAttackInterval` or `m_minAttackInterval` cooldowns to expire (`!weaponReady`), creatures with `m_circulateWhileCharging = true` orbit the target at `m_randomMoveRange`.
   - **Linear Velocity Interception (`m_interceptTime`)**: When closing distance, `MonsterAI` offsets its movement destination by `target.GetVelocity() * m_interceptTime` whenever distance exceeds $\frac{\|\vec{v} \cdot t_{\text{intercept}}\|}{4}$.
   - **Unreachable Target Fallbacks**:
     - If `!HavePath(m_targetCreature.transform.position)` while `m_unableToAttackTargetTimer > 0f` (set to $15\,\text{s}$ when failing to close within attack range after $15\,\text{s}$), the AI switches to `FindClosestStaticPriorityTarget()` or `FindRandomStaticTarget(10f)` to attack nearby player structures (`Piece`).
     - If `m_fleeIfHurtWhenTargetCantBeReached` is true and `m_timeSinceAttacking > 30f && m_timeSinceHurt < 20f`, the creature enters `Flee()` for $25\,\text{m}$ away from the player.

### Technical Limitations & Observed Behaviors
- **Step-Height Disconnection & Perch Exploits**: Because `Humanoid` agents have `agentClimb = 0.3f` (and `TrollSize` has $0.6\,\text{m}$) with no vertical jump-link generation across elevation steps, standing on a $0.5\,\text{m}$ boulder, fallen log, or steep hoe trench severs the NavMesh graph (`m_path.status == NavMeshPathStatus.PathPartial`). Because `BaseAI.HavePath` calls `GetPath(..., requireFullPath: true)`, partial paths are rejected outright, causing melee creatures to either freeze, attack random nearby workbench props, or flee when shot (`m_fleeIfHurtWhenTargetCantBeReached`).
- **Tile Rebuild Starvation Under High Agent Diversity**: Because `Pathfinding.m_tiles` keys tiles by `(x, z, agentType)` and `Buildtiles()` only starts **one** async tile build per $0.1\,\text{s}$ tick across the entire game, a biome or raid containing 4–5 distinct `AgentType`s (`Humanoid`, `HumanoidBig`, `TrollSize`, `GoblinBruteSize`) across a $3 \times 3$ tile grid ($36\text{–}45$ tiles) requires $3.6\text{–}4.5\,\text{seconds}$ to bake initial NavMesh coverage or update after terrain/structure destruction.
- **High Link Cost Boundary Detours**: `ConnectAlongEdge` assigns `costModifier = m_linkCost = 10f` to every $1\,\text{m}$ stitch link between adjacent $32 \times 32\,\text{m}$ tiles. A* pathfinding heavily penalizes crossing tile boundaries, causing creatures moving diagonally across a $32\,\text{m}$ tile seam to zig-zag along the interior of a tile before crossing.
- **Zero Local Collision Avoidance (Mob Stacking & Body-Blocking)**: Because `BaseAI.MoveTo` steers purely along static NavMesh corners without Unity `NavMeshAgent` RVO (Reciprocal Velocity Obstacles) or local separation forces, packs of creatures funnel into identical single-file trajectories, get stuck behind slower front-rank mobs, or push each other off narrow bridges.
- **Uncoordinated Pack Behavior & Aimless Circling**: Every `MonsterAI` instance rolls its `m_pauseTimer` and attack cooldowns independently without a shared blackboard. Packs either dogpile the player on the same frame or simultaneously enter `RandomMovementArroundPoint`, pacing tangentially at $10\,\text{m}$ without applying pressure.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**Shadows of Midgard**](https://valheim.hexium.gg/mods/Wubarrk/Shadows_Of_Midgard) | *Wubarrk* | Per-Player Stealth & Perception Engine | Intercepts `BaseAI.CanSeeTarget` / `CanHearTarget` / `CanSenseTarget` at `Priority.Low` and runs a 4-stage detection ladder (`Unaware -> Suspicious -> Alerted -> Engaged`) factoring directional sunlight (`RenderSettings.sun`), foliage (`LayerMasks.Vegetation`), weather, and armor weight/noise, driving investigation/ally-calls in a `MonsterAI.UpdateAI` postfix. Code-only perception + behavior layer. |
| [**Greydwarfs Don't Circle**](https://thunderstore.io/c/valheim/p/warpalicious/Greydwarfs_Dont_Circle/) | *warpalicious* | Circulation Parameter Suppression | Zeroes out `m_circleTargetInterval` and `m_circulateWhileCharging` on Greydwarf prefabs so mobs path directly into melee range. Code-only prefab field patch. |
| [**Spawn That**](https://thunderstore.io/c/valheim/p/ASharpPen/Spawn_That/) | *ASharpPen* | Spawn & Relentless AI Modifiers | Transpiles `MonsterAI.UpdateAI` and patches `BaseAI.SetAlerted` / `MonsterAI.Start` to support relentless pursuit (`SetHuntPlayer`), custom despawn rules, and faction overrides. Code-only patch + Config DSL. |
| [**CreatureLevelAndLootControl (CLLC)**](https://valheim.hexium.gg/mods/Smoothbrain/CreatureLevelAndLootControl) | *Smoothbrain* | Affix, Speed & Aggro Scaling | Scales creature star tiers, movement/attack speed, and adds elemental/splitting/cursed affixes while retaining vanilla `MonsterAI` pathing. Code-only patch + ZDO metadata. |
| [**Monstrum**](https://thunderstore.io/c/valheim/p/Therzie/Monstrum/) | *Therzie* | Biome Creature & AI Expansion | Adds new creature prefabs and patches `MonsterAI.SetTarget` to coordinate alert propagation across custom pack members. Asset expansion + Harmony patches. |
| [**ExtendedBosses**](https://thunderstore.io/c/valheim/p/j1gA/ExtendedBosses/) | *j1gA* | Boss Wave & Phase Scaling | Dynamically scales boss health and triggers minion summon waves at health thresholds during boss combat. Code-only patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Circling Delay Removal** `[Covered by Greydwarfs Don't Circle]`: Suppressing `m_circleTargetInterval` on specific prefabs to force direct melee engagement.
- **Relentless Aggro & Faction Reassignment** `[Covered by Spawn That]`: Forcing spawned creatures into permanent `m_huntPlayer` state and overriding `m_despawnInDay`.
- **Stat, Speed & Affix Scaling** `[Covered by CLLC]`: Scaling combat difficulty via movement speed multipliers, star levels, and on-hit status affixes.

### Open Technical White Space (Unaddressed)
Notably, across the entire Top 100 mods on Thunderstore, **zero mods patch `Pathfinding.cs`**, leaving Valheim's core navigation and tactical coordination completely untapped:

1. **Centralized Attack Token & Pack Role Coordinator (Code-Only)**:
   - A lightweight static manager (`CombatPackCoordinator`) tracking all alerted `MonsterAI` instances targeting a given `Player`.
   - Assigns a dynamic quota of **Attack Tokens** (e.g., 2–3 simultaneous melee tokens based on creature `AgentType` radius).
   - Token holders suppress `m_circleTargetInterval` and execute direct `MoveTo` + `DoAttack`, while non-token holders compute angular separation slots ($\Delta \theta = \frac{2\pi}{N}$) around the target to flank and contain the player without body-blocking each other.
2. **Local BoB / Boids Separation Steering in `BaseAI.MoveTowards` (Code-Only)**:
   - Injecting a fast spatial-hash separation vector in `BaseAI.MoveTowards` querying `BaseAI.BaseAIInstances` within $2.5 \times \text{radius}$.
   - Prevents melee packs from collapsing into a single overlapping collider stack and routes faster rear-rank creatures around slower heavy units (`TrollSize`, `GoblinBruteSize`).
3. **NavMesh Tile Budget Scaling & Seam Cost Reduction (`Pathfinding.cs` Patch)**:
   - Reducing `Pathfinding.m_linkCost` from `10f` to `1.5f` so creatures traverse $32\,\text{m}$ tile boundaries smoothly without diagonal zig-zag detours.
   - Allowing `Pathfinding.Update` to run parallel or multi-tile async builds when `m_tiles` has $>4$ unbuilt tiles queued, eliminating the $4\,\text{s}$ pathfinding freeze when mixed-size creature packs spawn.
4. **Anti-Perch Elevation Fallbacks & Vertical Jump Links (Code-Only)**:
   - When `Pathfinding.GetPath` returns `NavMeshPathStatus.PathPartial` due to a $0.4\text{–}1.8\,\text{m}$ vertical ledge between the final path corner and the player, humanoid/agile creatures (`m_jumpInterval > 0` or `Humanoid` agent type) can execute a directed `Character.Jump()` impulse toward the ledge or immediately swap to a secondary ranged/throw attack (`EquipBestWeapon` override) rather than idling or fleeing.
5. **Vulnerability & Stagger Aggro Scoring (`BaseAI.FindClosestEnemy` Override)**:
   - Replacing pure Euclidean distance in target selection with a weighted utility score factoring in `target.IsStaggering()`, low stamina/health ratio, and active weapon draw state.
