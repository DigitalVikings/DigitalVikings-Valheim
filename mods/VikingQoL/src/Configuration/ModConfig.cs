using BepInEx.Configuration;
using UnityEngine;
using VikingQoL.API;

namespace VikingQoL.Configuration
{
    public enum SortCriteriaMode
    {
        Name = 0,
        Type = 1,
        Weight = 2,
        StackSize = 3
    }

    public static class ModConfig
    {
        private static readonly char[] ForbiddenBepInExChars = { '=', '\n', '\t', '\\', '"', '\'', '[', ']' };

        // [01 - General]
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> DiagnosticLogging { get; private set; } = null!;

        // [02 - Craft and Build]
        public static ConfigEntry<QoLFeatureMode> CraftMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> BuildMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> RefuelMode { get; private set; } = null!;
        public static ConfigEntry<float> CraftContainerRange { get; private set; } = null!;
        public static ConfigEntry<bool> ShowContainerResourceTotals { get; private set; } = null!;
        public static ConfigEntry<bool> ExcludeVehicles { get; private set; } = null!;
        public static ConfigEntry<bool> ExcludeFeedingTroughs { get; private set; } = null!;
        public static ConfigEntry<bool> LeaveOneInChestForCraft { get; private set; } = null!;
        public static ConfigEntry<string> ChestIgnoreTags { get; private set; } = null!;

