# Changelog

All notable changes to **RestedRites** will be documented in this file.

## [0.5.0] - 2026-12-22

### Changed
- Replaced the Seeker trophy crit bonus with `+50%` parry duration.
- Removed legacy Hugin's Compendium rites category (now in VikingHub).

### Fixed
- Added Rested Rite powers and set bonuses to trophy tooltips for new VikingLib UI.

## [0.4.1] - 2026-12-11

### Changed
- **Shared Core Alignment**: Updated integration for VikingLib v0.5.0 with standardized Jotunn dependency handling and shared UI icon loading in the VikingHub Rites tab.
- **Lossless Configuration Layout**: Migrated configuration sections to two-digit numbered headers (`00 - ...`, `01 - ...`) while automatically preserving existing player and server settings.
- **Improved Rested Buff & Comfort Integration**: Refined rested buff synchronization and comfort breakdown reporting for cleaner in-game status visibility.

## [0.4.0] - 2026-11-23

### Added
- **Unified VikingHub Integration**: Added a dedicated **Rites** tab inside the centralized VikingHub window to browse active trophy rites, set synergies, and comfort scaling.
- **Expanded Trophy Roster**: Expanded the trophy roster from 55 to 59 rites with refreshed Leech rite balance tuning.

### Changed
- **Rested Buff & Stat Integration**: Improved rested buff synchronization, HUD display, and stat scaling on VikingLib v0.4.0.

## [0.3.0] - 2026-11-03

### Added
- **Step-Down Rested Buff System**: Comfort tiers now track independent durations, smoothly stepping down to lower active tiers when high comfort expires rather than dropping completely.
- **Resting Loss Diagnostics**: Optional diagnostic logging to pinpoint the exact condition preventing rest (fires, shelter, wet status, or nearby enemies).
- **Comprehensive Rite Configuration**: Fully configurable bonus values, durations, and comfort progression curves.

### Changed
- **Leech Rite Rebalance**: Increased health gained on kill for the Leech trophy rite to 10 HP.

## [0.2.1] - 2026-10-29

### Changed
- **Streamlined Attunement Prompts**: Simplified item stand hover prompts to clean "Attune / Attuned" actions with instant visual feedback.
- **Compendium Stats Tab Overhaul**: Dedicated formatting per trophy set synergy tier and distinct grayed-out styling for inactive or dormant rites.

## [0.2.0] - 2026-10-25

### Added
- **Configurable 24Ã—4 Comfort Progression**: Power scales across Comfort levels 1â€“24 and unlocks up to 4 trophy slots using configurable Reservoir, Uniform, or Custom progression models.
- **Day-1 Meadows Item Stands**: Added an early-game crafting recipe for vertical and horizontal item stands (4 Wood + 1 Leather Scraps at a Workbench), enabling early trophy attunement.
- **Dynamic Slot Hover Feedback**: Clear in-game hover text indicating active anchor, secondary slots, and current comfort scaling.

### Changed
- **55-Creature Rite & Set Synergy Rebalance**: Recalibrated rite power and set synergy bonuses across all biome trophies to align with canonical VikingLib stat tokens.
- **The Draugr Revenants 2-Piece Rework**: Landing a sneak attack now grants Revenant's Fury (+20% Attack Speed and -30% Physical damage taken for 10s) with a custom HUD buff icon.

## [0.1.0] - 2026-10-25

### Added
- **Hearth Trophy Attunement**: Mount creature trophies on item stands near comfort sources and attune (`Shift + E`) to channel passive combat and survival rites while Rested.
- **Configurable 24Ã—4 Comfort Progression**: Power scales across Comfort levels 1â€“24 and unlocks up to 4 trophy slots using configurable Reservoir, Uniform, or Custom progression models.
- **Day-1 Meadows Item Stands**: Added an early-game crafting recipe for vertical and horizontal item stands (4 Wood + 1 Leather Scraps at a Workbench), enabling early trophy attunement.
- **55 Creature Rites & 16 Set Synergies**: Unique passive rites for every native Valheim creature trophy and thematic multi-trophy set bonuses scaled through VikingLib's stat engine.
- **Dynamic Slot Feedback**: Clear in-game hover text indicating active anchor, secondary slots, and current comfort scaling.
