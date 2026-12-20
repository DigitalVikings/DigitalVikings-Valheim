# Valheim Research Dossier: Weathering, Decay, Rain Rot & Structural Maintenance

## 1. System Overview
Environmental exposure and material durability in Valheim enforce building maintenance across the varied biomes of the tenth realm. Handled through `WearNTear.cs` and `WearNTear.UpdateWear`, the game simulates environmental degradation: unroofed timber pieces suffer rain rot and fungal mold during storms, Deep North architecture experiences heavy snow load fractures, and Ashlands fortifications endure corrosive cinders, boiling seas, and volcanic ashfall.

While weathering creates a visceral sense of an unforgiving wilderness, the underlying implementation is hindered by jarring design compromises: unroofed wood decay is hard-capped at an arbitrary $50\%$ health threshold (causing outdoor fences, docks, and bridges to sit permanently at half-health as green-mottled ruins without ever collapsing), hammer repairs are completely free (requiring zero wood, stone, or iron to restore a battered fortress), and early-to-mid-game builders possess zero pine tar, beeswax, or varnish sealants to waterproof outdoor structures.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Environmental wear is computed inside `WearNTear.UpdateWear(float time)`:

1. **The 50% Rain Rot Health Floor**:
   - `WearNTear` periodically checks roof coverage and precipitation:
     ```csharp
     m_rainWet = !flag && !m_haveRoof && m_noRoofWear && EnvMan.IsWet();
     if (m_noRoofWear && !flag && GetHealthPercentage() > 0.5f) {
         if (IsWet()) {
             if (time - m_rainTimer > 60f) {
                 m_rainTimer = time;
                 num += 5f;
             }
         }
     }
     ```
   - Rain damage ticks only while `GetHealthPercentage() > 0.5f`. **The moment a piece drops to 50% health, rain rot ceases entirely.**
   - While intended to prevent player bases from vanishing while on extended voyages, it leaves docks, palisades, and open bridges in a permanent state of half-decayed stagnation.

2. **Free Hammer Repair Architecture (`Player.RepairPiece`)**:
   - When a player interacts with a damaged piece using the Hammer's repair mode, the engine validates workbench proximity and immediately restores `m_health` to 100%.
   - **Repairs cost zero resources.** Rebuilding a multi-ton stone bastion breached by troll logs requires zero stone or wood expenditure.

3. **Biome-Specific Weathering Hazards**:
   - **Deep North**: Pieces accumulate snow buildup (`m_snowBuildup`). If structural support color drops below `Game.instance.m_snowSupportLevel`, heavy snow weight inflicts continuous structural damage (`Game.instance.m_snowDamage`).
   - **Ashlands**: Unroofed pieces take continuous thermal ash damage (`Game.instance.m_ashDamage`) unless protected by a Shield Generator or built from heat-resistant Grausten. Contact with molten terrain inflicts heavy lava damage (`m_lavaValue * 70f`).

4. **Late-Game Tar Gating**:
   - Only darkwood pieces (crafted with Tar found in Plains tar pits) possess inherent water resistance (`m_noRoofWear = false`). Early-game beech and core wood structures have zero sealant options.

### Technical Limitations
- **The Permanent Half-Decay Eyesore**: Outdoor structures (piers, animal pens, open battlements) decay to 50% health during their first rainstorm and remain permanently discolored green-brown unless repeatedly tapped with a hammer.
- **Economic Disconnection in Base Maintenance**: Because repairs are free, players never need to stockpile maintenance materials. Repairing siege damage or decay requires zero logistics or resource reserves.
- **Absence of Traditional Wood Preservation**: Historical Vikings coated longships, stave churches, and stave palisades in boiling pine tar (*tjære*) and beeswax. In Valheim, players cannot brush pine pitch or resin onto beech beams to waterproof them.
- **Zero Automated Settlement Maintenance**: Village companions, thralls, or wards cannot repair damaged fences or roofs, forcing players to walk around with a hammer repairing pieces individually.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **Repair Requires Materials** | [sighsorry](https://thunderstore.io/c/valheim/p/sighsorry/RepairRequiresMaterials/) | Proportional material cost for repairs | Forces repairs to consume fractional recipe materials; includes skill checks and damage thresholds. | Restores economic realism to maintenance; does not alter rain rot curves or add waterproofing sealants. |
| **NoRainDamage** | [JoelOliMclean](https://thunderstore.io/c/valheim/p/JoelOliMclean/NoRainDamage/) | Toggles rain degradation off completely | Prevents rain from damaging unroofed building pieces via configurable filters. | Quality-of-life override; completely deletes weathering and decay rather than providing gameplay tools to counter it. |
| **NoWoodWaterDamage** | [cjayride](https://thunderstore.io/c/valheim/p/cjayride/NoWoodWaterDamage/) | Protects submerged wooden pier posts | Stops water/tide wear on wooden dock pilings while retaining dry-land unroofed rain wear. | Surgical fix for docks and piers; leaves standard outdoor fences and palisades unaddressed. |
| **RainproofBuildings** | [NegroniForge](https://thunderstore.io/c/valheim/p/NegroniForge/RainproofBuildings/) | Configurable health floors for weathering | Customizes the health threshold at which rain wear stops while preserving wet shaders. | Scalar configurator; maintains vanilla passive decay rather than introducing active maintenance. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Requiring crafting materials for piece repairs (*RepairRequiresMaterials*).
- Disabling rain rot on outdoor or submerged dock pilings (*NoRainDamage*, *NoWoodWaterDamage*).
- Configurable decay thresholds (*RainproofBuildings*).

### Open Architectural White Space
- **Pine Tar & Beeswax Waterproofing Sealants**:
  - Boiling Tree Resin in the Cauldron to craft **Pine Tar Varnish**: applying the sealant with a brush or hammer permanently sets `m_noRoofWear = false` on any standard wood piece, giving it a rich dark amber luster and 100% rain immunity.
- **Progressive Wood Rot & Structural Failure**:
  - Removing the arbitrary 50% health floor: unsealed outdoor wood continues rotting slowly down to 0% over 30 in-game days, eventually collapsing into rotted timber debris if totally abandoned.
- **Automated Settlement Repair Stations (`VikingWards` / `VikingAI`)**:
  - Incorporating a "Carpentry Ward" or assigning settlement thralls to maintenance roles: thralls automatically consume wood and stone from base chests to repair weathered palisades and storm-damaged roofs during peaceful mornings.
- **Copper Verdigris & Stone Lichen Aging**:
  - Introducing dynamic mineral patina: exposed copper building trim oxidizing from polished bronze into mint green verdigris, and stone castle walls accumulating lichen and ivy over real-time days.
- **Chimney Soot Coating & Cleaning**:
  - Smoke ducts (`Smoke.cs`) slowly accumulating black soot layers over time, slightly reducing exhaust draft velocity until scrubbed with a wire brush.
