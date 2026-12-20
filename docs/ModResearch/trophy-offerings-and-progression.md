# Research Dossier: Trophy Offerings & Progression

## 1. System Overview
Trophies in *Valheim* (`ItemDrop.ItemData.ItemType.Trophy`) represent tangible proof of martial mastery over the biome ecosystems. Dropped at low percentage rates ($5\%$ to $10\%$) upon defeating creatures, trophies intersect with boss summoning rites, isolated equipment crafting recipes, and settlement aesthetic decoration. However, beyond the initial boss summoning and decorative item stands, trophies quickly become dead inventory weight, cluttering chests with obsolete heads and totems.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Trophies function as standard inventory items registered in `ObjectDB`:

1. **Boss Summoning Protocol**:
   - Governed by `OfferingBowl.cs`:
     ```csharp
     public bool Interact(Humanoid user, bool hold, bool alt) {
         if (m_useItemStands) return false;
         if (m_bossItem == null) return false;
         // Searches user inventory for required trophy prefab and quantity
         int count = user.GetInventory().CountItems(m_bossItem.m_itemData.m_shared.m_name);
         if (count < m_amount) {
             user.Message(MessageHud.MessageType.Center, Localization.instance.Localize(m_name) + " " + count + "/" + m_amount);
             return false;
         }
         user.GetInventory().RemoveItem(m_bossItem.m_itemData.m_shared.m_name, m_amount);
         SpawnBoss(user.transform.position);
         return true;
     }
     ```
   - Boss altars are strictly binary: they only recognize their designated boss key (e.g. Deer Trophy for Eikthyr, Ancient Seed for The Elder, Withered Bone for Bonemass). Offering non-boss trophies does nothing.

2. **Crafting Consumption**:
   - Only a small fraction of items consume trophies:
     - *Meadows*: Stagbreaker (Deer Trophy).
     - *Black Forest*: Troll Hide Cape (Troll Trophy).
     - *Swamp*: Iron Sledge (Draugr Elite Trophy).
     - *Mountains*: Wolf Armor Cape (Wolf Trophy), Fenris Hood (Cultist Trophy).
     - *Ocean*: Serpent Scale Shield (Serpent Trophy).
   - Once these one-time pieces are crafted, regular enemy trophies have zero crafting utility.

3. **Settlement Comfort & Displays**:
   - Trophies attach to `ItemStand` pieces (horizontal and vertical).
   - While visually evocative, mounting trophies provides $0$ baseline comfort bonus (unlike rugs, beds, and chairs), offering purely visual vanity.

4. **The Obliterator Disposal Sink**:
   - Introduced in Hearth & Home, the `Incinerator` converts any item (including surplus trophies) into generic `Coal` via lightning strikes. This is an economically inefficient, unceremonious disposal that discards the heroic fantasy of the hunt.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**RestedRites**](https://thunderstore.io/c/valheim/p/DigitalVikings/RestedRites/) | *DigitalVikings* | Trophy Attunement & Comfort Synergies | Transforms mounted trophies into spiritual conduits woven into the `Rested` buff. Features a 24x4 Comfort progression matrix, 16 creature set synergies, and full `VikingLib` 3-tier stat integration. |
| [**TrophyEater**](https://thunderstore.io/c/valheim/p/Harchytek/TrophyEater/) | *Harchytek* | Direct Inventory Consumption | Adds right-click consumption to trophies, granting temporary buffs or skill XP. Code-only patch, but conceptually bizarre (eating rotting heads directly from pockets). |
| [**SlayerSkills**](https://thunderstore.io/c/valheim/p/Neobotics/SlayerSkills/) | *Neobotics* | Kill-Count Skill Progression | Adds distinct skill lines per monster family that level up through combat. Code-only patch; ignores physical trophy items. |
| [**UsefulTrophies**](https://thunderstore.io/c/valheim/p/probablykory/UsefulTrophies/) | *probablykory* | Permanent Stat Accumulation | Allows consuming trophies to permanently increase base character stats (health, stamina, carry weight). Permanently corrupts vanilla power scaling. |
| [**TrophyHunting**](https://thunderstore.io/c/valheim/p/Platypus/TrophyHunting/) | *Platypus* | First-Discovery Milestones | Awards perk points upon collecting unique trophies for the first time. Clean milestone logic, but does not solve recurring trophy stockpiles. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Proposed System: `VikingRites` (Sacrificial Altars & Apex Invocations)

```
                            ┌────────────────────────────────────────┐
                            │        World Monoliths & Altars        │
                            │ (OfferingBowl, Runestones, Stone Circles)
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│ Regular Trophy Stacks │ ─────────► │ Sacrificial Ritual   │ ─────────► │  VikingLib Stat Tokens│
│  (Boar, Troll, Draugr)│            │ Engine               │            │ (Expeditionary Buffs) │
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   VikingFoes         │
                                     │ Apex Dire Invocations│
                                     │ (Elite Mini-Bosses)  │
                                     └──────────────────────┘
```

#### 1. In-World Altar Offerings (Expeditionary Rituals)
Instead of consuming trophies directly from inventory, require players to visit physical monuments in the world (`OfferingBowl`, stone circles, burial chamber runestones):
- **Deer Offering (5 Trophies)** $\rightarrow$ *Blessing of the Stag*: $+20\%$ Sprint Stamina Efficiency and $+10\%$ Movement Speed for 1 in-game day ($24\,\text{minutes}$).
- **Boar Offering (5 Trophies)** $\rightarrow$ *Blessing of Gullinbursti*: $+20\%$ Foraging yield and $+15\%$ Health Regeneration for 1 in-game day.
- **Troll Offering (3 Trophies)** $\rightarrow$ *Titan's Might*: $+50\,\text{kg}$ Maximum Carry Weight and $+25\%$ Pickaxe damage against stone/ore.
- **Draugr Offering (5 Trophies)** $\rightarrow$ *Miasma Ward*: $+30\%$ Poison Resistance and $+15\%$ Swamp wading speed.
- **Wolf Offering (5 Trophies)** $\rightarrow$ *Howl of the Pack*: Freezes do not incur stamina recovery delays; $+10\%$ critical strike chance in Mountain blizzards.

*Persistence*: Implemented cleanly via `VikingLib`'s `VikingStatusEffect` and persisted across sessions through `Player.m_customData["VikingLib_StatusEffects"]`.

#### 2. Apex Dire Invocations (Targeted Reagent Farming)
Surplus late-game trophy stacks can be sacrificed at standing stone circles to summon dangerous **Apex Dire Variants**:
- **Invocation**: Sacrificing 10 Draugr Trophies + 3 Bloodbags summons the *Draugr Grave-Lord* (a massive 2-star elite with custom poise and cleave).
- Defeating the Apex variant yields guaranteed high-value bottlenecks (guaranteed 10 Iron Scraps, 5 Chains, 10 Bloodbags), turning surplus trophies into a deterministic farming loop rather than relying on RNG dungeon respawns.

#### 3. Bestiary Compendium Integration
Consuming or offering a trophy unlocks an entry in Hugin's Compendium (`CharacterStatsGlossaryPanel.RegisterCustomCategory`):
- Displays the creature's exact HP, body armor, damage resistances, weakness vulnerabilities, and stagger threshold (read directly from `EntityDefenseRegistry` and `CreatureStaggerTable`).
- Awards $+5\%$ damage bonus against that specific enemy family (implemented as a Tier 2 additive token in `DamagePhase.AttackerModifiers`).
