# Cartography, World Mapping & Exploration Records in Valheim

## 1. System Overview

Navigation and world discovery in *Valheim* revolve around a fog-of-war minimap and full-screen map interface (`Minimap.cs`). As players traverse the procedurally generated archipelago by foot, cart, or longship, their circular exploration radius burns away the shroud of uncertainty, revealing topological elevation, biome color coding, and water bodies. Players annotate discoveries using five native pin types (Fire, Camp, House, Bed, Rune) with text descriptions and death markers.

The introduction of the Cartography Table piece (`MapTable.cs`) provided a diegetic asynchronous multiplayer sharing mechanic: players copy their personal map exploration and pins onto the table, allowing clan mates to read the table and synthesize shared world knowledge into their personal profiles.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
The cartography engine is implemented through the following components:
- **`Minimap.cs`**: The monolithic singleton managing map textures, rendering, pins, and fog of war:
  - Fog of War Array: Maintained as a 1D boolean array `m_explored` of size $2048 \times 2048$ ($4,194,304$ elements).
  - Fog Texture: `Texture2D m_fogTexture` where the red channel represents fog density ($1.0 = \text{hidden}$, $0.0 = \text{revealed}$).
  - Exploration Loop: `Explore(Vector3 p, float radius)` calculates grid pixel bounds, queries `WorldToPixel`, clears the red pixel component, sets `m_explored[idx] = true`, and calls `m_fogTexture.Apply()` to upload modified pixel bytes to GPU VRAM.
  - Pin Management: Maintained via `List<PinData> m_pins`, serialized to the local player character profile save (`.fch`).
- **`MapTable.cs`**: The interactive piece managing clan map synchronization:
  - Dual interaction switches: `m_readSwitch` ("Read Map") and `m_writeSwitch` ("Record Map").
  - On write (`OnWrite`): Aggregates local exploration and pins via `Minimap.GetSharedMapData(currentMapData)`, compresses the payload with `Utils.Compress`, and broadcasts via `RPC_MapData` to set the table's ZDO byte array (`ZDOVars.s_data`).
  - On read (`OnRead`): Fetches `ZDOVars.s_data`, decompresses via `Utils.Decompress`, and merges bits into `m_explored` via `Minimap.AddSharedMapData(dataArray)`.

### Technical Limitations & Observed Behaviors
1. **CPU/GPU Texture2D Stutters on Discovery**:
   - `Minimap.Explore` executes `m_fogTexture.Apply()` on the main Unity thread whenever new terrain pixels are uncovered. During high-speed boat navigation or modded flight, this causes recurring frame-time spikes as multi-megabyte uncompressed textures are re-uploaded to VRAM.
2. **Binary 100-Meter Discovery Bubble**:
   - The exploration reveal radius is hardcoded to approximately $100\,\text{m}$ regardless of elevation, optical line-of-sight, or weather conditions. Standing atop a 500-meter Mountain peak during a crystal-clear midday reveals the exact same 100-meter circle as crouching in a pitch-black crypt or thick swamp fog.
3. **No Pin Categorization or Filter Layers**:
   - The pin system offers only 5 basic icons without category toggles, search bars, opacity controls, or coordinate grids. After 100 in-game days, multiplayer maps become cluttered with hundreds of overlapping player markers that obscure terrain features.
4. **Permanent Map Memory & Loss of Exploration Tension**:
   - Once explored, map pixels remain permanently visible forever. Terrain, trees, and resources do not update dynamically if players level forests or dig trenches elsewhere unless they re-traverse the coordinates.
5. **Pin Duplication & Deletion Desync in Cartography Tables**:
   - When multiple players write pins to a `MapTable`, deleted or renamed personal pins often reappear upon reading because the table's binary union merge accumulates pins additively without maintaining deletion tombstones.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Valheim Cartographer](https://thunderstore.io/c/valheim/p/ValheimCartographer/SharedMapAndAutoDiscover/)** | *ValheimCartographer* | Live-rendered detailed terrain and building views, continuous server-side exploration sync, and automated discovery triggers. | Complex client/server networking layer replacing standard map views. |
