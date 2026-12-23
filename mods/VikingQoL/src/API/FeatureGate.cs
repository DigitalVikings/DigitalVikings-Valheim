using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingQoL.Configuration;
using VikingQoL.Core;
using VikingQoL.Features;

namespace VikingQoL.API
{
    /// <summary>
    /// Central delegation and lazy Harmony patch gate for all VikingQoL features.
    /// Unclaimed Delegated features keep zero gameplay Harmony patches active.
    /// </summary>
    public static class FeatureGate
    {
        private const string BaseGuid = VikingQoLPlugin.ModGuid;

        private sealed class DelegateAccessFilter : IContainerAccessFilter
        {
            private readonly Func<Player, Container, Vector3, bool> _predicate;

            public DelegateAccessFilter(Func<Player, Container, Vector3, bool> predicate)
            {
                _predicate = predicate;
            }

            public bool CanAccess(Player player, Container container, Vector3 origin)
            {
                return _predicate(player, container, origin);
            }
        }

        private sealed class FeaturePatchGroup
        {
            public readonly Harmony Harmony;
            public readonly Type[] PatchTypes;
            public bool IsPatched;

            public FeaturePatchGroup(string harmonyId, params Type[] patchTypes)
            {
                Harmony = new Harmony(harmonyId);
                PatchTypes = patchTypes;
            }
        }

        private static readonly Dictionary<string, Dictionary<string, Func<Player, Vector3, FeatureAllowance>>> Claimants =
            new Dictionary<string, Dictionary<string, Func<Player, Vector3, FeatureAllowance>>>(StringComparer.Ordinal);

        private static readonly Dictionary<string, IContainerAccessFilter> AccessFilters =
            new Dictionary<string, IContainerAccessFilter>(StringComparer.Ordinal);

        private static readonly Harmony CoreHarmony = new Harmony($"{BaseGuid}.core");

