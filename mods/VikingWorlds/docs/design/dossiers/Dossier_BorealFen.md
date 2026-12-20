# Biome Dossier: Boreal Peat Fen

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Swamp`** *(expects Bronze gear entering; offers a crisp sub-arctic Iron-age foil alongside or instead of gloomy `Swamp`)*
* **Core Fantasy & Unique Twist**: Mirror-still glacial kettle lakes, autumn dwarf-birch islands, and spongy copper-brown peat fens under crisp northern skies — **an open, brightly lit northern wetland alternative to `Swamp`**, keeping `SunkenCrypt` Iron strictly gated behind the **`SwampKey`**.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Rusty autumn-sedge golds, dark wet peat soil, pale silver dwarf-birch bark, and reflective dark slate-blue kettle lakes (leveraging `VikingWorlds`'s spatial `WaterTable(x,z)` perched lakes).
* **Lighting, Weather & Soundscape**: Crisp pale northern sunlight and cold morning fog drifting across lake surfaces without eternal storm gloom. Ambient waterbirds, rustling reeds, and breeze through birch leaves.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_DwarfBirch` | Northern Bog Birch | `Tree` *(Small-Medium)* | **Vanilla Variant** *(warped white `Birch` trunk)* | `Wood x5–8`, `FineWood x3–4`, `ElderBark x1–2` (`50%`) |
| `DV_BogWillow` | Kneeling Bog Willow | `Tree` *(Medium)* | **New Simple Tree** (drooping wetland tree) | `Wood x7–10`, `ElderBark x2–3` |
| `DV_PeatHummock` | Dried Peat Mound | `Destructible` | **New Simple Mound** (dark fibrous turf lump) | `Coal x3–6`, `Wood x1–2` |
| `DV_BogReeds` | Fen Sedge & Cranberry | `Clutter / Pickable` | **Vanilla Variant** (autumn reed & berry tint) | `Blueberry x2–3` |
| `DV_KettleRock` | Mossy Fen Boulder | `Rock` | **Vanilla Variant** (`BlackForest` wet granite tint) | `Stone x6–9`, `Flint x1–2` (`35%`) |

### 4. Creatures, Coherent Faction & Boss *(Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Root-Woven Peat-Wights***: Ancient preserved Norse bog-mummies with dark charcoal-brown leathery faces, pale glowing marsh-green eyes, and wet weeping-willow roots woven through corroded bog-iron mail. Zero living humans mixed in.
  * **Base Proxy**: `DV_FenGreydwarf` (peat-stained Swamp-tier Greydwarves) until the full Peat-Wight 3D squad ships from [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md).
  * **Full 5-Class Concept Roster**: `DV_FenStalker` (Sickle-Stalker), `DV_FenWitch` (Root-Crone), `DV_WillowHusk` (Timber-Hulk), `DV_BogLanternShade` (Lantern-Warden), `DV_FenKingWight` (Bog-King — Tier S `#13`).
* **Forsaken Biome Boss Concept**: `DV_Boss_PeatHulk` (*The Sunken Root-Mother*, Tier S `#2`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_MireHound` | Peat Mire-Hound | `Medium` — Mud-coated pack hunter guarding lake islands | **Built 3D Mesh** (`assets/borealfen/`) | `LeatherScraps x2–4`, `WolfFang x1` (`50%`), `RawMeat x2`, `TrophyMireHound` (`10%`) |
| `DV_FenGreydwarf` / `Root-Woven Peat-Wights` | Bog-Mummy Faction *(Stalker/Crone/Hulk/Warden/King)* | `Medium-Large (Faction)` — Patrol kettle-lake islets and guard flooded peat barrows at **`Swamp` tier** | **Built Base** -> **Concept-to-3D Peat-Wights** | `Resin x2–3`, `Stone x1–2`, `Ooze x1–2` (`35%`), `Entrails x1` (`30%`), `TrophyFenGreydwarf` (`10%`) |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_BogStalker` (Antlered Bog Leshen Miniboss, `#24`), `DV_FenElk` (`#25`), `DV_PeatBoar` (`#26`), `DV_FenKelpie`, `DV_WispWeaver`, `DV_BogTurtle`, `DV_MireToad`, `DV_FenLynx`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Peat Causeway / Kettle Fishing Pier / Antler Totem** (`POI_BorealFen_Boardwalk`, `POI_BorealFen_KettlePier`, `POI_BorealFen_AntlerTotem`) | Path A (Zero-ZDO Runtime Blueprint) | `14–18` | `256–384m` | Shoreline piers use `m_snapToWater = true` locking to local `WaterTable(x,z)` |
| **2** | **Bog-Iron Extraction Mound / Sunken Fen Longship** (`POI_BorealFen_BogIronPit`, `POI_BorealFen_LongboatWreck`) | Path A (`Prioritized = true`) | `6–8` | `512m` | Shallow fen edge (`WaterTable` aware); `Coal`, `ElderBark`, `Amber` |
| **3** | **Fen-Witch Stilt Cabin Compound** (`POI_BorealFen_StiltHut`) | Path B (`CampRadial` Modular Stronghold) | `8–10` | `512–768m` | Dry peat islets; 8-point wet-edge check |
| **4** | **Sunken Bog Barrow *(SwampKey Gated)*** (`POI_BorealFen_PeatBarrow` — Tier S `#48`) | Path C (Cloned `SunkenCrypt4` `+5000m` Y) | `12–16` | `384–512m` | `Prioritized = true`; preserves `SwampKey` Iron progression |
| **5** | **Sunken Root-Mother Altar** (`POI_BorealFen_RootAltar` — Tier S `#34`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular flat peat clearing (`ExteriorRadius = 20m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can swap `DV_PeatHummock` (`Coal` → custom `PeatBrick` long-burn fuel) or add flat-bottom peat punts for lake dredging.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
