# Research Dossier: Equipment Reforging & Smithing

## 1. System Overview
Equipment crafting and upgrading in *Valheim* forms the spine of player character progression. Players progress through discrete material eras (Stone $\rightarrow$ Flint $\rightarrow$ Bronze $\rightarrow$ Iron $\rightarrow$ Silver $\rightarrow$ Black Metal $\rightarrow$ Eitr-infused $\rightarrow$ Flametal) by prospecting ore veins, constructing crafting stations (Workbench, Forge, Black Forge), attaching level-granting station extensions (Anvils, Bellows, Grinding Wheels), and upgrading equipment quality levels.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Equipment management, durability, quality scaling, and crafting are implemented across `ItemDrop.ItemData`, `Recipe.cs`, and `InventoryGui.cs`:

1. **Linear Quality Upgrades**:
   - Weapons and armor have a quality level (`m_quality`, default range 1 to 4).
   - Each quality level increases base values strictly linearly via `ItemDrop.ItemData`:
     ```csharp
     public HitData.DamageTypes GetDamage(int quality, float worldLevel) {
         HitData.DamageTypes damages = m_shared.m_damages;
         if (quality > 1) {
             damages.Add(m_shared.m_damagesPerLevel, quality - 1);
         }
         if (worldLevel > 0f) {
             damages.IncreaseEqually(worldLevel * (float)Game.instance.m_worldLevelGearBaseDamage, true);
         }
         return damages;
     }

     public float GetArmor(int quality, float worldLevel) {
         return m_shared.m_armor + (float)Mathf.Max(0, quality - 1) * m_shared.m_armorPerLevel
                + worldLevel * (float)Game.instance.m_worldLevelGearBaseAC;
     }
     ```
   - Upgrade recipes require a fixed subset of the original crafting recipe ingredients.

2. **The Shared Prefab Architecture & Mutation Trap**:
   - Every `ItemDrop.ItemData` points to a single static `m_shared` instance (`ItemDrop.ItemData.SharedData`) registered globally in `ObjectDB`.
   - Directly modifying `item.m_shared.m_damages` or `m_armor` alters the global template for all players, containers, and future game sessions until client restart.
   - Per-instance custom state must be tracked externally or stored inside the item's serialized metadata dictionary:
     ```csharp
     public Dictionary<string, string> m_customData = new Dictionary<string, string>();
     ```
   - `Inventory.Save(ZPackage pkg)` automatically serializes `m_customData` key-value pairs into the character `.fch` and world `.db` save files.

3. **Endgame Quality Expansion**:
   - The Ashlands update introduced the Forge of Potential and Celestial Infusions, allowing items to be upgraded beyond level 4 at the cost of high material inputs and a chance of degradation.