        private static readonly Dictionary<string, FeaturePatchGroup> FeatureGroups =
            new Dictionary<string, FeaturePatchGroup>(StringComparer.Ordinal)
            {
                [QoLFeature.CraftFromContainers] = new FeaturePatchGroup(
                    $"{BaseGuid}.craftfromcontainers",
                    typeof(CraftAndBuildModule.HaveRequirementItemsPatch),
                    typeof(CraftAndBuildModule.DoCraftingPatch),
                    typeof(CraftAndBuildModule.GetFirstRequiredItemPatch),
                    typeof(CraftAndBuildModule.InventoryRemoveSingleIngredientPatch)),

                [QoLFeature.BuildFromContainers] = new FeaturePatchGroup(
                    $"{BaseGuid}.buildfromcontainers",
                    typeof(CraftAndBuildModule.HavePieceRequirementsPatch)),

                [QoLFeature.RefuelFromContainers] = new FeaturePatchGroup(
                    $"{BaseGuid}.refuelfromcontainers",
                    typeof(RefuelFromContainersModule.FireplaceInteractPatch)),

                [QoLFeature.QuickStack] = new FeaturePatchGroup(
                    $"{BaseGuid}.quickstack"),

                [QoLFeature.Restock] = new FeaturePatchGroup(
                    $"{BaseGuid}.restock"),

                [QoLFeature.ItemFavoriting] = new FeaturePatchGroup(
                    $"{BaseGuid}.itemfavoriting",
                    typeof(ItemFavoritingModule.InventoryGuiOnSelectedItemPatch),
                    typeof(ItemFavoritingModule.InventoryGridUpdateGuiPatch)),

                [QoLFeature.InventorySorting] = new FeaturePatchGroup(
                    $"{BaseGuid}.inventorysorting",
                    typeof(InventorySortingModule.InventoryGuiAwakePatch),
                    typeof(InventorySortingModule.InventoryGuiShowPatch),
                    typeof(InventorySortingModule.PlayerUpdateHotkeyPatch)),

                [QoLFeature.AutoEquipShield] = new FeaturePatchGroup(
                    $"{BaseGuid}.autoequipshield",
                    typeof(AutoEquipShieldModule.HumanoidEquipItemPatch),
                    typeof(AutoEquipShieldModule.HumanoidUnequipItemPatch)),

                [QoLFeature.VehicleUnload] = new FeaturePatchGroup(
                    $"{BaseGuid}.vehicleunload",
                    typeof(VehicleUnloadModule.InventoryGuiAwakePatch),
                    typeof(VehicleUnloadModule.InventoryGuiShowPatch),
                    typeof(VehicleUnloadModule.PlayerUpdateHotkeyPatch)),

                [QoLFeature.ChestVisibility] = new FeaturePatchGroup(
                    $"{BaseGuid}.chestvisibility",
                    typeof(ChestVisibilityModule.ContainerGetHoverTextPatch),
                    typeof(ChestVisibilityModule.HudUpdateCrosshairPatch),
                    typeof(ChestVisibilityModule.HudOnDestroyPatch),
                    typeof(ChestVisibilityModule.InventoryGuiAwakePatch),
                    typeof(ChestVisibilityModule.InventoryGuiShowPatch),
                    typeof(ChestVisibilityModule.InventoryGuiUpdateContainerPatch),
                    typeof(ChestVisibilityModule.InventoryGuiUpdateRenameGuardPatch)),

                [QoLFeature.ChestSearchHighlight] = new FeaturePatchGroup(
                    $"{BaseGuid}.chestsearchhighlight",
                    typeof(ChestVisibilityModule.InventoryGuiSetupRequirementPatch),
                    typeof(ChestVisibilityModule.InventoryGuiUpdateSearchHighlightPatch),
                    typeof(ChestVisibilityModule.PlayerUpdateHighlightPatch),
                    typeof(ChestVisibilityModule.ZNetSceneShutdownPatch)),

                [QoLFeature.RecipeSearch] = new FeaturePatchGroup(
                    $"{BaseGuid}.recipesearch",
                    typeof(RecipeSearchModule.InventoryGuiUpdatePatch),
                    typeof(RecipeSearchModule.PlayerTakeInputPatch),
                    typeof(RecipeSearchModule.PlayerControllerTakeInputPatch),
                    typeof(RecipeSearchModule.BuildUiSearchFocusPatch),
                    typeof(RecipeSearchModule.ChatUpdatePatch),
                    typeof(RecipeSearchModule.MenuUpdatePatch)),

                [QoLFeature.CraftableFilter] = new FeaturePatchGroup(
                    $"{BaseGuid}.craftablefilter"),
                [QoLFeature.AutoRepairGear] = new FeaturePatchGroup(
                    $"{BaseGuid}.autorepairgear",
                    typeof(AutoRepairGearModule.InventoryGuiShowPatch)),
                [QoLFeature.RadiusBuildingRepair] = new FeaturePatchGroup(
                    $"{BaseGuid}.radiusbuildingrepair",
                    typeof(PieceRepairRegistry.WearNTearAwakePatch),
                    typeof(PieceRepairRegistry.WearNTearOnDestroyPatch),
                    typeof(PieceRepairRegistry.ZNetSceneShutdownPatch),
                    typeof(RadiusBuildingRepairModule.PlayerRepairPatch),
                    typeof(RadiusBuildingRepairModule.PlayerUpdateHighlightPatch),
                    typeof(RadiusBuildingRepairModule.ZNetSceneShutdownPatch)),
                [QoLFeature.StationQuickFill] = new FeaturePatchGroup(
                    $"{BaseGuid}.stationquickfill",
                    typeof(StationQuickFillModule.PlayerInteractPatch)),
                [QoLFeature.ProductionHoverTimers] = new FeaturePatchGroup(
                    $"{BaseGuid}.productionhovertimers",
                    typeof(ProductionHoverTimersModule.SmelterHoverOrePatch),
                    typeof(ProductionHoverTimersModule.SmelterHoverFuelPatch),
                    typeof(ProductionHoverTimersModule.FermenterHoverPatch),
                    typeof(ProductionHoverTimersModule.CookingStationHoverPatch),
                    typeof(ProductionHoverTimersModule.CookingStationHoverFuelPatch),
                    typeof(ProductionHoverTimersModule.BeehiveHoverPatch),
                    typeof(ProductionHoverTimersModule.PlantHoverPatch),
                    typeof(ProductionHoverTimersModule.TameableHoverPatch),
                    typeof(ProductionHoverTimersModule.EggGrowHoverPatch)),
                [QoLFeature.GridFarming] = new FeaturePatchGroup(
                    $"{BaseGuid}.gridfarming",
                    typeof(GridFarmingModule.PlayerUpdatePlacementGhostPatch),
                    typeof(GridFarmingModule.PlayerTryPlacePiecePatch)),
                [QoLFeature.RadiusHarvest] = new FeaturePatchGroup(
                    $"{BaseGuid}.radiusharvest",
                    typeof(PickableRegistry.PickableAwakePatch),
                    typeof(PickableRegistry.ZNetViewOnDestroyPatch),
                    typeof(PickableRegistry.ZNetSceneShutdownPatch),
                    typeof(RadiusHarvestModule.PlayerInteractPatch)),
                [QoLFeature.FloatingWaterDrops] = new FeaturePatchGroup(
                    $"{BaseGuid}.floatingwaterdrops",
                    typeof(FloatingWaterDropsModule.ItemDropAwakePatch)),
                [QoLFeature.InstantMonsterLoot] = new FeaturePatchGroup(
                    $"{BaseGuid}.instantmonsterloot",
                    typeof(InstantMonsterLootModule.RagdollSetupPatch)),
                [QoLFeature.AutoDoors] = new FeaturePatchGroup(
                    $"{BaseGuid}.autodoors",
                    typeof(AutoDoorsModule.DoorAwakePatch),
                    typeof(AutoDoorsModule.ZNetViewOnDestroyPatch),
                    typeof(AutoDoorsModule.DoorInteractPatch),
                    typeof(AutoDoorsModule.PlayerUpdatePatch),
                    typeof(AutoDoorsModule.ZNetSceneShutdownPatch)),
                [QoLFeature.DeconstructVehicles] = new FeaturePatchGroup(
                    $"{BaseGuid}.deconstructvehicles",
                    typeof(DeconstructVehiclesModule.PlayerRemovePiecePatch)),
                [QoLFeature.NoSlip] = new FeaturePatchGroup(
                    $"{BaseGuid}.noslip",
                    typeof(NoSlipModule.CharacterGetSlideAnglePatch)),
                [QoLFeature.InfiniteLightFuel] = new FeaturePatchGroup(
                    $"{BaseGuid}.infinitelightfuel",
                    typeof(InfiniteLightFuelModule.FireplaceAwakePatch),
                    typeof(InfiniteLightFuelModule.ZNetViewOnDestroyPatch),
                    typeof(InfiniteLightFuelModule.FireplaceGetHoverTextPatch),
                    typeof(InfiniteLightFuelModule.FireplaceInteractPatch),
                    typeof(InfiniteLightFuelModule.FireplaceUseItemPatch),
                    typeof(InfiniteLightFuelModule.ZNetSceneShutdownPatch)),
                [QoLFeature.HudTelemetry] = new FeaturePatchGroup(
                    $"{BaseGuid}.hudtelemetry",
                    typeof(HudTelemetryModule.HudUpdatePatch),
                    typeof(HudTelemetryModule.HudOnDestroyPatch)),
                [QoLFeature.MapAndCartography] = new FeaturePatchGroup(
                    $"{BaseGuid}.mapandcartography",
                    typeof(MapAndCartographyModule.MapTableOnReadPatch),
                    typeof(MapAndCartographyModule.PlayerInteractPinPatch),
                    typeof(MapAndCartographyModule.PlayerUpdateQuickPinPatch))
            };

