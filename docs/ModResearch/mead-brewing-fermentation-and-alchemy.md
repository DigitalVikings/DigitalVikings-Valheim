# Mead Brewing, Fermentation & Alchemy in Valheim

## 1. System Overview

Alchemical preparation and consumables in *Valheim* center on mead brewing and fermentation (`Fermenter.cs`). Rather than brewing instant potions in a cauldron, Valheim splits alchemy into a two-stage metallurgical/biological process: players boil raw honey, herbs, mushrooms, berries, and animal entrails into an unfermented liquid "Mead Base" at a Cooking Cauldron, then transfer the base into a wooden fermentation barrel (`Fermenter`) to ferment into drinkable elixirs over two in-game days.

Finished meads provide vital survival capabilities: instant and over-time healing, rapid stamina replenishment, environmental immunities (Frost resistance allowing mountain exploration without wolf armor, Poison resistance against swamp leeches, Fire resistance barley wine for plains shamans), and utility buffs (lingering stamina, Eitr restoration).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Mead brewing is controlled by the following components:
- **`Fermenter.cs`**: The interactive production piece managing fermentation:
  - Takes 1 unfermented base item and yields 6 finished potion bottles (`ItemConversion.m_producedItems = 6`).
  - Duration: Hardcoded to `m_fermentationDuration = 2400f` seconds (40 real-time minutes, or 2 world days).
  - Tracks progress via timestamps: calculates elapsed duration via `(ZNet.instance.GetTime() - startTime).TotalSeconds`.
  - Enforces strict shelter/roof coverage via `UpdateCover`:
    ```csharp
    Cover.GetCoverForPoint(m_roofCheckPoint.position, out var coverPercentage, out var underRoof);
    m_exposed = coverPercentage < 0.7f;
    m_hasRoof = underRoof;
    if ((m_exposed || !m_hasRoof) && m_nview.IsOwner()) {
        ResetFermentationTimer();
    }
    ```
    If weather exposure occurs or the roof is damaged below $70\%$ cover, the fermentation timer resets completely back to zero.
  - Tapping: When ready, player presses 'Use' to trigger `RPC_Tap`, invoking `DelayedTap()` to spawn 6 physics `ItemDrop` bottles ejected from `m_outputPoint`.
- **`SE_Mead.cs` & `SE_Stats.cs`**:
  - Potions apply status effects with hardcoded durations and cooldown locks (e.g., healing meads impose a 2-minute cooldown before another healing potion can be consumed).

### Technical Limitations & Observed Behaviors
1. **The 40-Minute Black Box Friction**:
   - Fermentation requires 40 real-world minutes of waiting per batch.
   - Hovering over a fermenter displays only generic text (`$piece_fermenter_fermenting`) without percentage progress, remaining time, or countdown timers, forcing players to guess when batches will complete.
2. **Punitive Exposure Timer Wipes**:
   - If an enemy damages a roof tile or rain angles during a storm to reduce cover below 70%, `ResetFermentationTimer()` is invoked, wiping 39 minutes of accumulated fermentation progress back to zero without warning.
3. **Single-Batch Barrel Lock**:
   - Each fermenter barrel holds strictly one single mead base at a time. Mass-producing mead for a multiplayer clan requires constructing dozens of bulky wooden barrels, dominating settlement space.
4. **Binary Potency & Zero Aging Dynamics**:
   - Meads have fixed vanilla stats. A mead brewed on day 10 has identical healing to one aged for 200 days.
   - There are no aging quality tiers (e.g., vintage barrel aging), keg storage pieces, or drinking horn mechanics.
