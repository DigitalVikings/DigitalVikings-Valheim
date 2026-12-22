## Data-Driven Foe Schema & Vanilla Creature Snapshot
- Generate an offline vanilla baseline snapshot (`vanilla_creatures.json`) from Valheim 1.0 + Deep North creature prefabs capturing base health, vanilla resistances, stagger animation availability, and native creature attacks (damage types, force, range, cooldown).
- Migrate hardcoded `FoeRegistry.cs` overrides into a layered, family-inherited `mods/VikingFoes/data/foes.json` schema (`families` + `extends` + per-attack overrides) with optional user/modpack override loading from `BepInEx/config/VikingFoes/`.
- Share the vanilla snapshot + `foes.json` schema directly with the Studio Command Center creature compendium and future in-game bestiary views.
