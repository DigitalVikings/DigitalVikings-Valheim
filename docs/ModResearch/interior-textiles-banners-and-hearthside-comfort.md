# Valheim Research Dossier: Interior Textiles, Banners & Hearthside Comfort

## 1. System Overview
Interior decoration and textile furnishings in Valheim represent the domestic architectural loop that bridges resource gathering with active combat preparedness. Through woolen banners, fur rugs (Deer, Wolf, Lox, Hare), and woven linen tapestries, players transform drafty wooden shacks into high-prestige Nordic longhouses. These furnishings interface directly with the Rested buff calculation engine (`SE_Rested.CalculateComfortLevel`), which evaluates nearby domestic comfort pieces to extend the duration of the player's core stamina and health regeneration multipliers.

Despite their aesthetic charm and wind-responsive physics (`Cloth.cs`), domestic textiles are constrained by narrow mechanical implementation: comfort calculations operate within a rigid 10-meter spherical bubble that forces players to cram all rugs and banners directly beside their bed, textiles lack dynamic soiling or smoke damage in unventilated rooms, rugs suffer from frequent floorboard mesh-clipping glitches, and banners are limited to static single-color faction symbols with zero clan heraldry customization.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Domestic textiles are managed across two core systems:

1. **`SE_Rested.CalculateComfortLevel` & Comfort Grouping**:
   - The engine iterates through nearby `Piece` instances within a hardcoded $10.0$m radius of the player.
   - To prevent spamming identical decorations, pieces assign a `m_comfortGroup` enum (e.g. `Bed`, `Fire`, `Chair`, `Table`, `Banner`, `Rug`).
   - If multiple pieces share the same comfort group, only the highest comfort value is registered:
     - Rugs: Deer Hide ($+1$), Wolf Rug ($+1$), Lox Rug ($+1$), Hare Rug ($+1$) belong to distinct sub-groups, allowing them to stack up to $+4$ comfort.
     - Banners: All colored banners share the same comfort group; hanging $10$ distinct colored banners grants only $+1$ comfort point total.

2. **Cloth Physics Simulation (`Cloth.cs` & `MagicaCloth`)**:
   - Banners and wall hangings attach skinned mesh cloth components.
   - Cloth simulation responds dynamically to ambient wind vectors (`EnvMan.instance.GetWindDir()`) when placed outdoors, or falls limp when placed in sheltered interiors (`Cover.GetCoverForPoint`).

3. **Collision & Floor Placement (`Piece.cs`)**:
   - Fur rugs possess flat box colliders that rest directly on top of wood or stone floor pieces.
   - When floor pieces receive slight elevation offsets from terrain leveling, rug meshes frequently suffer Z-fighting flickering or sub-floor clipping.

### Technical Limitations
- **The "10-Meter Closet Cramming" Paradox**: Because `CalculateComfortLevel` only samples a $10$m sphere around the bed, sprawling multi-room longhouses, banquet mead halls, and private master chambers are actively penalized. Builders are forced to pack tables, chairs, thrones, armor stands, four distinct rugs, and banners into an absurdly dense $5\times 5$m bedroom closet to attain maximum Comfort $17$ ($24$ minutes of Rested).
- **Zero Clan Heraldry or Custom Standards**: Banners feature fixed single-color faction icons (Black Forest blue, Swamp green, Plains red). Clan leaders cannot customize runic emblems, raven sigils, or clan color combinations.
- **Immunity to Smoke & Soot Deposition**: In real stave architecture, unventilated woodsmoke blackens high rafters and discolors fine woven linens. In Valheim, white linen tapestries hanging directly in toxic soot clouds (`Smoke.cs`) remain pristine.
- **Rugs as Flat Cosmetic Meshes**: Animal rugs serve solely as passive comfort stat-sticks; players cannot craft heavy winter fur bedspreads, wall-insulating tapestries that prevent room heat dissipation, or weather-resistant leather door curtains.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **CustomBanners** | [RustyMods](https://thunderstore.io/c/valheim/p/RustyMods/CustomBanners/) | Custom image textures on banner meshes | Allows loading arbitrary `.png` images and emissive maps onto banners via YAML files. | External asset loader; does not provide in-game diegetic banner crafting or clan heraldry tools. |
| **Beastheim Banners** | [Beasty](https://thunderstore.io/c/valheim/p/Beasty/BeastheimBanners/) | Handcrafted Norse myth standards | Adds original banners featuring Norse mythological beasts with wind physics. | Pure aesthetic asset pack; retains standard vanilla comfort mechanics. |
| **Moonforged Banner Collection** | [Caenos](https://thunderstore.io/c/valheim/p/Caenos/MoonforgedBannerCollection/) | Biome and boss-themed banners | Adds themed banners for every boss and vendor with proper indoor cloth damping. | Visual expansion; does not alter longhouse comfort calculations or clan systems. |
| **OdinBanners** | [OdinPlus](https://thunderstore.io/c/valheim/p/OdinPlus/OdinBanners/) | Decorative cloth variations | Expands longhouse aesthetic options with Viking-themed standards and wall hangings. | Decorative focus; leaves comfort calculation bubbles and smoke soot unaddressed. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Custom image and texture injection for banners (*CustomBanners*).
- New Norse mythic banner designs with authentic cloth physics (*Beastheim Banners*, *Moonforged Banner Collection*).
- Diverse banner models for clan castle decoration (*OdinBanners*).

### Open Architectural White Space
- **Whole-Building Structural Comfort Graph (`RestedRites`)**:
  - Replacing the restrictive 10m Euclidean sphere with a structural room graph: any decorative textile placed inside a contiguous enclosed room (sharing connected roof and wall pieces) contributes to that room's overall comfort aura, encouraging grand longhouses.
- **In-Game Diegetic Clan Heraldry Loom**:
  - A buildable wooden textile **Weaving Loom**: players combine flax thread, thistle dyes, and blueberries to design customized clan standards (selecting field patterns, primary/secondary colors, and runic sigils directly in-game).
- **Wall-Hanging Thermal Insulation**:
  - Hanging heavy woven tapestries and thick lox hides on exterior stone or wood walls increases the building's thermal retention, shielding interiors from severe mountain blizzards (`VikingClimate`).
- **Dynamic Soot Deposition & Washing**:
  - Hanging white linens in rooms choked with unventilated woodsmoke (`Smoke.cs`) causes fabrics to slowly turn gray-brown over in-game days, requiring a water bucket wash to restore their vibrant color and comfort value.
- **Ceremonial War Standards & Marching Banners**:
  - Equippable two-handed battle standards: carrying a clan banner into boss fights emits a $15$m morale aura that reduces stamina consumption by $10\%$ for all nearby clan members.
