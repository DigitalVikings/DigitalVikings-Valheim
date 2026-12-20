# Biome Dossier: Permafrost Tundra

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Mistlands`** *(positioned in the cold sub-arctic frontier just south of `Deep North`; expects Plains/Black Metal gear entering and delivers `Mistlands`-tier combat and volcanic mineral POIs)*
* **Core Fantasy & Unique Twist**: Bleak, wind-scoured Ice-Age tundra plains dotted with ordinary granite erratics, **almost zero vegetable or berry forage**, and towering prehistoric megafauna (**Woolly Mammoths**, **Woolly Rhinos**, **Saber-Tooth Tigers**) — stalked by **Hoarfrost Jotun-Kin** tribes and punctuated by steaming **Geothermal Hot-Spring & Basalt Fault POIs** rich in volcanic stone (`BlackMarble`/`Grausten`) and multi-tier metals.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Pale frost-scree, ordinary grey tundra boulders across open steppe, and vivid contrast only at steaming **Geothermal POIs** (charcoal hex basalt and milky-blue perched thermal pools via `WaterTable(x,z)`).
* **Lighting, Weather & Soundscape**: Stark pale winter light pierced by occasional steam plumes over hot springs; alternates naturally with **biting snow gales**. Ambient howling steppe wind and crunching frost.

### 3. Vegetation, Rocks & Destructibles *(Low Vegetation, Regular Tundra Rock + Volcanic POIs)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_TundraWillow` | Rare Frozen Scrub | `Bush / Deadwood` *(Sparse)* | **Built 3D Mesh** (`assets/permafrosttundra/`) | `Wood x2–4` |
| `DV_TundraBoulder` | Ordinary Tundra Erratic | `Rock` *(Abundant)* | **Vanilla Variant** (ordinary frosted granite boulder) | `Stone x8–12`, `Flint x1–2` (`25%`) |
| `DV_BasaltHexCluster` | Geothermal Basalt Pillar | `Ore / Rock` *(Geothermal POI Only)* | **Built 3D Hero Rock** (clustered hex organ-pipes) | `Stone x6–10`, **`BlackMarble` / `Grausten` x3–5**, `Obsidian x2–4`, `CopperOre` / `IronScrap` / `SilverOre` (`40%`), `Coal x2–4` |

*(No berry bushes or vegetable drops — expedition survival relies on hunting Ice-Age megafauna or bringing rations!)*

### 4. Creatures, Coherent Faction & Boss *(Ice-Age Megafauna + Decorative Trophies)*

* **Unified Biome Race — *Hoarfrost Jotun-Kin***: Thick-boned, heavy-browed pale glacial-blue Nordic ice-giant kin with jutting lower ivory tusks, frost-crusted ridges, and glowing ice-blue eyes clad in mammoth hides, carved tusks, and dark volcanic basalt weapons. Clearly an ancient non-human Norse race.
  * **Full 5-Class Concept Roster**: `DV_IvoryHunter` (Ivory Tracker), `DV_FrostPeltBrute` (Mammoth Mauler), `DV_BoneDrumShaman` (Frost-Seer), `DV_ThermalReaver` (Basalt Reaver), `DV_GlacierWarChief` (Frost-Tusk Jarl — Tier S `#14`).
* **Forsaken Biome Boss Concept**: `DV_Boss_FimbulMammoth` (*Frost-Crowned Elder Mammoth*, Tier S `#3`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_SaberTooth` | Saber-Tooth Tiger | `Medium` — Mistlands-tuned apex ambush cat stalking frozen scree *(verified 0 overlap w/ Deep North)* | **Built 3D Mesh** (`assets/permafrosttundra/`) | `WolfPelt x2`, `WolfFang x2–3`, `FreezeGland x1` (`40%`), `TrophySaberTooth` (`10%`) |
| `DV_WoollyRhino` | Woolly Rhinoceros | `Large` — Shaggy horned ice-age tank charging across steppe | **Built 3D Mesh** | `LoxPelt x2–3`, `SeekerMeat x2`, `BoneFragments x3`, `TrophyWoollyRhino` (`10%`) |
| `DV_WoollyMammoth` | Woolly Mammoth | `Large (Signature Titan)` — Towering prehistoric herd titan | **Built 3D Mesh** | `LoxPelt x4`, `SeekerMeat x4`, `BoneFragments x5`, `TrophyWoollyMammoth` (`10%`) |
| `Hoarfrost Jotun-Kin` | Tundra Jotun Clan *(Tracker/Mauler/Seer/Reaver/Jarl)* | `Large (Faction)` — Guard mammoth-rib camps, basalt fissures & glacial caves | **Concept-to-3D Jotun-Kin** | `BlackMarble x1–2`, `Obsidian x2`, `Coins`, `FreezeGland` (`30%`), decorative trophy |
| *(Vanilla)* `Surtling` & `StoneGolem` | Geothermal Vent Guardians | `Medium / Large` — Guard steaming fissure POIs | **Vanilla Reuse** (`0` new assets) | Standard vanilla drops (`SurtlingCore`, `Coal`, `Crystal`, `Stone`) |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_MuskOx` (`#19`), `DV_CaveBear` (`#20`), `DV_TundraYeti` (Miniboss), `DV_FrostCrystalStalker`, `DV_IceBison`, `DV_TundraWalrus`, `DV_ReindeerStag`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Steaming Basalt Falls / Ice-Locked Ship / Ivory Cache / Frost Obelisk** (`POI_PermafrostTundra_ThermalCascade`, `POI_PermafrostTundra_FrozenShip`, `POI_PermafrostTundra_HunterRack`, `POI_PermafrostTundra_RuneObelisk`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Cascades & frozen ships align cleanly to `WaterTable(x,z)` edges |
| **2** | **Geothermal Basalt Pool / Steam Geyser / Frozen Mammoth Grave** (`POI_PermafrostTundra_HotSpring` — Tier S `#42`, `POI_PermafrostTundra_SteamGeyser`, `POI_PermafrostTundra_MammothGrave`) | Path A (`Prioritized = true` on HotSpring) | `6–10` | `512–640m` | Signature thermal refuge; spawns `DV_BasaltHexCluster`, `Obsidian`, multi-tier ores |
| **3** | **Jotun-Kin Mammoth-Rib Camp** (`POI_PermafrostTundra_BoneCamp`) | Path B (`CampRadial` Modular Stronghold) | `8–10` | `512–768m` | 8-point perimeter wet-edge check; `m_maxTilt = 22` |
| **4** | **Glacial Basalt Cavern** (`POI_PermafrostTundra_IceCave`) | Path C (Underground Dungeon `+5000m` Y) | `10–14` | `384–512m` | `Prioritized = true`; basalt cave mouth |
| **5** | **Fimbul-Mammoth Boss Altar** (`POI_PermafrostTundra_FimbulAltar` — Tier S `#38`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular glacial plain (`ExteriorRadius = 22m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods (e.g., `VikingClimate`) can grant passive warmth comfort around hot springs or craft Mammoth ivory weapons and pack sleds.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
