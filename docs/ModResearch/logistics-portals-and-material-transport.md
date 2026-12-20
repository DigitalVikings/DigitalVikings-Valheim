# Research Dossier: Logistics, Portals & Material Transport

## 1. System Overview
Logistics in *Valheim* dictates the friction of long-distance resource distribution. The core loop balances high-value, heavy resources (metals, ores, dragon eggs) against teleportation restrictions, incentivizing reliance on maritime voyages, overland cart routes, or portal network logistics.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Transport and logistics are implemented across `TeleportWorld.cs`, `Inventory.cs`, `ItemDrop.ItemData`, and `Vagon.cs`:
1. **Portal Pairing (`TeleportWorld`)**:
   - `m_tag`: A string identifier matching portal pairs. Only two active portals sharing the identical case-sensitive string form an active wormhole.
   - Proximity & Trigger: `TeleportWorld.Teleport` triggers upon player trigger collider entry.
   - Item Validation: Iterates through player inventory checking `item.m_shared.m_teleportable`. If any non-teleportable item is found, the portal refuses activation with an error banner.
   - **Ashlands Stone Portal (`portal_stone`)**: Permits metal and ore teleportation. It requires high-tier upfront construction materials (Flametal, Molten Cores), but operates with zero recurring running or fuel costs once built.
2. **Ground Transport (`Vagon`)**:
   - Physical rigid-body cart attached to player via `m_spring` and character attachment harness.
   - Mass scales dynamically with total contained cargo weight in `Container.m_inventory`, increasing drag and steep-slope resistance.

### Technical Limitations & Observed Behaviors
- **String Matching Pair Bottleneck**: Vanilla 1:1 tag pairing forces players to construct expansive "portal hubs" with dozens of individual portal structures, creating local draw-call and ZDO network serialization overhead.
- **Cart Physics & Road Design**: High-mass carts on uneven terrain tilt and roll over easily. While the high terrain friction is an intentional design mechanic to encourage road building and cultivator pathway leveling, physics collision hitches against small ground stones and stepped slope seams can feel glitchy.
- **Binary Teleport Restrictions**: Vanilla applies an all-or-nothing check on metal ores without distance-scaled costs, weight limits, or energy depletion systems.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**PortalMonuments**](https://thunderstore.io/c/valheim/p/Disrod/PortalMonuments/) | *Disrod* | Stationary World Waystones | Generates indestructible ancient stone portals scattered across the world; players discover and teleport between them via map pins. World generation + UI integration. |
| [**Wayshrine**](https://thunderstore.io/c/valheim/p/Azumatt/Wayshrine/) | *Azumatt* | World Discovery Transit | Adds discoverable wayshrines scattered across biomes that form a world-transit backbone. Prefab + Network patch. |
| [**XpandedPortal**](https://thunderstore.io/c/valheim/p/DigitalVikings/XpandedPortal/) | *DigitalVikings* | Targeted UI, Energy & Travel Limits | Dropdown destination list, distance/weight-scaled energy consumption, configurable fuel buffers, teleportation sickness debuffs (`SE_TeleportSickness`), and full server synchronization. Code-only patch on `TeleportWorld`. |
| [**XPortal**](https://thunderstore.io/c/valheim/p/SpikeHimself/XPortal/) | *SpikeHimself* | Targeted Portal Selection | Provides dropdown list of all existing portal tags upon interaction, eliminating 1:1 portal pairs. Code-only UI patch. |
| [**TargetPortal**](https://thunderstore.io/c/valheim/p/Smoothbrain/TargetPortal/) | *Smoothbrain* | Map-Based Destination UI | Integrates portal selection directly into the fullscreen map interface. Code-only UI patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Targeted Destination UI** `[Covered by XPortal / TargetPortal / XpandedPortal]`: Eliminating the need for massive portal hubs by selecting destinations dynamically from a single gateway.
- **Stationary World Monuments** `[Covered by PortalMonuments / Wayshrine]`: Replacing player-crafted portable portals with pre-generated ancient stone monoliths discovered through exploration.
- **Dynamic Energy & Travel Penalties** `[Covered by XpandedPortal]`: Recharging energy reserves, transit sickness debuffs, and carry-weight scaling.

### Open Technical White Space (Unaddressed)
- **Platform-Based Vehicle / Cart Teleportation**: Large horizontal stone teleportation pads designed for wheel transit, allowing hitched carts or pack animals to teleport without clipping through vertical arch portals.
- **Paved Road Traction & Cart Buffs**: Explicitly rewarding road engineering by granting cart velocity buffs, collision dampening, and reduced stamina drain when wheels remain on paved or cultivated stone roads.
- **Pack Beast Saddlebags & Caravan Routing**: Equipping tamed beasts with cargo bags and setting waypoints between established bases for automated or escorted logistics.
