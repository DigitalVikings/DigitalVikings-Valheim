# Biome Dossier: Primeval Wilds *(Far-West Endgame Dinosaur Wing)*

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Ashlands` / `Deep North` *(Endgame)*** — positioned symmetrically in the **Far West** of the world (`x << 0`), balancing Far-East `Savannah`, Far-North `Deep North`, and Far-South `Ashlands` as four distinct cardinal endgame frontiers.
* **Core Fantasy & Unique Twist**: Lush, primordial cycad valleys, steaming amber tar pools, and giant petrified conifer trunks overrun by **roaming prehistoric dinosaurs** and **Tar-Scarred Primal Ape-Kin** clans. Instead of undead legions or charred wasteland, players face colossal living apex beasts — swift **Raptor** packs, horned **Triceratops** chargers, and towering **Tyrannosaur** alphas — using **`Ashlands` tier** combat readiness.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Deep prehistoric volcanic loam, bright chartreuse fern mats (`Fiddlehead`), dark bubbling tar/amber basins, and mossy giant cycad silhouettes against misty western ridges and primeval lakes (`WaterTable(x,z)`).
* **Lighting, Weather & Soundscape**: Warm humid amber light pierced by sudden tropical steam haze and heavy primordial downpours. Ambient resonant dino bellows, rustling giant ferns, and rhythmic heavy footsteps.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_PrimevalCycad` | Giant Tree-Fern / Cycad | `Tree` *(Medium-Large)* | **Built 3D Mesh** (`assets/primevalwilds/`) | `Wood x8–12`, `FineWood x3–5`, `Resin x2–3` |
| `DV_PetrifiedLog` | Fallen Amber-Veined Log | `Destructible` | **Built 3D Mesh** | `Wood x6–10`, `ElderBark x2–4`, `Resin x3–5` |
| `DV_FiddleheadBed` | Primeval Fern Patch | `Pickable / Clutter` | **Vanilla Reuse** (`Ashlands` `Fiddlehead` + giant ferns!) | **`Fiddlehead x2–3`** *(natural dinosaur-era vanilla vegetable!)* |
| `DV_BasaltAmberOutcrop` | Amber-Shot Stone Outcrop | `Rock / Ore` | **Vanilla Variant** (mossy dark stone w/ golden streaks) | `Stone x8–14`, `BlackMarble x2–4`, `FlametalOre x2–4` (`30%` deep core veins) |
| `DV_AmberTarPool` | Primordial Tar Seep | `Deposit` *(POI/Hazard)* | **Vanilla Reuse** (`Tar` Pit variant) | `Tar`, `BoneFragments`, `Amber x1–2` (`35%`) |

### 4. Creatures, Coherent Faction & Boss *(Dinosaurs — Vanilla Endgame Drops + Decorative Trophies)*

* **Unified Biome Race — *Tar-Scarred Primal Ape-Kin***: Massive hunched dark-furred prehistoric proto-troll simians smeared with black tar and glowing amber markings, wearing dinosaur skulls and wielding fossil-bone halberds, atlatls, and flaming resin torches. Distinct from Emerald Jungle's Saurians and every other biome.
  * **Full 5-Class Concept Roster**: `DV_PrimalTracker` (Atlatl Stalker), `DV_DinoSkullBrute` (Trike-Skull Juggernaut), `DV_AmberShaman` (Tar-Flame Shaman), `DV_SaurianRaider` (Bone-Halberd Raider), `DV_PrimalAlphaChief` (Alpha Silverback — Tier S `#15`).
