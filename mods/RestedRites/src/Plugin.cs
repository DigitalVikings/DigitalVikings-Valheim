using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Utils;
using RestedRites.Configuration;
using RestedRites.Patches;
using RestedRites.UI;
using VikingLib.UI.Hub;

namespace RestedRites
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    [BepInDependency("com.digitalvikings.vikinglib", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Jotunn.Main.ModGuid, BepInDependency.DependencyFlags.HardDependency)]
    public class RestedRitesPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.restedrites";
        public const string ModName = "RestedRites";
        public const string ModVersion = "0.5.0";

        internal static ManualLogSource Log = null!;
        private Harmony _harmony = null!;
        private readonly TrophyRiteTooltipContributor _tooltipContributor = new();

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo($"{ModName} v{ModVersion} initializing...");

            // Initialize configuration
            ModConfig.Init(Config);

            // Initialize PowerCalculator 24x4 table
            RestedRites.Rites.PowerCalculator.Initialize();

            // Initialize VikingLib adapter and pipeline subscriptions
            RestedRites.Services.RestedRitesStatAdapter.Init();

            // Register Rites tab in VikingHub and trophy tooltip contributor in VikingLib
            VikingHubRegistry.RegisterTab(new RitesHubTab());
            VikingLib.UI.Tooltip.TooltipDocumentPipeline.RegisterContributor(_tooltipContributor);

            // Apply Harmony patches
            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            // Hook server sync events managed by Jotunn
            HookJotunnSync();

            Log.LogInfo($"{ModName} v{ModVersion} loaded successfully.");
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void HookJotunnSync()
        {
            Jotunn.Managers.SynchronizationManager.OnConfigurationSynchronized += (sender, args) =>
            {
                Log.LogInfo("Server configuration synchronized successfully. Reloading power table and reapplying active Rested Rites modifiers...");
                RestedRites.Rites.PowerCalculator.ReloadTable();
                SERestedPatch.ReapplyCustomModifiers(Player.m_localPlayer);
            };
        }

        private void OnDestroy()
        {
            VikingLib.UI.Tooltip.TooltipDocumentPipeline.UnregisterContributor(_tooltipContributor);
            VikingHubRegistry.UnregisterTab(RitesHubTab.TabId);
            _harmony?.UnpatchSelf();
        }
    }
}
