using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using VikingWorlds.Configuration;

namespace VikingWorlds
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    public sealed class VikingWorldsPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikingworlds";
        public const string ModName = "VikingWorlds";
        public const string ModVersion = "0.1.0";

        public static VikingWorldsPlugin Instance { get; private set; } = null!;
        internal static ManualLogSource Log { get; private set; } = null!;

        private Harmony? _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            Log.LogInfo($"==================================================");
            Log.LogInfo($" {ModName} v{ModVersion} by DigitalVikings");
            Log.LogInfo($"==================================================");

            ModConfig.Init(Config);
            Patches.WorldMapPersistence.CleanupLegacySaveFolderMaps();
            _harmony = Harmony.CreateAndPatchAll(Assembly.GetExecutingAssembly(), ModGuid);

            Log.LogInfo($"[{ModName}] Initialized (Enabled={ModConfig.Enabled.Value}).");
        }

        private void OnDestroy()
        {
            _harmony?.UnpatchSelf();
            _harmony = null;
        }
    }
}
