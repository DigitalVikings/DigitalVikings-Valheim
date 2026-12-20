# VikingAI Navigation, Flow Fields & Context Steering Reference

VikingAI replaces vanilla pathfinding and locomotion bottlenecks with a 2.5D clearance navigation graph, player-centric tactical flow fields, 16-ray context steering, and automated doorway actuation.

---

## 1. 2.5D Clearance Navigation (`NavGraphManager`)

Native Valheim pathfinding is restricted by 12 fixed agent types, high seam costs (`m_linkCost = 10f`), and closed door failures. VikingAI provides:
- **Native Patch Acceleration**: Lowers seam penalty to `1.2f` and processes up to 3 async tile builds per tick.
- **Clearance A* Grid (`ClearanceAStarSolver`)**: Solves over $32 \times 32\,\text{m}$ sectors with 2-pass Chamfer distance transform, supporting door opening, vertical ledge hops, and structural breach pathing.

### Custom Traversal Rules (`INavTraversalRule`)
```csharp
using VikingAI.Navigation;
using VikingAI.Profiles;

public sealed class LadderTraversalRule : INavTraversalRule
{
    public string Id => "MyMod.Ladder";

    public bool TryEvaluateEdge(Character? agent, AgentBehaviorProfile profile,
        in NavCell from, in NavCell to, float horizontalDist, out float costMultiplier)
    {
        costMultiplier = 1.5f;
        // Evaluate vertical structural connection
        return (to.Flags & NavSurfaceFlags.Structure) != 0 && Mathf.Abs(to.FloorY - from.FloorY) > 1.2f;
    }
}

// Register during Awake()
NavGraphManager.RegisterTraversalRule(new LadderTraversalRule());
```

---

## 2. Tactical Flow Fields (`TacticalFlowField`)

Maintains a $64 \times 64\,\text{m}$ ($32 \times 32$ cells at $2\,\text{m}$ resolution) Dijkstra flow field around combat targets, updating at $5\,\text{Hz}$:
- Stamps dynamic obstacles, fire hazards, and crowd density.
- $O(1)$ sampling for crowd coordination:
```csharp
var field = TacticalFlowField.GetOrUpdateForTarget(target);
if (field.TrySampleFlow(agent.transform.position, out Vector3 flowDir))
{
    // Use flowDir for fluid crowd movement around chokepoints
}
```

---

## 3. 16-Ray Context Steering (`SteeringPipeline`)

Replaces vanilla single-ray `MoveAndAvoid` with a 16-slot radial map (`Interest[16]` and `Danger[16]` at $22.5^\circ$ spacing with parabolic interpolation).

### Built-in Contributors
1. `PathAndFlowSteeringContributor` (Priority 10): Desired path waypoint & flow blend.
2. `NeighborSeparationContributor` (Priority 20): Flocking repulsion via `SpatialCharacterGrid`.
3. `ObstacleWhiskerContributor` (Priority 30): Short-range whiskers for doorway and corner rounding.
4. `HazardAvoidanceContributor` (Priority 40): Repulsion from burning fires in `PieceRegistry`.
5. `PlayerYieldContributor` (Priority 50): Friendly/tamed agents yield to player walk paths.

### Custom Contributor (`ISteeringContributor`)
```csharp
using VikingAI.Locomotion;
using VikingAI.Profiles;

public sealed class ZoneRepulsionContributor : ISteeringContributor
{
    public string Id => "MyMod.Repulsion";
    public int Priority => 35;

    public void Evaluate(Character agent, AgentBehaviorProfile profile, Vector3 desiredDir, ContextSteeringMap map)
    {
        // map.AddDirectionalDanger(dirToAvoid, dangerStrength: 0.8f, spreadCos: 0.4f);
    }
}

// Register during Awake()
SteeringPipeline.RegisterContributor(new ZoneRepulsionContributor());
```

---

## 4. Decoupled 360° Strafing & Doors

- **360° Combat Strafing**: `LocomotionPatches` locks `LookTowards` onto target while directing movement vector into `character.SetMoveDir(desiredDir)`.
- **Door Actuation (`DoorTraversalController`)**: Agents with `CanOpenDoors` trigger `"UseDoor"` RPC within $2.4\,\text{m}$, and close it after stepping clear ($> 2.2\,\text{m}$) if `AutoCloseDoors` is enabled.
- **Polar Formations**: Assigns deterministic V-wedge follower slots behind leaders.
