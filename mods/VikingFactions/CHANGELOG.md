# Changelog

All notable changes to **VikingFactions** will be documented in this file.

## [0.2.1] - 2026-12-11

### Changed
- **VikingAI 0.3.0 Alignment**: Updated to require VikingAI 0.3.0 and standardized Jotunn as a required dependency for consistent server-synced configuration.
- **Two-Digit Config Sections**: Migrated configuration sections to numbered two-digit prefixes so settings stay cleanly ordered in configuration managers.
- **Hospitality & Interaction Polish**: Refined Wayfarer base hospitality detection and NPC interaction responsiveness.

## [0.2.0] - 2026-11-03

### Added
- **Wayfarer Domestic Living**: Wayfarers resting inside player bases now seek out chairs and benches to sit, sleep properly in beds, and walk at a leisurely indoor pace.
- **Fortress Egress Dialogue**: Wayfarers visiting enclosed player fortresses speak parting farewell dialogue before cleanly departing once their visit completes.

### Fixed
- **Star Level Suppression**: Wayfarer NPCs are strictly locked to level 1, preventing accidental high-star combat stat scaling.

## [0.1.0] - 2026-10-25

### Added
- **Wayfarers & Mead Hall Hospitality**: High-comfort sheltered halls with lit hearths attract wandering Viking travelers who rest by the fire, eat from communal chests, sleep in free beds, and depart if neglected.
- **Physical Raider Warbands & Camps**: Base raids manifest as physical warbands (Exile Marauders, Draugr Reavers, Fuling Plunderers) marching from real fortified camps.
- **Chest Heist Mechanics**: Raiders breach defenses to siphon goods from storage chests, slowing down under heavy loads as they retreat toward their camp with stolen loot.
- **Bounty Retaliation**: Intercept raiders on the road to recover stolen goods, or assault their map-marked camp to reclaim your loot and claim the Warlord's bounty.
- **Configurable Raid Interception**: Server-authoritative settings allow vanilla raids to seamlessly convert into physical camp assaults or remain in standard arcade mode.

### Fixed
- **Wayfarer Base Navigation & Enclosed Hall Traversal**: Added raycast obstruction detection and doorway waypoint staging during arrival and departure. Wayfarers autonomously pathfind through gates and doors rather than walking endlessly into palisades or walls, with graceful despawn timeouts for sealed bases.
- **Wayfarer Furniture Sitting & Ceiling Teleport Prevention**: Enforced strict vertical elevation and line-of-sight checks on chair and bed arrival, preventing wayfarers from interacting with furniture on upper floors through ceilings. Extended sitting dwell to 45â€“90 seconds.
- **Bed Sleeping Alignment**: Wayfarers sleep aligned directly atop the mattress facing the bed length rather than on the floorboards, cleanly stepping onto the spawn point when waking.
- **Wayfarer Star Suppression**: Hard-locked Wayfarers to Level 1, preventing unwanted star ranks or chevrons.
- **AI Locomotion Heap Allocation**: Replaced reflective method invocations with zero-allocation delegates in AiHelpers, eliminating per-frame memory churn during raider heists and wayfarer wandering.
- **Wayfarer Dialogue Interaction**: Direct interaction now triggers contextual spoken dialogue bubbles, reserving detailed guest dossiers for Shift-inquiries.
