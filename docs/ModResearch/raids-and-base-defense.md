# Research Dossier: Raids & Base Defense

## 1. System Overview
Base raids in *Valheim* are periodic events that spawn hostile creature waves near player-constructed shelters. The system tests structural durability, perimeter defenses, and the player's ability to defend fixed assets. Raids scale with boss defeats (`GlobalKeys`, e.g. `defeated_eikthyr`, `defeated_gdking`, `defeated_bonemass`), escalating from petty forest skirmishes to full-scale siege incursions featuring trolls, drakes, and fuling berserkers.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Raid selection, entity spawning, and structural destruction operate through `RandEventSystem.cs`, `BaseAI.cs`, and `WearNTear.cs`:

1. **Event Spawning Architecture (`RandEventSystem.cs`)**:
   - `RandEventSystem` triggers an event check at a fixed interval (default 46 minutes) with a 20% success roll when a player is within range of at least 3 base structures (`PlayerBase` components: beds, workbenches, campfires).
   - Once triggered, creatures spawn inside an annular radius (~40–80m) around the player at world ground height.
   - Raid waves run on a finite duration timer (`m_time`, typically 90 to 180 seconds). Killing raiding mobs does not end the raid early; waves continue spawning until time expires.

2. **Targeting Priority & Aggro Hierarchy (`BaseAI.cs`)**:
   - Spawns select targets via `BaseAI.FindClosestEnemy()`.
   - If no player or tamed creature is pathable or within detection range, AI falls back to targeting the nearest `Piece` instance containing a `WearNTear` component via `BaseAI.FindRandomPiece()`.
   - Targeting does not prioritize entrances, structural integrity chokepoints, or gates; monsters attack the physically closest piece collider, which is often an arbitrary perimeter fence, beehive, or torch.

3. **Structural Damage Modeling (`WearNTear.cs`)**:
   - `WearNTear.RPC_Damage(HitData hit)` processes structural damage. Structures have flat HP values (e.g. Wood Wall: 400 HP; Stone Wall: 1500 HP; Black Marble: 3000 HP).
   - Structural pieces evaluate damage multipliers per damage type (`m_damageModifiers`), but **do not have an armor calculation**:
     - Wood is resistant to Pierce ($0.25\text{x}$) and weak to Fire ($2.0\text{x}$).
     - Stone is resistant to Pierce/Slash ($0.25\text{x}$) and weak to Pickaxe ($1.0\text{x}$).
     - However, any incoming damage value above 0 applies flat reduction to HP. There is no minimum damage threshold or hardness barrier.

### Technical Limitations & Observed Behaviors
- **Terrain NavMesh Invalidation (The Moat / Earthwall Exploit)**: `Heightmap.cs` terrain manipulation (digging near-vertical trenches or raising vertical earth berms) creates boundaries where the baked Unity NavMesh cannot generate traversal links. Raiding creatures lack vertical climb logic, jump bridging, or projectile siege capabilities and idle or wander aimlessly outside the perimeter.
- **Absence of Piece Armor / Material Hardness**: Because structures lack armor values or damage absorption thresholds, high-frequency, low-damage attacks (e.g. Greydwarf throwing stones or Boar nudges) wear down high-tier masonry and black marble structures at the same rate per raw damage point as specialized siege strikes.
- **Peripheral Targeting & Lack of Gate Breaching**: When AI cannot establish a path to the player, targeting falls back to the nearest piece collider rather than identifying primary structural barriers (such as doors or perimeter gates), resulting in dispersed attacks on random exterior props rather than focused wall breaches.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**Custom Raids**](https://thunderstore.io/c/valheim/p/ASharpPen/Custom_Raids/) | *ASharpPen* | Raid Event Configuration | Provides declarative JSON/YAML configuration for raid waves, creature types, spawn rates, and biome conditions. Configuration engine. |
| [**ValheimFortress**](https://thunderstore.io/c/valheim/p/MidnightMods/ValheimFortress/) | *MidnightMods* | Wave Defense System | Adds defense shrines, automated turrets, wave mechanics, and currency rewards. Introduces new piece and item prefabs. |
| [**ZenRaids**](https://thunderstore.io/c/valheim/p/ZenDragon/ZenRaids/) | *ZenDragon* | Dynamic Raid Scaling | Adjusts raid frequency, scales mob compositions based on progression, and handles spawn distance. Code-only patch. |
| [**BetterRaids**](https://thunderstore.io/c/valheim/p/Smoothbrain/BetterRaids/) | *Smoothbrain* | Progression Scaling | Modifies raid event difficulty dynamically based on player gear tiers and day count. Code-only patch. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Proposed System: `VikingSiege` (Structural Hardness, Breaching AI & Anti-Trench Artillery)

```
                            ┌────────────────────────────────────────┐
                            │          Incoming Attack on Piece      │
                            │      (WearNTear.RPC_Damage Intercept)  │
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│ Vanilla WearNTear Hit │ ─────────► │ VikingLib            │ ─────────► │ Piece Armor &         │
│  (DamagePipeline)     │            │ DamagePipeline       │            │ Hardness Deflection   │
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   VikingAI           │
                                     │ Breaching & Artillery│
                                     │ (Door & Siege AI)    │
                                     └──────────────────────┘
```

#### 1. Piece Armor & Material Hardness Thresholds (`VikingLib` Bridge)
Route structural piece hits through `VikingLib`'s `DamagePipeline` via `WearNTearCombatPatch.cs`:
- Register structural hardness thresholds in `EntityDefenseRegistry`:
  - **Thatch & Straw**: $0\,\text{Armor}$, full damage from all sources.
  - **Wood (Walls, Beams)**: $5\,\text{Armor}$, $10\,\text{Hardness Threshold}$. Any individual hit dealing $\le 10$ damage is completely deflected with a ricochet spark.
  - **Core Wood**: $10\,\text{Armor}$, $20\,\text{Hardness Threshold}$.
  - **Stone & Ashwood**: $25\,\text{Armor}$, $40\,\text{Hardness Threshold}$. Immune to light arrows, throwing stones, and basic bites. Requires Pickaxe, Blunt, or Siege weaponry (Battering rams, Trolls) to damage.
  - **Iron-Reinforced Wood & Black Marble**: $50\,\text{Armor}$, $80\,\text{Hardness Threshold}$. Complete immunity to non-siege attacks.

*Result*: Completely eliminates the immersion-breaking visual of Greydwarfs throwing small stones to destroy stone fortifications.

#### 2. Gate Breaching & Chokepoint Prioritization (`VikingAI` Bridge)
- Hook `BaseAI.FindRandomPiece` and `TacticalFlowField`:
  - When a direct path to the player is obstructed by walls, query `PieceRegistry.Doors`.
  - Calculate Euclidean distance to the nearest `Door` or gate within the defensive perimeter.
  - Assign a $5.0\text{x}$ targeting weight to `Door` pieces over standard walls, focusing siege attackers on functional breach points.

#### 3. Anti-Trench Artillery & Boulder Lobs (Moat Counter)
- When a raid mob detects an unreachable target across a vertical terrain trench or moat:
  - If the creature is a siege entity (Troll, Stone Golem, Fuling Berserker, Lox):
    - Switch behavioral state via `IAIBrainModule` to **Siege Bombardment**.
    - Rips boulders from the earth and throws high-arc siege projectiles (`m_projectileVel = 20`, high parabolic arc) directly into the interior settlement, targeting roofs and living quarters.
