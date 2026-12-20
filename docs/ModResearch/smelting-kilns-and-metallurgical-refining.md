# Valheim Research Dossier: Smelting, Kilns & Metallurgical Refining Loops

## 1. System Overview
Metallurgical processing in Valheim forms the technological spine of character empowerment. Transforming unrefined ore deposits into functional armor, weapons, and reinforced structural beams requires continuous operation of thermodynamic refining pieces: the **Charcoal Kiln**, standard **Smelter**, advanced **Blast Furnace**, and **Eitr Refinery**. Governed primarily through `Smelter.cs`, the processing loop pairs fuel combustion (Coal, Wood, Refined Eitr) with mineral queues to eject forged ingots through kinetic physics chutes.

Despite being a satisfying industrial milestone, vanilla smelting suffers from extreme logistical friction: tiny hopper capacity caps ($20$ ore / $25$ fuel) require players to babysit blast furnaces every 3 minutes when processing large cargo hauls, refined metal bars spew indiscriminately onto the dirt as active physics rigidbodies (causing severe physics jitter in multi-furnace workshops), and the underlying metallurgy lacks authentic chemical depth—featuring zero bloomery furnace slag, limestone flux requirements, casting crucibles, or alloy blending.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Thermal refining is governed by `Smelter.cs`:

1. **Input Hoppers & Queue Arrays**:
   - `m_maxOre` and `m_maxFuel` define storage capacities (typically $10$ to $25$ items).
   - Inputs are fed via interaction switches (`m_addWoodSwitch` and `m_addOreSwitch`).
   - The pending mineral queue is serialized as an ordered string list in the entity's ZDO (`GetQueueSize()` / `GetQueuedOre()`).

2. **Thermodynamic Tick Loop (`UpdateSmelter`)**:
   - Polled once every second (`InvokeRepeating("UpdateSmelter", 1f, 1f)`).
   - Validates that fuel is available (`GetFuel() > 0`), ore queue is populated (`GetQueueSize() > 0`), roof exposure rules are met (`!m_requiresRoof || m_haveRoof`), and chimney exhaust is clear (`!m_blockedSmoke`).
   - Every `m_secPerProduct` seconds (typically $10$s), consumes fuel (`m_fuelPerProduct = 4` or $2$) and invokes `Spawn(ore, 1)`.

3. **Physics Chute Ejection**:
   - `Spawn(ore, stack)` instantiates the refined ingot prefab at `m_outputPoint` with an initial rotational and velocity impulse.
   - Refined ingots possess active `Rigidbody` and `ItemDrop` components that roll down the chute onto the ground.

4. **Instantaneous Forge Alloy Crafting**:
   - Multi-metal alloys (such as Bronze: 2 Copper + 1 Tin) bypass furnace chemistry entirely: they are produced as instantaneous 2D menu craft recipes directly at the Forge crafting station (`CraftingStation.cs`).

### Technical Limitations
- **The Smelter Babysitting Bottleneck**: A standard smelter with $20$ ore capacity processes an entire load in exactly $200$ seconds ($3.3$ minutes). Smelting a single Longship cargo hold of $450$ scrap iron requires a player to manually reload the furnace $23$ consecutive times, forcing players into monotonous base chores.
- **Physics Debris & Collider Clutter**: Because smelters spit physical bars out onto the dirt, processing large batches creates mounds of active physics rigidbodies rolling against each other. In high-density player bases, dozens of dropped ingots colliding with terrain cause measurable framerate hitches.
- **Absence of Slag & Metallurgical Flux**: Historical Norse iron extraction relied on bog iron bloomery furnaces, requiring charcoal, bog ore, and flux stones (limestone/calcite) to draw out glassy slag impurities. In Valheim, raw ore yields 100% pure metal with zero waste byproducts.
- **Zero Crucible Casting or Hot Work**: Metal ingots pop out of a 1,200°C furnace cold to the touch and can be immediately shoved into a backpack. There are no molten metal crucibles, casting molds, quenching troughs, or tongs.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **AutomaticFuel** | [TastyChickenLegs](https://thunderstore.io/c/valheim/p/TastyChickenLegs/AutomaticFuel/) | Autonomous container proximity auto-feeding | Automatically pulls ores, coal, and wood from nearby chests directly into smelters, kilns, and torches. | Solves manual loading grind; however, completely eliminates physical hauling logistics and workshop interaction. |
| **SmelterUpgrades** | [OverDrive](https://thunderstore.io/c/valheim/p/OverDrive/SmelterUpgrades/) | Modular smelter station upgrade extensions | Adds buildable station extensions that increase capacity, unlock alternative fuels, and add queue readouts. | Diegetic progression model; retains standard instantaneous item ejection without alloy physics. |
| **Smelter Control** | [FrizzQOL](https://thunderstore.io/c/valheim/p/FrizzQOL/Smelter_Control/) | Configurable processing speeds & capacities | Allows server admins to increase hopper capacities (e.g. 100 ore) and speed up refining time per bar. | Simple scalar config editor; does not alter mechanics or output handling. |
| **BetterSmelting** | [Ruijven](https://thunderstore.io/c/valheim/p/Ruijven/BetterSmelting/) | Expanded ore compatibility & blast furnace tuning | Allows blast furnaces to smelt lower-tier ores and adjusts fuel consumption ratios. | Quality of life tuning; lacks physical casting or molten metal dynamics. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Eliminating manual hopper reloading via chest proximity pulling (*AutomaticFuel*).
- Modular station upgrades for increased capacity and efficiency (*SmelterUpgrades*).
- Custom processing speeds and fuel ratios (*Smelter Control*).

### Open Architectural White Space
- **Direct Chute-to-Chest Container Output**:
  - Allowing smelters to snap directly to wooden chest hoppers: refined bars flow seamlessly into adjacent storage containers instead of spewing onto the dirt as loose physics rigidbodies, eliminating lag and manual pickup clutter.
- **Molten Crucible Casting & Alloy Smelting**:
  - Replacing instantaneous forge Bronze crafting with molten crucible mixing: loading Copper and Tin ores into a dual-chamber furnace crucible at a 2:1 ratio to pour liquid Bronze directly into clay ingot molds.
- **Bloomery Slag & Byproduct Metallurgy**:
  - Smelting iron yielding glassy *Slag* byproducts: using crushed limestone/calcite as flux to increase ingot yield from bog ore, while slag can be crushed into gravel for paved roads or mortar.
- **Settlement Foundry Smith Thralls (`VikingAI`)**:
  - Assigning settlement thralls to forge foundry duties: NPCs retrieve charcoal from kilns, stoke the blast furnace bellows to maintain smelting temperature, and stack finished metal bars in longhouse armories.
- **Thermal Heat Dissipation & Metal Quenching**:
  - Freshly smelted ingots remaining red-hot for 60 seconds (inflicting burn damage if picked up with bare hands), requiring water troughs for quenching or tongs for handling.
