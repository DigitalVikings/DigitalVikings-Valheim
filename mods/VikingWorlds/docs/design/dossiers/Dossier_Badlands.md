# Biome Dossier: Red Canyon (Badlands)

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Plains` → `Mistlands` Bridge** *(a harder counterpart to `Plains` — expects Plains/Black Metal gear entering and bridges cleanly toward `Mistlands`)*
* **Core Fantasy & Unique Twist**: Towering stratified terracotta mesas, rugged red rock ridges, and dry canyon choke points anchored around stark **Salt Flat & Alkaline Oasis Basins** — a sunlit cliff-choked gauntlet ruled by desert **Anubian Jackal-Kin** nomads and canyon megafauna.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Burnt terracotta rock striations, dusty rust-orange gravel, gnarled desert junipers, and blinding pale white salt crusts inside deep dry basins.
* **Lighting, Weather & Soundscape**: Harsh amber sun casting sharp canyon shadows, clear dry air, and brisk canyon crosswinds echoing off cliff faces.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_CanyonJuniper` | Gnarled Canyon Juniper | `Tree` *(Small-Medium)* | **New Simple Tree** (twisted dry wood) | `Wood x5–8`, `FineWood x2–3` |
| `DV_CanyonAgave` | Canyon Agave / Prickly Pear | `Bush / Pickable` | **Vanilla Variant / Simple Prop** | `Wood x1–2`, `Resin x1` (`40%`), `Cloudberry x1–2` (`35%`) |
| `DV_RedMesaPillar` | Stratified Sandstone Crag | `Rock` | **Vanilla Variant** (tall red-striped monolith) | `Stone x8–14`, **`BlackMarble x2–4`** |
| `DV_BadlandsTarPool` | Canyon Tar Seep | `Deposit` *(Rare)* | **Vanilla Reuse** (`Plains` Tar Pit) | Vanilla `Tar` + `BoneFragments` |

### 4. Creatures, Coherent Faction & Boss *(Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Anubian Jackal-Kin***: Tall, gaunt rust-ochre desert jackal-headed nomads clad in terracotta wraps, bleached bone, and hammered bronze. Zero mixed races within the biome.
  * **Phase 2 Vertical Slice Proxy**: Black-stained `Goblin` / `GoblinBrute` (`DV_BlackFuling`) until the full Jackal-Kin 3D squad ships from [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md).
  * **Full 5-Class Concept Roster**: `DV_CanyonScout` (Dune Archer), `DV_CanyonRaider` (Spear-Stalker), `DV_CanyonShaman` (Sun-Oracle), `DV_CanyonBrute` (Sandstone Mauler), `DV_CanyonWarlord` (Mesa Warlord — Tier S `#12`).
* **Forsaken Biome Boss Concept**: `DV_Boss_SunColossus` (*Sol-Jotun Mesa Titan*, Tier S `#7`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_RockArmadillo` | Armored Canyon Lizard | `Medium-Large` — Heavy canyon grazer rolling/slamming along ledges | **Built 3D Mesh** (`assets/badlands/`) | `LeatherScraps x3–4`, `Stone x2–4`, `LoxMeat x2`, `TrophyCanyonLizard` (`10%`) |
| `DV_CanyonBuzzard` | Canyon Volture *(Mesa Scavenger)* | `Medium (Air)` — High-perch bird swooping on canyon travelers | **Vanilla Reuse / Reskin** *(Ashlands `Volture` rig)* | **`Feathers x8–14`** *(pure generous feather source; no extra clutter)* |
| `DV_BlackFuling` *(Phase 2 Proxy)* / `Anubian Jackal-Kin` | Mesa Faction Raiders *(Skirmisher/Warrior/Shaman/Brute/Warlord)* | `Medium-Large (Faction)` — Fortify mesa bridges, cliff tombs, and nomad camps | **Phase 2 Proxy** -> **Concept-to-3D Jackal-Kin** | `Coins`, `BlackMetalScrap`, `Needle` (chests) *(proxy uses `TrophyGoblin`; Jackal-Kin adds decorative trophy)* |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_SandGila` (`#31`), `DV_SandGolem` (Miniboss), `DV_CanyonBighorn`, `DV_CanyonPuma`, `DV_MesaRattler`, `DV_MesaTarantula`, `DV_DesertTortoise`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Waystone / Canyon Rope Bridge / Caravan Wreck** (`POI_Badlands_RunePillar`, `POI_Badlands_CanyonBridge`, `POI_Badlands_WagonWreck`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Dry land; `RandomRotation = true` |
| **2** | **Salt Flat & Red-Rock Canyon Oasis** (`POI_Badlands_DesertSpring`, `POI_Badlands_CopperSeam`) | Path A (`Prioritized = true`) | `6–8` | `512m` | Basin / `WaterTable` wet-edge safe; spawns `DV_RockArmadillo`, `BlackMarble`, `Tar` |
| **3** | **Jackal-Kin Bone-Tent Nomad Outpost** (`POI_Badlands_NomadCamp`) | Path B (`CampRadial` Modular Stronghold) | `8–10` | `512–768m` | 8-point perimeter dry check; `m_maxTilt = 22` |
| **4** | **Sandstone Canyon Tomb** (`POI_Badlands_CliffCrypt`) | Path C (Underground Dungeon `+5000m` Y) | `10–14` | `384–512m` | `Prioritized = true`; cliff-side entrance facade |
| **5** | **Sol-Jotun Boss Altar** (`POI_Badlands_SunAltar` — Tier S `#33`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular flat mesa pad (`ExteriorRadius = 20m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can harvest basin salt inside Salt Flats for food curing or carve red-sandstone masonry blocks from `DV_RedMesaPillar`.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