        // [03 - Quick Stack and Restock]
        public static ConfigEntry<QoLFeatureMode> QuickStackMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> RestockMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> VehicleUnloadMode { get; private set; } = null!;
        public static ConfigEntry<float> QuickStackRange { get; private set; } = null!;
        public static ConfigEntry<float> VehicleUnloadRange { get; private set; } = null!;
        public static ConfigEntry<bool> ProtectHotbar { get; private set; } = null!;
        public static ConfigEntry<bool> LeaveOneInChestOnRestock { get; private set; } = null!;
        public static ConfigEntry<bool> ShowInventoryButtons { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> QuickStackHotkey { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> RestockHotkey { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> UnloadVehicleHotkey { get; private set; } = null!;

        // [04 - Inventory Hygiene]
        public static ConfigEntry<QoLFeatureMode> ItemFavoritingMode { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> FavoriteSlotShortcut { get; private set; } = null!;
        public static ConfigEntry<Color> FavoriteBorderColor { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> InventorySortingMode { get; private set; } = null!;
        public static ConfigEntry<bool> ShowSortButtons { get; private set; } = null!;
        public static ConfigEntry<SortCriteriaMode> SortCriteria { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> SortHotkey { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> AutoEquipShieldMode { get; private set; } = null!;

        // [05 - Chest Visibility]
        public static ConfigEntry<QoLFeatureMode> ChestHoverPreviewMode { get; private set; } = null!;
        public static ConfigEntry<int> HoverTopItemsCount { get; private set; } = null!;
        public static ConfigEntry<bool> EnableChestRename { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> ChestSearchHighlightMode { get; private set; } = null!;
        public static ConfigEntry<float> SearchHighlightRange { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> SearchHighlightShortcut { get; private set; } = null!;
        public static ConfigEntry<float> SearchHighlightDuration { get; private set; } = null!;

        // [06 - Crafting UX]
        public static ConfigEntry<QoLFeatureMode> RecipeSearchMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> CraftableFilterMode { get; private set; } = null!;
        public static ConfigEntry<bool> CraftableOnlyToggleDefault { get; private set; } = null!;
        public static ConfigEntry<bool> CraftableFirstSort { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> AutoRepairGearMode { get; private set; } = null!;
        public static ConfigEntry<bool> AutoRepairShowMessage { get; private set; } = null!;

        // [07 - Repair and Stations]
        public static ConfigEntry<QoLFeatureMode> RadiusBuildingRepairMode { get; private set; } = null!;
        public static ConfigEntry<float> RadiusBuildingRepairRange { get; private set; } = null!;
        public static ConfigEntry<bool> RadiusRepairRequireModifier { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> RadiusRepairShortcut { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> StationQuickFillMode { get; private set; } = null!;
        public static ConfigEntry<float> StationQuickFillRange { get; private set; } = null!;
        public static ConfigEntry<float> StationRapidHoldInterval { get; private set; } = null!;
        public static ConfigEntry<bool> StationChestFillRequireModifier { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> StationChestFillShortcut { get; private set; } = null!;

        // [08 - Production Timers]
        public static ConfigEntry<QoLFeatureMode> ProductionHoverTimersMode { get; private set; } = null!;
        public static ConfigEntry<bool> ShowExactTimeRemaining { get; private set; } = null!;

        // [09 - Farming]
        public static ConfigEntry<QoLFeatureMode> GridFarmingMode { get; private set; } = null!;
        public static ConfigEntry<bool> GridFarmingRequireModifier { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> GridFarmingShortcut { get; private set; } = null!;
        public static ConfigEntry<int> GridColumns { get; private set; } = null!;
        public static ConfigEntry<int> GridRows { get; private set; } = null!;
        public static ConfigEntry<float> GridSpacingMultiplier { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> RadiusHarvestMode { get; private set; } = null!;
        public static ConfigEntry<bool> RadiusHarvestRequireModifier { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> RadiusHarvestShortcut { get; private set; } = null!;
        public static ConfigEntry<float> HarvestRadius { get; private set; } = null!;

        // [10 - World Polish]
        public static ConfigEntry<QoLFeatureMode> FloatingWaterDropsMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> InstantMonsterLootMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> AutoDoorsMode { get; private set; } = null!;
        public static ConfigEntry<bool> AutoDoorOpenEnabled { get; private set; } = null!;
        public static ConfigEntry<float> AutoDoorOpenDistance { get; private set; } = null!;
        public static ConfigEntry<bool> AutoDoorCloseEnabled { get; private set; } = null!;
        public static ConfigEntry<float> AutoDoorCloseDelay { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> DeconstructVehiclesMode { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> NoSlipMode { get; private set; } = null!;
        public static ConfigEntry<bool> NoSlipStructures { get; private set; } = null!;
        public static ConfigEntry<float> NoSlipStructureAngle { get; private set; } = null!;
        public static ConfigEntry<bool> NoSlipNaturalSlopes { get; private set; } = null!;
        public static ConfigEntry<float> NoSlipTerrainAngle { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> InfiniteLightFuelMode { get; private set; } = null!;
        public static ConfigEntry<bool> InfiniteLightSources { get; private set; } = null!;
        public static ConfigEntry<bool> InfiniteCookingFires { get; private set; } = null!;

        // [11 - HUD and Map]
        public static ConfigEntry<QoLFeatureMode> HudTelemetryMode { get; private set; } = null!;
        public static ConfigEntry<bool> ShowClockTelemetry { get; private set; } = null!;
        public static ConfigEntry<bool> ShowInventoryTelemetry { get; private set; } = null!;
        public static ConfigEntry<QoLFeatureMode> MapAndCartographyMode { get; private set; } = null!;
        public static ConfigEntry<bool> CartographyAutoReadAndWrite { get; private set; } = null!;
        public static ConfigEntry<KeyboardShortcut> QuickPinHotkey { get; private set; } = null!;
        public static ConfigEntry<bool> AutoPinOnInteract { get; private set; } = null!;
        public static ConfigEntry<float> PinDeduplicationRadius { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            // [01 - General]
            ModEnabled = Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of VikingQoL.",
                order: 100,
                isAdminOnly: true
            );

            DiagnosticLogging = Bind(
                config,
                "01 - General",
                "Diagnostic Logging",
                false,
                "Enable verbose diagnostic logging for container sync, transactions, and feature gating.",
                order: 50,
                isAdminOnly: false
            );

            // [02 - Craft and Build]
            CraftMode = Bind(
                config,
                "02 - Craft and Build",
                "Craft Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for crafting and upgrading from nearby containers (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            BuildMode = Bind(
                config,
                "02 - Craft and Build",
                "Build Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for hammer building from nearby containers (Delegated, AlwaysOn, or Disabled).",
                order: 95,
                isAdminOnly: true
            );

            RefuelMode = Bind(
                config,
                "02 - Craft and Build",
                "Refuel Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for refueling fires, torches, sconces, and braziers from nearby containers when pressing Use without fuel in your inventory (Delegated, AlwaysOn, or Disabled).",
                order: 90,
                isAdminOnly: true
            );

            CraftContainerRange = Bind(
                config,
                "02 - Craft and Build",
                "Container Range",
                15f,
                "Maximum container search radius in meters (m) when Craft or Build mode is AlwaysOn.",
                order: 70,
                acceptableValues: new AcceptableValueRange<float>(2f, 100f),
                isAdminOnly: true
            );

            ShowContainerResourceTotals = Bind(
                config,
                "02 - Craft and Build",
                "Show Container Resource Totals",
                true,
                "Display combined player and nearby container item counts in crafting and building requirements.",
                order: 60,
                isAdminOnly: false
            );

            ExcludeVehicles = Bind(
                config,
                "02 - Craft and Build",
                "Exclude Vehicles",
                false,
                "If true, ship and cart containers are excluded from Craft, Build, Quick Stack, and Restock.",
                order: 50,
                isAdminOnly: true
            );

            ExcludeFeedingTroughs = Bind(
                config,
                "02 - Craft and Build",
                "Exclude Feeding Troughs",
                true,
                "If true, VikingHusbandry feeding troughs are automatically excluded from Craft, Build, Quick Stack, Restock, Vehicle Unload, and Station Quick Fill.",
                order: 48,
                isAdminOnly: true
            );

            LeaveOneInChestForCraft = Bind(
                config,
                "02 - Craft and Build",
                "Leave One In Chest",
                false,
                "If true, Craft and Build reserve at least 1 item of each matching stack in every chest to preserve placeholder slots.",
                order: 45,
                isAdminOnly: true
            );

            ChestIgnoreTags = Bind(
                config,
                "02 - Craft and Build",
                "Chest Ignore Tags",
                "[Ignore],[Locked]",
                "Comma-separated case-insensitive tags in a chest label or adjacent sign (within 2.5 m) that exclude the chest from Craft, Build, Quick Stack, Restock, and Vehicle Unload.",
                order: 40,
                isAdminOnly: true
            );

            // [03 - Quick Stack and Restock]
            QuickStackMode = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Quick Stack Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for Quick Stack into nearby matching containers (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            RestockMode = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Restock Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for Restock from nearby containers into partial player stacks (Delegated, AlwaysOn, or Disabled).",
                order: 95,
                isAdminOnly: true
            );

            VehicleUnloadMode = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Vehicle Unload Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for one-click unloading of docked ship and cart containers into nearby chests (Delegated, AlwaysOn, or Disabled).",
                order: 90,
                isAdminOnly: true
            );

            QuickStackRange = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Container Range",
                15f,
                "Maximum container search radius in meters (m) when Quick Stack or Restock mode is AlwaysOn.",
                order: 70,
                acceptableValues: new AcceptableValueRange<float>(2f, 100f),
                isAdminOnly: true
            );

            VehicleUnloadRange = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Vehicle Unload Range",
                15f,
                "Maximum destination chest search radius in meters (m) when Vehicle Unload mode is AlwaysOn.",
                order: 65,
                acceptableValues: new AcceptableValueRange<float>(2f, 100f),
                isAdminOnly: true
            );

            ProtectHotbar = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Protect Hotbar",
                true,
                "If true, items in the top hotbar row (slots 1-8) are never moved by Quick Stack or Player Sort.",
                order: 60,
                isAdminOnly: false
            );

            LeaveOneInChestOnRestock = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Leave One In Chest On Restock",
                false,
                "If true, Restock always leaves at least 1 item remaining in each chest stack to preserve sorting.",
                order: 55,
                isAdminOnly: false
            );

            ShowInventoryButtons = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Show Inventory Buttons",
                true,
                "Show Quick Stack, Restock, and Vehicle Unload buttons in the inventory UI when active.",
                order: 50,
                isAdminOnly: false
            );

            QuickStackHotkey = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Quick Stack Hotkey",
                KeyboardShortcut.Empty,
                "Optional keyboard shortcut to trigger Quick Stack while playing.",
                order: 40,
                isAdminOnly: false
            );

            RestockHotkey = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Restock Hotkey",
                KeyboardShortcut.Empty,
                "Optional keyboard shortcut to trigger Restock while playing.",
                order: 35,
                isAdminOnly: false
            );

            UnloadVehicleHotkey = Bind(
                config,
                "03 - Quick Stack and Restock",
                "Unload Vehicle Hotkey",
                KeyboardShortcut.Empty,
                "Optional keyboard shortcut to unload the open, hovered, or nearest cart/ship container into nearby storage chests.",
                order: 30,
                isAdminOnly: false
            );

            // [04 - Inventory Hygiene]
            ItemFavoritingMode = Bind(
                config,
                "04 - Inventory Hygiene",
                "Item Favoriting Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for slot favoriting in the player inventory grid (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            FavoriteSlotShortcut = Bind(
                config,
                "04 - Inventory Hygiene",
                "Favorite Slot Shortcut",
                new KeyboardShortcut(KeyCode.LeftAlt),
                "Shortcut held while left-clicking a player inventory slot to toggle Favorite protection.",
                order: 90,
                isAdminOnly: false
            );

            FavoriteBorderColor = Bind(
                config,
                "04 - Inventory Hygiene",
                "Favorite Indicator Color",
                new Color(1f, 0.84f, 0.25f, 0.95f),
                "RGBA color used for the favorite slot frame and star indicator in the player inventory.",
                order: 80,
                isAdminOnly: false
            );

            InventorySortingMode = Bind(
                config,
                "04 - Inventory Hygiene",
                "Inventory Sorting Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for player and container inventory sorting (Delegated, AlwaysOn, or Disabled).",
                order: 70,
                isAdminOnly: true
            );

            ShowSortButtons = Bind(
                config,
                "04 - Inventory Hygiene",
                "Show Sort Buttons",
                true,
                "Show Sort buttons on the player and container inventory panels when sorting is active.",
                order: 60,
                isAdminOnly: false
            );

            SortCriteria = Bind(
                config,
                "04 - Inventory Hygiene",
                "Sort Criteria",
                SortCriteriaMode.Type,
                "Primary sort criterion used when sorting player or chest inventories (Name, Type, Weight, or StackSize).",
                order: 50,
                isAdminOnly: false
            );

            SortHotkey = Bind(
                config,
                "04 - Inventory Hygiene",
                "Sort Hotkey",
                KeyboardShortcut.Empty,
                "Optional keyboard shortcut to sort the open chest (or player inventory if no chest is open).",
                order: 40,
                isAdminOnly: false
            );

            AutoEquipShieldMode = Bind(
                config,
                "04 - Inventory Hygiene",
                "Auto Equip Shield Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for automatically equipping the strongest shield (prioritizing favorited shields) when equipping a one-handed weapon (Delegated, AlwaysOn, or Disabled).",
                order: 30,
                isAdminOnly: true
            );

            // [05 - Chest Visibility]
            string? legacyChestVisibility = ConsumeOrphanedValue(config, "05 - Chest Visibility", "Chest Visibility Mode");

            ChestHoverPreviewMode = Bind(
                config,
                "05 - Chest Visibility",
                "Chest Hover Preview Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for chest hover icon previews and custom chest renaming (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );
            ApplyLegacyMode(ChestHoverPreviewMode, legacyChestVisibility);

            HoverTopItemsCount = Bind(
                config,
                "05 - Chest Visibility",
                "Hover Preview Icon Count",
                3,
                "Maximum number of top item icons (items) displayed left-to-right when hovering a chest (0 disables icons).",
                order: 90,
                acceptableValues: new AcceptableValueRange<int>(0, 8),
                isAdminOnly: false
            );

            EnableChestRename = Bind(
                config,
                "05 - Chest Visibility",
                "Enable Chest Rename",
                true,
                "Show a Rename button on the open container panel to set a persistent custom chest label.",
                order: 80,
                isAdminOnly: false
            );

            ChestSearchHighlightMode = Bind(
                config,
                "05 - Chest Visibility",
                "Chest Search Highlight Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for highlighting nearby chests containing a hovered item (Delegated, AlwaysOn, or Disabled).",
                order: 70,
                isAdminOnly: true
            );
            ApplyLegacyMode(ChestSearchHighlightMode, legacyChestVisibility);

            SearchHighlightRange = Bind(
                config,
                "05 - Chest Visibility",
                "Search Highlight Range",
                25f,
                "Maximum container search radius in meters (m) when highlighting chests containing an item in AlwaysOn mode.",
                order: 60,
                acceptableValues: new AcceptableValueRange<float>(5f, 100f),
                isAdminOnly: true
            );

            SearchHighlightShortcut = Bind(
                config,
                "05 - Chest Visibility",
                "Search Highlight Shortcut",
                new KeyboardShortcut(KeyCode.Mouse2),
                "Shortcut pressed while hovering an item in inventory, chest, or crafting recipe to highlight matching nearby chests.",
                order: 50,
                isAdminOnly: false
            );

            SearchHighlightDuration = Bind(
                config,
                "05 - Chest Visibility",
                "Search Highlight Duration",
                10f,
                "Duration in seconds (s) that matching chests glow after triggering a search highlight.",
                order: 40,
                acceptableValues: new AcceptableValueRange<float>(2f, 30f),
                isAdminOnly: false
            );

            // [06 - Crafting UX]
            RecipeSearchMode = Bind(
                config,
                "06 - Crafting UX",
                "Recipe Search Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for the crafting panel recipe search bar (Delegated, AlwaysOn, or Disabled). Automatically yields if ZenUI is loaded.",
                order: 100,
                isAdminOnly: true
            );

            CraftableFilterMode = Bind(
                config,
                "06 - Crafting UX",
                "Craftable Filter Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for the Craftable-Only toggle and Craftable-First recipe sorting (Delegated, AlwaysOn, or Disabled). Automatically yields if ZenUI is loaded.",
                order: 90,
                isAdminOnly: true
            );

            CraftableOnlyToggleDefault = Bind(
                config,
                "06 - Crafting UX",
                "Craftable Only Default",
                false,
                "If true, the Craftable-Only recipe filter starts enabled when opening the crafting menu.",
                order: 85,
                isAdminOnly: false
            );

            CraftableFirstSort = Bind(
                config,
                "06 - Crafting UX",
                "Craftable First Sort",
                true,
                "Prioritize craftable recipes at the top of the crafting and upgrade recipe list.",
                order: 80,
                isAdminOnly: false
            );

            AutoRepairGearMode = Bind(
                config,
                "06 - Crafting UX",
                "Auto Repair Gear Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for automatically repairing eligible carried gear when opening a crafting station (Delegated, AlwaysOn, or Disabled).",
                order: 60,
                isAdminOnly: true
            );

            AutoRepairShowMessage = Bind(
                config,
                "06 - Crafting UX",
                "Auto Repair Show Message",
                true,
                "Display a notification when gear is automatically repaired upon opening a crafting station.",
                order: 50,
                isAdminOnly: false
            );

            // [07 - Repair and Stations]
            RadiusBuildingRepairMode = Bind(
                config,
                "07 - Repair and Stations",
                "Radius Building Repair Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for sweeping nearby damaged pieces when repairing with a hammer (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            RadiusBuildingRepairRange = Bind(
                config,
                "07 - Repair and Stations",
                "Radius Building Repair Range",
                10f,
                "Maximum repair sweep radius in meters (m) when Radius Building Repair is AlwaysOn.",
                order: 90,
                acceptableValues: new AcceptableValueRange<float>(2f, 30f),
                isAdminOnly: true
            );

            RadiusRepairRequireModifier = Bind(
                config,
                "07 - Repair and Stations",
                "Require Radius Repair Key",
                false,
                "If true, radius building repair only sweeps nearby pieces when holding the Radius Repair Shortcut (false = always active on repair).",
                order: 80,
                isAdminOnly: false
            );

            RadiusRepairShortcut = Bind(
                config,
                "07 - Repair and Stations",
                "Radius Repair Shortcut",
                new KeyboardShortcut(KeyCode.LeftAlt),
                "Shortcut held during hammer repair when Require Radius Repair Key is enabled.",
                order: 75,
                isAdminOnly: false
            );

            StationQuickFillMode = Bind(
                config,
                "07 - Repair and Stations",
                "Station Quick Fill Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for Hold-Use rapid station loading and Shortcut+Use one-shot filling from nearby chests (Delegated, AlwaysOn, or Disabled).",
                order: 60,
                isAdminOnly: true
            );

            StationQuickFillRange = Bind(
                config,
                "07 - Repair and Stations",
                "Station Quick Fill Range",
                15f,
                "Maximum container search radius in meters (m) when filling stations from nearby chests in AlwaysOn mode.",
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(2f, 50f),
                isAdminOnly: true
            );

            StationRapidHoldInterval = Bind(
                config,
                "07 - Repair and Stations",
                "Rapid Load Hold Interval",
                0.15f,
                "Repeat interval in seconds (s) while holding Use on smelters, kilns, fireplaces, and cooking stations.",
                order: 40,
                acceptableValues: new AcceptableValueRange<float>(0.05f, 0.5f),
                isAdminOnly: false
            );

            StationChestFillRequireModifier = Bind(
                config,
                "07 - Repair and Stations",
                "Require Chest Fill Key",
                true,
                "If true, filling stations from nearby chests requires holding Chest Fill Shortcut (false = always fill from chests on Use).",
                order: 35,
                isAdminOnly: false
            );

            StationChestFillShortcut = Bind(
                config,
                "07 - Repair and Stations",
                "Chest Fill Shortcut",
                new KeyboardShortcut(KeyCode.LeftAlt),
                "Shortcut held while pressing Use on a station to fill missing capacity from nearby chests.",
                order: 30,
                isAdminOnly: false
            );

            // [08 - Production Timers]
            ProductionHoverTimersMode = Bind(
                config,
                "08 - Production Timers",
                "Production Hover Timers Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for read-only hover progress and remaining time timers on stations, crops, beehives, eggs, and taming creatures (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            ShowExactTimeRemaining = Bind(
                config,
                "08 - Production Timers",
                "Show Exact Time Remaining",
                true,
                "Display formatted remaining time alongside progress percentage (%) in hover tooltips.",
                order: 80,
                isAdminOnly: false
            );

            // [09 - Farming]
            GridFarmingMode = Bind(
                config,
                "09 - Farming",
                "Grid Farming Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for Cultivator grid planting (Delegated, AlwaysOn, or Disabled). Automatically yields if PlantEasily or MassFarming is loaded.",
                order: 100,
                isAdminOnly: true
            );

            GridFarmingRequireModifier = Bind(
                config,
                "09 - Farming",
                "Require Grid Farming Key",
                true,
                "If true, Cultivator grid planting requires holding Grid Farming Shortcut (false = always active).",
                order: 97,
                isAdminOnly: false
            );

            GridFarmingShortcut = Bind(
                config,
                "09 - Farming",
                "Grid Farming Shortcut",
                new KeyboardShortcut(KeyCode.LeftAlt),
                "Shortcut held while planting crops with the Cultivator to preview and plant a full grid.",
                order: 95,
                isAdminOnly: false
            );

            GridColumns = Bind(
                config,
                "09 - Farming",
                "Grid Columns",
                3,
                "Number of columns (count) in the Cultivator planting grid.",
                order: 85,
                acceptableValues: new AcceptableValueRange<int>(1, 5),
                isAdminOnly: true
            );

            GridRows = Bind(
                config,
                "09 - Farming",
                "Grid Rows",
                3,
                "Number of rows (count) in the Cultivator planting grid.",
                order: 80,
                acceptableValues: new AcceptableValueRange<int>(1, 5),
                isAdminOnly: true
            );

            GridSpacingMultiplier = Bind(
                config,
                "09 - Farming",
                "Grid Spacing Multiplier",
                1.0f,
                "Multiplier (x) applied to each plant's minimum grow diameter (2 x grow radius).",
                order: 75,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 2.0f),
                isAdminOnly: true
            );

            RadiusHarvestMode = Bind(
                config,
                "09 - Farming",
                "Radius Harvest Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for radius harvesting of matching mature pickables (Delegated, AlwaysOn, or Disabled).",
                order: 60,
                isAdminOnly: true
            );

            RadiusHarvestRequireModifier = Bind(
                config,
                "09 - Farming",
                "Require Radius Harvest Key",
                true,
                "If true, radius harvesting requires holding Radius Harvest Shortcut (false = always active on harvest).",
                order: 57,
                isAdminOnly: false
            );

            RadiusHarvestShortcut = Bind(
                config,
                "09 - Farming",
                "Radius Harvest Shortcut",
                new KeyboardShortcut(KeyCode.LeftAlt),
                "Shortcut held while pressing Use on a mature pickable to harvest all matching pickables in radius.",
                order: 55,
                isAdminOnly: false
            );

            HarvestRadius = Bind(
                config,
                "09 - Farming",
                "Harvest Radius",
                2f,
                "Maximum radius in meters (m) for radius harvesting when Radius Harvest is AlwaysOn.",
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(1f, 20f),
                isAdminOnly: true
            );

            // [10 - World Polish]
            FloatingWaterDropsMode = Bind(
                config,
                "10 - World Polish",
                "Floating Water Drops Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for making dropped items float on water surfaces (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            InstantMonsterLootMode = Bind(
                config,
                "10 - World Polish",
                "Instant Monster Loot Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for spawning creature ragdoll loot immediately upon death without double drops (Delegated, AlwaysOn, or Disabled).",
                order: 80,
                isAdminOnly: true
            );

            AutoDoorsMode = Bind(
                config,
                "10 - World Polish",
                "Auto Doors Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for automatic door opening and closing (Delegated, AlwaysOn, or Disabled).",
                order: 60,
                isAdminOnly: true
            );

            AutoDoorOpenEnabled = Bind(
                config,
                "10 - World Polish",
                "Auto Open Doors",
                true,
                "Automatically open nearby accessible doors when approaching them.",
                order: 55,
                isAdminOnly: true
            );

            AutoDoorOpenDistance = Bind(
                config,
                "10 - World Polish",
                "Auto Open Distance",
                2.2f,
                "Distance in meters (m) within which closed doors automatically open as you approach.",
                order: 53,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 4.0f),
                isAdminOnly: true
            );

            AutoDoorCloseEnabled = Bind(
                config,
                "10 - World Polish",
                "Auto Close Doors",
                true,
                "Automatically close player-opened doors after a delay when clear of players.",
                order: 50,
                isAdminOnly: true
            );

            AutoDoorCloseDelay = Bind(
                config,
                "10 - World Polish",
                "Auto Door Close Delay",
                3.0f,
                "Delay in seconds (s) after opening a door before it automatically closes when clear of players.",
                order: 45,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 30.0f),
                isAdminOnly: true
            );

            DeconstructVehiclesMode = Bind(
                config,
                "10 - World Polish",
                "Deconstruct Vehicles Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for cleanly deconstructing your own ships and carts with the hammer, refunding materials to your inventory (Delegated, AlwaysOn, or Disabled).",
                order: 40,
                isAdminOnly: true
            );

            NoSlipMode = Bind(
                config,
                "10 - World Polish",
                "No Slip Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for preventing sliding on roofs, beams, and optionally steep terrain slopes (Delegated, AlwaysOn, or Disabled).",
                order: 30,
                isAdminOnly: true
            );

            NoSlipStructures = Bind(
                config,
                "10 - World Polish",
                "No Slip On Structures",
                true,
                "Raise the slide angle threshold on player-built structures (roofs, beams, stairs, and floors).",
                order: 28,
                isAdminOnly: true
            );

            NoSlipStructureAngle = Bind(
                config,
                "10 - World Polish",
                "Structure Slide Angle",
                70f,
                "Maximum walkable slope angle in degrees (°) on player-built structures (vanilla is 38°).",
                order: 26,
                acceptableValues: new AcceptableValueRange<float>(38f, 90f),
                isAdminOnly: true
            );

            NoSlipNaturalSlopes = Bind(
                config,
                "10 - World Polish",
                "No Slip On Natural Slopes",
                false,
                "Raise the slide angle threshold on natural terrain, rocks, and cliffs (disabled by default to preserve mountain traversal).",
                order: 24,
                isAdminOnly: true
            );

            NoSlipTerrainAngle = Bind(
                config,
                "10 - World Polish",
                "Natural Slope Slide Angle",
                55f,
                "Maximum walkable slope angle in degrees (°) on natural terrain when No Slip On Natural Slopes is enabled (vanilla is 38°).",
                order: 22,
                acceptableValues: new AcceptableValueRange<float>(38f, 90f),
                isAdminOnly: true
            );

            InfiniteLightFuelMode = Bind(
                config,
                "10 - World Polish",
                "Infinite Light Fuel Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for infinite fuel on decorative torches, sconces, braziers, and optionally cooking fires (Delegated, AlwaysOn, or Disabled).",
                order: 20,
                isAdminOnly: true
            );

            InfiniteLightSources = Bind(
                config,
                "10 - World Polish",
                "Infinite Light Sources",
                true,
                "Grant infinite fuel to decorative light sources (torches, sconces, braziers, lanterns, and lamps).",
                order: 18,
                isAdminOnly: true
            );

            InfiniteCookingFires = Bind(
                config,
                "10 - World Polish",
                "Infinite Cooking Fires",
                false,
                "Grant infinite fuel to heating and cooking fires (campfires, hearths, bonfires). Kept false by default so survival fuel still matters alongside VikingClimate.",
                order: 16,
                isAdminOnly: true
            );

            // [11 - HUD and Map]
            HudTelemetryMode = Bind(
                config,
                "11 - HUD and Map",
                "HUD Telemetry Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for compact HUD clock, day counter, weight, and free slots readouts (Delegated, AlwaysOn, or Disabled).",
                order: 100,
                isAdminOnly: true
            );

            ShowClockTelemetry = Bind(
                config,
                "11 - HUD and Map",
                "Show In-Game Clock",
                true,
                "Display a compact Day and 24h time readout tucked beneath the minimap when HUD Telemetry is active.",
                order: 95,
                isAdminOnly: false
            );

            ShowInventoryTelemetry = Bind(
                config,
                "11 - HUD and Map",
                "Show Weight and Free Slots",
                true,
                "Display a compact carry weight and empty inventory slots readout when HUD Telemetry is active.",
                order: 90,
                isAdminOnly: false
            );

            MapAndCartographyMode = Bind(
                config,
                "11 - HUD and Map",
                "Map and Cartography Mode",
                QoLFeatureMode.Delegated,
                "Activation mode for one-click Cartography Table read/write sync and smart map pins (Delegated, AlwaysOn, or Disabled).",
                order: 70,
                isAdminOnly: true
            );

            CartographyAutoReadAndWrite = Bind(
                config,
                "11 - HUD and Map",
                "Cartography Auto Read and Write",
                true,
                "Automatically record your exploration to the Cartography Table when reading from it (2-way sync).",
                order: 65,
                isAdminOnly: false
            );

            QuickPinHotkey = Bind(
                config,
                "11 - HUD and Map",
                "Quick Pin Hotkey",
                KeyboardShortcut.Empty,
                "Optional keyboard shortcut to place a context-aware map pin for the hovered object or your current location.",
                order: 60,
                isAdminOnly: false
            );

            AutoPinOnInteract = Bind(
                config,
                "11 - HUD and Map",
                "Auto Pin on Interact",
                true,
                "Automatically place a deduplicated map pin when interacting with dungeon entrances, portals, crafting stations, and wild pickables.",
                order: 55,
                isAdminOnly: false
            );

            PinDeduplicationRadius = Bind(
                config,
                "11 - HUD and Map",
                "Pin Deduplication Radius",
                12f,
                "Minimum distance in meters (m) within which an existing matching pin prevents duplicate pin placement.",
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(4f, 50f),
                isAdminOnly: false
            );
        }

        public static QoLFeatureMode GetFeatureMode(string featureId)
        {
            return featureId switch
            {
                QoLFeature.CraftFromContainers => CraftMode.Value,
                QoLFeature.BuildFromContainers => BuildMode.Value,
                QoLFeature.RefuelFromContainers => RefuelMode.Value,
                QoLFeature.QuickStack => QuickStackMode.Value,
                QoLFeature.Restock => RestockMode.Value,
                QoLFeature.ItemFavoriting => ItemFavoritingMode.Value,
                QoLFeature.InventorySorting => InventorySortingMode.Value,
                QoLFeature.AutoEquipShield => AutoEquipShieldMode.Value,
                QoLFeature.VehicleUnload => VehicleUnloadMode.Value,
                QoLFeature.ChestVisibility => ChestHoverPreviewMode.Value,
                QoLFeature.ChestSearchHighlight => ChestSearchHighlightMode.Value,
                QoLFeature.RecipeSearch => RecipeSearchMode.Value,
                QoLFeature.CraftableFilter => CraftableFilterMode.Value,
                QoLFeature.AutoRepairGear => AutoRepairGearMode.Value,
                QoLFeature.RadiusBuildingRepair => RadiusBuildingRepairMode.Value,
                QoLFeature.StationQuickFill => StationQuickFillMode.Value,
                QoLFeature.ProductionHoverTimers => ProductionHoverTimersMode.Value,
                QoLFeature.GridFarming => GridFarmingMode.Value,
                QoLFeature.RadiusHarvest => RadiusHarvestMode.Value,
                QoLFeature.FloatingWaterDrops => FloatingWaterDropsMode.Value,
                QoLFeature.InstantMonsterLoot => InstantMonsterLootMode.Value,
                QoLFeature.AutoDoors => AutoDoorsMode.Value,
                QoLFeature.DeconstructVehicles => DeconstructVehiclesMode.Value,
                QoLFeature.NoSlip => NoSlipMode.Value,
                QoLFeature.InfiniteLightFuel => InfiniteLightFuelMode.Value,
                QoLFeature.HudTelemetry => HudTelemetryMode.Value,
                QoLFeature.MapAndCartography => MapAndCartographyMode.Value,
                _ => QoLFeatureMode.Disabled
            };
        }

        public static bool IsShortcutHeld(KeyboardShortcut shortcut, bool requireModifier)
        {
            if (!requireModifier || shortcut.MainKey == KeyCode.None)
            {
                return true;
            }

            if (!Input.GetKey(shortcut.MainKey))
            {
                return false;
            }

            foreach (KeyCode mod in shortcut.Modifiers)
            {
                if (!Input.GetKey(mod))
                {
                    return false;
                }
            }

            return true;
        }

        public static bool IsFavoriteShortcutHeld(KeyboardShortcut shortcut)
        {
            if (shortcut.MainKey == KeyCode.None)
            {
                return false;
            }

            bool mainHeld = ZInput.GetKey(shortcut.MainKey)
                || (shortcut.MainKey == KeyCode.LeftAlt && ZInput.GetKey(KeyCode.RightAlt))
                || (shortcut.MainKey == KeyCode.RightAlt && ZInput.GetKey(KeyCode.LeftAlt));

            if (!mainHeld)
            {
                return false;
            }

            foreach (KeyCode mod in shortcut.Modifiers)
            {
                if (!ZInput.GetKey(mod))
                {
                    return false;
                }
            }

            return true;
        }

        private static string? ConsumeOrphanedValue(ConfigFile config, string section, string key)
        {
            try
            {
                var prop = typeof(ConfigFile).GetProperty("OrphanedEntries", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (prop?.GetValue(config) is System.Collections.IDictionary dict)
                {
                    var def = new ConfigDefinition(section, key);
                    if (dict.Contains(def))
                    {
                        string? val = dict[def]?.ToString();
                        dict.Remove(def);
                        return val;
                    }
                }
            }
            catch
            {
                // Ignore migration reflection errors.
            }

            return null;
        }

        private static void ApplyLegacyMode(ConfigEntry<QoLFeatureMode> entry, string? raw)
        {
            if (!string.IsNullOrEmpty(raw) && System.Enum.TryParse(raw, ignoreCase: true, out QoLFeatureMode parsed))
            {
                entry.Value = parsed;
            }
        }

        private static string SanitizeBepInExToken(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return input;
            }

            if (input.IndexOfAny(ForbiddenBepInExChars) < 0)
            {
                return input;
            }

            string clean = input;
            for (int i = 0; i < ForbiddenBepInExChars.Length; i++)
            {
                clean = clean.Replace(ForbiddenBepInExChars[i], ' ');
            }
            return clean.Trim();
        }

        private static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false)
        {
            string safeSection = SanitizeBepInExToken(section);
            string safeKey = SanitizeBepInExToken(key);
            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = safeSection,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            return config.Bind(safeSection, safeKey, defaultValue, configDesc);
        }
    }
}
