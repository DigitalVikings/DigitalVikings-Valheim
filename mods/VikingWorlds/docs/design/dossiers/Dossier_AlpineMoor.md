# Biome Dossier: Alpine Moor (Cairn Heath)

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Swamp` → `Mountain` Bridge** *(slightly harder than `Swamp`, expects Iron gear entering; supplies rich **buried `IronOre` veins gated by `Wishbone`** while keeping `SilverOre` strictly in `Mountain`)*
* **Core Fantasy & Unique Twist**: Windswept purple-heather plateaus, weathered granite tors, and rocky goat-herding ridges just below the freezing snowline — serving as **the Goatkin highlands bridging Iron-age `Swamp` into `Mountain`** with halberd- and axe-wielding caprine beastmen and deep underground Iron seams.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Muted heather-violet, olive highland grass, slate-grey granite outcrops, and cold crystal-clear highland tarns (fed by `VikingWorlds` perched `WaterTable(x,z)` lakes and sloped streams).
* **Lighting, Weather & Soundscape**: Brisk clear high-altitude sunlight mixed with rolling ridge mist (Clear/Mist transitions). Ambient mountain breeze and distant goat horns.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_HighlandRowan` | Stunted Highland Rowan | `Tree` *(Small)* | **Built 3D Mesh** (`assets/alpinemoor/`) | `Wood x5–8`, `FineWood x2–3` |
| `DV_HeatherPatch` | Purple Heather Bush | `Clutter / Pickable` | **Built 3D Mesh** | `Wood x1` (`30%`), `Cloudberry x1–2` (`40%`) |
| `DV_GraniteTor` | Granite Tor & Slate Ridge | `Rock` | **Built 3D Mesh** | `Stone x7–12`, `Flint x1–2` (`30%`) |
| `DV_HighlandIronVein` | Buried Highland Iron Vein | `Ore` *(Underground Seam)* | **Vanilla Variant** *(retextured `SilverVein` buried underground)* | Rich **`IronOre` / `IronScrap`** yield *(strictly `Wishbone`-gated; zero `SilverOre`)* |

### 4. Creatures, Coherent Faction & Boss *(Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Highland Goatkin Clan***: 100% true caprine beastmen across every class — shaggy mountain goat heads, horizontal-slit yellow goat eyes, ridged swept/spiral horns, furred bodies, and cloven hooves clad in dark heather tartan and bog-iron mail. Zero human-faced Vikings mixed in.
  * **Built Base Unit**: `DV_GoatkinWarrior` (`assets/alpinemoor/`).
  * **Full 5-Class Concept Roster**: `DV_GoatkinSkirmisher` (Javelin-Scout), `DV_GoatkinBerserker` (Crag-Berserker), `DV_GoatkinSeer` (Rune-Seer), `DV_GoatkinShielder` (Granite-Guard), `DV_GoatkinHornLord` (Clan Warlord — Tier S `#9`).
* **Forsaken Biome Boss Concept**: `DV_Boss_CairnGiant` (*Storm-Crowned Cairn Jotun*, Tier S `#6`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_CragGoat` | Horned Crag Goat | `Small-Medium` — Tough grazing herd goats (stronger highland `Boar` equivalent) | **Built 3D Mesh** (`assets/alpinemoor/`) | `DeerHide x2–3`, `RawMeat x2`, `BoneFragments x1`, `TrophyCragGoat` (`10%`) |
| `DV_GoatkinWarrior` + `Highland Goatkin Clan` | Crag Goatkin *(Scout/Berserker/Seer/Shielder/Warlord)* | `Medium-Large (Faction)` — Territorial caprine warriors wielding halberds, axes, shields & storm staves | **Built 3D Mesh** + **Concept-to-3D Classes** | `LeatherScraps x2–3`, `IronScrap x1` (`25%`), `Coins x4–8` (`50%`), `TrophyGoatkin` (`10%`) |
| *(Vanilla)* `Wolf` / `Fenring` | Ridge Wolves & Night Fenrings | `Medium` — Patrol upper ridges & howl near cairns at night | **Vanilla Reuse** (`0` new assets) | Standard vanilla drops (`WolfPelt`, `WolfFang`, `TrophyFenring`) |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_CragRamTitan` (Iron-Horned Alpha Ram Miniboss, `#27`), `DV_MoorHound` (Spectral Barghest, `#28`), `DV_CragWyvern`, `DV_MoorStag`, `DV_HighlandBull`, `DV_CragBadger`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Arched Granite Bridge / Beacon / Bothy / Tarn Landing** (`POI_AlpineMoor_TarnBridge`, `POI_AlpineMoor_BeaconTower`, `POI_AlpineMoor_ShepherdHut`, `POI_AlpineMoor_TarnDock`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Tarn docks & bridges lock to perched `WaterTable(x,z)` (`m_snapToWater = true`) |
| **2** | **Wayfarer Stone Cairn & Wind-Swept Rowan Tor** (`POI_AlpineMoor_CairnShrine`, `POI_AlpineMoor_RowanGrove`) | Path A (`Prioritized = false`) | `6–8` | `512m` | `SlopeRotation = true` on hillside ridges |
| **3** | **Goatkin Clan Hold & Ruined Highland Broch** (`POI_AlpineMoor_GoatkinKraal`, `POI_AlpineMoor_BrochTower` — Tier S `#46`) | Path B (`CampRadial` Modular Stronghold) | `8–12` | `512–768m` | 8-point perimeter wet-edge check; `m_maxTilt = 25` |
| **4** | **Highland Crag Iron Mine** (`POI_AlpineMoor_IronMine`) | Path C (Underground Dungeon `+5000m` Y) | `10–14` | `384–512m` | `Prioritized = true`; hillside shaft entrance |
| **5** | **Cairn-Giant Storm Henge** (`POI_AlpineMoor_StormHenge` — Tier S `#35`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular highland plateau (`ExteriorRadius = 22m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can add goat milk/cheese recipes from `DV_CragGoat` or Goatkin halberd/horned-helm upgrades.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
