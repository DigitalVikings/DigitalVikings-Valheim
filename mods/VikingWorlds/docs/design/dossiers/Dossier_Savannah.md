# Biome Dossier: Savannah *(Far-East Endgame Wing)*

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Ashlands` / `Deep North` *(Endgame)*** — positioned cleanly in the **Far East** of the world (`x >> 0`), giving the biome a bold geographical destination matching `Ashlands` South, `Deep North` North, and `Primeval Wilds` West.
* **Core Fantasy & Unique Twist**: Blistering, wind-swept eastern acacia savannas broken by **large sweeping Sand Dune & Palm Oasis pockets** — where apex African predators tuned to endgame lethality hunt across tall amber grass while **Savannah Gnoll-Kin** warbands fortify thorn-walled kraals and **Giant Dune Scorpions** ambush travelers inside shimmering desert basins.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Sun-parched ochre earth, tall golden grass waves, **broad cream-gold sand dune pockets**, red laterite boulders, and vivid emerald oasis watering holes (`WaterTable(x,z)`).
* **Lighting, Weather & Soundscape**: Blinding white-gold eastern sunlight and shimmering horizon mirage; alternates naturally with **fierce red dust & sand squalls** cutting visibility. Ambient dry wind in tall grass, cicadas, and distant deep roars.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_AcaciaTree` | Umbrella Acacia | `Tree` *(Large/Flat)* | **Built 3D Mesh** (`assets/savannah/`) | `Wood x8–12`, `FineWood x5–8`, `Resin x2–3` |
| `DV_DatePalm` | Oasis Date Palm | `Tree` *(Large Dune Oases)* | **Built 3D Mesh** | `Wood x6–10`, `FineWood x3–5` |
| `DV_SavannahScrub` | Thorn Scrub & Cactus | `Tree/Bush` | **Built 3D Mesh** | `Wood x3–5`, `Resin x1–2` (`35%`) |
| `DV_SavannahBerry` | Sun-Berry / Oasis Shrub | `Pickable` | **Vanilla Variant** (`Vineberry` / `Cloudberry` tint) | `Vineberry x2–3` *(or `Cloudberry x2–3` near oases)* |
| `DV_LateriteRock` | Laterite & Desert Sandstone | `Rock / Ore` | **Vanilla Variant** (red-ochre & sun-bleached stone) | `Stone x8–12`, `BlackMarble` / `Grausten x2–4` (`35%`), rare deep `FlametalOre` vein |

### 4. Creatures, Coherent Faction & Boss *(Endgame Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Savannah Gnoll-Kin***: Hunched, powerfully built spotted hyena-headed beastfolk with bristling dark dorsal manes, spotted coarse fur, and bone-crushing muzzles clad in crimson desert hides, zebra-hide shields, rhino-plate armor, and sun-forged bronze/obsidian blades. Zero generic humans mixed in.
  * **Full 5-Class Concept Roster**: `DV_AcaciaSkirmisher` (Spear-Scout), `DV_LionManeChampion` (Pride-Slayer), `DV_DustWitchdoctor` (Bone-Shaman), `DV_RhinoJuggernaut` (Rhino-Juggernaut), `DV_SunCrownWarlord` (Sun-Crown Warlord — Tier S `#16`).
* **Forsaken Biome Boss Concept**: `DV_Boss_SolarManticore` (*Sun-Mane Manticore*, Tier S `#4`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_SavannahZebra` | Plains Zebra | `Medium` — Swift striped savanna herd prey stalked by Lions and Hyenas across golden flats | **Built 3D Mesh** (`assets/savannah/`) | `LoxPelt x1–2`, `LoxMeat x2`, `TrophyZebra` (`10%`) |
| `DV_SpottedHyena` | Apex Spotted Hyena | `Small-Medium` — Relentless endgame pack stalkers surrounding isolated targets | **Built 3D Mesh** | `AsksvinPelt x1–2`, `WolfFang x2`, `AsksvinMeat x1–2`, `TrophyHyena` (`10%`) |
| `DV_SavannahLion` | Eastern Pride Lion | `Medium` — Lightning-fast high-damage predator ambushing from tall grass | **Built 3D Mesh** | `AsksvinPelt x2`, `MorgenSinew x1` (`35%`), `AsksvinMeat x2`, `TrophyLion` (`10%`) |
| `DV_DuneScorpion` | Giant Dune Scorpion | `Medium-Large` — **Endgame venomous ambush predator inside Sand Dune & Oasis pockets** | **Built 3D Mesh** | `Chitin x3–4`, `AsksvinBladder x1` (`40%`), `Needle x2–3`, `TrophyDuneScorpion` (`10%`) |
| `DV_SavannahRhino` | Dread Bull Rhino | `Large (Endgame Titan)` — Massive armored juggernaut shattering trees on charge | **Built 3D Mesh** | `AsksvinPelt x3–4`, `AsksvinMeat x3–4`, `CharredBone x3`, `TrophyRhino` (`10%`) |
| `Savannah Gnoll-Kin` | Oasis Gnoll Clan *(Scout/Champion/Shaman/Juggernaut/Warlord)* | `Medium-Large (Faction)` — Fortify thorn-walled kraals and sun tombs at `Ashlands` tier | **Concept-to-3D Gnoll-Kin** | `BlackMetalScrap x2–3`, `FlametalOre x1` (`20%` chests/elite), `Coins`, decorative trophy |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_SavannahElephant` (`#17`), `DV_CapeBuffalo` (`#18`), `DV_SandWyrm` (Miniboss), `DV_BoneHyenaAlpha`, `DV_SunScarab`, `DV_SavannahHippo`, `DV_SavannahGiraffe`, `DV_SavannahWarthog`, `DV_HoneyBadger`, `DV_GiantPangolin`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Watering Hole / Acacia Watchtower / Sun Obelisk / Kopje Outcrop** (`POI_Savannah_WateringHole`, `POI_Savannah_Watchtower`, `POI_Savannah_SunObelisk`, `POI_Savannah_KopjeRocks`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Watering holes snap cleanly to `WaterTable(x,z)` basins |
| **2** | **Grand Dune Palm Oasis / Ancient Hollow Baobab / Termite Spire** (`POI_Savannah_OasisBasin` — Tier S `#44`, `POI_Savannah_BaobabTree`, `POI_Savannah_TermiteSpire`) | Path A (`Prioritized = true` on Oasis) | `6–10` | `512–640m` | `DV_DatePalm`, `DV_DuneScorpion`, `Vineberry`, sunken `FlametalOre` / `AmberPearl` |
| **3** | **Gnoll-Kin Thorn-Wall Kraal Stronghold** (`POI_Savannah_KraalFort`) | Path B (`CampRadial` Modular Stronghold) | `8–12` | `512–768m` | 8-point perimeter wet-edge check; `m_maxTilt = 22` |
| **4** | **Half-Buried Sun Tomb** (`POI_Savannah_DuneVault`) | Path C (Underground Dungeon `+5000m` Y) | `10–14` | `384–512m` | `Prioritized = true`; desert vault portal |
| **5** | **Solar Manticore Boss Altar** (`POI_Savannah_SolarAltar` — Tier S `#40`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular flat savannah dais (`ExteriorRadius = 22m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods (e.g., `VikingClimate`) can add heatstroke/hydration shade mechanics, craft Rhino-plate endgame shields, or unlock `AcaciaWood` desert architecture.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
