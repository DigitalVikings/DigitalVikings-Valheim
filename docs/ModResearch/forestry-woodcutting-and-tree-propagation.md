# Valheim Research Dossier: Forestry, Woodcutting & Arboricultural Propagation

## 1. System Overview
Wood harvesting and forestry constitute the initial mechanical threshold and perpetual building resource loop in Valheim. Governed by `TreeBase.cs`, `TreeLog.cs`, and `Destructible.cs`, Valheim features one of the most dynamic physics-based logging loops in survival gaming: chopping down a tree trunk causes the entire timber column to topple under directional impulse (`AddForceAtPosition`), colliding with terrain, crushing enemies and structures, and shattering into rolling log segments (`TreeLog`) that can be chopped into raw wood.

Despite this visceral kinetic foundation, the arboricultural ecology of the game is fundamentally static and sterile. Chopping down a forest creates permanent ecological devastation around player settlements: stumps (`m_stubPrefab`) remain indefinitely as inert collision hazards, mature trees never drop natural saplings or propagate seed cones autonomously, and clearing timber leaves sterile clear-cuts that never naturally regenerate unless a player tediously replants individual seeds with a Cultivator one by one.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Arboriculture is partitioned across three core classes:

1. **`TreeBase.cs` (Standing Trunks & Felling Physics)**:
   - **Damage RPC & Tool Tier**: Trunks register `RPC_Damage`, validating axe tool tiers (`hit.CheckToolTier(m_minToolTier)`)—e.g., Birch and Oak trees require Bronze or better axes. Hits play visual shakes (`RPC_Shake` with sinusoidal procedural sway) and broadcast audio noise to nearby predators (`closestPlayer.AddNoise(100f)`).
   - **Log & Stump Instantiation**: Upon health reaching zero, `SpawnLog(hit.m_dir)` instantiates `m_logPrefab` and `m_stubPrefab`.
   - **Kinetic Felling Impulse**: The falling log is launched using an impulse applied high along its mast:
     ```csharp
     component.AddForceAtPosition(hitDir * 0.2f * component.mass, gameObject.transform.position + Vector3.up * 4f * base.transform.localScale.y, ForceMode.Impulse);
     ```
     This imparts rotational momentum, pitching the tree forward in the strike direction.

2. **`TreeLog.cs` (Rolling Timber Chunks)**:
   - Logs inherit `IDestructible`. When attacked or experiencing high-velocity impacts against rocks, logs shatter into two child logs (`m_subLogPrefab`), which subsequently break into wood drops.
   - While in motion, logs register `IProjectile` or `ImpactEffect`, inflicting crushing kinetic damage to players, creatures, and building pieces based on velocity and mass.

3. **Tree Saplings & Hand-Planting (`Plant.cs`)**:
   - Seed drops (Beech seeds, Pine cones, Fir cones, Acorns) are planted manually using the Cultivator tool.
   - Saplings require $1.5$m to $2.5$m grow radius clearance and open sky, maturing into `TreeBase` prefabs after $\approx 3{,}000$ seconds.

### Technical Limitations
- **Permanent Deforestation & Dead Stumps**: When trees are felled, the remaining stump never rots, regrows, or sprouts coppice shoots. Stumps block future sapling growth due to `Physics.OverlapSphere` collision checks, requiring players to spend additional durability and stamina chopping down inert roots.
- **Zero Natural Forest Regeneration**: Wild forests possess zero autonomous propagation logic. Mature trees in Black Forest or Meadows never cast seeds, drop volunteer saplings, or expand their canopy into clear-cuts. Once a forest near a base is cleared, the landscape remains a barren wasteland forever.
- **Lack of Directional Felling Control**: Felling direction is determined by the final axe strike vector `hit.m_dir` and terrain slope gravity. Players cannot cut directional undercut notches (*felling notches*) to deliberately drop multi-ton trees away from their longhouse or into river flumes.
- **Absence of Timber Seasoning or Charcoal Pits**: Raw green wood chopped 5 seconds ago burns with identical thermal efficiency to cured timber. There are no outdoor log seasoning stacks, split-rail wood fences, or earthen charcoal burning clamps (*milor*).

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **TreesReborn** | [ImmernDar](https://thunderstore.io/c/valheim/p/ImmernDar/TreesRebornImmernDar/) | Auto-replanting on tree felling | Automatically replaces felled trees with new saplings and cleans up stumps. | Instant arcade automation; deletes the mechanical presence of stumps and eliminates clear-cutting consequences. |
| **Regrove** | [RegroveTeam](https://thunderstore.io/c/valheim/p/RegroveTeam/Regrove/) | Timed stump-to-sapling transition | Slowly transforms isolated wilderness tree stumps into fresh saplings over several in-game days. | Elegant server-side logic, but restricts regrowth strictly to existing stump positions rather than organic seed spread. |
| **Resource Regrowth** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/Resource_Regrowth/) | Unvisited zone environmental respawn | Regenerates harvested trees, rocks, and bushes in world zones unvisited by players for set days. | Coarse zone-wipe regeneration; does not simulate local seed dispersal or continuous ecological growth. |
| **FallingTrees** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/FallingTrees/) | Timber chain-reaction damage | Amplifies kinetic crushing damage and cascading domino collapse of adjacent trees. | Enhances physics spectacles, but accelerates deforestation without addressing stump decay or replanting. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Automatic stump removal and sapling placement (*TreesReborn*).
- Gradual transformation of stumps into saplings (*Regrove*).
- Zone-based environmental nature respawning (*Resource Regrowth*).

### Open Architectural White Space
- **Ecological Stump Decomposition & Mycological Succession**:
  - Instead of requiring manual chopping, tree stumps slowly rot over 5–10 in-game days, sprouting wild edible mushrooms (Yellow Mushrooms, Blue Mushrooms) before collapsing into rich humus that enriches adjacent soil fertility.
- **Autonomous Seed Dispersal & Volunteer Forest Propagation**:
  - Mature birch, oak, and pine trees periodically spawning wind-carried seed packets during stormy weather: seeds landing on untamed, unpaved soil with sufficient open space naturally sprout into wild saplings, allowing forests to organically reclaim abandoned settlements.
- **Directional Felling Wedges & Notching**:
  - Secondary axe attack ($M_2$) carving a directional notch into the tree trunk: locks the tree's fall hinge along a specific azimuth vector, allowing woodcutters to fell timber away from base walls or downhill into river channels.
- **River Log Flumes & Water Hauling**:
  - Enhancing `TreeLog` hydrodynamics: floating chopped timber logs down mountain rivers directly into coastal mill ponds, avoiding tedious cart hauling across rugged topography.
- **Traditional Charcoal Pits (*Milor*)**:
  - Stacking logs into earth-covered charcoal mounds ignited from the center: provides an authentic Norse alternative to blast furnaces, converting 50 logs into coal over 24 in-game hours with dense aromatic smoke plumes.
