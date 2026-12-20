# VikingAI NPC Simulation, Equipment & Virtual Director Reference

VikingAI provides declarative NPC behavior profiles, ZDO-backed inventories, `VisEquipment` syncing for non-players, contextual interaction prompts, and 1 Hz unloaded-zone world simulation.

---

## 1. Declarative Behavior Profiles (`AgentBehaviorProfile`)

Every character resolves an `AgentBehaviorProfile` via `AgentProfileRegistry`:

```csharp
using VikingAI.Profiles;

// Register default profile for custom NPC prefab
var companion = AgentBehaviorProfile.CreateCompanionDefault("MyCompanion");
AgentProfileRegistry.RegisterPrefabProfile("MyCompanion", companion);

// Assign dynamic roles to live NPC and persist to ZDO
var villager = AgentBehaviorProfile.CreateVillagerDefault(
    npc.name, NpcRoleFlags.SmelterTender | NpcRoleFlags.Builder);
AgentProfileRegistry.SetInstanceProfile(npc, villager, persistRoleToZdo: true);
```
When `persistRoleToZdo: true`, writes `VAI_v1_IsNpc` and `VAI_v1_Roles` into the `ZDO`, preserving roles across world sessions.

---

## 2. Non-Player Equipment & Inventories (`NpcEquipmentController`)

Valheim skips beard/hair/back items on non-players. `NpcEquipmentController` fixes this:
- **Paperdoll Sync**: Syncs `m_beardItem`, `m_hairItem`, `m_hiddenLeftItem`, and `m_hiddenRightItem` on `VisEquipment` for non-players.
- **ZDO Inventory Persistence (`"VAI_v1_Inv"`)**:
```csharp
using VikingAI.NPC.Equipment;

npcHumanoid.GetInventory().AddItem(weaponItem);
NpcEquipmentController.EquipBestAvailableGear(npcHumanoid);
NpcEquipmentController.SaveNpcInventory(npcHumanoid);
```
Restored automatically on zone load via `Humanoid.Start`.

---

## 3. Contextual Dialogue & Hover (`NpcInteractionRegistry`)

Add `E` / `Shift+E` interactions without conflicting with native `Tameable`:

```csharp
using VikingAI.NPC.Dialogue;
using VikingAI.Profiles;

public sealed class TalkHandler : INpcInteractionHandler
{
    public string Id => "MyMod.Talk";

    public bool CanInteract(Character npc, AgentBehaviorProfile profile, Player player)
        => profile.IsCustomNpc;

    public string GetHoverSuffix(Character npc, AgentBehaviorProfile profile, Player player)
        => $"[<color=yellow><b>$KEY_Use</b></color>] Talk";

    public bool OnInteract(Character npc, AgentBehaviorProfile profile, Player player, bool hold, bool alt)
    {
        if (hold) return false;
        // Trigger dialog window
        return true; // Handled
    }
}

// Register during Awake()
NpcInteractionRegistry.RegisterHandler(new TalkHandler());
```

---

## 4. Unloaded-Zone Simulation (`VirtualAgentDirector`)

Valheim despawns objects outside the player's active $3 \times 3$ sector grid ($64 \times 64\,\text{m}$). `VirtualAgentDirector` maintains global continuity:
- **Spawn in Unloaded Sectors**: `VirtualAgentDirector.SpawnVirtualAgentZdo(prefab, pos, rot, roles)` creates a raw `ZDO` anywhere on the map.
- **Marching Unloaded ZDOs**: Advance offline agents along terrain heightmaps using `MoveZdoAlongTerrain`.
- **Portal Companion Transit**: Active followers with `CanTraversePortals = true` teleport automatically when their leader steps through a portal.
- **1 Hz Offline Simulation (`IVirtualAgentTask`)**:
  - `TickUnloadedZdo`: Periodically updates agent state/inventory while unloaded.
  - `ApplyCatchUpOnLoad`: Reconciles accumulated offline progress when instantiated.
