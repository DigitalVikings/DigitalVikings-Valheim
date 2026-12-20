# Valheim Research Dossier: Armor Sets, Synergies & Graduated Set Bonuses

## 1. System Overview
Equipment loadouts in Valheim are differentiated not only by raw defensive body armor values (`Character.GetBodyArmor`), but also by unique passive set bonuses granted when equipping coordinated armor ensembles. Handled through `ItemDrop.ItemData.m_shared.m_setStatusEffect` and `SEMan.AddStatusEffect`, set bonuses reward players for specializing in specific tactical archetypes—such as stealth reconnaissance (**Troll Leather**: Sneak $+15$), botanical archery (**Root Armor**: Bows $+15$, Pierce Resistance), agile unarmed brawling (**Fenris**: Movement $+9\%$, Fire Resistance, Unarmed Damage), and spellcasting (**Eitr-Weave**: Eitr Regeneration $+40\%$).

Despite creating distinct gameplay playstyles, the vanilla set bonus architecture is hindered by rigid binary constraints: bonuses operate strictly on an "all-or-nothing" threshold (requiring all 3 or 4 pieces to be equipped simultaneously), completely penalizing hybrid equipment theorycrafting (such as combining a Root Harness with Fenris Leggings), offering zero partial 2-piece set bonuses, and maintaining static numerical values that fail to scale with item upgrade quality.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Armor set bonuses are checked inside `Humanoid.UpdateEquipmentStatusEffects`:

1. **`ItemDrop.ItemData` Set Effect Fields**:
   - Armor items define:
     - `m_setName`: A shared string tag identifying the set (e.g. `"troll"`, `"fenris"`, `"root"`).
     - `m_setSize`: An integer defining the exact piece count required to activate the bonus (typically $3$ or $4$).
     - `m_setStatusEffect`: A reference to the `StatusEffect` script applied upon completion.

2. **Binary Set Validation (`Humanoid.GetSetStatusEffect`)**:
   - On equipment changes, the player counts equipped items matching `item.m_shared.m_setName`.
   - If `count >= m_setSize`, the engine invokes:
     ```csharp
     m_seman.AddStatusEffect(m_setStatusEffect);
     ```
   - If the player unequips even a single piece (e.g. swapping a Troll Hood for an Iron Helmet), **the entire set bonus is instantly revoked**.

3. **Status Effect Payload (`SE_Stats.cs`)**:
   - The applied status effect injects skill bonuses (`m_skills.ModifySkill`), movement modifiers (`m_speedModifier`), or damage resistance overrides (`m_damageModifiers`).
   - The bonus magnitude is completely static; a Level 1 leather tunic set provides the exact same $+15$ sneak bonus as a fully upgraded Level 4 set.

### Technical Limitations
- **Catastrophic Mixing Penalties**: Players cannot mix and match armor pieces to create nuanced hybrid builds. Wearing 2 pieces of Root armor and 2 pieces of Fenris armor yields zero set bonuses from either set, forcing players into homogeneous monochrome uniforms.
- **Missing Heavy Armor Identity**: Vanilla heavy metallic armors (Bronze, Iron, Silver, Padded, Carapace) possess **zero set bonuses**. Heavy armor functions solely as a passive linear damage sponge with a punitive $-5\%$ movement speed penalty per piece.
- **Absence of Tiered (2/4) Milestone Progression**: The game lacks graduated set milestone tiers (e.g. 2-piece partial bonus, 4-piece capstone bonus) common in modern RPG theorycrafting.
- **Disconnection from Weaponry & Accessories**: Weapons, shields, belts (Megingjord), and wishbones never participate in set bonuses; sets are restricted strictly to the head, chest, leg, and shoulder slots.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **MoreArmorBonuses** | [Jawlessjman665](https://thunderstore.io/c/valheim/p/Jawlessjman665/MoreArmorBonuses/) | Set bonuses for vanilla heavy armors | Grants custom set effects to heavy armor sets (Bronze, Iron, Silver, Black Metal) lacking vanilla bonuses. | Retains strict all-or-nothing piece count requirements without graduated tiers. |
| **Armory** | [Therzie](https://thunderstore.io/c/valheim/p/Therzie/Armory/) | Massive armor overhaul & branching paths | Introduces tiered armor variants with custom modular set effects via an Armory Forge. | Expansive custom asset ecosystem; heavily alters vanilla gear balancing and crafting progression. |
| **Jewelcrafting** | [Smoothbrain](https://thunderstore.io/c/valheim/p/Smoothbrain/Jewelcrafting/) | Gem sockets & synergistic jewelry sets | Adds socketable gems, rings, and necklaces that grant set-like passive synergies. | Focuses on socketed jewelry rather than systemic restructuring of vanilla armor set thresholds. |
| **Terraheim** | [Various](https://thunderstore.io/c/valheim/p/Terraheim/Terraheim/) | Class-based RPG armor set redesign | Redesigns armors into Berserker, Ranger, Tank, and Mage sets with unique active procs. | High-fantasy conversion; alters baseline Valheim survival damage curves. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Adding set bonuses to neglected vanilla heavy armors (*MoreArmorBonuses*).
- Multi-tier branching armor upgrades (*Armory*).
- Synergistic gem and jewelry sets (*Jewelcrafting*).

### Open Architectural White Space
- **Graduated 2-Piece / 4-Piece Milestone System (`VikingLib`)**:
  - Overhauling `Humanoid.UpdateEquipmentStatusEffects` to support multi-tier dictionaries:
    - *Root Armor (2-Piece)*: Pierce Resistance ($0.5\times$).
    - *Root Armor (4-Piece Capstone)*: Bows $+15$ Skill and $+10\%$ Sneak Ambush Multiplier.
    - *Fenris (2-Piece)*: Movement Speed $+5\%$.
    - *Fenris (4-Piece Capstone)*: Fire Immunity and $+25\%$ Unarmed Stagger Force.
- **Hybrid Build Viability**:
  - Allowing players to combine a 2-piece Root set with a 2-piece Fenris set, unlocking both partial tier-1 bonuses simultaneously and fostering rich character loadout diversity.
- **Dynamic Quality-Scaling Set Bonuses**:
  - Scaling set bonus magnitude with item upgrade quality: a full Level 4 Troll Leather set granting Sneak $+20$ and $+10\%$ sneak movement speed, rewarding late-game crafting investment into early-game armor archetypes.
- **Relic & Weapon Set Partnerships**:
  - Linking specific legendary weapons to armor sets: wielding the *Draugr Fang* while wearing the full *Root Armor* set granting a $+15\%$ poison coating critical chance.
- **Heavy Armor Bulwark Juggernaut Set Identities**:
  - *Iron Plate (4-Piece)*: $+25\%$ Stagger Threshold and Knockback Immunity.
  - *Silver Wolf Plate (4-Piece)*: Frost Damage Retaliation on Block and $+15\%$ Cold Weather Damage.
