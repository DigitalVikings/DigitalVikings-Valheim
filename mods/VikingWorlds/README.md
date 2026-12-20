# VikingWorlds

World generation and POI placement overhaul for Valheim (`com.digitalvikings.vikingworlds`) by **DigitalVikings**.

## Vision
Replace Valheim's stateless Perlin-ring worldgen with a **cohesive, geomorphology-driven world generation pipeline** built around a saved macro-grid (`1024×1024`) + deterministic `1 m` runtime micro-noise:
- **Believable Archipelago Geography**: Multi-scale domain-warped islands, navigable sea channels, and gentle walkable foothills.
- **Real Hydrology & Climate**: Hydraulic valley erosion, catchment-driven inland streams & lakes, sea-level estuaries, prevailing wind moisture, and orographic rain shadows.
- **Coherent Biomes**: SLIC superpixel clustering (`IBiomeClassifier`) over physical fields for clean, readable biome regions without single-pixel confetti.
- **Reliable POI Placement** *(upcoming)*: Macro-grid suitability queries replacing vanilla's blind random placement.

## Current Architecture & Status
- **Resumable 6-Stage Pipeline (`src/WorldGen/`)**: `landmass` → `fixups` → `erosion` → `hydrology` → `climate` → `biomes`, gated by `WorldQualityEvaluator`.
- **Unified World Project Format (`VikingWorldsMaps/<WorldName>/`)**: Human-readable `project.yaml` + GZip-compressed `stages/<N>_<stageId>.bin` snapshots supporting stage-by-stage execution, rollback, and loading into 3D at any stage.
- **World-Gen Studio UI (`src/UI/`, `src/Patches/NewWorldUiPatches.cs`)**: `Advanced Setup (Studio)` toggle on `New World` + `Open UI` / `Close UI` panel on `Select World` with visual `o===o===o` stage stepper, `512×512` preview, per-stage sliders, and per-world runtime layer toggles (`Skip Vegetation`, `Skip POIs`, `Skip Creatures`, `Skip Clutter`, `No Fog/Mist`, `No Clouds`, `No Yggdrasil Tree`, `1m Micro-Noise` + `Micro-Noise Strength`).
- **Custom Minimap Shader (`VikingWorlds/MapShader`, `assets/vikingworlds_shaders`)**: Biome-driven Unity `6000.0.75f1` replacement shader eliminating height-based mountain snow overrides in AshLands and DeepNorth.
- **Save Isolation**: `+10000` `Version.World` offset keeps modded and vanilla worlds cleanly separated.

## Next Up
1. **Minimap Shader Polish & Filter Debug Menu**: Fix blockiness/speckles, Mistlands & Ashlands boiling-sea colors, and forest tree-canopy rendering in `VikingWorlds_MapShader.shader`, and add an in-game Minimap Filter Debug Menu (`Normal`, `Elevation`, `Moisture`, `Temperature`, `Hydrology`, `Biomes Flat`).
2. **Intelligent Macro-Grid POI Placement**: Replace vanilla `ZoneSystem` dart-throwing with terrain-aware suitability placement.
3. **Biome Feel & Gameplay Passes**: Refine 3D biome character, coastal transitions, and future custom biome support.

## Assets & Design Wiki
- **Content Assets**: [`content/biomes/`](content/biomes/)
- **Design Schemas & Wiki**: [`docs/design/`](docs/design/) and [`docs/wiki/`](docs/wiki/) (`scripts/build_wiki.py`, `scripts/serve_wiki.py`)
