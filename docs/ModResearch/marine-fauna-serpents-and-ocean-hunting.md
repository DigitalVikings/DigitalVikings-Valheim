# Marine Fauna, Sea Serpents & Ocean Hunting in Valheim

## 1. System Overview

Maritime ecology and oceanic hunting in *Valheim* govern survival encounters across the vast open-water expanses separating island continents (`Ocean` biome). The marine ecosystem is anchored by two legendary nautical entities: the predatory Sea Serpent (`Serpent`), an aggressive carnivorous sea dragon that ambushes longships during nightfall or oceanic storms; and the Leviathan (*Hafgufa*), a colossal floating living atoll upon whose barnacle-encrusted shell players land to quarry rare Chitin.

Marine hunting blends seamanship, ranged archery, and cooperative whaling mechanics: harpooning a serpent with the Abyssal Harpoon anchors the beast to the ship or player, dragging the serpent through coastal surf onto shallow beaches where its heavy scales can be harvested before sinking into the ocean abyss.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Marine hunting is driven by the following components:
- **`Serpent.cs` & `MonsterAI.cs`**:
  - Spawn Conditions: Spawns in the `Ocean` biome at night ($0.75 \le \text{DayFraction} < 0.20$) or during rain/thunderstorms.
  - Sinking Drops: When slain, drops Serpent Meat (which possesses a `Floating` component and remains on the surface), alongside Serpent Scales and Serpent Trophies (which lack floating physics and immediately sink to the seabed).
  - Dawn Despawning: If dawn breaks while a serpent is unengaged, its AI enters a flee state and despawns upon crossing biome boundaries.
- **`Leviathan.cs`**: The living island controller:
  - Spawns as a static floating landmass with `m_alignToWaterLevel = true`.
  - Encapsulates `MineRock m_mineRock` barnacles yielding Chitin.
  - Hit Reaction: Every pickaxe strike on a barnacle rolls a $25\%$ chance (`m_hitReactionChance = 0.25f`) to trigger a rumble/shake animation, initiating a 5-second countdown (`m_leaveDelay = 5f`) before the leviathan submerges, destroying all standing structures and submerging miners.
- **`Abyssal Harpoon` (`ItemDrop`)**:
  - Applies a physical elastic tether line connecting the player to the harpooned target, draining player stamina continuously while dragging the entity.

### Technical Limitations & Observed Behaviors
1. **The Sinking Trophy & Scale Tragedy**:
   - Because Serpent Scales and Serpent Trophies lack buoyant `Floating` components, slaying a serpent on the open ocean causes its primary crafting materials to sink into the abyss ($Y < -100\,\text{m}$), where players cannot reach them without drowning.
   - Slaying serpents at sea is actively penalized; players are forced to perform the immersion-breaking chore of harpooning the beast and dragging it 2 kilometers back to land before killing it.
2. **Extreme Ecological Emptiness**:
   - The Ocean biome spans thousands of square kilometers of open water, yet features only *one* hostile creature (Serpent) and *one* passive entity (Leviathan).
   - There are no whales, sharks, seals, dolphins, jellyfish swarms, or bioluminescent plankton, making long oceanic voyages monotonous outside infrequent serpent encounters.
3. **5-Second Leviathan Evacuation Whack-A-Mole**:
   - The Leviathan submergence timer is only 5 seconds (`m_leaveDelay = 5f`). Mining barnacles is an all-or-nothing scramble where players hit 2–3 rocks before being dumped into freezing water, stranding their boat.
4. **Harpoon Stamina Depletion Disconnect**:
   - The Abyssal Harpoon drains player stamina rapidly while holding a serpent. If the player runs out of stamina, the harpoon snaps instantly, allowing the wounded serpent to dive and escape without recovery.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[SeaAnimals](https://thunderstore.io/c/valheim/p/SeaAnimals/SeaAnimals/)** | *SeaAnimals* | Populates open oceans with diverse marine life including orcas, sharks, whales, and rideable marine beasts. | Asset-heavy expansion adding new prefabs and creature models. |
| **[OceanAdventures](https://thunderstore.io/c/valheim/p/OceanAdventures/OceanAdventures/)** | *OceanAdventures* | Server-authoritative sea encounters: ghost ships, floating shipwrecks, merchant smugglers, and oceanic siren events. | Scripted encounter spawner using vanilla assets. |
| **[UnderTheSea](https://thunderstore.io/c/valheim/p/UnderTheSea/UnderTheSea/)** | *UnderTheSea* | Adds swimming depth controls (hold crouch to dive), an oxygen meter, and underwater loot salvage. | Camera and locomotion patch enabling 3D swimming. |
| **[Tides](https://thunderstore.io/c/valheim/p/Tides/Tides/)** | *Tides* | Semi-diurnal oceanic tidal simulation altering water levels, revealing coastal reefs and beaching boats. | Low-level heightfield water plane displacement patch. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Underwater Diving & Salvage**: Solved by *UnderTheSea*, allowing retrieval of sunken scales.
- **Oceanic Encounter Diversity**: Covered by *OceanAdventures* and *SeaAnimals*, expanding creature pools.

### Open Technical White Space (Unaddressed)

1. **Buoyant Marine Carcass Harvesting & Whaling Slicing**:
   - *Current State*: Scales sink to the seafloor, forcing players to drag serpents onto land.
   - *White Space*: Marine carcass physics:
     - Slain serpents spawn a massive floating carcass that drifts on surface ocean swells.
     - Players pull their longship alongside the carcass and harvest it with butchering knives or axes, extracting scales, blubber, and meat directly into boat cargo holds without land dragging.

2. **Mounted Ship Harpoon Ballistas & Winches (`VikingWeapons` Integration)**:
   - *Current State*: Harpooning relies on hand-held spears that drain personal player stamina.
   - *White Space*: Ship-mounted harpoon guns:
     - Hammer-buildable mechanical harpoon ballista mounted to longship prows.
     - Mechanical winch powered by ship crew or windlass rope, tethering megafauna to the ship's hull without draining player character stamina.

3. **Leviathan Deep-Sea Resurfacing & Symbiotic Ecosystems**:
   - *Current State*: Once mined, the Leviathan dives and despawns permanently.
   - *White Space*: Living, roving megafauna:
     - Leviathans submerge to escape predators, migrating slowly across ocean zones before resurfacing days later with regrown barnacle clusters.
     - Schools of fish and sea birds gather around active Leviathans, serving as living oceanic navigation landmarks.

4. **Serpent Venom & Corrosive Hull Damage**:
   - *Current State*: Serpents deal basic physical blunt/pierce bites to ship hulls.
   - *White Space*: Specialized naval damage channels:
     - Elder serpents spray corrosive acidic bile that coats ship decks, inflicting damage-over-time on `WearNTear` ship timbers and forcing crew members to douse flames/acid with water buckets during stormy battles.
