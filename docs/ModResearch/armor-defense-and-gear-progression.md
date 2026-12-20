# Armor, Defense & Gear Progression Dynamics in Valheim

## 1. System Overview

Defensive equipment in *Valheim* provides survivability against hostile creatures and environmental hazards across the game's tiered biome progression (Meadows through Ashlands). Players craft helmets, chest pieces, leg greaves, and capes out of refined metals and hunted hide materials.

Unlike conventional RPGs that utilize linear flat reduction or simple percentage armor scaling, Valheim employs a non-linear piecewise mathematical function. Defense is characterized by an abrupt threshold: incoming attacks dealing damage greater than twice the character's armor suffer linear flat subtraction, whereas attacks dealing damage less than twice the armor transition into an inverse-quadratic diminishing returns curve. Furthermore, armor mitigation is completely global—armor rating reduces physical and elemental damages uniformly, while body part location is purely cosmetic.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Armor calculation and mitigation are governed by the following C# classes:
- **`Character.GetBodyArmor()` & `Player.GetBodyArmor()`**:
  - Aggregates base armor and upgrade levels across all equipped inventory slots:
    $$\text{AC}_{\text{total}} = \sum_{i \in \text{Equipped}} \text{ItemData.GetArmor}()$$
- **`HitData.DamageTypes.ApplyArmor(float dmg, float ac)`**:
  - The native static method executing the piecewise mitigation curve:
    $$\text{Damage}_{\text{taken}} = \begin{cases} \text{Damage} - \text{Armor} & \text{if } \text{Armor} < \frac{\text{Damage}}{2} \\[8pt] \frac{\text{Damage}^2}{4 \times \text{Armor}} & \text{if } \text{Armor} \ge \frac{\text{Damage}}{2} \end{cases}$$
  - The proportional factor $\frac{\text{Damage}_{\text{taken}}}{\text{Damage}}$ is then multiplied across all damage channels: Blunt, Slash, Pierce, Fire, Frost, Lightning, Poison, and Spirit.
- **`Character.RPC_Damage(long sender, HitData hit)`**:
  - Evaluates defense in strict order:
    1. Stagger / block checking (`BlockAttack`).
    2. Weakspot resolution (`GetWeakSpot`).
    3. Multiplicative resistance application (`hit.ApplyResistance`).
    4. Armor subtraction / quadratic mitigation (`hit.ApplyArmor(bodyArmor)`).
    5. Durability wear application (`DamageArmorDurability`).
    6. Health deduction and status effect procs.
- **`ItemDrop.ItemData.SharedData.m_movementModifier`**:
  - Imposes flat multiplicative movement speed penalties (typically $-5\%$ for heavy metal cuirasses and $-5\%$ for greaves, totaling $-10\%$ movement speed).

### Technical Limitations & Observed Behaviors
1. **The Sudden "Paper-to-Tank" Bifurcation**:
   - The piecewise function exhibits extreme sensitivity around the $\text{Armor} = 0.5 \times \text{Damage}$ inflection point.
   - If a player enters a new biome with slightly substandard armor, enemy hits exceed $2 \times \text{Armor}$, causing damage to scale linearly and chunk 70–90% of player health. Upgrading armor by a mere 5–10 points suddenly crosses the threshold into the quadratic regime, instantly halving incoming damage.
2. **Universal Elemental Mitigation Leak**:
   - Native `DamageTypes.ApplyArmor` sums physical and elemental damage channels into a single aggregate total before calculating the reduction ratio.
   - Consequently, heavy steel or bronze plates protect against elemental fire bolts, frost breaths, or venom spit just as effectively as against blunt clubs, undermining the tactical necessity of elemental resistance meads.
3. **Absence of Directional / Locational Hitboxes**:
   - Hits hitting the player's skull or boots evaluate total aggregated body armor identically. Wearing a padded helmet with rags on the chest provides the exact same protection as wearing rags on the head and a padded cuirass.
4. **Binary Movement Speed Penalties**:
   - Heavy armors apply static $-5\%$ speed debuffs regardless of character strength, carry weight, or athleticism skills, making light armor (Root armor, Fenris set) disproportionately dominant in kiting meta.