        private static readonly FeaturePatchGroup SharedCraftBuildGroup = new FeaturePatchGroup(
            $"{BaseGuid}.shared.craftbuild",
            typeof(CraftAndBuildModule.ConsumeResourcesPatch),
            typeof(CraftAndBuildModule.SetupRequirementPatch));

        private static readonly FeaturePatchGroup SharedQuickStackRestockGroup = new FeaturePatchGroup(
            $"{BaseGuid}.shared.quickstackrestock",
            typeof(QuickStackRestockModule.InventoryGuiAwakePatch),
            typeof(QuickStackRestockModule.InventoryGuiShowPatch),
            typeof(QuickStackRestockModule.PlayerUpdateHotkeyPatch));

        private static readonly FeaturePatchGroup SharedCraftingUxGroup = new FeaturePatchGroup(
            $"{BaseGuid}.shared.craftingux",
            typeof(RecipeSearchModule.InventoryGuiAwakePatch),
            typeof(RecipeSearchModule.InventoryGuiShowPatch),
            typeof(RecipeSearchModule.InventoryGuiHidePatch),
            typeof(RecipeSearchModule.InventoryGuiUpdateRecipeListPatch));

        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            PatchTypes(CoreHarmony,
                typeof(ContainerRegistry.ContainerAwakePatch),
                typeof(ContainerRegistry.ContainerOnDestroyedPatch),
                typeof(ContainerRegistry.SignAwakePatch),
                typeof(ContainerRegistry.WearNTearOnDestroyPatch),
                typeof(ContainerRegistry.ZNetSceneShutdownPatch),
                typeof(ContainerLoadGuard.ContainerSavePatch),
                typeof(ContainerLoadGuard.InventoryLoadPatch),
                typeof(ContainerLoadGuard.InventoryLoadBoolPatch),
                typeof(ContainerBatchScope.ContainerOnContainerChangedPatch),
                typeof(ContainerTransactionService.ZNetSceneAwakePatch));

