# Trade, Economy, Merchant Caravans & Currency in Valheim

## 1. System Overview

Commerce in *Valheim* provides an auxiliary outlet for converting subterranean valuables into targeted progression utility, convenience consumables, and cosmetic vanity items. The vanilla economy operates through static merchant encampments (*Haldor* in the Black Forest, *Hildir* in the Meadows, and the *Bog Witch* in the Swamps) surrounded by protective wards. Players interact with these entities to liquidate excess gold and raw gemstones (*Amber*, *Amber Pearls*, *Rubies*, *Silver Necklaces*) into irreplaceable utility equipment (such as the *Megingjord* carry-weight belt, *Dvergr Circlet*, fishing rods, fireworks, eggs, and specialized cooking ingredients).

Unlike standard survival sandbox economies that incorporate dynamic pricing, localized regional supply/demand curves, barter exchanges, or player-driven trade stalls, Valheim's economic framework is static, linear, and completely supply-inelastic. Merchants possess infinite stock, fixed unit pricing, and a unidirectional inventory sink where coins and raw valuables cannot be reclaimed once spent.

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Vanilla trade is driven by a small cluster of interconnected C# classes:
- **`Trader.cs`**: The root MonoBehaviour attached to merchant prefabs. Manages ambient proximity triggers, head-tracking (`LookAt`), dialogue bark trees (`ConditionalDialog`), animation states (`Animator.SetBool("Stand")`), and the primary inventory table (`List<TradeItem> m_items`).
  - Evaluates item availability via `Trader.GetAvailableItems()` against world global keys (`ZoneSystem.instance.GetGlobalKey(item.m_requiredGlobalKey)`) or player-unique unlock keys (`Player.HaveUniqueKey(item.m_buyKey)`).
  - Handles key-item transactions via `TraderUseItem` (e.g., submitting Hildir's quest chests).
- **`StoreGui.cs`**: The singleton UI manager (`StoreGui.instance`) displaying the merchant viewport.
  - Controls item selection, coin tally verification (`CanAfford(TradeItem item)`), and transaction execution.
  - `BuySelectedItem()` verifies sufficient inventory room (`AddItem`), decrements coins (`Player.GetInventory().RemoveItem("Coins", item.m_price)`), and executes purchase effects.
  - `SellItem()` queries `GetSellableItem()`, searching player inventory exclusively for items where `ItemData.m_shared.m_value > 0`.
- **`ItemDrop.ItemData.SharedData.m_value`**: The native integer property defining the coin redemption rate of an item. In vanilla, only Coins, Amber (5), Amber Pearl (10), Ruby (20), and Silver Necklace (30) possess non-zero values.

### Technical Limitations & Observed Behaviors
1. **Blind FIFO Auto-Selling**:
   - `StoreGui.SellItem()` calls `GetSellableItem()`, which sequentially iterates the player's inventory and liquidates the first matching valuable it encounters.
   - Players have no UI interface to select which valuables or quantities to sell; clicking "Sell" empties items indiscriminately.
2. **Hardcoded Zero-Valuation on Goods**:
   - Because vanilla economy logic strictly requires `m_shared.m_value > 0`, 99% of in-game items (timber, surplus ores, monster trophies, farmed produce, refined meads) have zero trade value. Surplus resources become unliquidatable waste dumped into obliterator incinerators.
3. **Infinite Supply & Fixed Price Inelasticity**:
   - Merchant stock is infinite. Purchasing 10,000 fishing baits or 50 Megingjords does not deplete merchant reserves or trigger price inflation.
   - There is no dynamic pricing based on distance from world spawn, regional biome scarcity, or trade frequency.
4. **Static Geometric Encounters**:
   - Merchants are permanently rooted to a single procedurally placed coordinate once discovered.
   - The world generator rolls several potential spawn coordinates per merchant, but as soon as the player enters within 2,000 meters of one candidate pin, that pin solidifies permanently and all alternative candidate locations are purged. Merchants never travel, relocate, or form pack caravans between settlements.
5. **Single-Currency Hardcoding**:
   - `StoreGui.m_coinPrefab` is hardcoded to `Coins` (`ItemDrop`). There is no multi-currency framework, regional token system, or barter matrix (e.g., trading Tin Ingots for Copper).

---

## 3. Existing Mod Landscape

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| **[Better Trader](https://thunderstore.io/c/valheim/p/Menthus/Better_Trader/)** | *Menthus* | Replaces vanilla trader UI with a custom multi-tab store supporting 310+ buy/sell items, item category filtering, and Epic Loot integration. | Client/Server Harmony patch replacing `StoreGui` logic with custom UI views. |
| **[Marketplace and Server NPCs Revamped](https://thunderstore.io/c/valheim/p/KGvalheim/Marketplace_And_Server_NPCs_Revamped/)** | *KGvalheim* | Full-scale MMORPG economy suite featuring player-to-player trade stalls, custom quest-giver NPCs, banking deposits, server currenices, and territory management. | Heavy client/server framework with custom RPCs, serialized database backend, and bespoke GUI panels. |
| **[TraderOverhaul](https://thunderstore.io/c/valheim/p/ProfMags/TraderOverhaul/)** | *ProfMags* | Unified multi-merchant interface (Haldor, Hildir, Bog Witch), category filtering, coin bank integration, and boss-gated item unlocks. | UI patch modernizing `StoreGui` layout and consolidating trader tables. |
| **[Traders Extended](https://thunderstore.io/c/valheim/p/shudnal/Traders_Extended/)** | *shudnal* | Lightweight JSON-based config system extending buy/sell tables for all vanilla merchants with global key gating. | Code-only patch intercepting `Trader.GetAvailableItems` and `StoreGui.GetSellableItem`. |
| **[Traveling Haldor](https://thunderstore.io/c/valheim/p/OdinPlus/Traveling_Haldor/)** | *OdinPlus* | Spawns Haldor and his lox cart as a roving merchant encounter traversing roads and biomes. | AI prefab controller manipulating creature waypoints and temporary camp spawning. |
| **[Player Traders](https://thunderstore.io/c/valheim/p/yaroaku/Player_Traders/)** | *yaroaku* | Hammer-buildable vending stalls allowing players to set custom buy/sell orders and exchange goods asynchronously. | Custom piece prefab with networked ZDO storage and transactional buy/sell hooks. |

---

## 4. Design Potentials & Technical White Space

### Addressed Potentials (Covered by Existing Mods)
- **Arbitrary Custom Item Buy/Sell Lists**: Implemented by *Traders Extended* and *Better Trader*, allowing admins to assign coin values and buy costs to vanilla and modded prefabs via JSON/YAML configs.
- **Player-to-Player Market Stalls & Banking**: Solved by *KGvalheim* and *Player Traders*, enabling dedicated multiplayer server auction houses, coin banks, and vending stalls.
- **Unified Multi-Trader UI & Categorization**: Solved by *ProfMags/TraderOverhaul*, providing clean tabbed navigation over vanilla's unorganized vertical scroll view.

### Open Technical White Space (Unaddressed)

1. **Dynamic Regional Price Elasticity & Biome Scarcity Curves**:
   - *Current State*: Every trader in every biome charges the exact same coin price for every item regardless of location.
   - *White Space*: A purely mathematical pricing layer that scales item buy/sell valuations based on geographical coordinates, altitude, and local biome tags. For instance:
     $$\text{Price}(item, \vec{x}) = \text{BasePrice} \times \left(1.0 + k_{\text{distance}} \frac{\|\vec{x}\|}{10000} + M_{\text{biome}}\right)$$
     Wood and stone sell for premium prices in the Deep North or Ashlands; Black Metal and Eitr sell at extreme premiums when brought back to Meadows/Black Forest traders.
   - *Implementation*: Code-only patch wrapping `StoreGui.BuySelectedItem` and `StoreGui.SellItem` calculation steps, injecting localized multipliers without modifying underlying prefab data.

2. **Autonomous Merchant Caravans & Road-Bound Pack Trains**:
   - *Current State*: Traveling trader mods spawn temporary stationary camps or rudimentary roaming creatures that ignore constructed roads or player infrastructure.
   - *White Space*: Integration with `VikingAI`'s `NavGraphManager` and piece discovery:
     - Merchants travel between designated player settlement waypoints (e.g., active Ward radii or Cartography Tables) along stone/dirt paths.
     - Pack mules or lox carts dynamically path along road gradients using tactical flowfields, defended by hired guard mercenaries (`VikingAI` companion profiles).
     - Bandits and hostile factions (`VikingFactions`) target caravan cargo, creating emergent open-world escort and ambush events.

3. **Multi-Asset Barter & Non-Monetary Trade Matrices**:
   - *Current State*: All trading mods strictly enforce single-currency (Coins or custom token items) liquidation.
   - *White Space*: A declarative barter engine allowing trades specified as item-for-item transformations:
     $$\text{Recipe}: 20 \times \text{Bronze} + 5 \times \text{DeerHide} \longrightarrow 1 \times \text{Finebow}$$
     Enables immersive wilderness peddlers, wanderers, and mountain hermits who reject coin currency entirely in favor of food, pelts, or alchemical reagents.

4. **Trader Stock Finite Replenishment & Supply Depletion**:
   - *Current State*: Trader inventories never run out. Players can buy infinite supplies instantly as long as coin tallies suffice.
   - *White Space*: Persistent finite stock per merchant instance tracked in `m_customData` or ZDO:
     - Merchants restock inventory over time ($\Delta t$ world days).
     - High-demand items (e.g., Megingjord, Thunder Stones) have finite seasonal quotas ($Q = 1$).
     - Buying out a merchant's stock induces temporary stock-out delays, incentivizing exploration of alternative merchant outposts.
