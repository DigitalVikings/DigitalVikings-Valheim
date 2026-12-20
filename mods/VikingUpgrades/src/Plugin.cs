#nullable enable
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using VikingLib.UI.Tooltip;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;
using VikingUpgrades.Tooltips;

namespace VikingUpgrades
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency("com.digitalvikings.vikinglib")]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public class Plugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikingupgrades";
        public const string ModName = "VikingUpgrades";
        public const string ModVersion = "0.1.0";

        public static ManualLogSource Log { get; private set; } = null!;

        private Harmony? _harmony;
        private UpgradeTooltipContributor? _tooltipContributor;

        private void Awake()
        {
            Log = Logger;
            ModConfig.Init(Config);
            UpgradeTraitRegistry.RegisterDefaults();

            _tooltipContributor = new UpgradeTooltipContributor();
            TooltipDocumentPipeline.RegisterContributor(_tooltipContributor);

            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            Log.LogInfo($"{ModName} v{ModVersion} loaded.");
        }

        private void OnDestroy()
        {
            UI.UpgradeChoiceModal.DestroyInstance();

            if (_tooltipContributor != null)
            {
                TooltipDocumentPipeline.UnregisterContributor(_tooltipContributor);
                _tooltipContributor = null;
            }

            _harmony?.UnpatchSelf();
            _harmony = null;
        }
    }
}
