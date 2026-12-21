# Changelog

All notable changes to **XpandedPortal** will be documented in this file.

## [1.2.0] - 2026-12-21

### Added
- **External Portal Recharge Integration**: Added support for companion mods (such as `VikingWards` Heimdall conduits) to control or require territory power for portal energy recharge.

## [1.1.3] - 2026-12-11

### Changed
- **JÃ¶tunn Hard Dependency**: Updated to require JÃ¶tunn directly for reliable server-synced configuration and portal UI integration.
- **Configuration & Build Alignment**: Streamlined configuration synchronization, portal restriction settings, and embedded UI asset loading.

## [1.1.2] - 2026-11-03

### Changed
- **Energy System Tuning**: Synchronized energy system default enablement and balanced wood and stone base teleport costs.

### Fixed
- **Teleport Sickness Duration**: Consecutive portal jumps or overdraft transit now properly refresh and extend the active sickness duration.

## [1.1.1] - 2026-10-29

### Changed
- **Canonical GUID & Namespace Migration**: Formally updated plugin GUID to `com.digitalvikings.xpandedportal` and namespaces to `DigitalVikings.XpandedPortal`.
- **Automatic Configuration Migration**: Seamlessly preserves and migrates player settings from previous configuration files on first launch.

### Fixed
- **Teleport Sickness Duration Refresh**: Consecutive portal jumps or overdraft transit now properly refresh and extend the active sickness duration rather than retaining the original timer.

## [1.1.0] - 2026-10-25

### Added
- **Gear Energy Exemption**: Equipped weapons, armor, and tools no longer penalize portal teleport energy.
- **Multiplayer Group Conduit**: Traveling through an active portal opens a 30-second discount window for following party members with glowing rune visual cues.
- **Categorized Weight Accounting**: Granular configuration toggles for food, consumable, and ammunition portal energy costs.

## [1.0.0] - 2026-10-25

### Added
- **Targeted Destination UI**: Interactive dropdown dial-a-destination portal selection menu (inspired by XPortal).
- **Portal Energy & Recharge System**: Configurable portal energy consumption scaling with carry weight and distance, with automatic equipment weight exemption.
- **Multiplayer Group Conduit**: Traveling through an active portal opens a 30-second discount window for following party members with glowing rune visuals.
- **Travel Restrictions & Safety**: Configurable item transport tiers, weight thresholds, transition speeds, and optional Teleportation Sickness debuff.
- **Ashlands Stone Portal & Server Sync**: Native Stone Portal integration and server-enforced configuration synchronization via JÃ¶tunn.
