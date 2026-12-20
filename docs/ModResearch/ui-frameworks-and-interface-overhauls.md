# Research Dossier: UI Frameworks & Interface Overhauls

## 1. System Overview
The user interface in *Valheim* serves as the primary visual conduit for survival gameplay, inventory logistics, crafting, navigation, and combat telemetry. Unlike modern titles that rely on extensive multi-window menus, Valheim's interface design is strictly minimalist, contextual, and diegetic, utilizing a low-resolution Nordic aesthetic with rough stone, wood-carved borders, and rune-inspired typography (`Norsebold`). 

A significant portion of the *Valheim* modding ecosystem focuses on the user interface, ranging from non-invasive quality-of-life additions (quick stacking, crafting search filters, numerical status effect countdowns) to comprehensive game-loop expansions (RPG character sheets, party unit frames, equipment paperdolls, and full recipe encyclopedias). Understanding how vanilla Valheim constructs its UI, how third-party mods modify it, and where architectural conflicts occur is critical when deciding whether to integrate with existing UI mods or implement modular interface extensions.

> **Domain Boundary**: This dossier covers runtime interface rendering (`UnityEngine.UI` / TextMeshPro), GUI manager singletons (`Hud`, `InventoryGui`, `Minimap`, `EnemyHud`, `StoreGui`), tooltip pipelines, inventory grid manipulation, third-party mod collision surfaces, and UI extension patterns. For backend inventory data persistence and item damage calculations, see [**Equipment Reforging & Smithing**](../ModResearch/equipment-reforging-and-smithing.md) and [**Logistics, Portals & Material Transport**](../ModResearch/logistics-portals-and-material-transport.md).

---

## 2. Vanilla Implementation & Limitations

### Architectural Structure
Vanilla *Valheim*'s user interface is built upon Unity's standard `UnityEngine.UI` (uGUI) system, with recent updates partially adopting TextMeshPro (`TMPro.TMP_Text`) for dynamic text rendering. The interface operates through distinct singleton managers attached to persistent canvas hierarchies:

1. **`Hud.cs` (In-Game Heads-Up Display)**:
   - Manages non-interactive combat and survival HUD elements in `ScreenSpaceOverlay`.
   - **Telemetry Components**: Crosshair (`m_crosshair`), sneak stealth meter, action hotbar slots $1\text{--}8$ (`m_rootObject.transform.Find("HotKeyBar")`), health/stamina/eitr bars, food duration timers (`m_foodBars`), status effect tray (`m_statusEffects`), and maritime sailing controls (`m_shipHudRoot`).
   - **Building Overlay**: Governs `BuildUi`, piece category tabs (`m_pieceCategoryTabs`), material requirement costs (`m_requirementItems`), and piece hover tooltips (`m_hoveredPieceAuthorWindow`).
   - **Update Loop**: Driven by `Hud.Update()`, which queries `Player.m_localPlayer` every frame to sync bar fill amounts (`Image.fillAmount`) and toggle visibility flags.

2. **`InventoryGui.cs` (Interactive Menu & Crafting Controller)**:
   - Governs all full-screen player interactions triggered by the `Tab` key or chest/station interaction.
   - **Layout Hierarchy**:
     - `m_player`: The local player's $8 \times 4$ inventory grid (`InventoryGrid`).
     - `m_container`: The active chest, cart, or ship container grid (`InventoryGrid`), dynamically sized based on container capacity.
     - `m_crafting`: Crafting/upgrading panel containing the recipe list (`m_recipeListRoot`), requirements list (`m_recipeRequirementList`), and craft button (`m_craftButton`).
     - `m_info`: Selected item display panel, item stat text (`m_itemDetails`), and repair button (`m_repairButton`).
     - `m_dragItem`: The floating UI icon used for drag-and-drop slot exchanges across grids.
   - **Input Management**: Inherits modal focus via `TakeInput()`, suppressing player movement (`Player.SetControls`) and releasing cursor lock (`Cursor.lockState = CursorLockMode.None`).

3. **`InventoryGrid.cs` (Slot Tile Engine)**:
   - Renders a 1D item array into a fixed 2D grid (`m_width`, `m_height`) using instantiated `UIInputHandler` element prefabs (`m_elementPrefab`).
   - Handles mouse hover states, left-click drags, and right-click consumption/equipping.
   - Hardcoded grid dimensions ($8$ columns for player inventory) calculate screen coordinates mathematically:
     $$\text{Pos}_x = x \times m\_elementSpace,\quad \text{Pos}_y = -y \times m\_elementSpace$$

