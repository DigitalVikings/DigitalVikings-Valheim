# Valheim Research Dossier: Beast Genetics, Selective Breeding & Mutations

## 1. System Overview
Animal domestication and selective breeding in Valheim constitute the biological livestock pillar of homestead survival. Handled primarily through `Tameable.cs` and `Procreation.cs`, players tame wild fauna (Boars, Wolves, Lox, Asksvins, Chickens) by dropping food offerings and sheltering them within enclosure pens until the trust percentage reaches $100\%$. Once tamed and well-fed, adjacent beasts generate "love points" to produce offspring, multiplying meat, leather, and guard companion yields.

While domesticating wolves or heavy lox is a milestone accomplishment, the underlying reproductive architecture is mechanically primitive: inheritance is strictly binary (offspring simply clone the mother's star level), breeding operates on flat density caps that halt production in crowded pens, taming relies on exploit-heavy "pit cheese" (trapping beasts in earthen holes for 30 minutes), and animals possess zero genetic depth—featuring zero coat color variations (melanistic, albino, piebald), temperament traits, or selective attribute breeding.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Animal reproduction is managed inside `Procreation.Procreate()`:

1. **Love Points & Procreation Check**:
   - Polled periodically (`InvokeRepeating("Procreate", interval, interval)`).
   - Validates that the entity is tamed (`m_tameable.IsTamed()`), not hungry (`!m_tameable.IsHungry()`), not alerted (`!m_baseAI.IsAlerted()`), and not currently pregnant.
   - Counts nearby creatures within `m_totalCheckRange` ($10.0$m):
     $$\text{Count}_{\text{adults}} + \text{Count}_{\text{babies}} < m_{\text{maxCreatures}}$$
     If total population in the $10$m sphere reaches $4$ to $6$, procreation shuts down completely.
   - If adjacent to an un-hungry partner within `m_partnerCheckRange` ($3.0$m), increments `s_lovePoints`. Upon reaching `m_requiredLovePoints` (typically $4$), the female becomes pregnant.

2. **Star Level Inheritance Cloning**:
   - When gestation completes (`m_pregnancyDuration`), the baby prefab is instantiated:
     ```csharp
     component.SetLevel(Mathf.Max(m_minOffspringLevel, m_character ? m_character.GetLevel() : m_minOffspringLevel));
     ```
   - Offspring simply inherit the exact star level of the pregnant parent. There is zero Mendelian genetic crossover, mutation roll, or paternal trait inheritance.

3. **Taming Gating (`Tameable.cs`)**:
   - Wild animals transition to tamed over time by consuming dropped food (berries, mushrooms, meat, barley).
   - Being alarmed by players or fire resets the feeding timer and emits angry exclamation marks (`m_alerted`), halting taming progress.

### Technical Limitations
- **The "Pit Cheese" Taming Loop**: Because wild wolves and boars continuously attack players or flee, the optimal taming strategy is digging a $4$-meter vertical pit with a pickaxe, harpooning the wild animal into the hole, tossing down 10 carrots, and standing crouched on the edge for 30 minutes.
- **Strict Biological Uniformity (Zero Genetic Diversity)**: Every 2-star wolf in Valheim is visually and mechanically identical to every other 2-star wolf. There are no coat variations, body scale distributions, sprint speed genetics, bite damage variations, or carrying capacity differences.
- **Density Stagnation in Large Enclosures**: Because `m_totalCheckRange` samples a simple $10$m radius sphere, animals naturally herd together in corners, artificially triggering the density cap ($>4$) and halting breeding across massive acres of empty pasture.
- **Absence of Animal Husbandry Infrastructure**: Players cannot craft feed troughs, veterinary healing salves, livestock branding irons, or breeding pens.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **AllTameable** | [Marlthon](https://thunderstore.io/c/valheim/p/Marlthon/AllTameable/) | Universal creature taming & breeding | Allows taming and breeding almost any creature in Valheim (Trolls, Drakes, Serpents, Goblins). | Unlocks sandbox breeding; retains standard vanilla cloning inheritance without genetic traits. |
| **BeastMaster** | [Various](https://thunderstore.io/c/valheim/p/OdinPlus/BeastMaster/) | Expanded pet controls & companion leveling | Adds companion equipment, pet leveling systems, and command whistles. | Focuses on active companion combat rather than livestock genetic breeding or coat mutations. |
| **PetManager** | [Smoothbrain](https://thunderstore.io/c/valheim/p/Smoothbrain/PetManager/) | Networked pet management & commands | Grants remote command tracking, health bars, and teleportation rules for tamed animals. | Management and UI utility; leaves core procreation and breeding mechanics untouched. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Expanding taming to all world fauna (*AllTameable*).
- Companion command radial menus and whistles (*BeastMaster*, *PetManager*).
- Pet telemetry and HUD status tracking (*PetManager*).

### Open Architectural White Space
- **Mendelian Genetic Inheritance & Coat Mutations (`VikingHusbandry`)**:
  - Overhauling `Procreation.Procreate` to track distinct alleles in `m_customData`:
    - *Coat Colors*: breeding rare wild variants (e.g. Melanistic Black Wolves, Albino Boars, Brindle Lox).
    - *Phenotypic Traits*: Sprint Velocity ($0.8\times$ to $1.3\times$), Max Health ($0.8\times$ to $1.4\times$), and Aggression Thresholds.
    - Offspring inheriting a blend of maternal and paternal traits with a $5\%$ chance of positive/negative mutation.
- **Diegetic Feeding Troughs & Water Basins**:
  - Buildable wooden feed troughs that hold 50 food items: animals naturally path to the trough to feed, preventing food items from rotting in the mud and distributing breeding evenly across pastures.
- **Active Subdual & Halter Taming (Replacing Pit Cheese)**:
  - Replacing passive pit waiting with active subdual: using leather lariats and tranquilizing root darts to lasso wild boars or wolves, tying them to hitching posts, and feeding them by hand to build trust.
- **Veterinary Medicine & Herbology**:
  - Crafting soothing herbal poultices to cure sick or wounded livestock after raid attacks, preventing domestic animal loss.
- **Branding Irons & Clan Pedigrees**:
  - Crafting an iron branding tool to stamp clan crests onto tamed livestock, preventing friendly-fire and locking ownership in multiplayer worlds.