            BuiltInContainerAccessFilters.RegisterAll();

            ReevaluateAllPatches();
        }

        public static void Shutdown()
        {
            if (!_initialized)
            {
                return;
            }

            _initialized = false;

            UnpatchGroup(SharedCraftBuildGroup);
            UnpatchGroup(SharedQuickStackRestockGroup);
            UnpatchGroup(SharedCraftingUxGroup);

            foreach (FeaturePatchGroup group in FeatureGroups.Values)
            {
                UnpatchGroup(group);
            }

            CoreHarmony.UnpatchSelf();
            QuickStackRestockModule.DestroyInventoryButtons();
            ItemFavoritingModule.ClearIndicators();
            InventorySortingModule.DestroyButtons();
            VehicleUnloadModule.DestroyButtons();
            ChestVisibilityModule.DestroyButtons();
            ChestVisibilityModule.DestroyHoverPreviewUi();
            ChestVisibilityModule.ClearAllHighlights();
            RecipeSearchModule.DestroyUi();
            PieceRepairRegistry.ClearAll();
            RadiusBuildingRepairModule.ClearAllHighlights();
            GridFarmingModule.ClearGhosts();
            PickableRegistry.ClearAll();
            FloatingWaterDropsModule.ClearAddedFloatings();
            AutoDoorsModule.ClearAll();
            InfiniteLightFuelModule.RestoreAll();
            HudTelemetryModule.DestroyUi();
            MapAndCartographyModule.ResetState();
            ContainerRegistry.ClearAll();
            ContainerTransactionService.ClearPendingState();
            Claimants.Clear();
            AccessFilters.Clear();
        }

        public static void RegisterClaimant(
            string featureId,
            string claimantId,
            Func<Player, Vector3, FeatureAllowance> provider)
        {
            if (string.IsNullOrEmpty(featureId) || string.IsNullOrEmpty(claimantId) || provider == null)
            {
                return;
            }

            if (!Claimants.TryGetValue(featureId, out Dictionary<string, Func<Player, Vector3, FeatureAllowance>>? map))
            {
                map = new Dictionary<string, Func<Player, Vector3, FeatureAllowance>>(StringComparer.Ordinal);
                Claimants[featureId] = map;
            }

            map[claimantId] = provider;
            ReevaluateAllPatches();
        }

        public static void UnregisterClaimant(string featureId, string claimantId)
        {
            if (string.IsNullOrEmpty(featureId) || string.IsNullOrEmpty(claimantId))
            {
                return;
            }

            if (Claimants.TryGetValue(featureId, out Dictionary<string, Func<Player, Vector3, FeatureAllowance>>? map))
            {
                map.Remove(claimantId);
                if (map.Count == 0)
                {
                    Claimants.Remove(featureId);
                }
            }

            ReevaluateAllPatches();
        }

