# Changelog

All notable changes to **VikingFoes** will be documented in this file.

## [0.3.0] - 2026-12-22

### Added
- Added bleed, stagger, `Exposed`, and flinch immunities for undead, slime, stone, and spirit creatures.
- Variant creatures now inherit their parent creature's defense and immunity profile.

## [0.2.1] - 2026-12-11

### Changed
- **VikingLib 0.5.0 Alignment**: Updated to require VikingLib 0.5.0 and standardized Jotunn as a required dependency for reliable multiplayer config syncing.
- **Configuration & Migration**: Switched to shared configuration helpers with automatic cleanup of deprecated entries for cleaner server and client config files.
- **Creature Combat Sync**: Streamlined enemy combat stat and bleed integration with VikingLib for smoother progression tuning.

## [0.2.0] - 2026-11-03

### Added
- **Expanded Swamp & Mountain Foes**: Added thematic combat definitions, resistances, and poise thresholds for Blobs, Draugr, Abominations, Deathsquitos, and Fenrings.
- **Multi-Target Cleave Scaling**: Large creatures and behemoths now possess custom multi-target cleave ratios for sweeping heavy attacks.
- **Creature Bleed Lacerations**: Configurable bleeding afflictions applied by beasts and sharp-tipped strikes (Boar, Serpent, Wolf, Draugr Elite, Deathsquito).

### Changed
- **Monster Bleed Toggle**: Added master toggle under feature settings to enable or disable monster-inflicted bleeding.

## [0.1.1] - 2026-10-25

### Added
- **Monster Bleed Toggle**: Added a configuration option to toggle creature on-hit bleed afflictions, defaulting to disabled.
- **Large Enemy Cleave Profiles**: Integrated with VikingLib's creature cleave table to assign 100% continuous cleave to large behemoths and sea monsters.
- **Expanded Creature Combat Profiles**: Configured physical damage types, continuous resistances, decoupled poise thresholds, and on-hit bleed afflictions for Skeletons, Blobs, Draugr, Abominations, Deathsquitos, and Fenrings.

### Fixed
- **Build & Packaging Automation**: Resolved version string escaping in deployment and packaging toolchain.
- **Documentation & Compendium**: Clarified anatomical damage profiles and poise stagger thresholds across creature tiers.

## [0.1.0] - 2026-10-22

### Added
- **Anatomical Damage Resistances**: Physical resistances tailored to creature physiology, penalizing mismatched attacks while rewarding elemental counter-play.
- **Physical Attack Type Conversions**: Creature attacks deliver accurate physical damage types (Boar slashing tusks, Brute blunt strikes, Serpent piercing bites).
- **Poise Stagger Ratings**: Creatures have calibrated poise pools governing stagger resistance, rewarding heavy blunt strikes and timed parries.
- **Organic Bleed Afflictions**: Predator attacks naturally inflict lacerating bleeds scaling with target armor through VikingLib's status effect pipeline.