5. **Set Bonus Scarcity**:
   - Vanilla provides only a handful of hardcoded armor set bonuses (Fenris speed/fire resistance, Root pierce resistance/archery, Eitr-weave regen). Most metallic tiers (Bronze, Iron, Silver, Black Metal, Carapace) possess zero passive set bonuses or distinct tactical identity outside numerical armor increments.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Armory](https://thunderstore.io/c/valheim/p/Therzie/Armory/)** | *Therzie* | Adds comprehensive modular armor sets, heavy plate variants, and weapon-skill set bonuses across all biomes. | Asset-heavy expansion adding new prefabs, status effects, and recipes. |
| **[EquipmentAndQuickSlots](https://thunderstore.io/c/valheim/p/RandyKnapp/EquipmentAndQuickSlots/)** | *RandyKnapp* | Dedicated inventory paperdoll slots for equipped armor pieces, helmets, capes, and hotkeyable consumable slots. | Custom UI framework modifying inventory sizing and layout. |
| **[Terraheim](https://thunderstore.io/c/valheim/p/DasSauerkraut/Terraheim/)** | *DasSauerkraut* | Class-based armor specialization overhaul (Berserkr, Ranger, Tank), reforging early armor sets, and active set perks. | RPG progression patch extending `ItemDrop.ItemData` properties and combat hooks. |
| **[ArmorModifier](https://thunderstore.io/c/valheim/p/MainStreetGaming/ArmorModifier/)** | *MainStreetGaming* | Configuration engine allowing global and per-slot multipliers for armor values to tune difficulty balance. | Prefix patch on `ItemData.GetArmor`. |
| **[Armoire](https://thunderstore.io/c/valheim/p/Advize/Armoire/)** | *Advize* | Full transmogrification engine allowing players to visually display any previously unlocked armor model while keeping equipped stats. | Client-side visual model override patch on player character meshes. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Dedicated Equipment Inventory Slots**: Solved by *RandyKnapp/EquipmentAndQuickSlots*, freeing 4–5 main inventory spaces.
- **Armor Expansion & Class Specialization**: Covered by *Therzie/Armory* and *Terraheim*, adding varied aesthetic sets and role-based perks.
- **Transmogrification**: Solved by *Armoire*, decoupling aesthetics from mechanical stats.

### Open Technical White Space (Unaddressed)

1. **Continuous Asymptotic Armor Curves (`VikingLib` Mitigation Integration)**:
   - *Current State*: Piecewise curve creates harsh bifurcations between trivial damage and catastrophic one-shots.
   - *White Space*: Replace piecewise branch with continuous asymptotic saturation:
     $$\text{Damage}_{\text{taken}} = \text{Damage} \times \frac{K_{\text{armor}}}{K_{\text{armor}} + \text{Armor}_{\text{eff}}}$$
     Eliminates the arbitrary $0.5 \times \text{Damage}$ cliff while ensuring each point of armor provides consistent effective health ($\text{EHP}$) scaling. Integrated cleanly via `VikingLib`'s `DamagePipeline` Phase 4 (`Mitigation`).

2. **Decoupled Physical vs Elemental Insulation**:
   - *Current State*: Steel armor dampens elemental fire and poison identically to physical bludgeons.
   - *White Space*: Channel-specific mitigation:
     - Metallic armor provides high physical absorption (Blunt/Slash/Pierce) but conducts cold/lightning.
     - Leather and fur provide frost and thermal insulation.
     - Bone and carapace absorb pierce and venom.
     - Solved cleanly in code-only pipeline without creating new items.

3. **Locational Armor Coverage & Critical Weakspots**:
   - *Current State*: Body armor is a global single-sum scalar.
   - *White Space*: Raycast-evaluated locational mitigation:
     - Inspect `hit.m_point` relative to player skeleton (Head, Torso, Legs).
     - Headshots from archers test helmet armor exclusively ($M_{\text{head}} = 1.5\text{x}$ if unhelmeted).
     - Leg sweeps from wolves test greaves armor and alter stagger recovery.

4. **Dynamic Weight & Agility Integration**:
   - *Current State*: Static $-5\%$ movement penalty per heavy piece.
   - *White Space*: Agility scaling via `CharacterStatManager`:
     - Run skill and carry weight capacity offset armor movement penalties:
       $$\text{Penalty}_{\text{eff}} = \text{BasePenalty} \times \left(1.0 - \frac{\text{RunSkill}}{200.0}\right)$$
     - Endgame master warriors in heavy padded iron armor suffer zero speed penalties, reflecting trained combat proficiency.