        public static void RegisterAccessFilter(string filterId, IContainerAccessFilter filter)
        {
            if (!string.IsNullOrEmpty(filterId) && filter != null)
            {
                AccessFilters[filterId] = filter;
            }
        }

        public static void RegisterAccessFilter(string filterId, Func<Player, Container, Vector3, bool> predicate)
        {
            if (!string.IsNullOrEmpty(filterId) && predicate != null)
            {
                AccessFilters[filterId] = new DelegateAccessFilter(predicate);
            }
        }

        public static void UnregisterAccessFilter(string filterId)
        {
            if (!string.IsNullOrEmpty(filterId))
            {
                AccessFilters.Remove(filterId);
            }
        }

        internal static bool EvaluateAccessFilters(Player player, Container container, Vector3 origin)
        {
            if (AccessFilters.Count == 0)
            {
                return true;
            }

            foreach (IContainerAccessFilter filter in AccessFilters.Values)
            {
                if (!filter.CanAccess(player, container, origin))
                {
                    return false;
                }
            }

            return true;
        }

        public static FeatureAllowance Evaluate(string featureId, Player? player, Vector3 origin)
        {
            if (!ModConfig.ModEnabled.Value || string.IsNullOrEmpty(featureId))
            {
                return FeatureAllowance.Denied;
            }

            QoLFeatureMode mode = ModConfig.GetFeatureMode(featureId);
            if (mode == QoLFeatureMode.Disabled)
            {
                return FeatureAllowance.Denied;
            }

            bool excludeVehicles = ModConfig.ExcludeVehicles.Value;
            bool configLeaveOne = (featureId == QoLFeature.CraftFromContainers || featureId == QoLFeature.BuildFromContainers || featureId == QoLFeature.RefuelFromContainers)
                && ModConfig.LeaveOneInChestForCraft.Value;

            if (mode == QoLFeatureMode.AlwaysOn)
            {
                float configRange = featureId switch
                {
                    QoLFeature.CraftFromContainers or QoLFeature.BuildFromContainers or QoLFeature.RefuelFromContainers => ModConfig.CraftContainerRange.Value,
                    QoLFeature.QuickStack or QoLFeature.Restock => ModConfig.QuickStackRange.Value,
                    QoLFeature.VehicleUnload => ModConfig.VehicleUnloadRange.Value,
                    QoLFeature.ChestVisibility or QoLFeature.ChestSearchHighlight => ModConfig.SearchHighlightRange.Value,
                    QoLFeature.RadiusBuildingRepair => Mathf.Clamp(ModConfig.RadiusBuildingRepairRange.Value, 2f, 30f),
                    QoLFeature.StationQuickFill => ModConfig.StationQuickFillRange.Value,
                    QoLFeature.RadiusHarvest => Mathf.Clamp(ModConfig.HarvestRadius.Value, 1f, 20f),
                    _ => 15f
                };

                bool leaveOne = featureId == QoLFeature.Restock
                    ? ModConfig.LeaveOneInChestOnRestock.Value
                    : configLeaveOne;

                return new FeatureAllowance(true, Mathf.Clamp(configRange, 2f, 200f), !excludeVehicles, 0, leaveOne);
            }

            if (player == null || !Claimants.TryGetValue(featureId, out Dictionary<string, Func<Player, Vector3, FeatureAllowance>>? map) || map.Count == 0)
            {
                return FeatureAllowance.Denied;
            }

            bool anyAllowed = false;
            float maxRange = 0f;
            bool allowVehicles = false;
            int maxPriority = int.MinValue;
            bool anyLeaveOne = configLeaveOne;

            foreach (Func<Player, Vector3, FeatureAllowance> provider in map.Values)
            {
                FeatureAllowance candidate = provider(player, origin);
                if (!candidate.Allowed)
                {
                    continue;
                }

                anyAllowed = true;
                if (candidate.Range > maxRange)
                {
                    maxRange = candidate.Range;
                }
                if (candidate.AllowVehicles)
                {
                    allowVehicles = true;
                }
                if (candidate.Priority > maxPriority)
                {
                    maxPriority = candidate.Priority;
                }
                if (candidate.LeaveOneInChest)
                {
                    anyLeaveOne = true;
                }
            }

            if (!anyAllowed)
            {
                return FeatureAllowance.Denied;
            }

            return new FeatureAllowance(
                true,
                Mathf.Clamp(maxRange, 0f, 200f),
                !excludeVehicles && allowVehicles,
                maxPriority == int.MinValue ? 0 : maxPriority,
                anyLeaveOne);
        }

