# Research Dossier: Cooking, Nutrition & Metabolism

## 1. System Overview
Nutrition in *Valheim* replaces traditional survival hunger/starvation meters with stat-governing dietary buffs. Food items determine maximum health, maximum stamina, Eitr capacity, and natural health regeneration rates, dictating combat readiness, physical endurance, and environmental survivability. Rather than penalizing starvation with death, the system treats baseline un-fed characters as frail survivors (25 Health, 50 Stamina, 0 Eitr), turning cooking into the game's primary preparation and progression loop.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Nutrition is managed by `Player.cs` (`m_foods`, `UpdateFood`, `EatFood`, `GetTotalFoodValue`), `Player.Food`, and item stats defined in `ItemDrop.ItemData.SharedData`:

1. **Capacity & Slots**:
   - Hardcoded array limit of 3 distinct foods simultaneously (`Player.m_foods.Count <= 3`).
   - Duplicate foods of the same prefab cannot be consumed simultaneously (`Player.CanEat`).
   - Foods are serialized to disk in `Player.Save` with prefab name and elapsed time (`pkg.Write(food.m_name); pkg.Write(food.m_time);`).

2. **Decay Dynamics**:
   - Each food item has a total duration (`m_item.m_shared.m_foodBurnTime`).
   - Stat contribution scales dynamically with remaining duration in `Player.UpdateFood(float dt)`:
     ```csharp
     float f = Mathf.Clamp01(food.m_time / food.m_item.m_shared.m_foodBurnTime);
     f = Mathf.Pow(f, 0.3f);
     food.m_health = food.m_item.m_shared.m_food * f;
     food.m_stamina = food.m_item.m_shared.m_foodStamina * f;
     food.m_eitr = food.m_item.m_shared.m_foodEitr * f;
     ```
   - When remaining duration reaches $50\%$ or less, the UI icon begins flashing (`Hud.UpdateFood`), allowing the player to consume a replacement food to overwrite the decaying entry.

3. **Regeneration Intervals**:
   - `Player.m_foodRegenTimer`: Evaluates on a hardcoded 10-second discrete pulse. Every 10 seconds, it evaluates:
     ```csharp
     float num2 = 0f;
     foreach (Food food2 in m_foods) num2 += food2.m_item.m_shared.m_foodRegen;
     if (num2 > 0f) {
         float regenMultiplier = 1f;
         m_seman.ModifyHealthRegen(ref regenMultiplier);
         Heal(num2 * regenMultiplier);
     }
     ```

4. **Culinary State Machines**:
   - Handled via `CookingStation.cs` (meat spits, iron cooking stations) and `Smelter.cs` (ovens).
   - Meat spits poll for a valid heat source below (`m_fireCheckRay`, checking `LayerMask.NameToLayer("piece")` or `Fireplace`), transition from raw to cooked at `m_cookTime`, and immediately begin transitioning to burnt charcoal at `m_cookTime * 2f`.

### Technical Limitations & Observed Behaviors
- **Static Time Degradation vs. Metabolic Exertion**: A player sprinting, jumping up mountainsides, and parrying trolls burns through food at the exact same clock rate ($1.0\,\text{s}$ per second) as an idle player sitting in a tavern. Digestion is completely decoupled from physical exertion.
- **Power Curve Half-Life Penalty**: While $\text{Pow}(f, 0.3)$ softens the initial linear drop, players still lose $\approx 20\%$ of their peak health and stamina halfway through a food's lifecycle, creating constant inventory friction where players repeatedly "top off" expensive endgame meals.
- **Strict 3-Slot Ceiling & Drink Omission**: No dedicated slot exists for beverages, broths, or light snacks. Restorative meads are relegated to finite status effects in `SEMan`, leaving the food bar incapable of distinguishing between solid meals and hot liquids.
- **Disconnected Thermodynamic Feedback**: In vanilla, cold/freezing biomes only check armor frost resistance and ambient fire proximity. Consuming a piping hot bowl of Wolf Skewer or Minced Meat Sauce provides zero internal core thermal regulation in blizzards.

---

## 3. Existing Mod Landscape

### State-of-the-Art Solutions

