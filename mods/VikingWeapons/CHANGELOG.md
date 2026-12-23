# Changelog

All notable changes to **VikingWeapons** will be documented in this file.

## [0.5.0] - 2026-12-23

### Changed
- Reworked Knives into low-stamina flurry weapons, removing unaware ambush bonuses from the first two slash swings while keeping the standard `2x` pierce ambush bonus on the thrust finisher.
- Kept the `6x` unaware ambush bonus exclusively on the Knife secondary leap-strike.
- Removed the vanilla `4x`/`6x` backstab bonuses from Unarmed and Fist/Claw weapons so piercing claws only receive the standard `2x` pierce ambush bonus.

## [0.4.0] - 2026-12-22

### Added
- Added combat overhaul sections (`02 - Combat Mechanics`, `03 - Blocking & Guard`, `04 - Armor & Durability`).
- Added shield and weapon poise retaliation settings.

### Changed
- Reorganized config into 13 sections with Advanced sliders and migration.
- Mace Stagger Executioner now requires a full poise stagger.
- Removed the 1H Sword Parry Riposte buff.

## [0.3.1] - 2026-12-20

### Added
- **Visual Dossier Integration**: Weapon family passives (Parry Riposte, Timber Cleave, Stagger Executioner) and overhauled attack profiles now display directly inside VikingLib's visual item dossiers.

### Changed
- **VikingLib 0.5.0 Alignment**: Updated to require VikingLib 0.5.0 and standardized Jotunn as a required dependency for consistent server-synced configuration.
- **Live Config & Weapon Families**: Reorganized settings by weapon family so toggling features or tuning values in-game applies immediately without restarting.
- **Configuration Migration**: Automatically migrates legacy config entries and cleans up deprecated settings on startup.

## [0.3.0] - 2026-11-03

### Added
- **Secondary Attack Overhaul**: Added Sword Riposte, Claw Kick-to-Pounce leap chain, Sledge Haft Jab for rapid interrupts, and 2H Battleaxe Hook & Drag.
- **Log Splitter Trait**: 1H Battleaxes deal bonus secondary chop damage against felled trees and fallen timber logs.
- **Fist Combat Tuning**: Added dedicated attack speed and damage multipliers for crafted fist and claw weapons.
- **Shield Poise Retaliation**: Blocking attacks now deals poise damage to attackers, with massive poise bursts on timed parries.

### Changed
- **Bare-Hand Separation**: Unarmed bare hands retain the classic kick secondary while only crafted claws execute the pounce leap combo.
- **Organized Configuration**: Restructured all settings into sequential weapon categories with master category toggles at the top.

### Fixed
- **Atgeir Secondary Scaling**: Fixed knockback scaling on polearm spin attacks and removed redundant tooltip trait lines.

## [0.2.0] - 2026-10-25

### Added
- **Knives Archetype Overhaul**: Primary combo attacks deliver Slashing damage, while combo finishers and leap attacks deal heavy Piercing strikes.
- **Swords Secondary Calibration**: Added secondary damage multiplier and cleave configuration options.
- **Dynamic Config Reloading**: Automatic in-game weapon profile and prefab re-registration upon configuration changes.
- **1H Axe Log Splitter**: Secondary overhead chop deals bonus Chop damage against felled trees and fallen logs.
- **Fists & Claws Speed Calibration**: Added configurable attack animation speed multipliers for primary punches and secondary kicks.
- **Secondary Weapon Overhauls**: Riposte counter-thrust for 1H swords, kick-to-pounce chain for claws, haft jab for sledges, and hook & drag for battleaxes.

### Changed
- **Configuration Hierarchy**: Reorganized settings into clean per-weapon sections with top-level master toggles and seamless migration from legacy configs.

### Fixed
- **Atgeir Secondary Knockback**: Resolved redundant tooltip traits and extraneous combat logging on secondary spin attacks while maintaining dynamic knockback scaling.

## [0.1.0] - 2026-10-25

### Added
- **1H Spear Overhaul & Hamstring**: Forward underhand thrusts with +0.6m reach and lowered hitboxes; throws inflict a 30% Hamstring slow for 6 seconds.
- **Tactical Secondary Conversions**: Distinct damage profiles for heavy attacks: Piercing sword thrusts, Blunt battleaxe pommel pokes, Slashing atgeir spins, and Piercing knife leaps.
- **Weapon Cleave Engine**: Primary swings on swords (25%), battleaxes (40%), and 1H axes (35%) cleave multiple foes without split damage penalties.
- **Stagger Executioner**: Mace secondary uppercuts deliver a 4.0Ã— damage multiplier against staggered foes (6.0Ã— total damage).
- **Knife Archetype Overhaul**: Primary swings convert to Slashing damage, while combo finishers and leap stabs deliver Piercing strikes.
- **Responsive Attack Cadence**: Accelerated secondary windup animations on 1H Axes and Clubs for fluid combat pacing.
