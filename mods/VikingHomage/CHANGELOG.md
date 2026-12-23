# Changelog

All notable changes to **VikingHomage** will be documented in this file.

## [0.2.1] - 2026-12-23

### Fixed
- Restricted offering homage to campfires, hearths, and bonfires instead of torches and other light sources.

## [0.2.0] - 2026-12-21

### Added
- **Favor Refund Overflow Grace**: Refunded deity Favor (such as from dismantling consecrated wards) can temporarily exceed your Favor cap with a timed grace window before decaying.

### Changed
- **Ward Interaction Priority**: Looking at a ward while pressing the `Q` spell hotkey now hands off cleanly to ward consecration instead of opening the spell wheel.

## [0.1.1] - 2026-12-11

### Changed
- **VikingLib 0.5.0 Alignment**: Updated configuration handling, spell visual effects, and Homage tab integration to align with `VikingLib` v0.5.0.
- **UI & Stability Polish**: Refined BlÃ³t Wheel sprite loading and server-synced configuration behavior.

## [0.1.0] - 2026-12-10

### Added
- **BlÃ³t Wheel Altar Offerings**: Press `Q` while looking at Campfires (`1.0x`), Hearths (`1.15x`), and Bonfires (`1.30x`) to sacrifice curated items from `DivineOfferings.yml` to Odin, Thor, Tyr, Heimdall, and Freya.
- **Favor Economy & Disfavor**: Personal boss-milestone favor caps, diminishing returns, optional daily decay, and Disfavor penalties when favor drops below threshold.
- **27 Deity Spells & 2-Tier Spell Radial (`Q`)**: Unlock and cast 27 spells across Eikthyr through The Queen progression, with favor costs, durations, and stats configurable via server-synced `DivineSpells.yml`.
- **VikingHub Integration**: Added a Homage spellbook and favor overview tab to `VikingHub` with save-safe character persistence.