4. **`Tooltip` & `ItemDrop.ItemData.GetTooltip`**:
   - Tooltips are generated as monolithic formatted strings via `ItemDrop.ItemData.GetTooltip(item, crafting, qualityLevel)`.
   - Vanilla Valheim evaluates damage values, armor, durability, set bonuses, and food properties in a single monolithic StringBuilder, returning a localized string displayed on `UITooltip.m_tooltip`.

5. **`EnemyHud.cs` (World-Space Floating Overlays)**:
   - Tracks world-space entities (`Character`) and projects nameplates, health bars, star icons, and alert awareness symbols into screen-space coordinates using `Camera.main.WorldToScreenPoint`.

---

### Technical Limitations & Observed Behaviors

1. **Monolithic String Tooltip Pipeline**:
   - `ItemDrop.ItemData.GetTooltip` returns a single concatenated `string` rather than structured data objects. Mods attempting to add or modify item stats must either append text to the end via Harmony `Postfix`, or perform fragile regex string substitutions on the returned string. If a mod replaces the method entirely via `Prefix(runOriginal = false)`, all downstream mods appending text are silently broken.
2. **Rigid Coordinate Math in `InventoryGrid`**:
   - `InventoryGrid` does not use Unity `GridLayoutGroup` or dynamic flex layouts; it computes fixed local position vectors based on rigid column/row indices. Inserting extra slots (e.g. dedicated equipment paperdolls or quickslot rows) breaks coordinate indexing unless the underlying grid logic is intercepted via transpilers.
3. **Hardcoded Screen Space & Transform Anchoring**:
   - Most vanilla UI panels use hardcoded absolute pixel anchors (`anchoredPosition = new Vector2(...)`). When third-party mods inject new buttons, labels, or panels using static pixel offsets, any mod that shifts the base panel (such as inventory resizing or widescreen adjustments) leaves injected elements floating or overlapping existing buttons.
4. **Lack of Native Event Bus for UI Extensions**:
   - Vanilla Valheim provides no event contracts or registry hooks for third-party UI integration. There is no native hook to register a new tab in `InventoryGui`, add a custom compendium category in `TextsDialog`, or append an overlay to `Hud`. Everything must be achieved via runtime Harmony injection into `Awake`, `Show`, or `Update`.
5. **Draw Call Overhead & Canvas Dirtying**:
   - In vanilla Valheim, frequent UI updates (such as stamina regeneration ticking every frame in `Hud.Update`) dirty the primary canvas root, forcing Unity to regenerate vertex buffers for the entire HUD hierarchy. Adding unoptimized third-party canvas elements under the root canvas exacerbates micro-stuttering.

---

## 3. Existing Mod Landscape

The Valheim UI mod ecosystem is divided into five core architectural tiers:

