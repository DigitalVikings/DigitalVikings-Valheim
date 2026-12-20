# VikingAI Spatial Grid & Smart Affordances Reference

VikingAI replaces expensive per-frame physics queries and Unity scene searches with a zero-allocation spatial grid and a synchronized Smart Object reservation system.

---

## 1. Spatial Character Grid (`SpatialCharacterGrid`)

Never call `Physics.OverlapSphere` or `FindObjectsOfType<Character>` in AI ticks or combat loops.

```csharp
using VikingAI.Core;

// Fast O(1) cell lookup for nearby characters within radius
var nearby = SpatialCharacterGrid.QueryRadius(position, radius: 10f);
foreach (var character in nearby)
{
    // Process neighbor
}
```
- Maintained automatically via `Character` lifecycle patches.
- Powers pack separation, ally alert calls, and follower spacing.

---

## 2. Piece Registry (`PieceRegistry`)

Tracks interactive base pieces and workstations without scene scans:
- Subscribes to `WearNTear`, `Door`, `Smelter`, `Container`, `Fireplace`, `Plant`, `Pickable`, `Bed`, `Chair`.
- Instant spatial lookups for crafting, fueling, and repair affordance candidates.

---

## 3. Smart Object Settlement Affordances (`AffordanceRegistry`)

Coordinates multi-NPC settlement labor without race conditions:

### Built-in Providers
- **`SmelterAffordanceProvider`**: Empty ore/coal and refuel smelters (`SmelterTender` role).
- **`FireplaceAffordanceProvider`**: Refuel fires below 45% fuel (`Guard`, `SmelterTender`, `Hauler`).
- **`RepairPieceAffordanceProvider`**: Path to damaged pieces ($< 85\%$ HP) with hammer (`Builder`).
- **`HarvestPickableAffordanceProvider`**: Pick ripe crops/berries (`Farmer`).
- **`LeisureChairAffordanceProvider`**: Relax/sit during evening hours (`AllSettlement`).

### Reservation Protocol
Before interacting with an affordance, the slot must be claimed:
```csharp
if (!AffordanceRegistry.IsReservedByOther(target, agent))
{
    if (AffordanceRegistry.TryReserve(target, agent))
    {
        // Proceed with pathing and interaction
    }
}

// Upon completion or interruption:
AffordanceRegistry.ReleaseReservation(target, agent);
```

### Implementing Custom `IAffordanceProvider`
```csharp
using VikingAI.NPC.Affordances;
using VikingAI.Profiles;

public sealed class AnvilWorkProvider : IAffordanceProvider
{
    public string Id => "MyMod.AnvilWork";
    public NpcRoleFlags RequiredRole => NpcRoleFlags.Builder;

    public bool TryFindBestCandidate(Character agent, AgentBehaviorProfile profile,
        float searchRadius, out AffordanceCandidate candidate)
    {
        candidate = default;
        // Search PieceRegistry for available workstation piece
        return false;
    }

    public void CompleteInteraction(Character agent, AgentBehaviorProfile profile, in AffordanceCandidate candidate)
    {
        // Interaction logic
    }
}

// Register during Awake()
AffordanceRegistry.RegisterProvider(new AnvilWorkProvider());
```
