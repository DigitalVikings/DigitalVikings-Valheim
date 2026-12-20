# Biome Dossier: Emerald Jungle

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: **`Swamp`** *(expects Bronze gear entering; delivers `Swamp`-tier wood/drops and gates Iron strictly behind `SwampKey` crypts)*.
* **Core Fantasy & Unique Twist**: A bright, humid rainforest acting as a **daylit, high-mobility foil to the gloomy `Swamp`**. Players weave between giant kapok buttress trunks, bamboo clusters, and wide jade riverbanks where dense brush breaks sightlines and mossy step-temples hide `SunkenCrypt` vaults guarded by **Jade-Scale Saurians**.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Deep mossy soil, warm red river clay, moss-velveted boulders, and jade-green rivers/cistern pools (powered by `VikingWorlds` spatial `WaterTable(x,z)`).
* **Lighting, Weather & Soundscape**: Warm dappled daylight with dawn/dusk valley mist; alternates naturally with **heavy tropical monsoon squalls**. Ambient cicadas, distant canopy birds, and rain pattering on broad leaves.

### 3. Vegetation, Rocks & Destructibles *(100% Vanilla Drops)*

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_JungleKapok` | Kapok Buttress Tree | `Tree` *(Large)* | **Built 3D Mesh** (`assets/emeraldjungle/`) | `Wood x10–14`, `FineWood x3–5`, `ElderBark x2–4`, `Resin x1–3` |
| `DV_JunglePalm` | Jungle Palm | `Tree` *(Medium)* | **Built 3D Mesh** | `Wood x6–9` |
| `DV_JungleBamboo` | Bamboo Clump | `Tree/Bush` | **Built 3D Mesh** | `Wood x4–6` |
| `DV_JungleFern` | Giant Fern & Brush | `Clutter / Bush` | **Vanilla Variant** (tinted `Swamp` fern) | `Wood x1` (`60%`), `Resin x1` (`20%`) |
| `DV_JungleBerry` | Wild Jungle Berry | `Pickable` | **Vanilla Variant** (`Blueberry` warm tint) | `Blueberry x2–3` |
| `DV_JungleBoulder` | Mossy River Boulder | `Rock` | **Vanilla Variant** (`Swamp` mossy rock) | `Stone x5–9`, `Flint x1–2` (`45%` near rivers) |

### 4. Creatures, Coherent Faction & Boss *(Vanilla Drops + Decorative Trophies)*

* **Unified Biome Race — *Jade-Scale Saurians***: 100% reptilian emerald-scaled crested lizardfolk across all 5 classes — elongated toothed snouts, slit amber eyes, spiny head crests, thick lizard tails, and clawed digitigrade feet wearing carved mossy jade, macaw plumes, and obsidian weapons. Zero human mask-wearers or mismatched species mixed in.
  * **Base Proxy**: Vanilla `Draugr` / `Draugr_Elite` around temple crypts until the full Saurian 3D squad ships from [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md).
  * **Full 5-Class Concept Roster**: `DV_SerpentKinScout` (Blowgun Scout), `DV_JadeSpearHunter` (Jade-Spear Hunter), `DV_JungleShaman` (Venom-Priest), `DV_CaymanBrute` (Temple Brute), `DV_SunPlumePriest` (High-Warlord — Tier S `#10`).
