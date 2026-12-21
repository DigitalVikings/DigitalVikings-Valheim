# Changelog

All notable changes to **VikingWards** will be documented in this file.

## [0.3.0] - 2026-12-21

### Added
- **VikingHomage Pantheon Alignment**: Aligned wards 1:1 with the five `VikingHomage` deities (**Odin**, **Thor**, **Freya**, **Heimdall**, and **Tyr**).
- **Delegated VikingQoL & Portal Charging**: Consecrated wards now unlock patron-specific `VikingQoL` conveniences within their territory.
- **Deconstruction Refunds**: Dismantling a consecrated ward refunds spent Favor with a temporary overflow grace window above your Favor cap.

### Changed
- **Direct Favor Channeling & Dialog Redesign**: Pressing `Q` while looking at a ward now opens the redesigned obsidian-and-gold consecration dialog directly (requiring `VikingHomage` as a dependency).

## [0.2.1] - 2026-12-11

### Changed
- **Shared Core Alignment**: Updated integration for VikingLib v0.5.0 with standardized Jotunn dependency handling and shared stat synchronization.
- **Lossless Configuration Layout**: Migrated configuration sections to two-digit numbered headers (`00 - ...`, `01 - ...`) while automatically preserving existing player and server settings.
- **Ward Conduit Stability**: Refined ward offering, sanctuary, and stat scaling behavior for smoother multiplayer and server synchronization.

## [0.2.0] - 2026-11-03

### Added
- **Level 0 Baseline Deity Blessings**: Newly consecrated wards immediately grant thematic baseline blessings (Odin domestic sanctuary, Thor carry weight, Frey food drain reduction, Tyr posture and defense, Freya health regeneration).
- **Substantial Tier 1-5 Scaling**: Complete scaling overhaul making high-tier wards powerfully impact settlement life, agriculture, crafting, and defense.
- **Sequential Configuration Layout**: Reorganized all ward settings into sequential, numbered sections with server-authoritative synchronization.

### Changed
- **Rebalanced Upgrade Recipes**: Slashed metal and core requirements by 50% and replaced unteleportable items to provide smoother base progression.

## [0.1.1] - 2026-10-25

### Added
- **Seat of Power Baseline Blessings**: Unupgraded dedicated wards provide immediate utility: Odin PvP sanctuary, Thor +75kg carry weight, Frey 50% slower food decay, Tyr fortified posture, and Freya +100% health regen.
- **Sequential Configuration**: Exposed all baseline and tier bonuses as server-synced BepInEx settings with two-digit section numbering.

### Changed
- **Deity Power Scaling**: Significantly elevated blessings across all tiers so warded bases feel like authentic seats of power.
- **Rebalanced Upgrade Costs**: Reduced material quantities across all deity tiers, replacing prohibitive prerequisites to keep progression accessible and rewarding.

### Fixed
- **Crafting Speed Acceleration**: Thor Tier 4 (Craftsman's Spark) now accelerates crafting station production within the ward zone.
- **Dynamic Tooltips & Inscriptions**: Ward hover text and slate dialog inscriptions now dynamically display live configured values.

## [0.1.0] - 2026-10-22

### Added
- **Divine Conduits**: Dedicate defensive Wards to one of five Norse patrons (Odin, Thor, Frey, Tyr, Freya) through an interactive inscribed Ward Slate interface.
- **Consecration Offerings**: Deposit thematic offerings (gems, trophies, resin, fine wood) to unlock higher rite tiers within the ward perimeter.
- **Domestic Sanctuary & Deterrence**: Restricts unauthorized door and container tampering while reducing wild predator detection ranges outside walls by 85%.
- **Territory Buffs & Rites**: Attuned wards project passive combat, harvest acceleration, and health/stamina restoration bonuses to defenders within the dome.
