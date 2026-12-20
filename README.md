# DigitalVikings — Valheim Mod Suite

A modular, systemic Valheim mod suite built around two orthogonal foundational frameworks (`VikingLib` and `VikingAI`), a delegated logistics foundation (`VikingQoL`), and a curated set of independent gameplay overhauls — developed and packaged together in a single monorepo while remaining independently installable via Thunderstore.

---

## Mods

### Foundations
| Mod | Description |
|---|---|
| [VikingLib](mods/VikingLib/README.md) | Combat damage pipeline, 3-tier stat math, canonical status effects, visual item dossiers, and 910-item genealogy database. |
| [VikingAI](mods/VikingAI/README.md) | 2.5D clearance navigation graph, tactical flow fields, context steering, smart affordances, and unloaded-zone NPC simulation. |
| [VikingQoL](mods/VikingQoL/README.md) | Delegated storage, crafting, farming, and base logistics foundation unlocked by progression mods or toggled `AlwaysOn`. |

### Core Overhauls (`VikingLib`)
| Mod | Description |
|---|---|
| [RestedRites](mods/RestedRites/README.md) | Mounted trophy attunement (`Shift+E`), Comfort-scaled rites, set synergies, and step-down Rested timers. |
| [VikingClimate](mods/VikingClimate/README.md) | Dynamic thermodynamic climate engine with microclimates, building insulation, gear insulation, and progressive exposure. |
| [VikingFoes](mods/VikingFoes/README.md) | Enemy stat overhauls, calibrated armor/poise curves, anatomical resistances, and bleed afflictions. |
| [VikingHomage](mods/VikingHomage/README.md) | Blót Wheel fire offerings (`Q`) for 5 Norse deities, Favor progression/disfavor, and 27 unlockable spells. |
| [VikingNutrition](mods/VikingNutrition/README.md) | Biome-balanced food signature stats, long-horizon digested echoes, and Spice of Life milestones. |
| [VikingSkills](mods/VikingSkills/README.md) | Panoramic Rune Sanctuary HUD, 240 milestone keystones across 24 skills, and Hearthside Rested attunement. |
| [VikingUpgrades](mods/VikingUpgrades/README.md) | Class-driven RPG equipment upgrade trait choices and station reforging. |
| [VikingWards](mods/VikingWards/README.md) | Divine Conduit wards aligned 1:1 with VikingHomage's pantheon, unlocking VikingQoL perks and XpandedPortal charging. |
| [VikingWeapons](mods/VikingWeapons/README.md) | Tactile melee weapon and shield overhauls with distinct class identities and combat cues. |

### Living World (`VikingAI`)
| Mod | Description |
|---|---|
| [VikingFactions](mods/VikingFactions/README.md) | Wayfarer Mead Hall hospitality NPCs and Marauder heist warbands with physical retaliation camps. |

### Standalone (Jötunn)
| Mod | Description |
|---|---|
| [VikingHusbandry](mods/VikingHusbandry/README.md) | Active rodeo subdual taming, 4-state companion stances, feeding troughs, and paddock density control. |
| [VikingWorlds](mods/VikingWorlds/README.md) | Geomorphology-driven 6-stage world generation pipeline, Studio UI, and custom minimap shader. |
| [XpandedPortal](mods/XpandedPortal/README.md) | Targeted destination portal UI, energy & recharge economy, travel restrictions, and server sync. |

---

## Repository Structure

```text
DigitalVikings-Valheim/
├── DigitalVikings.sln        # All 16 mods + tests + preview tools
├── Environment.props.template# Copy to Environment.props for local paths & profile
├── suite.json                # Canonical mod registry, dependency order & TS categories
├── mods/
│   ├── Directory.Build.props # Shared Valheim / Unity / Jötunn / BepInEx config
│   ├── Directory.Build.targets
│   └── <ModName>/            # Independent manifest.json, changelogs/, src/, README.md
├── tests/
│   └── VikingClimate.Tests/
├── tools/
│   ├── AssetPipeline/        # Blender/AI/Unity asset pipeline (venvs & caches local-only)
│   ├── TooltipPreviewer/     # Cross-mod item & dossier explorer
│   ├── VikingHubPreview/     # SkiaSharp UI previewer
│   └── scripts/              # Release, Thunderstore publish, config sync & verification
└── docs/
    └── ModResearch/          # Domain design & vanilla mechanics research notes
```

---

## Development Setup

1. Install **.NET 8 SDK** and **Valheim** (with BepInExPack + Jötunn in a Gale or r2modman profile).
2. Copy `Environment.props.template` to `Environment.props` and set your `ValheimPath`, `ModManager`, and `Profile`.
3. Build any mod (including version sync, changelog composition, static Harmony audit, and profile deploy):
   ```powershell
   .\mods\VikingLib\build.ps1 -Configuration Debug
   ```
4. Build the full solution:
   ```powershell
   dotnet build DigitalVikings.sln -c Debug
   ```

## License & Attribution

All mods in this suite are authored and maintained by **DigitalVikings**.
