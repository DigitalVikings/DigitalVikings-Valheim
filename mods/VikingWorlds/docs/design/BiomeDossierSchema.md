# Custom Biome Dossier Schema (Vanilla-Drops & Trophy Contract)

> **Guiding Principle**: Base biome mods ship **new places, flora, creatures, and POIs using 100% vanilla functional drops** — keeping zero orphan crafting materials and zero recipe bloat. The **only new items** added directly are **decorative creature Trophies** for wall mounts. Every entity defines a stable **`Prefab ID`** so downstream mods can cleanly override or inject custom drops later.

---

## Template: `<Biome Name>`

### 1. Tier Anchor & Identity
* **Vanilla Progression Tier**: `<Single vanilla biome>` *(sets HP/damage scale, expected gear, ore/timber tier, and respects vanilla gates like `SwampKey` for Iron crypts or `Wishbone` for Silver veins)*.
* **Core Fantasy & Unique Twist**: 2–3 sentences describing what makes the biome distinct using grounded terrain, atmosphere, and layout.

### 2. Atmosphere & Visual Direction
* **Palette & Terrain Feel**: Ground/rock tones, water look, and silhouette readability.
* **Lighting, Weather & Soundscape**: General lighting/audio mood plus distinctive biome weather **only where it adds strong identity**.

### 3. Vegetation, Rocks & Destructibles *(Vanilla Drops + Prefab IDs)*
Aim for **`~4–6` entities** mixing `1–3` new silhouettes with recolored/rescaled vanilla variants. Functional drops are **100% vanilla**.

| Prefab ID | Display Name | Kind | Asset Strategy | Exact Vanilla Drops |
| :--- | :--- | :--- | :--- | :--- |
| `DV_<Id>` | `<Name>` | `Tree` / `Clutter` / `Pickable` / `Rock` | `New Mesh` vs. `Vanilla Variant` | Vanilla items & quantities |

### 4. Creatures & Factions *(Vanilla Drops + Trophies Only)*
Aim for **`2–3` custom/adapted biome creatures** plus **direct reuse of fitting vanilla creatures** where humanoid factions or tier threats fit naturally. Creatures yield **vanilla functional drops + `1` decorative `Trophy*`**.

| Prefab ID | Creature Name | Size & Ecology Role | Asset Strategy | Exact Vanilla Drops + Trophy |
| :--- | :--- | :--- | :--- | :--- |
| `DV_<Id>` | `<Name>` | `Small` / `Medium` / `Large` | `New Mesh` vs. `Vanilla Rig Adapt` | Vanilla items + `Trophy*` (`10%`) |

* **Faction & World Behavior**: Inter-species rivalries, optional neutral/pack behavior, and day/night shift.

### 5. Points of Interest (`~2–3` Modular Types)
* `<POI Name>`: Theme, placement context, spawners, and vanilla progression/loot rewards.

### 6. Optional Downstream Extension Hooks
* Suggested custom item/building/recipe overrides that separate Layer 2 mods can attach via `Prefab ID`.