### Technical Limitations & Observed Behaviors
- **Absence of Horizontal Specialization**: Upgrades are strictly vertical numbers escalation ($+3$ Slash, $+2$ Armor). All weapons of the same tier and quality level share identical properties. There are no situational branches, weight-tuning options, or customized grips.
- **Premature Obsolescence of Aesthetic Designs**: Earlier weapon tiers (such as the Bronze Spear, Iron Broadsword, or Abyssal Razor) become completely obsolete upon entering the Mountains or Plains, despite players preferring their visual models over later biomes' aesthetics.
- **Absence of a Non-Destructive Material Sink**: Once a player team finishes crafting Tier 4 armor sets, excess metal ingots (Bronze, Iron, Silver) accumulate endlessly in storage with no continuous smithing economy outside basic repairs (which cost 0 resources).

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**Epic Loot**](https://thunderstore.io/c/valheim/p/RandyKnapp/EpicLoot/) | *RandyKnapp* | ARPG Enchantment System | Adds rarities (Magic/Rare/Epic/Legendary), randomized affixes, salvage stations, and enchanting tables. Adds custom item prefabs and complex UI layers. Highly invasive; transforms Valheim into a looter-slasher. |
| [**Jewelcrafting**](https://valheim.hexium.gg/mods/Smoothbrain/Jewelcrafting) | *Smoothbrain* | Gem Socketing System | Introduces gem ores, socketed equipment, cut gems, and station attachments. Adds dozens of new custom prefabs, particle effects, and mechanics. Asset-heavy. |
| [**ValheimArmory**](https://thunderstore.io/c/valheim/p/MidnightMods/ValheimArmory/) | *MidnightMods* | Custom Weapon Content | Adds an extensive catalog of new lore-friendly weapons and armor across all biomes. Prefab-heavy; adds new models, recipes, and items to `ObjectDB`. |
| [**ItemUpgrade**](https://thunderstore.io/c/valheim/p/Azumatt/ItemUpgrade/) | *Azumatt* | Extended Quality Limits | Unlocks upgrade levels beyond vanilla limits based on crafting station extension levels. Code-only patch. |
| [**SimpleRecycling**](https://thunderstore.io/c/valheim/p/damnsneaker/SimpleRecycling/) | *damnsneaker* | Material Salvaging | Enables dismantling weapons and armor at crafting stations to recover raw materials. Code-only patch. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Proposed System: `VikingForge` (Deterministic Tempering & Reforging)

```
                            ┌────────────────────────────────────────┐
                            │        Crafting Station Interactor     │
                            │   (Forge, Anvil, Grinding Wheel, Tub)  │
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│ Vanilla Item Instance │ ─────────► │ Deterministic        │ ─────────► │  VikingLib Stat Tokens│
│  (m_customData Keys)  │            │ Tempering Engine     │            │(Cleave, Crit, Stagger)│
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   TooltipEngine      │
                                     │ Dynamic Dossier Badges│
                                     │ (Tempered & Tier Tag)│
                                     └──────────────────────┘
```

#### 1. Zero-Asset Save Portability (`m_customData` Invariant)
Rather than registering dozens of new item prefabs that permanently corrupt player save files if the mod is removed, `VikingForge` operates **100% through serialized `m_customData`**:
- `item.m_customData["VikingForge_Tempering"]`: Stores the chosen specialization token (`"Honed"`, `"Weighted"`, `"Balanced"`, `"Serrated"`, `"Reinforced"`).
- `item.m_customData["VikingForge_Material"]`: Stores the transmuting material tier (`"Iron"`, `"Silver"`, `"BlackMetal"`, `"Flametal"`).
- If uninstalled, Valheim loads the vanilla weapon without errors or missing item icons.

#### 2. Deterministic Horizontal Tempering
When an item reaches Quality 4, the upgrade tab at the Forge unlocks a **Tempering Rite** requiring biome-specific reagents (e.g. Ooze, Sharpening Stones, Dragon Tears):

- **Weapon Specializations**:
  - **Honed Edge**: $+15\%$ Primary Damage, $-10\%$ Durability, $+5\%$ Stamina Drain.
  - **Weighted Pommel**: $+30\%$ Stagger Multiplier, $-10\%$ Attack Speed.
  - **Balanced Counterweight**: $-20\%$ Stamina Drain, $+10\%$ Attack Speed, $-10\%$ Stagger.
  - **Serrated Fluting**: Converts $20\%$ physical damage to continuous `SE_Bleed` (using VikingLib's canonical Bleed pipeline).
  - **Cold Quenched**: $+10\%$ Spirit damage vs Unholy / Undead foes.

- **Armor Specializations**:
  - **Padded Gambeson Lining**: $+20\%$ Blunt Mitigation, $+10\%$ Item Weight.
  - **Hardened Scale Rivets**: $+20\%$ Pierce Mitigation, $-2\%$ Movement Speed.
  - **Runic Weave**: $+20\%$ Elemental Resistance, $-10\%$ Physical Armor.
  - **Boiled Leather Waxing**: $+50\%$ faster drying from `Wet` status.

#### 3. Tier-Transmuting Reforging (Aesthetic Preservation)
Allows players to reforge iconic early-tier weapons to match endgame damage profiles:
- *Mechanism*: Reforging a Bronze Spear with Silver and Wolf Fangs sets `m_customData["VikingForge_Material"] = "Silver"`.
- *Pipeline Integration*: `DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers)` intercepts the attack, calculating base damage from the target tier's scaling curve while retaining the weapon's native attack animation, mesh, and sound effects.

#### 4. UI & Tooltip Integration
- Uses `VikingLib.UI.Tooltip.TooltipEngine.RegisterLineProvider` to inject high-signal, Norse-themed tempering dossiers directly beneath weapon damage ranges:
  ```
  • Tempered: Honed Edge (+15% Slash, -10% Durability)
  • Metal Tier: Silver Infusion (Base 75 Pierce, 30 Spirit)
  ```