* **Forsaken Biome Boss Concept**: `DV_Boss_AmberTyrant` (*Tar-Crowned Giga-Rex*, Tier S `#1`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_PrimevalDodo` | Primeval Dodo | `Small` — Plump, flightless prehistoric bird waddling through cycad fern mats as ambient forage prey | **Built 3D Mesh** (`assets/primevalwilds/`) | `Feathers x2–3`, `ChickenMeat x1–2`, `TrophyDodo` (`10%`) |
| `DV_Dromaeosaur` | Pack Raptor | `Medium` — Hyper-agile feathered pack hunters flanking in 3–4s | **Built 3D Mesh** | `AsksvinPelt x1–2`, `WolfFang x2`, `AsksvinMeat x1–2`, `TrophyRaptor` (`10%`) |
| `DV_TrikeCharger` | Horned Triceratops | `Large` — Armored frill-headed herd guardian delivering crushing frontal charges | **Built 3D Mesh** | `AsksvinPelt x3`, `AsksvinMeat x3`, `CharredBone x3`, `TrophyTriceratops` (`10%`) |
| `DV_ApexTyrannosaur` | Apex Tyrannosaur | `Huge (Signature Titan)` — Towering endgame apex carnivore shaking the ground on approach | **Built 3D Mesh** | `AsksvinPelt x4–5`, `MorgenHeart x1` (`35%`) / `MorgenSinew x2`, `AsksvinMeat x5`, `TrophyTyrannosaur` (`10%`) |
| `Tar-Scarred Primal Ape-Kin` | Primal Bone-Clan *(Stalker/Raider/Shaman/Brute/Silverback)* | `Large (Faction)` — Fortify bone caves and lookout camps; hunt dinosaurs for skulls & amber | **Concept-to-3D Ape-Kin** | `CharredBone x2`, `Tar x2`, `Amber`, `FlametalOre` (chests), decorative trophy |
| *(Vanilla)* `Volture` | Primeval Voltures | `Small-Medium (Air)` — Circling prehistoric scavengers over kills | **Vanilla Reuse** (`0` new assets) | Standard vanilla drops (`Feathers`, `VoltureEgg` / `VoltureMeat`) |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_SpinoApex` (Sailback Spinosaurus Miniboss, `#21`), `DV_AnkyloClub` (`#22`), `DV_StegoSpiker` (`#23`), `DV_FossilRex`, `DV_BrontoTitan`, `DV_TerrorBird`, `DV_CarnoBull`, `DV_Dimetrodon`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Petrified Log Bridge / Clutch Nest / Titan Ribcage / Amber Geode** (`POI_PrimevalWilds_LogBridge`, `POI_PrimevalWilds_DinoNest`, `POI_PrimevalWilds_FossilRibs`, `POI_PrimevalWilds_AmberGeode`) | Path A (Zero-ZDO Runtime Blueprint) | `12–16` | `256–384m` | Log bridges span `WaterTable(x,z)` streams (`m_snapToWater = true`) |
| **2** | **Fossil Tar-Pit & Nests / Colossal Amber-Weeping Tree / Beast-Monolith** (`POI_PrimevalWilds_TarMire` — Tier S `#45`, `POI_PrimevalWilds_AmberTree`, `POI_PrimevalWilds_Megalith`) | Path A (`Prioritized = true` on TarMire) | `6–10` | `512–640m` | `LiquidVolume` (`TarLiquid`) + Raptor nests; `Amber`, `FlametalOre`, `CharredBone` |
| **3** | **Primal Ape-Kin Bone-Clan Camp** (`POI_PrimevalWilds_PrimalCamp`) | Path B (`CampRadial` Modular Stronghold) | `8–10` | `512–768m` | 8-point perimeter wet-edge check; `m_maxTilt = 22` |
| **4** | **Primal Den Bone Cavern** (`POI_PrimevalWilds_BoneCave`) | Path C (Underground Dungeon `+5000m` Y) | `10–14` | `384–512m` | `Prioritized = true`; fossil-framed cave entrance |
| **5** | **Giga-Tyrant Amber Boss Altar** (`POI_PrimevalWilds_AmberAltar` — Tier S `#39`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Circular flat primeval arena (`ExteriorRadius = 24m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can make **Raptors** or **Triceratops** hatchable/tameable mounts from nest eggs, or craft Tyrannosaur-bone endgame heavy armor and amber torches.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
