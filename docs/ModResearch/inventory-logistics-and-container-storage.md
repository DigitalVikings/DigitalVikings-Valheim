# Inventory Management, Item Stacking & Container Logistics in Valheim

## 1. System Overview

Survival progression in *Valheim* relies fundamentally on physical item logistics (`Inventory.cs`). Players gather raw timber, mined mineral ores, forage produce, mob trophies, and refined equipment, managing a fixed 2D grid of 32 player inventory slots ($8 \times 4$) constrained by slot capacity, per-item stack sizes, and a strict carry-weight threshold (base 300 units, expandible to 450 with the *Megingjord* belt).

In player settlements, storage logistics are anchored to crafted containers (`Container.cs`): wooden chests, reinforced iron chests, blackmetal chests, and personal lockboxes. However, vanilla Valheim provides zero automated storage management: containers do not link to nearby workstations, players must manually open each chest and transfer materials by hand, quick-sorting does not exist, and adding items via code incurs severe memory allocation spikes due to transient GameObject instantiation.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The storage and inventory engine is implemented through the following components:
- **`Inventory.cs`**: The core inventory data container attached to players, containers, tombstones, and carts:
  - Backed by `List<ItemDrop.ItemData> m_inventory` with dimensional bounds `m_width` and `m_height`.
  - Item Add Lifecycle (`AddItem(string name, ...)`):
    - When adding an item by prefab name, the vanilla engine literally executes:
      ```csharp
      GameObject gameObject = Object.Instantiate(itemPrefab);
      ItemDrop component = gameObject.GetComponent<ItemDrop>();
      ...
      AddItem(component.m_itemData, ...);
      Object.Destroy(gameObject);
      ```
    - Instantiating and immediately destroying a full Unity GameObject prefab simply to extract its `ItemData` generates severe heap allocations and garbage collection pressure during batch loot operations.
- **`Container.cs`**: The interactive piece managing stationary or mobile storage:
  - Houses an internal `Inventory` instance serialized directly into the container's networked ZDO byte array (`ZDOVars.s_items`).
  - Implements proximity locking: `IsInUse()` prevents simultaneous access by multiple players to prevent item cloning desync.
- **`InventoryGui.cs`**: The master inventory UI manager:
  - Coordinates drag-and-drop mechanics between player inventory, container grids, crafting station queues, and split dialogs.

### Technical Limitations & Observed Behaviors
1. **The "Transient Prefab Instantiation" Memory Leak**:
   - Every programmatic invocation of `Inventory.AddItem(string name, ...)` calls `Object.Instantiate` followed by `Object.Destroy`. In large multiplayer servers where automation mods or trader bots deposit hundreds of items, this triggers frequent multi-millisecond GC hitches on the main thread.
2. **Workstation Disconnect (Manual Hauling Friction)**:
   - Workbenches, forges, black forges, and cooking cauldrons strictly pull resources from the player’s personal inventory.
   - Crafting endgame armor or upgrading tools requires opening 5–10 separate categorized chests, withdrawing heavy metal ingots, walking encumbered to the anvil, crafting, and returning excess ingots to storage.
3. **Absence of Quick-Stack & Auto-Sort**:
   - Returning from a gathering expedition requires opening every storage chest individually and manually clicking/dragging items. There is no native "Quick Stack to Nearby Chests" or "Restock Consumables" button.
4. **Binary Carry-Weight Cliff (Encumbered Paralysis)**:
   - Exceeding max carry weight by even $0.1$ unit instantly imposes the `Encumbered` debuff: sprint, run, and jump are completely disabled, stamina does not regenerate while walking, and stamina drains steadily until the player halts.
