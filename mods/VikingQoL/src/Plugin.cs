using BepInEx;
using BepInEx.Logging;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public class VikingQoLPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikingqol";
        public const string ModName = "VikingQoL";
        public const string ModVersion = "0.1.0";

        internal static ManualLogSource Log = null!;

        private void Awake()
        {
            Log = Logger;
            Log.LogInfo($"{ModName} v{ModVersion} initializing...");

            ModConfig.Init(Config);
            Config.SettingChanged += OnConfigSettingChanged;

            FeatureGate.Initialize();

            Log.LogInfo($"{ModName} v{ModVersion} loaded successfully (delegated lazy patching active).");

            HookJotunnSync();
        }

        private void OnConfigSettingChanged(object sender, BepInEx.Configuration.SettingChangedEventArgs e)
        {
            FeatureGate.ReevaluateAllPatches();
        }

        private void HookJotunnSync()
        {
            Jotunn.Managers.SynchronizationManager.OnConfigurationSynchronized += (sender, args) =>
            {
                FeatureGate.ReevaluateAllPatches();
                if (ModConfig.DiagnosticLogging.Value)
                {
                    Log.LogInfo("Server configuration synchronized successfully.");
                }
            };
        }

        private void OnDestroy()
        {
            Config.SettingChanged -= OnConfigSettingChanged;
            FeatureGate.Shutdown();
        }
    }
}
