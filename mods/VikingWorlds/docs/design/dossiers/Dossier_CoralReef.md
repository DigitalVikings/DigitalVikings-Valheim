# Biome Dossier: Coral Reef *(Merged Maritime Biome)*

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Mountain`** *(Maritime — balanced around Longship voyages & Iron/Silver-tier durability; rewards `Chitin`, `SerpentScale`, `SilverOre` salvage, and ocean treasure)*
* **Core Fantasy & Unique Twist**: Expansive **mostly underwater, crystal-clear turquoise and emerald coral reefs** punctuated by low shell-sandbars and half-submerged stone arches. **Ships sail straight through** winding lagoon channels over vibrant seabed gardens without hitting solid walls, turning outer-sea travel into active reef navigation and coastal delving against **Abyssal Gill-Kin** raiders.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Pale sand seabed, vivid turquoise-to-emerald water refraction, pastel pink/amber and dark volcanic coral shelves, and white-shell tidal bars (`h <= 0.145f`, `-9m .. -1m` below `30m` sea level).
* **Lighting, Weather & Soundscape**: Sunlit coastal clarity grading into moody outer ocean swells and sea mist. Ambient rolling surf over shoals, creaking timber wrecks, and deep underwater echoes.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_CoralShelf` | Submerged Coral & Volcanic Spire | `Submerged Rock/Prop` | **Built 3D Mesh** (`assets/coralreef/`) | `Stone x5–9`, `Chitin x2–3` *(where reachable on tidal bars)* |
| `DV_ReefKelp` | Submerged Lagoon Kelp | `Submerged Clutter` | **Built 3D Mesh** | Visual clutter framing deep ship channels |
| `DV_DriftwoodLog` | Tidal Sandbar Driftwood | `Destructible` | **Vanilla Variant** (sun-bleached log on tiny sandbars) | `Wood x5–8`, `FineWood x2–3` (`40%`) |
| `DV_BarnacleCluster` | Clam & Barnacle Outcrop | `Rock / Pickable` | **Vanilla Variant** (barnacle cluster on low-tide ledges) | `Flint x2–3`, `Stone x4–6`, `FishRaw x1` (`30%`) |

### 4. Creatures, Coherent Faction & Boss *(Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Abyssal Gill-Kin***: 100% amphibious deep-reef aquatic warriors across all 5 classes — wet slate-teal shark/fish-scaled skin, glowing pale cyan eyes, swept-back spiny dorsal head crests, neck gill slits, and webbed clawed hands/feet carrying salvaged shipwreck cutlasses, harpoons, and anchors. Zero bearded human Vikings or mismatched fairies mixed in.
  * **Full 5-Class Concept Roster**: `DV_DrownedDeckhand` (Cutlass Raider), `DV_BarnacleBrute` (Anchor-Hulk), `DV_TideCaller` (Tide-Shaman), `DV_ReefMerRaider` (Harpoon Stalker), `DV_CoralCaptain` (Reef War-Captain — Tier S `#11`).
* **Forsaken Biome Boss Concept**: `DV_Boss_KrakenMonarch` (*The Sunken Kraken*, Tier S `#8`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_ReefCrab` | Giant Reef Crab | `Small-Medium` — Armored sandbar guardian patrolling emergent shoals | **Built 3D Mesh** (`assets/coralreef/`) | `Chitin x2–3` (`55%`), `RawMeat x1–2`, `TrophyReefCrab` (`10%`) |
| `DV_ReefShark` | Reef Shark | `Medium (Aquatic)` — Cruises shallow channels beneath hulls & hunts swimmers | **Built 3D Mesh** | `FishRaw x2–3`, `BoneFragments x2`, `Chitin x1–2` (`35%`), `TrophyReefShark` (`10%`) |
| `DV_SunkenMoray` | Giant Lagoon Moray | `Large (Aquatic)` — Lunges from deep reef crevices & flooded arches | **Built 3D Mesh** | `Bloodbag x2`, `Entrails x1–2`, `FishRaw x3–4`, `TrophySunkenMoray` (`10%`) |
| `Abyssal Gill-Kin` | Reef Corsair Faction *(Raider/Stalker/Shaman/Hulk/Captain)* | `Medium-Large (Faction)` — Fortify coral-crusted shipwrecks, stilt docks & sea caves | **Concept-to-3D Gill-Kin** | `Chitin x1–2`, `Coins`, `Chain` (`20%`), `AmberPearl` (`25%`), decorative trophy |
| *(Vanilla)* `Serpent` | Open-Sea Serpents | `Large (Aquatic)` — Patrol outer reef drop-offs | **Vanilla Reuse** (`0` new assets) | Standard vanilla drops (`SerpentMeat`, `SerpentScale`, `TrophySerpent`) |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_ReefLeviathan` (Coral Sea-Dragon Miniboss, `#32`), `DV_HermitTitan` (Shipwreck Hermit-Titan), `DV_SeaTurtle`, `DV_ReefOctopus`, `DV_ReefManta`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

> **Submerged Placement Rule**: Every `CoralReef` POI **must** set `m_minAltitude = -9f`, `m_maxAltitude = -0.5f`, and `m_biomeArea = Heightmap.BiomeArea.Everything` (exempt from dry-land wet-edge rejection). Surface wrecks/docks set `m_snapToWater = true` with `9–10m` downward foundation skirts; seabed reefs set `m_snapToWater = false`.

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Tidal Atoll Pool / Lighthouse Cairn / Castaway Sandbar / Coral Arch** (`POI_CoralReef_TidePool`, `POI_CoralReef_BeaconCairn`, `POI_CoralReef_CastawayCamp`, `POI_CoralReef_CoralArch`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Surface arches/cairns use `m_snapToWater = true` + foundation skirts |
| **2** | **Coral-Grown Leviathan Ribs / Giant Pearl-Bed** (`POI_CoralReef_WhaleSkeleton`, `POI_CoralReef_PearlClam`) | Path A (`Prioritized = true` on Pearl-Bed) | `6–8` | `512m` | Seabed placement (`m_snapToWater = false`) |
| **3** | **Coral-Crusted Shipwreck & Gill-Kin Reef Outpost** (`POI_CoralReef_SunkenGalleon` — Tier S `#41`, `POI_CoralReef_StiltDock`) | Path A/B (`Prioritized = true` on Galleon) | `8–10` | `512–768m` | `m_snapToWater = true` with submerged piling skirts; `Silver`, `Chain`, `AmberPearl` loot |
| **4** | **Tidal Smuggler Grotto** (`POI_CoralReef_SeaCave`) | Path C (Underground Sea-Cave Dungeon `+5000m` Y) | `8–12` | `384–512m` | `Prioritized = true`; emergent limestone island portal |
| **5** | **Sunken Kraken Boss Shrine** (`POI_CoralReef_KrakenAltar` — Tier S `#37`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Emergent tidal atoll ring (`m_snapToWater = true`, `ExteriorRadius = 22m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can add diving/water-breathing gear to mine deep submerged `DV_CoralShelf` nodes or craft coral-limestone masonry and reinforced keels.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