        public static bool IsFeaturePatchActive(string featureId)
        {
            return FeatureGroups.TryGetValue(featureId, out FeaturePatchGroup? group) && group.IsPatched;
        }

        public static void ReevaluateAllPatches()
        {
            if (!_initialized)
            {
                return;
            }

            bool craftWanted = ShouldPatchFeature(QoLFeature.CraftFromContainers);
            bool buildWanted = ShouldPatchFeature(QoLFeature.BuildFromContainers);
            bool refuelWanted = ShouldPatchFeature(QoLFeature.RefuelFromContainers);
            bool quickStackWanted = ShouldPatchFeature(QoLFeature.QuickStack);
            bool restockWanted = ShouldPatchFeature(QoLFeature.Restock);
            bool itemFavWanted = ShouldPatchFeature(QoLFeature.ItemFavoriting);
            bool sortingWanted = ShouldPatchFeature(QoLFeature.InventorySorting);
            bool autoEquipShieldWanted = ShouldPatchFeature(QoLFeature.AutoEquipShield);
            bool vehicleUnloadWanted = ShouldPatchFeature(QoLFeature.VehicleUnload);
            bool chestVisibilityWanted = ShouldPatchFeature(QoLFeature.ChestVisibility);
            bool chestSearchHighlightWanted = ShouldPatchFeature(QoLFeature.ChestSearchHighlight);
            bool recipeSearchWanted = ShouldPatchFeature(QoLFeature.RecipeSearch);
            bool craftableFilterWanted = ShouldPatchFeature(QoLFeature.CraftableFilter);
            bool autoRepairWanted = ShouldPatchFeature(QoLFeature.AutoRepairGear);
            bool radiusRepairWanted = ShouldPatchFeature(QoLFeature.RadiusBuildingRepair);
            bool stationQuickFillWanted = ShouldPatchFeature(QoLFeature.StationQuickFill);
            bool hoverTimersWanted = ShouldPatchFeature(QoLFeature.ProductionHoverTimers);
            bool gridFarmingWanted = ShouldPatchFeature(QoLFeature.GridFarming);
            bool radiusHarvestWanted = ShouldPatchFeature(QoLFeature.RadiusHarvest);
            bool floatingDropsWanted = ShouldPatchFeature(QoLFeature.FloatingWaterDrops);
            bool instantLootWanted = ShouldPatchFeature(QoLFeature.InstantMonsterLoot);
            bool autoDoorsWanted = ShouldPatchFeature(QoLFeature.AutoDoors);
            bool deconstructVehiclesWanted = ShouldPatchFeature(QoLFeature.DeconstructVehicles);
            bool noSlipWanted = ShouldPatchFeature(QoLFeature.NoSlip);
            bool infiniteLightFuelWanted = ShouldPatchFeature(QoLFeature.InfiniteLightFuel);
            bool hudTelemetryWanted = ShouldPatchFeature(QoLFeature.HudTelemetry);
            bool mapAndCartographyWanted = ShouldPatchFeature(QoLFeature.MapAndCartography);

            SyncGroup(FeatureGroups[QoLFeature.CraftFromContainers], craftWanted, QoLFeature.CraftFromContainers);
            SyncGroup(FeatureGroups[QoLFeature.BuildFromContainers], buildWanted, QoLFeature.BuildFromContainers);
            SyncGroup(FeatureGroups[QoLFeature.RefuelFromContainers], refuelWanted, QoLFeature.RefuelFromContainers);
            SyncGroup(FeatureGroups[QoLFeature.QuickStack], quickStackWanted, QoLFeature.QuickStack);
            SyncGroup(FeatureGroups[QoLFeature.Restock], restockWanted, QoLFeature.Restock);
            SyncGroup(FeatureGroups[QoLFeature.ItemFavoriting], itemFavWanted, QoLFeature.ItemFavoriting);
            SyncGroup(FeatureGroups[QoLFeature.InventorySorting], sortingWanted, QoLFeature.InventorySorting);
            SyncGroup(FeatureGroups[QoLFeature.AutoEquipShield], autoEquipShieldWanted, QoLFeature.AutoEquipShield);
            SyncGroup(FeatureGroups[QoLFeature.VehicleUnload], vehicleUnloadWanted, QoLFeature.VehicleUnload);
            SyncGroup(FeatureGroups[QoLFeature.ChestVisibility], chestVisibilityWanted, QoLFeature.ChestVisibility);
            SyncGroup(FeatureGroups[QoLFeature.ChestSearchHighlight], chestSearchHighlightWanted, QoLFeature.ChestSearchHighlight);
            SyncGroup(FeatureGroups[QoLFeature.RecipeSearch], recipeSearchWanted, QoLFeature.RecipeSearch);
            SyncGroup(FeatureGroups[QoLFeature.CraftableFilter], craftableFilterWanted, QoLFeature.CraftableFilter);
            SyncGroup(FeatureGroups[QoLFeature.AutoRepairGear], autoRepairWanted, QoLFeature.AutoRepairGear);
            SyncGroup(FeatureGroups[QoLFeature.RadiusBuildingRepair], radiusRepairWanted, QoLFeature.RadiusBuildingRepair);
            SyncGroup(FeatureGroups[QoLFeature.StationQuickFill], stationQuickFillWanted, QoLFeature.StationQuickFill);
            SyncGroup(FeatureGroups[QoLFeature.ProductionHoverTimers], hoverTimersWanted, QoLFeature.ProductionHoverTimers);
            SyncGroup(FeatureGroups[QoLFeature.GridFarming], gridFarmingWanted, QoLFeature.GridFarming);
            SyncGroup(FeatureGroups[QoLFeature.RadiusHarvest], radiusHarvestWanted, QoLFeature.RadiusHarvest);
            SyncGroup(FeatureGroups[QoLFeature.FloatingWaterDrops], floatingDropsWanted, QoLFeature.FloatingWaterDrops);
            SyncGroup(FeatureGroups[QoLFeature.InstantMonsterLoot], instantLootWanted, QoLFeature.InstantMonsterLoot);
            SyncGroup(FeatureGroups[QoLFeature.AutoDoors], autoDoorsWanted, QoLFeature.AutoDoors);
            SyncGroup(FeatureGroups[QoLFeature.DeconstructVehicles], deconstructVehiclesWanted, QoLFeature.DeconstructVehicles);
            SyncGroup(FeatureGroups[QoLFeature.NoSlip], noSlipWanted, QoLFeature.NoSlip);
            SyncGroup(FeatureGroups[QoLFeature.InfiniteLightFuel], infiniteLightFuelWanted, QoLFeature.InfiniteLightFuel);
            SyncGroup(FeatureGroups[QoLFeature.HudTelemetry], hudTelemetryWanted, QoLFeature.HudTelemetry);
            SyncGroup(FeatureGroups[QoLFeature.MapAndCartography], mapAndCartographyWanted, QoLFeature.MapAndCartography);

            SyncGroup(SharedCraftBuildGroup, craftWanted || buildWanted, "SharedCraftBuild");
            SyncGroup(SharedQuickStackRestockGroup, quickStackWanted || restockWanted, "SharedQuickStackRestock");
            SyncGroup(SharedCraftingUxGroup, recipeSearchWanted || craftableFilterWanted, "SharedCraftingUx");

            if (!quickStackWanted && !restockWanted)
            {
                QuickStackRestockModule.DestroyInventoryButtons();
            }
            else
            {
                QuickStackRestockModule.RefreshInventoryButtons();
            }

            if (!itemFavWanted)
            {
                ItemFavoritingModule.ClearIndicators();
            }

            if (!sortingWanted)
            {
                InventorySortingModule.DestroyButtons();
            }
            else
            {
                InventorySortingModule.RefreshButtons();
            }

            if (!vehicleUnloadWanted)
            {
                VehicleUnloadModule.DestroyButtons();
            }
            else
            {
                VehicleUnloadModule.RefreshButtons();
            }

            if (!chestVisibilityWanted)
            {
                ChestVisibilityModule.DestroyButtons();
                ChestVisibilityModule.DestroyHoverPreviewUi();
            }
            else
            {
                ChestVisibilityModule.RefreshButtons();
            }

            if (!chestSearchHighlightWanted)
            {
                ChestVisibilityModule.ClearAllHighlights();
            }

            if (!recipeSearchWanted && !craftableFilterWanted)
            {
                RecipeSearchModule.DestroyUi();
            }
            else
            {
                RecipeSearchModule.RefreshUi();
            }

            if (!radiusRepairWanted)
            {
                PieceRepairRegistry.ClearAll();
                RadiusBuildingRepairModule.ClearAllHighlights();
            }
            else
            {
                PieceRepairRegistry.EnsureSeeded();
            }

            if (!gridFarmingWanted)
            {
                GridFarmingModule.ClearGhosts();
            }

            if (!radiusHarvestWanted)
            {
                PickableRegistry.ClearAll();
            }
            else
            {
                PickableRegistry.EnsureSeeded();
            }

            if (!floatingDropsWanted)
            {
                FloatingWaterDropsModule.ClearAddedFloatings();
            }
            else
            {
                FloatingWaterDropsModule.EnsureSeeded();
            }

            if (!autoDoorsWanted)
            {
                AutoDoorsModule.ClearAll();
            }
            else
            {
                AutoDoorsModule.EnsureSeeded();
            }

            if (!infiniteLightFuelWanted)
            {
                InfiniteLightFuelModule.RestoreAll();
            }
            else
            {
                InfiniteLightFuelModule.EnsureSeeded();
                InfiniteLightFuelModule.RefreshAll();
            }

            if (!hudTelemetryWanted)
            {
                HudTelemetryModule.DestroyUi();
            }

            if (!mapAndCartographyWanted)
            {
                MapAndCartographyModule.ResetState();
            }
        }

