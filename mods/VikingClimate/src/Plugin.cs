using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using VikingClimate.Configuration;
using VikingClimate.Core;
using VikingClimate.Features.Temperature;
using VikingClimate.UI;
using VikingLib.Stats;
using VikingLib.UI.Hub;
using VikingLib.UI.Tooltip;

namespace VikingClimate
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [BepInDependency("com.digitalvikings.vikinglib", BepInDependency.DependencyFlags.HardDependency)]
    public class VikingClimatePlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikingclimate";
        public const string ModName = "VikingClimate";
        public const string ModVersion = "0.4.2";

        public static VikingClimatePlugin Instance { get; private set; } = null!;
        internal static ManualLogSource Log = null!;
        private Harmony _harmony = null!;
        private ClimateTooltipContributor? _tooltipContributor;

        private void Awake()
        {
            Instance = this;
            Log = Logger;
            Log.LogInfo($"{ModName} v{ModVersion} initializing...");

            // Initialize configuration
            ModConfig.Init(Config);

            // Initialize survival manager and temperature system
            SurvivalManager.Init();
            TemperatureSystem.Init();

            // Register Climate tab with VikingHub and tooltip contributor with VikingLib
            VikingHubRegistry.RegisterTab(new ClimateHubTab());
            ComfortBreakdownRegistry.RegisterProvider(ModGuid, EvaluateClimateComfortBreakdown);
            _tooltipContributor = new ClimateTooltipContributor();
            TooltipDocumentPipeline.RegisterContributor(_tooltipContributor);

            // Apply Harmony patches
            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            Log.LogInfo($"{ModName} v{ModVersion} loaded successfully. Thermal simulation active.");

            // Listen for server synchronization events managed by Jotunn
            HookJotunnSync();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void HookJotunnSync()
        {
            Jotunn.Managers.SynchronizationManager.OnConfigurationSynchronized += (sender, args) =>
            {
                Log.LogInfo("Server configuration synchronized successfully.");
                ThermalStatusEffects.ReapplyConfigModifiers();
            };
        }

        private void OnDestroy()
        {
            if (_tooltipContributor != null)
            {
                TooltipDocumentPipeline.UnregisterContributor(_tooltipContributor);
                _tooltipContributor = null;
            }
            ComfortBreakdownRegistry.UnregisterProvider(ModGuid);
            VikingHubRegistry.UnregisterTab(ClimateHubTab.TabId);
            _harmony?.UnpatchSelf();
        }

        private static ComfortBreakdownSnapshot? EvaluateClimateComfortBreakdown(Player player)
        {
            if (player == null ||
                !ModConfig.ModEnabled.Value ||
                !ModConfig.EnableStructureComfort.Value ||
                ModConfig.ThermalMassSimulationMode.Value != ThermalMassMode.StructuralGraph)
            {
                return null;
            }

            bool isInside = player.InShelter() || ThermalGraphManager.IsInsideCompound(player);
            ThermalGraphManager.Instance.CalculateDwellingComfort(player, isInside, player.transform.position);
            DwellingComfortInfo info = ThermalGraphManager.Instance.LastComfortInfo;

            var entries = new List<ComfortSourceEntry>(info.ContributingItems.Count);
            for (int i = 0; i < info.ContributingItems.Count; i++)
            {
                var item = info.ContributingItems[i];
                entries.Add(new ComfortSourceEntry(item.Name, item.Comfort, item.Group));
            }

            entries.Sort((a, b) =>
            {
                int cmp = b.Comfort.CompareTo(a.Comfort);
                return cmp != 0 ? cmp : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });

            return new ComfortBreakdownSnapshot(
                info.TotalComfort,
                info.InShelter,
                "Dwelling-Wide (VikingClimate)",
                entries,
                info.RedundantCount);
        }
    }
}
