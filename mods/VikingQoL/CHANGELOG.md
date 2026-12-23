# Changelog

All notable changes to **VikingQoL** will be documented in this file.

## [0.2.0] - 2026-12-23

### Added
- **Deconstruct Ships & Carts**: Cleanly remove empty ships and carts with the hammer, refunding materials directly into your inventory (overflow drops at your feet instead of sinking in deep water).
- **No Slip on Roofs & Slopes**: Raises the walkable slope angle on player-built structures (`70Â°` default), with an optional separate toggle for natural terrain slopes (`false` / `55Â°` default).
- **Infinite Torch & Light Fuel**: Grants infinite fuel to decorative torches, sconces, braziers, and lanterns while keeping cooking/heating fires (campfires, hearths, bonfires) independently configurable (`false` by default for `VikingClimate` compatibility).
- **Refuel from Chests**: Added `Refuel Mode` in `[02 - Craft and Build]` next to Craft and Build Mode, pulling fuel from nearby containers when pressing Use on fires, torches, sconces, or braziers without fuel in your inventory.

### Fixed
- Moved the player inventory action buttons (`Quick Stack`, `Restock`, `Sort`) into a fixed-slot bar above the inventory panel so they stay clear of `Take All` and keep fixed positions as buttons are toggled or added.
- Fixed infinite-fuel light sources still displaying remaining fuel or accepting fuel input when toggled on while already loaded in the world.
- Fixed vehicle deconstruction allowing removal of ships or carts that still contained cargo, were in use, or had players aboard.

## [0.1.0] - 2026-12-18

### Added
- Delegated storage logistics: craft and build from nearby containers, quick stack and restock (including the currently open chest), one-click vehicle unloading, `Leave One In Chest` preservation, `[Ignore]` / `[Locked]` exclusions, and feeding trough protection.
- Inventory hygiene and crafting UX: slot favoriting, genealogy-aware inventory sorting with `EquipmentAndQuickSlots` slot protection, auto-equip strongest shield (prioritizing favorites) with 1H weapons, decoupled recipe search (with full keyboard capture) and craftable-only filtering, and automatic gear repair at matching stations.
- Chest visibility and station helpers: left-to-right top item icon hover previews, persistent custom chest renaming, glowing item-search chest highlights, and read-only production hover timers.
- Base maintenance and farming: hammer radius building repair with brief repair highlights, rapid/chest station quick-fill, all-or-nothing `5x5` Cultivator grid planting, `2m` radius harvesting, and customizable shortcuts with always-on toggles.
- World, HUD, and map polish: floating water drops, instant creature ragdoll loot, separate auto-open and auto-close doors, compact HUD clock and inventory telemetry, 2-way Cartography Table sync, and deduplicated smart map pins.