* **Forsaken Biome Boss Concept**: `DV_Boss_FeatheredSerpent` (*Jade Plumed World-Serpent*, Tier S `#5`).

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_JungleViper` | Jungle Viper | `Small` — Stealth ambush in fern beds | **Built 3D Mesh** (`assets/emeraldjungle/`) | `Ooze x1–2`, `RawMeat x1` (`50%`), `TrophyJungleViper` (`10%`) |
| `DV_JaguarStalker` | Jaguar Stalker | `Medium` — Agile predator circling through bamboo | **Built 3D Mesh** | `LeatherScraps x2–4`, `WolfFang x1` (`50%`), `RawMeat x2`, `TrophyJaguar` (`10%`) |
| `DV_RiverCayman` | River Cayman | `Medium-Large` — Ambush hunter in shallows & riverbanks | **Built 3D Mesh** | `LeatherScraps x3–4`, `Entrails x1–2`, `RawMeat x2`, `TrophyRiverCayman` (`10%`) |
| `Jade-Scale Saurians` *(Proxy: `Draugr`)* | Temple Saurian Guard *(Scout/Hunter/Priest/Brute/Warlord)* | `Medium-Large (Faction)` — Patrols step-temples, canopy outposts & sunken crypts | **Vanilla Proxy** -> **Concept-to-3D Saurians** | `Entrails`, `Ooze`, `Coins`, `Amber` *(proxy drops `TrophyDraugr`; Saurians add decorative trophy)* |

* **Top Backlog Expansion Wildlife (Tier S/A)**: `DV_TempleGuardian` (Jade Jaguar Colossus Miniboss, `#29`), `DV_JungleJaguar` (`#30`), `DV_ShadowPanther`, `DV_CanopyApe`, `DV_RiverTapir`, `DV_GoliathBeetle`, `DV_JungleAnaconda`.

### 5. Points of Interest *(5-Tier Architecture — [`POI_ARCHITECTURE.md`](../../architecture/POI_ARCHITECTURE.md))*

| Tier | POI Archetype | Blueprint / Path | Target Qty | Min Spacing | `WaterTable` & Terrain Rules |
| :---: | :--- | :--- | :---: | :---: | :--- |
| **1** | **Bamboo Rope Bridge / Stone Ghat Steps / Root Gate / Brazier Shrine** (`POI_EmeraldJungle_BambooBridge`, `POI_EmeraldJungle_RiverDock`, `POI_EmeraldJungle_RuinedArch`, `POI_EmeraldJungle_BrazierShrine`) | Path A (Zero-ZDO Runtime Blueprint) | `14–18` | `256–384m` | River ghats & bridges snap cleanly to local `WaterTable(x,z)` (`m_snapToWater = true`) |
| **2** | **Temple Cistern Pool / Overgrown Jade Idol / Giant Rafflesia** (`POI_EmeraldJungle_WaterfallBasin`, `POI_EmeraldJungle_JadeShrine`, `POI_EmeraldJungle_Rafflesia`) | Path A (`Prioritized = true` on Cistern) | `6–8` | `512m` | Basin water edge aware |
| **3** | **Saurian Bamboo Canopy Outpost** (`POI_EmeraldJungle_TreeVillage`) | Path B (`CampRadial` Modular Stronghold) | `8–10` | `512–768m` | 8-point perimeter dry check; `m_maxTilt = 22` |
| **4** | **Sunken Jade Temple Crypt *(SwampKey Gated)*** (`POI_EmeraldJungle_TempleVault` — Tier S `#43`) | Path C (Cloned `SunkenCrypt4` `+5000m` Y) | `12–16` | `384–512m` | `Prioritized = true`; jaguar-mouth facade preserving `SwampKey` Iron gate |
| **5** | **Plumed Serpent Ziggurat Altar** (`POI_EmeraldJungle_ZigguratAltar` — Tier S `#36`) | Path A (`Prioritized = true`) | `2–4` | `1024m+` | Stepped jungle clearing (`ExteriorRadius = 24m`) |

### 6. Optional Downstream Extension Hooks
* Layer 2 mods can swap `DV_JungleBamboo` (`Wood` → `Bamboo`), add tropical fruit/antitoxin herbs on `DV_JungleBerry`, or replace `LeatherScraps` on `DV_RiverCayman` with `CaymanScale` + light stilt build pieces.
* Full ranked concept art: [RANKED_CONCEPT_REVIEW.md](../../review/RANKED_CONCEPT_REVIEW.md) | [CONCEPT_CATALOG.md](../../review/CONCEPT_CATALOG.md).