| **[CartographyTableMapRestriction](https://thunderstore.io/c/valheim/p/aedenthorn/CartographyTableMapRestriction/)** | *aedenthorn* | Completely disables the on-person minimap and full-screen map, restricting map inspection strictly to physical Cartography Tables. | Code-only Harmony patch intercepting `Minimap.Show` and HUD visibility. |
| **[SpecialMapMod](https://thunderstore.io/c/valheim/p/Aldhari/SpecialMapMod/)** | *Aldhari* | Immersive exploration overhaul requiring a crafted parchment map item with durability to open the map, hiding player position icons. | Custom item integration and HUD toggle patch. |
| **[BiggerMinimapDiscoveryRadius](https://thunderstore.io/c/valheim/p/FXCK_U2/BiggerMinimapDiscoveryRadius/)** | *FXCK_U2* | Expands the map uncovering radius with dynamic multipliers based on boat navigation, time of day, and weather clarity. | Prefix patch on `Minimap.Explore`. |
| **[BetterMinimap](https://thunderstore.io/c/valheim/p/AndrewSha/BetterMinimap/)** | *AndrewSha* | Rotating compass minimap, smooth zooming, customizable HUD widgets (coordinates, wind direction, weight), and pin filters. | GUI overhaul modifying `Minimap` viewport transformations. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Table-Only Hardcore Mapping**: Solved by *CartographyTableMapRestriction* and *ValheimCartographer*, restoring diegetic navigation without omniscient GPS minimaps.
- **Dynamic Weather/Boat Radius Scaling**: Solved by *BiggerMinimapDiscoveryRadius*, increasing naval scouting visibility.
- **Rotating Compass & HUD Metrics**: Solved by *BetterMinimap*, improving situational navigation.

### Open Technical White Space (Unaddressed)

1. **Elevation & Optical Line-of-Sight Horizon Discovery**:
   - *Current State*: Discovery is a flat 100-meter Euclidean circle around the player.
   - *White Space*: Line-of-sight raymarched horizon reveal:
     - When standing at high altitude ($Y > 100\,\text{m}$) with clear weather, trace radial rays outward across the heightmap:
       $$R_{\text{reveal}} = R_{\text{base}} \times \left(1.0 + \sqrt{\frac{\Delta h}{10.0}}\right) \times (1.0 - \text{FogDensity})$$
     - Climbing to the summit of a mountain ridge during a sunrise clears panoramic coastlines and distant islands 1,000+ meters away, while valley shadows behind ridges remain occluded in fog of war.

2. **Drawn Ink Cartography & Paper Wear (`VikingCartography`)**:
   - *Current State*: Maps are instant digital raster interfaces.
   - *White Space*: Physical parchment cartography:
     - Players craft parchment sheets and charcoal pens. Uncovering terrain consumes ink/durability.
     - Hand-drawn maps have stylized, imperfect hand-sketched coastlines and Norse contour runes rather than high-resolution satellite imagery.
     - Physical parchment maps can be stored in chests, lost upon death, or traded to other players as tangible goods.

3. **Pin Filtering, Layer Hierarchies & Deletion Tombstones**:
   - *Current State*: Five unfilterable pin types that desync additively on Cartography Tables.
   - *White Space*: Vector pin database:
     - Tag pins with distinct layers: *Ore/Mining*, *Portals*, *Dungeons/Crypts*, *Bases*, *Hazards*.
     - Allow players to toggle visibility per layer with hotkeys.
     - Cartography Table sync incorporates 64-bit UTC timestamps and deletion tombstones to cleanly synchronize pin deletions across all clan members without resurrection loops.

4. **Sextant, Sun Shadow & Celestial Navigation**:
   - *Current State*: Minimap includes an omniscient player arrow pointing exactly north.
   - *White Space*: In "No-Map" immersive modes, provide diegetic tools:
     - A hand-held sunstone or wooden sundial indicating true north via shadow cast.
     - Constellation tracking during night navigation across the open ocean, guiding voyagers when landmarks disappear.