5. **Rigid Drink-Slot Contention**:
   - Meads share the exact same 32-slot inventory grid and hotbar as weapons and heavy materials. Because potions cannot be equipped to dedicated belt flasks, quick-chugging in intense boss fights requires sacrificing weapon hotbar slots.

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[FermenterUtilities](https://thunderstore.io/c/valheim/p/KompjoeFriek/FermenterUtilities/)** | *KompjoeFriek* | Adds progress percentages and color-coded timers to hover text, customizes fermentation duration, and removes roof requirements. | Harmony patch intercepting `Fermenter.GetHoverText` and `UpdateCover`. |
| **[Fermenter Control](https://thunderstore.io/c/valheim/p/FrizzleQOL/Fermenter_Control/)** | *FrizzleQOL* | Configurable real-world minute timers per batch with color-coded countdown displays. | Prefix patch on `Fermenter.GetFermentationTime`. |
| **[Simpler Meads](https://thunderstore.io/c/valheim/p/Dwarf_Haven_Games/Simpler_Meads/)** | *Dwarf_Haven_Games* | Adds specialized utility meads (clearing the Wet debuff, accelerating skill XP gain, temporary portal transport of metals). | Custom recipes and status effect prefabs injected into `ObjectDB`. |
| **[Simple Meads](https://thunderstore.io/c/valheim/p/Allegiant_Games/Simple_Meads/)** | *Allegiant_Games* | Tactical combat meads granting increased attack speed, movement buffs, and acoustic noise reduction. | Custom item prefabs and combat status effects. |
| **[FastFerment](https://thunderstore.io/c/valheim/p/Fang86/FastFerment/)** | *Fang86* | Lightweight configuration to accelerate fermentation times from 40 minutes down to minutes or seconds. | Configuration patch on `Fermenter.m_fermentationDuration`. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Hover Progress Timers & Percentages**: Solved by *FermenterUtilities* and *Fermenter Control*.
- **Fermentation Speed Acceleration**: Solved by *FastFerment*.
- **Custom Utility Meads (Wet-clearing, XP boosting)**: Covered by *Simpler Meads* and *Simple Meads*.

### Open Technical White Space (Unaddressed)

1. **Oak Cask Aging & Vintage Potency Tiers (`VikingBrewing`)**:
   - *Current State*: Fermentation is a binary finished/not-finished state producing static potions.
   - *White Space*: Dynamic aging curves tracked via ZDO timestamps:
     - **Fresh Brew (2 Days)**: Standard vanilla potency.
     - **Aged Reserve (10 Days)**: $+25\%$ duration, $+15\%$ healing rate.
     - **Ancient Vintage (30 Days)**: Grants temporary "Skald's Courage" buff (stagger immunity for 10s upon drinking).
     - Allows taverns and cellar cellars to accumulate valuable vintage stock.

2. **Multi-Batch Wooden Vats & Cask Tapping**:
   - *Current State*: Barrels hold exactly 1 base.
   - *White Space*: Multi-capacity brewery vats:
     - Large communal brewery barrels holding up to 5 bases simultaneously.
     - Players can tap individual drinking horns or flagons directly from the barrel during feasts rather than filling inventory slots with glass bottles.

3. **Herbal Distillation & Synergistic Reagent Alchemy**:
   - *Current State*: All mead bases are fixed 4-ingredient recipes in the cauldron.
   - *White Space*: Modular alchemical matrix:
     - Base wort (Honey + Water) combined with any two botanical reagents:
       $$\text{Dandelion} + \text{Thistle} \longrightarrow \text{Stamina Rebound}$$
       $$\text{Cloudberry} + \text{Guck} \longrightarrow \text{Toxin Cleanser}$$
       $$\text{Bloodbag} + \text{Freeze Gland} \longrightarrow \text{Coagulation Shield}$$
     - Encourages experimental botany and wilderness foraging throughout all biomes.

4. **Drinking Horns, Intoxication & Taverns**:
   - *Current State*: Consuming mead is an instant clinical click that plays a gulp audio clip.
   - *White Space*: Social drinking rituals:
     - Equippable Norse Drinking Horn items.
     - Imbibing mead at a banquet table with clan members grants comfort surges but accumulates drunkenness (screen sway, reduced accuracy, heightened melee attack damage).
