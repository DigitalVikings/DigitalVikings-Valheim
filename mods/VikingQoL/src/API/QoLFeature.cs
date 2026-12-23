namespace VikingQoL.API
{
    /// <summary>
    /// Canonical feature identifiers supported by <see cref="FeatureGate"/>.
    /// </summary>
    public static class QoLFeature
    {
        public const string CraftFromContainers = "CraftFromContainers";
        public const string BuildFromContainers = "BuildFromContainers";
        public const string RefuelFromContainers = "RefuelFromContainers";
        public const string QuickStack = "QuickStack";
        public const string Restock = "Restock";
        public const string ItemFavoriting = "ItemFavoriting";
        public const string InventorySorting = "InventorySorting";
        public const string AutoEquipShield = "AutoEquipShield";
        public const string VehicleUnload = "VehicleUnload";
        public const string ChestVisibility = "ChestVisibility";
        public const string ChestSearchHighlight = "ChestSearchHighlight";
        public const string RecipeSearch = "RecipeSearch";
        public const string CraftableFilter = "CraftableFilter";
        public const string AutoRepairGear = "AutoRepairGear";
        public const string RadiusBuildingRepair = "RadiusBuildingRepair";
        public const string StationQuickFill = "StationQuickFill";
        public const string ProductionHoverTimers = "ProductionHoverTimers";
        public const string GridFarming = "GridFarming";
        public const string RadiusHarvest = "RadiusHarvest";
        public const string FloatingWaterDrops = "FloatingWaterDrops";
        public const string InstantMonsterLoot = "InstantMonsterLoot";
        public const string AutoDoors = "AutoDoors";
        public const string DeconstructVehicles = "DeconstructVehicles";
        public const string NoSlip = "NoSlip";
        public const string InfiniteLightFuel = "InfiniteLightFuel";
        public const string HudTelemetry = "HudTelemetry";
        public const string MapAndCartography = "MapAndCartography";
    }

    /// <summary>
    /// Controls how a QoL feature is activated.
    /// </summary>
    public enum QoLFeatureMode
    {
        /// <summary>
        /// Feature remains dormant (zero gameplay Harmony patches) unless claimed by an external mod.
        /// </summary>
        Delegated = 0,

        /// <summary>
        /// Feature is always enabled using the configured range and rules without requiring an external claimant.
        /// </summary>
        AlwaysOn = 1,

        /// <summary>
        /// Feature is forcibly disabled regardless of external claimants.
        /// </summary>
        Disabled = 2
    }
}