        private static bool ShouldPatchFeature(string featureId)
        {
            if (!ModConfig.ModEnabled.Value)
            {
                return false;
            }

            if ((featureId == QoLFeature.RecipeSearch || featureId == QoLFeature.CraftableFilter)
                && RecipeSearchModule.IsIncompatibleUiModLoaded())
            {
                return false;
            }

            if (featureId == QoLFeature.GridFarming && GridFarmingModule.IsIncompatibleFarmingModLoaded())
            {
                return false;
            }

            QoLFeatureMode mode = ModConfig.GetFeatureMode(featureId);
            if (mode == QoLFeatureMode.Disabled)
            {
                return false;
            }

            if (mode == QoLFeatureMode.AlwaysOn)
            {
                return true;
            }

            return Claimants.TryGetValue(featureId, out Dictionary<string, Func<Player, Vector3, FeatureAllowance>>? map) && map.Count > 0;
        }

        private static void SyncGroup(FeaturePatchGroup group, bool shouldBePatched, string label)
        {
            if (shouldBePatched == group.IsPatched)
            {
                return;
            }

            if (shouldBePatched)
            {
                PatchTypes(group.Harmony, group.PatchTypes);
                group.IsPatched = true;
                if (ModConfig.DiagnosticLogging.Value)
                {
                    VikingQoLPlugin.Log.LogInfo($"[FeatureGate] Activated patches for '{label}'.");
                }
            }
            else
            {
                UnpatchGroup(group);
                if (ModConfig.DiagnosticLogging.Value)
                {
                    VikingQoLPlugin.Log.LogInfo($"[FeatureGate] Unpatched '{label}' (dormant).");
                }
            }
        }

        private static void UnpatchGroup(FeaturePatchGroup group)
        {
            if (!group.IsPatched)
            {
                return;
            }

            group.Harmony.UnpatchSelf();
            group.IsPatched = false;
        }

        private static void PatchTypes(Harmony harmony, params Type[] types)
        {
            for (int i = 0; i < types.Length; i++)
            {
                harmony.CreateClassProcessor(types[i]).Patch();
            }
        }
    }
}
