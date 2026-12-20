# Valheim Research Dossier: Fermentation, Mead Horns & Social Intoxication

## 1. System Overview
Brewing and alchemy in Valheim represent the chemical preparation loop necessary for conquering hostile biomes and surviving elemental afflictions. Through the Cauldron and **Fermenter** (`Fermenter.cs`), players combine honey, bloodbags, cloudberries, and entrails into liquid mead bases, fermenting them into vital survival potions (Major Healing, Stamina, Frost Resistance, Poison Resistance, Lingering Stamina).

Despite the rich mythic role of mead halls and drinking horns in Viking culture, the in-game brewing and consumption loop is surprisingly sterile: the Fermenter operates as an opaque 40-minute black box with a brutal exposure bug that completely wipes elapsed progress upon temporary shelter damage, potions are consumed out of generic pharmaceutical flasks with zero intoxication or drunken physics, and the game features zero ceremonial drinking horns, communal ale casks, or celebratory toasts (*Skål!*).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Fermentation mechanics are driven through `Fermenter.cs`:

1. **Chemical Conversion Cycle**:
   - Accepts a single input item from `m_conversion` (e.g. `MeadBaseHealthMedium`).
   - Requires $2{,}400$ real-time seconds ($40$ minutes / $2$ in-game days) to mature:
     ```csharp
     private double GetFermentationTime() {
         DateTime dateTime = new DateTime(m_nview.GetZDO().GetLong(ZDOVars.s_startTime, 0L));
         return (ZNet.instance.GetTime() - dateTime).TotalSeconds;
     }
     ```
   - When `GetFermentationTime() > m_fermentationDuration`, status transitions to `Status.Ready`.
   - Interacting with the barrel via $E$ calls `RPC_Tap`, which invokes `DelayedTap()` to spawn $4$ or $6$ finished mead potions at `m_outputPoint`.

2. **The Catastrophic Shelter Reset Bug**:
   - `Fermenter.UpdateCover` periodically evaluates roof and exposure:
     ```csharp
     Cover.GetCoverForPoint(m_roofCheckPoint.position, out var coverPercentage, out var underRoof);
     m_exposed = coverPercentage < 0.7f;
     m_hasRoof = underRoof;
     if ((m_exposed || !m_hasRoof) && m_nview.IsOwner()) {
         ResetFermentationTimer();
     }
     ```
   - If a stray troll club, drake frost blast, or roofing modification temporarily breaches shelter at minute $39$ of a $40$-minute brew, **`ResetFermentationTimer()` wipes all elapsed time, resetting `s_startTime` to current clock time**.

3. **Status Effect Consumption & Zero Intoxication**:
   - Meads are categorized as `ItemDrop.ItemData.ItemType.Consumable`.
   - Consuming a potion applies an instantaneous `SE_Stats` effect (e.g., ticking health regeneration, cold resistance bitmask).
   - Valheim possesses **zero drunken physics or toxicity mechanics**: a Viking can chug 10 flagons of strong mead consecutively and sprint in a perfectly straight line with zero visual sway, slurred speech, or motor impairment.

### Technical Limitations
- **The 40-Minute Black Box**: Vanilla hover text provides only binary state strings: `$piece_fermenter_fermenting` or `$piece_fermenter_ready`. Players cannot inspect remaining brew minutes without third-party UI overlays.
- **Punitive Progress Wipe on Exposure**: Pausing fermentation during exposure is logical; completely discarding 35 minutes of fermentation progress due to a momentary cover breach is an egregious design flaw.
- **Absence of Norse Drinking Horns & Ceremonial Toasts**: Players drink mead from clinical glass apothecary bottles. The game lacks ceremonial bighorn sheep drinking horns (*drykkjarhorn*), ceremonial mead vats, or table tap casks.
- **Static Potency Without Oak Cask Aging**: Mead quality is strictly static. Aging fermented mead in oak barrels for multiple seasons confers zero bonus to buff duration, potency, or trade value.

---

## 3. Existing Mod Landscape

| Mod Name | Author / Source | Primary Mechanism | Architectural Strengths | Unaddressed White Space / Bottlenecks |
| :--- | :--- | :--- | :--- | :--- |
| **FermenterTimer** | [Brainless_Azura](https://thunderstore.io/c/valheim/p/Brainless_Azura/FermenterTimer/) | Live countdown hover tooltip | Injects a live remaining minutes/seconds counter into the fermenter hover text. | Surgical QoL fix; does not address the shelter timer wipe bug or add intoxication mechanics. |
| **Odins Drunk Cam** | [BeardedGiants](https://thunderstore.io/c/valheim/p/BeardedGiants/OdinsDrunkCam/) | Camera sway intoxication effect | Adds procedural camera roll and sway after consuming alcoholic meads. | Client-side visual effect only; lacks physical ragdoll stumbling, speech slurring, or hangover states. |
| **Simpler Meads** | [Dwarf_Haven_Games](https://thunderstore.io/c/valheim/p/Dwarf_Haven_Games/Simpler_Meads/) | Utility mead expansion | Adds specialized meads for mining speed, stealth noise reduction, and death penalty prevention. | Content pack adding new potion stats without changing fermentation or social drinking loops. |
| **SosalMeads** | [EgorikSigma52](https://thunderstore.io/c/valheim/p/EgorikSigma52/SosalMeads/) | Fantasy mead recipes & magic potions | Introduces troll-strength and elemental breath potions. | High-fantasy arcade potions; diverges from grounded Norse mead hall culture. |

---

## 4. Design Potentials & Technical White Space

### Addressed by Existing Solutions
- Displaying remaining fermentation time on the HUD (*FermenterTimer*).
- Basic camera sway post-drinking (*Odins Drunk Cam*).
- Expanding potion utility recipes (*Simpler Meads*).

### Open Architectural White Space
- **Surgical Fermentation Pause (Progress Preservation)**:
  - Patching `Fermenter.UpdateCover` so exposure pauses fermentation progress rather than wiping `s_startTime` to zero:
    $$\Delta t_{\text{effective}} = \int [1 - \text{IsExposed}(t)] \, dt$$
    Ensuring that shelter repairs resume the brew exactly where it left off.
- **Authentic Norse Drinking Horns & Social Toasts (*Skål!*)**:
  - Craftable ox/lox horn drinking vessels: holding a filled horn and pressing secondary attack raises the horn in a salute.
  - When clan members clink horns within $3$m and toast together, all participants receive the *Skaldic Fellowship* buff ($+15\%$ stamina regeneration for 10 minutes).
- **Graduated Intoxication & Drunken Physics Engine**:
  - Overhauling high-proof mead consumption with tiered intoxication:
    - *Mild Buzz* (1 drink): $+10\%$ melee stagger resistance, $+1$ comfort.
    - *Merry Drunk* (2–3 drinks): slight camera sway, slurred runic letters in chat messages, $+20\%$ unarmed damage.
    - *Dead Drunk* (4+ drinks): drunken stumbling locomotion (procedural random impulses applied to `Character.m_moveDir`), occasional tripping ragdoll states, and morning hangover thirst.
- **Oak Barrel Vintage Aging**:
  - Aging tapped mead in dark cellar barrels: aging for 10 in-game days increases potion duration by $+25\%$; aging for 30 days (*Ancient Vintage*) yields luxury trade goods valued by Haldor and Hildir.