| Mod | Author | Core Mechanism | Architecture & Trade-Offs |
| :--- | :--- | :--- | :--- |
| [**NoFoodDecay**](https://thunderstore.io/c/valheim/p/the_red_shadow/NoFoodDecay/) | *the_red_shadow* | Decay Prevention | Overrides `UpdateFood` to lock $f = 1.0f$ until duration expires. Targeted code-only fix, but removes the tension of digestion timing entirely. |
| [**Chef's Kiss**](https://thunderstore.io/c/valheim/p/creco06/Chefs_Kiss/) | *creco06* | Cooking Mini-Games | Adds interactive timing mini-games to cooking stations, awarding double yields and biome mastery. Code-only gameplay overhaul. |
| [**Fatty**](https://thunderstore.io/c/valheim/p/Wubarrk/Fatty/) | *Wubarrk* | Capacity Expansion | Expands capacity to 4 food + 1 drink slot, allows stacking identical foods, and introduces dietary synergy bonuses. Alters UI layout; can conflict with custom HUDs. |
| [**BoneAppetit**](https://thunderstore.io/c/valheim/p/RockerKitten/BoneAppetit/) | *RockerKitten* | Recipe & Station Expansion | Adds dozens of tier-balanced recipes, cooking stations (grill, smoker), and ingredient variants. Asset-heavy; risks orphan prefabs if uninstalled. |
| [**ValheimCuisine**](https://thunderstore.io/c/valheim/p/Gravebear/ValheimCuisine/) | *Gravebear* | Wild Foraging & Butchery | Broad culinary tree incorporating wild plants and meat butchering into mid-tier foods. Asset expansion. |

---

## 4. Architectural Roadmap for Mod Suite Expansion

### Proposed System: `VikingNutrition` (Metabolism & Culinary Thermodynamics)

```
                            ┌────────────────────────────────────────┐
                            │          Player Exertion Inputs        │
                            │  (Sprinting, Swimming, Combat, Resting)│
                            └───────────────────┬────────────────────┘
                                                │
                                                ▼
┌───────────────────────┐            ┌──────────────────────┐            ┌───────────────────────┐
│     Active Foods      │ ─────────► │ Dynamic Metabolic    │ ─────────► │  VikingLib Stat Tokens│
│ (m_foods + DrinkSlot) │            │ Rate Solver (dt_burn)│            │(MaxHP, MaxStam, Regen)│
└───────────────────────┘            └──────────┬───────────┘            └───────────────────────┘
                                                │
                                                ▼
                                     ┌──────────────────────┐
                                     │   VikingClimate      │
                                     │ Core Thermal Satiety │
                                     │ (Internal Body Heat) │
                                     └──────────────────────┘
```

#### 1. Dynamic Metabolic Exertion Burn
Instead of decrementing `food.m_time -= dt`, introduce dynamic burn rate scaling:
$$\frac{d(\text{m\_time})}{dt} = \text{BaseRate} \times \left(1.0 + \sum \text{ExertionMultipliers}\right)$$
- **Resting / Sheltered / Seated**: $0.4\text{x}$ burn rate (food lasts $2.5\text{x}$ longer while crafting, resting, or socializing in hall).
- **Idle Standing / Walking**: $1.0\text{x}$ burn rate (baseline).
- **Sustained Sprinting**: $+0.4\text{x}$ burn rate.
- **Swimming**: $+0.8\text{x}$ burn rate.
- **Melee Swing / Mining**: $+0.3\text{x}$ burn rate.
- **Boss / Hard Combat**: $+0.5\text{x}$ burn rate.

*Impact*: Pre-combat meals last throughout dungeon crawling; long evenings in the mead hall preserve expensive provisions.

#### 2. Core Thermal Satiety (`VikingClimate` Bridge)
Bridge prepared hot stews, broths, and roasted meats directly into `VikingClimate`'s internal body temperature solver:
- Foods tagged with `m_spicy` or `m_warmth` grant continuous internal thermal flux ($+1.5\,\text{W}/\text{m}^2$) for the first $300\,\text{s}$ after consumption.
- Drinking hot tea or onion soup temporarily suppresses the `Cold` status effect even while drenched (`Wet`), modeling internal metabolic heat generation.

#### 3. Dedicated 4th Channel: Drink & Brew Slot
- Add an isolated 4th consumable channel dedicated to fermented brews, teas, and meads.
- Preserves 100% save portability by serializing the drink into `Player.m_customData["VikingNutrition_Drink"]`.
- Drinks provide high stamina recovery rates, elemental resistances, and thermal buffers without consuming the 3 solid food slots.

#### 4. Dietary Synergy Matrix
Rather than consuming 3 pure meat or 3 pure stamina items, reward balanced viking diets:
- **Carnivore (3 Meat)**: $+15\%$ Physical Stagger Resistance, $-10\%$ Stamina Regeneration.
- **Balanced (1 Meat + 1 Veg/Herb + 1 Carbohydrate/Fish)**: $+10\%$ to all food stat effectiveness (`FoodHealthEffectiveness`, `FoodStaminaEffectiveness`).
- **Seafarer (2 Fish + 1 Brew)**: $+25\%$ Swim and Row Stamina Efficiency.
- Implemented declaratively via `CharacterStatManager` tokens keyed to `FoodOwnerKey`.