5. **No Visual Container Indexing**:
   - Vanilla chests have identical external appearances within each tier. Differentiating between a chest filled with Iron vs Copper requires placing manual wooden sign pieces above every chest and typing labels by hand.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Quick Stack Store](https://thunderstore.io/c/valheim/p/Goldenrevolver/Quick_Stack_Store/)** | *Goldenrevolver* | One-click button to dump matching items from player inventory into all nearby chests within range, with item-favoriting locks and inventory sorting. | Harmony UI patch hooking `InventoryGui` and container scanning loops. |
| **[AzuCraftyBoxes](https://thunderstore.io/c/valheim/p/Azumatt/AzuCraftyBoxes/)** | *Azumatt* | Enables crafting stations, building hammer placement, smelters, and kilns to draw resources directly from nearby chests. | Transpiler patch intercepting `Player.HaveRequirements` and inventory queries. |
| **[ItemDrawers](https://thunderstore.io/c/valheim/p/makail/ItemDrawers/)** | *makail* | Compact physical wooden drawer pieces holding up to 9,999 units of a single item, projecting the item's 3D icon and quantity directly on the face. | Custom piece prefab with bespoke serialized ZDO storage. |
| **[SmartContainers](https://thunderstore.io/c/valheim/p/Searica/SmartContainers/)** | *Searica* | Automatically sorts items deposited into a master inbox chest across a network of categorized base containers. | Background container routing engine. |
| **[AzuExtendedPlayerInventory](https://thunderstore.io/c/valheim/p/Azumatt/AzuExtendedPlayerInventory/)** | *Azumatt* | Expands player inventory with dedicated slots for equipped armor, utility accessories, and customizable hotkey quick slots. | UI grid overhaul and save data manager. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Crafting from Nearby Containers**: Solved by *AzuCraftyBoxes* and *CraftFromContainers*, eliminating base hauling.
- **One-Click Quick-Stacking**: Solved by *Quick Stack Store*, allowing effortless inventory offloading.
- **Bulk Item Drawers & Visual Labeling**: Solved by *makail/ItemDrawers*, enabling high-density bulk warehouse storage.

### Open Technical White Space (Unaddressed)

1. **Zero-Allocation Item Cloning Architecture**:
   - *Current State*: `Inventory.AddItem(name)` instantiates full Unity GameObjects in memory.
   - *White Space*: Pure memory cloning via `ItemData`:
     - Cache prototype `ItemDrop.ItemData` references in `ObjectDB`.
     - When synthesizing items, execute `ItemData.Clone()` directly in RAM without touching Unity scene graph instantiation (`Object.Instantiate`), completely eliminating GC spikes during inventory operations.

2. **Graduated Encumbrance & Athletic Strain**:
   - *Current State*: Encumbrance is an all-or-nothing binary paralysis cliff.
   - *White Space*: Non-linear progressive encumbrance curve:
     $$\text{OverloadRatio} = \frac{\text{CurrentWeight} - \text{MaxWeight}}{\text{MaxWeight}}$$
     - Overload $0\% - 25\%$: Movement speed reduced by $-15\%$, jump stamina increased by $+25\%$.
     - Overload $25\% - 50\%$: Speed reduced by $-40\%$, health drains slowly (straining muscles).
     - Overload $> 50\%$: Complete immobilization.
     - Allows desperate players to slowly hobble 10 meters back to a chest with a heavy load rather than dropping items in the dirt.

3. **Settlement Villager Hauling & Logistics (`VikingAI` Settlement Integration)**:
   - *Current State*: Containers rely on player manual interaction or instantaneous magical wireless teleportation mods.
   - *White Space*: Physical NPC logistics:
     - Tamed thralls or settlement companions (`VikingAI` work roles) claim "Hauler" duties.
     - NPCs physically walk to smelter output piles, gather refined bars, carry them to designated storage chests, and restock kiln fuel, creating living, animated domestic settlements.

4. **Diegetic Chest Inscription & Runemarked Locks**:
   - *Current State*: Players attach floating 2D text signs above chests.
   - *White Space*: Direct wood carving:
     - Interacting with a chest with a flint knife carves glowing runic icons directly onto the wooden lid (e.g., Wood rune, Metal rune, Food rune), providing aesthetic organization without cluttering bases with floating sign entities.