| Mod | Author & Link | Core Mechanism | Architecture & Scope |
| :--- | :--- | :--- | :--- |
| [**BetterUI Reforged**](https://thunderstore.io/c/valheim/p/TheDefside/BetterUI_Reforged/) | *TheDefside* | Comprehensive HUD & Tooltip Overhaul | Replaces vanilla health/stamina bars with numeric displays, adds item durability colors, custom XP progress bars, and custom crosshair detection meters. Code-only Harmony patches + Custom uGUI prefabs. |
| [**EquipmentAndQuickSlots**](https://thunderstore.io/c/valheim/p/RandyKnapp/EquipmentAndQuickSlots/) | *RandyKnapp* | Dedicated Paperdoll & Quickslot Grid | Re-architects `InventoryGui` by shifting the player inventory grid and injecting separate equipment slots and quickslots. Uses custom asset bundle prefabs + deep CIL transpilers on `InventoryGui` and `Inventory`. |
| [**ExtraSlots**](https://thunderstore.io/c/valheim/p/shudnal/ExtraSlots/) | *shudnal* | Non-Invasive Equipment & Quickbars | Modern alternative to EAQS. Dynamically injects extra equipment slots and hotkey bars without moving the vanilla inventory grid or mutating base grid coordinates. Surgical code patches + dynamic slot rendering. |
| [**Quick Stack Store Sort Trash Restock**](https://thunderstore.io/c/valheim/p/Goldenrevolver/Quick_Stack_Store_Sort_Trash_Restock/) | *Goldenrevolver* | Container & Inventory Action Buttons | Injects "Quick Stack", "Restock", "Sort", and "Trash" buttons directly into `InventoryGui` by cloning vanilla buttons. High-compatibility surgical DOM injection with configurable button coordinates. |
| [**MyLittleUI**](https://thunderstore.io/c/valheim/p/shudnal/MyLittleUI/) | *shudnal* | Modular QoL UI Enhancements | Adds search filters and sorting to crafting lists and chests, multi-craft buttons, tooltip font scaling, customizable status effect grids, and clock overlays. Modular surgical Harmony patches. |
| [**VNEI (Valheim Network Entity Information)**](https://thunderstore.io/c/valheim/p/MSchmoecker/VNEI/) | *MSchmoecker* | In-Game Recipe & Item Browser | Independent full-screen encyclopedia window allowing players to search items, recipes, drop tables, and creature stats. Custom uGUI Canvas loaded via AssetBundle with an independent window controller. |
| [**EpicLoot**](https://thunderstore.io/c/valheim/p/RandyKnapp/EpicLoot/) | *RandyKnapp* | RPG Loot, Crafting & Tooltip System | Injects rarity border sprites onto inventory tiles, adds custom Enchant/Augment tabs to crafting stations, and overrides item tooltips with a rich multi-column TextMeshPro layout. AssetBundle UI + deep Harmony overrides. |
| [**Jewelcrafting**](https://thunderstore.io/c/valheim/p/Smoothbrain/Jewelcrafting/) | *Smoothbrain* | Gem Cutting & Socketing Interface | Injects custom gem socketing stations, socket overlay icons on item slots, and custom crystal interaction menus. Custom AssetBundle prefabs + Harmony hooks. |
| [**HUDCompass**](https://thunderstore.io/c/valheim/p/Neobotics/HUDCompass/) | *Neobotics* | Top-Screen Navigation Compass | Renders a Skyrim-style horizontal compass bar displaying cardinal directions, nearby pins, and ping locations. Independent canvas element hooked to `Hud.Update`. |
| [**SeneaL UI & SeneaL API**](https://thunderstore.io/c/valheim/p/seneaL/SeneaL_UI/) | *seneaL* | Total-Conversion Procedural UI & Public API Bridge | Complete replacement of all vanilla UI windows (HUD, inventory, build, crafting, map, settings). Ships `SeneaL-API.dll` featuring dynamic slot registries, dialog bridges, and automated runtime hijacking of `AzuEPI` stubs across loaded assemblies. |
| [**JatifyUI**](https://thunderstore.io/c/valheim/p/Jatify/JatifyUI/) | *Jatify* | Dark-Glass Norse Total Overhaul & Virtual Inventory | Replaces game menus with dark glass, Celtic knots, and Norse typography. Features built-in WoW-style Campfire character selection, auto-smelting cards, and a secondary virtual $4 \times 4$ slot inventory serialized as Base64 in `Player.m_customData`. |
| [**Jötunn (GUIManager)**](https://thunderstore.io/c/valheim/p/ValheimModding/Jotunn/) | *ValheimModding* | Modding UI Abstraction & Styling Library | Provides a centralized UI helper library (`GUIManager`) for creating native-styled buttons, wood panels, text, pixel-perfect scaling, and custom asset registration. |

---

### 3.1 Comparative Analysis: SeneaL UI vs. JatifyUI

Both **SeneaL UI** and **JatifyUI** represent total-conversion interface overhauls, but they adopt fundamentally divergent architectural philosophies regarding third-party mod integration:

#### A. SeneaL UI & SeneaL API (The Framework & Provider Paradigm)
- **Decoupled Architecture**: Separated into `SeneaL-API.dll` (lightweight public contract) and `SeneaL-UI.dll` (4.9 MB monolithic renderer containing over 460 methods and 70 patch classes).
- **Public API Contract (`SeneaL.API.Api`)**: Exposes an explicit feature bus (`Contract = 2`) covering `"notices"`, `"dialogs"`, `"hud"`, `"slots"`, `"azuepi"`, `"hud.gauges"`, and `"theme"`.
- **Provider-Based Dynamic Slots (`SeneaL.API.CustomSlots`)**: Implements an open registry where downstream mods register `SlotDef` instances (`Add`, `Remove`, `Get`, `Set`) with priority scoring. If no UI provider is present, slots fall back to a headless internal store.
- **Runtime Stub Siphoning (`StubBridge`)**: `SeneaL.API` includes an aggressive runtime reflection engine that inspects all assemblies in `AppDomain`. When it detects embedded stubs for `AzuExtendedPlayerInventory` (`AzuEPI.API.AddSlot`), it dynamically Harmony-patches the third-party mod's own stub methods to redirect them into `SeneaL.API.CustomSlots`. This allows mods built for AzuEPI to work inside SeneaL UI without recompilation.
- **Integration Evaluation**:
  - *Pros*: Highest degree of third-party extensibility among total overhauls; prevents foreign mods from opening ugly vanilla windows by routing them into SeneaL's dialog and notice pipeline.
  - *Cons*: Severe ecosystem monopolization. Compiling against `SeneaL.API` locks a mod into SeneaL's paradigm. If a user uninstalls SeneaL UI, the mod's UI calls become inert. Additionally, SeneaL's massive Harmony footprint (patching hundreds of core game methods) makes it vulnerable to breaking during major Valheim engine updates.

#### B. JatifyUI (The Integrated Celtic Monolith)
- **Monolithic In-Place Suite**: All visual themes, Campfire character select screens, custom fonts, Deeds/achievements, smelter automation cards, and inventory logic are compiled into a single 1.46 MB assembly (`JatifyUI.dll`).
- **Zero Public API Surface**: Almost all types, methods, and controllers in JatifyUI are marked `internal` (`internal static class ModSlots`, `internal static class Smelters`, `internal static class ChestPanel`). Downstream mods cannot link against a public interface or call programmatic registration methods.
- **Virtual Inventory Serialization (`Jatify.UI.ModSlots`)**:
  - Does not mutate vanilla `Inventory` grid indices. Instead, it instantiates an independent virtual `Inventory("JatifySlots", null, 4, 4)`.
  - Persists items by serializing the virtual inventory to a `ZPackage` and writing it to `Player.m_customData["jatify.store"]` as a Base64 string.
  - **Death Handling**: Intercepts `Player.OnDeath` (`BeforeDeath`) to inject virtual slot items into the player's main inventory (tagging them with `m_customData["jatify.slot"]`) so they transfer into the vanilla tombstone. Upon respawning (`Restore`), items are retrieved from the grave inventory back into the virtual grid.
  - **Soft Compatibility**: Employs hardcoded reflection checks for `AzuExtendedPlayerInventory` (`Azu.Drives`) and `EpicLoot`. If AzuEPI is present, Jatify completely disables its own slot handling.
- **Integration Evaluation**:
  - *Pros*: Completely isolated persistence that avoids corrupting vanilla save files; highly unified aesthetic without external asset dependencies.
  - *Cons*: Impossible for third-party mods to cleanly extend. Adding custom elements or slots to JatifyUI requires brittle reflection or invasive Harmony patching of Jatify's internal types. Feature creep (bundling auto-smelting, coin weight changes, and ore scouts) increases conflict frequency with non-UI gameplay mods.

---

## 4. UI Extension Patterns: Integration vs. Standalone

When a mod requires custom UI elements (buttons, progress bars, stat displays, or new dialogs), developers face a choice: **integrate with existing third-party UI mods**, or **implement an independent UI module**.

### 4.1 The Fragility of Direct 3rd-Party UI Integration
Integrating directly with third-party UI mods (e.g. hooking specifically into `EquipmentAndQuickSlots`, `BetterUI`, or `MyLittleUI`) introduces severe architectural hazards:
- **No Stable Public APIs**: Over 90% of Valheim UI mods do not ship public API packages or stable DLL contracts. Their UI components are private classes subject to renaming or removal across updates.
- **Ecosystem Fragmentation**: If your mod relies on `EquipmentAndQuickSlots` to display custom equipment stats, players using `ExtraSlots` or vanilla inventory cannot use your mod without errors.
- **Harmony Patch Collision**: Patching a third-party mod's patch methods (e.g., patching `EquipmentAndQuickSlots.InventoryGui_DoCrafting_UpgradeInSlot`) results in non-deterministic execution orders across different mod loaders and load priorities.
- **Brittle Layout Scrapes**: Searching for third-party GameObject names via `GameObject.Find("QuickSlotsRoot")` fails silently if the author refactors their prefab hierarchy.

### 4.2 Integration Feasibility Matrix

| UI Use Case | Feasibility of 3rd-Party Integration | Recommended Architectural Pattern |
| :--- | :--- | :--- |
| **Adding New Buttons to Inventory / Chests** | **High** (via vanilla DOM injection) | **Do Not Integrate with Specific Mods**: Clone vanilla buttons (`InventoryGui.m_repairButton`), attach to vanilla containers (`m_player` or `m_container`), and use dynamic anchoring or configurable offset vectors. |
| **Adding New Tooltip Information** | **Medium** (High risk of overwrite) | **Append to Vanilla Tooltip**: Use a late-priority (`Priority.Last`) `ItemDrop.ItemData.GetTooltip` Postfix, or integrate with an open extensible tooltip framework (like `VikingLib.TooltipEngine`). |
| **Adding Extra Slots (Gear / Hotbars)** | **Low** (Extremely fragile) | **Do Not Re-implement or Hard-Link**: Let dedicated slot mods handle inventory layouts. Read items via abstract interfaces or query `Humanoid.GetEquipment` rather than assuming fixed slot coordinates. |
| **New Full Windows / Dialogs (Compendiums, Skill Trees)** | **High** (Self-Contained Canvas) | **Implement Standalone UI**: Create an isolated `Canvas` using Jötunn `GUIManager` or pure uGUI, hook into `ZInput` for key toggles, and pause gameplay via `TakeInput()`. |

---

## 5. Architectural White Space & Best Practices

### Best-Practice UI Implementation Rules

1. **Surgical DOM Cloning (Vanilla Match)**:
   - To add buttons or indicators that match Valheim's aesthetic without bundling heavy assets, clone existing vanilla elements during `InventoryGui.Awake` or `Hud.Awake`:
     ```csharp
     GameObject newBtn = UnityEngine.Object.Instantiate(InventoryGui.instance.m_repairButton.gameObject, parentTransform);
     newBtn.name = "CustomMod_ActionButton";
     Button btnComponent = newBtn.GetComponent<Button>();
     btnComponent.onClick.RemoveAllListeners();
     btnComponent.onClick.AddListener(OnButtonClicked);
     ```
   - Cloned elements automatically inherit the vanilla font (`Norsebold`), 9-slice wood/stone button frames, hover highlights, and audio feedback (`AudioMan.instance.CreateItemSound`).

2. **Parenting to Logical Vanilla RectTransforms**:
   - Always parent injected UI elements to the specific functional panel they belong to (e.g., `InventoryGui.instance.m_player`, `m_container`, or `m_crafting`), never to the root canvas `InventoryGui.instance.transform`. When layout overhaul mods (like `ExtraSlots` or `ValheimPlus`) reposition or scale the inventory, your element moves relative to its parent container rather than clipping or floating.

3. **Defensive Layout Spacing (Unity `LayoutGroup` Integration)**:
   - When injecting buttons alongside existing button rows (such as container "Take All" or "Stack All"), wrap injected buttons in a `HorizontalLayoutGroup` or `UIAnchor` rather than assigning fixed pixel positions (`anchoredPosition = new Vector2(120, -50)`). This prevents overlapping when mods like `QuickStackStore` also inject buttons.

4. **Independent Window Canvas Isolation**:
   - For complex, multi-page dialogs (custom crafting trees, NPC trade menus, skill sheets):
     - Instantiate a dedicated `Canvas` with its own `CanvasScaler` (`ScaleWithScreenSize`, $1920 \times 1080$, match width/height $0.5$).
     - Add a `GraphicRaycaster` to handle mouse events independently.
     - Never attach heavy custom UI trees directly under `Hud.instance.m_rootObject`, as animating or updating complex hierarchies forces Unity to rebuild the entire game HUD vertex buffer.

5. **Extensible Open Tooltip Contracts**:
   - Instead of scraping or regex-replacing vanilla tooltip strings, downstream libraries should expose structured line/section providers (e.g., VikingLib's `TooltipEngine.RegisterLineProvider(provider, priority)`), allowing multiple mods to contribute lines without clobbering one another.