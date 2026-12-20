# Valheim Research Dossier: Cooking, Cauldrons, Ovens & Feast Culinary Mechanics

## 1. System Overview
Culinary preparation in Valheim forms the mechanical bedrock of character progression. Because Viking characters possess a baseline pool of only $25$ health and $50$ stamina without natural level scaling, survival and combat capability depend almost entirely on active food buffs. Food preparation is handled across three distinct processing architectures: open-fire grilling racks (`CookingStation.cs`), instantaneous boiling cauldrons (`CraftingStation.cs`), and fueled baking ovens (`Smelter.cs`).

Despite food's vital mechanical role, the cooking loop is split awkwardly between extremes: tedious micro-management (placing and babysitting individual meat strips on open spits before they turn into coal) and detached instant-click cauldron crafting menus. Furthermore, the culinary system completely lacks multi-ingredient stew simmering, food preservation or decay physics (curing, smoking, pickling), and communal feasting tables, restricting Vikings to consuming individual snacks directly from their pocket inventory.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Culinary mechanics are distributed across three distinct game loops:

1. **`CookingStation.cs` (Spits & Grills)**:
   - **Slot-Based Conversion**: Features a fixed array of bone attachment transforms (`Transform[] m_slots`). Items added via interaction (`RPC_AddItem`) are stored in individual ZDO fields (`"slot0"`, `"slotstatus0"`, `"slot0"` float for cook timer).
   - **Raycast Heat Checks**: `CookingStation` validates an active fire source (`m_requireFire = true`) by checking `m_fireCheckPoints` within `m_fireCheckRadius` (0.25m).
   - **Overcooking Loop**: In `UpdateCooking`, every second of fire exposure increments cooking time. Once `cookedTime >= m_cookTime`, status transitions to `Status.Done`. If left unattended, status becomes `Status.Burnt`, permanently converting the meat into Coal (`m_overCookedItem`).
   - **Cooking Skill Integration**: Higher `Skills.SkillType.Cooking` rolls bonus yield chances (`m_canGiveBonusYield`).

2. **`CraftingStation.cs` (Cauldron)**:
   - Functions as an unmodified crafting station. Upgrading the cauldron via extension pieces (Spice Rack, Butcher Table, Pots, Mortar & Pestle) unlocks higher tier recipes.
   - **Zero Dynamic Cooking**: Crafting complex culinary dishes (Serpent Stew, Wolf Skewer, Blood Pudding) is instantaneous: players select the recipe in a 2D UI list and click "Craft", immediately depositing the finished consumable into their inventory.

3. **`Smelter.cs` (Stone Baking Oven)**:
   - Repurposes the metallurgical blast-furnace class: takes raw wood as combustible fuel and accepts uncooked food items (Bread Dough, Uncooked Lox Pie) in its input hopper, slowly outputting baked goods through a chute.

4. **Food Consumption & Decay (`Player.cs` / `Player.Food`)**:
   - Players can digest up to 3 distinct foods simultaneously.
   - Food health and stamina buffs decay linearly over `m_item.m_shared.m_ttl` duration.
   - Foods never spoil or rot in containers; raw meat and cooked stews remain indefinitely fresh across hundreds of in-game days.

### Technical Limitations
- **The Grilling Babysitting Bottleneck**: Open-fire cooking stations have only 2 or 5 slots. Preparing provisions for a four-player raid requires players to stand motionless for 15 real-world minutes repeatedly pressing $E$ to reload skewers while watching for the smoke pop effect to avoid burning.
- **Detached Instantaneous Cauldron Chemistry**: Cauldrons operate as generic assembly benches rather than culinary cooking vessels. There is no concept of simmering, reducing broth, adjusting heat levels, or stirring ingredients.
- **Complete Absence of Food Spoilage or Preservation**: Raw boar meat stored in a wooden chest for 500 game days retains identical nutritional value to fresh quarry. The game lacks smokehouses, salting barrels, or pickling jars.
- **Zero Communal Feasting Archetypes**: Vikings consume elaborate multicourse meals out of their personal backpacks while sprinting or fighting. There are no communal feast platters, roast boars, or banquet table pieces where clans can break bread together to share amplified comfort buffs.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **BreathOfTheCauldron** | [SunRay](https://thunderstore.io/c/valheim/p/SunRay/BreathOfTheCauldron/) | Food seasoning & flavor pairing system | Allows seasoning prepared foods with herbs/spices (Sweet, Spicy, Meaty) for customized stats and hidden pairings. | Enhances 2D cauldron crafting stats; does not address cooking stations, simmering, or banquet presentation. |
| **ValheimCuisine** | [Xutz](https://thunderstore.io/c/valheim/p/Xutz/ValheimCuisine/) | Massive Nordic recipe expansion & feast items | Introduces dozens of historically accurate recipes, specialized cultural cauldrons, and large feast platters. | Asset and recipe pack; retains standard instantaneous crafting station mechanics without dynamic cooking physics. |
| **CraftableCooking** | [BozachokTeam](https://thunderstore.io/c/valheim/p/BozachokTeam/CraftableCooking/) | Safe non-burning cooking stations | Adds upgraded spit and oven variants that prevent food from turning into coal. | Quality-of-life bandaid; completely removes the risk-reward attention loop rather than providing engaging cooking tools. |
| **CookingAdditions** | [blacks7ar](https://thunderstore.io/c/valheim/p/blacks7ar/CookingAdditions/) | New kitchen processing stations & recipes | Introduces butter churns, butcher blocks, and prep tables into base kitchen workflows. | Focuses on multi-stage recipe dependencies rather than overhaul of physical simmering or communal dining. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Post-crafting seasoning and ingredient synergies (*BreathOfTheCauldron*).
- Expansive cultural Nordic recipes and specialized cooking containers (*ValheimCuisine*).
- Anti-burn automation and recipe safety (*CraftableCooking*).

### Open Architectural White Space
- **Simmering Pot Cauldron Physics**:
  - Overhauling `CraftingStation` on Cauldrons into interactive simmering vessels: players toss meat cuts, vegetables, and broths directly into the steaming pot, letting it simmer over an active hearth. Longer simmer times (tracked in ZDO) deepen flavor profiles, granting $+10\%$ to $+25\%$ buff duration.
- **Communal Banquet Tables & Feast Platters**:
  - Introducing buildable Feast Pieces (e.g. *Whole Roasted Boar*, *Grand Mead Trench*): placed on longhouse tables, feasting pieces hold multiple serving portions. When seated clan members interact with the platter, they all receive synchronized extended meal buffs and $+3$ Comfort aura.
- **Smokehouse & Salt-Curing Preservation Loops**:
  - Introducing dynamic meat decay: raw meats slowly rot into organic mush if left in warm, uninsulated chests.
  - Adding authentic Norse preservation pieces: hanging racks in high-smoke attic spaces (`Smoke.cs`) to smoke jerky, and salt barrels to cure fish and red meat for indefinite voyage storage.
- **Settlement Hearth Cooking Roles (`VikingAI`)**:
  - Assigning tamed settlement NPCs or thralls to manage cooking spits and ovens: NPCs automatically fetch raw meats from food chests, tend the spit fires, remove meats at `Status.Done`, and stock longhouse larders.
