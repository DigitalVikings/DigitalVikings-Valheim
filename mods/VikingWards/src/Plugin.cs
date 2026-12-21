using BepInEx;
using HarmonyLib;

namespace VikingWards
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency("com.digitalvikings.vikinglib", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("com.digitalvikings.vikinghomage", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency(Jotunn.Main.ModGuid, BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("com.digitalvikings.vikingqol", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.digitalvikings.xpandedportal", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string ModGuid = "com.digitalvikings.vikingwards";
        public const string ModName = "VikingWards";
        public const string ModVersion = "0.3.0";

        private Harmony? _harmony;

        private void Awake()
        {
            Configuration.ModConfig.Init(Config);
            Effects.WardStatSyncService.RegisterStatusEffects();

            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll();

            VikingHomage.Patches.RadialSpellPatch.OnHomageKeyPressed = Patches.PrivateAreaPatch.TryOpenHoveredWard;
            Integration.VikingQoLBridge.RegisterAllClaimants();
            Integration.XpandedPortalBridge.Initialize();

            Logger.LogInfo($"{ModName} v{ModVersion} loaded successfully with 5 Divine Conduits.");
        }

        private void OnDestroy()
        {
            if (VikingHomage.Patches.RadialSpellPatch.OnHomageKeyPressed == Patches.PrivateAreaPatch.TryOpenHoveredWard)
            {
                VikingHomage.Patches.RadialSpellPatch.OnHomageKeyPressed = null;
            }
            Integration.XpandedPortalBridge.Shutdown();
            Integration.VikingQoLBridge.UnregisterAllClaimants();
            _harmony?.UnpatchSelf();
        }
    }
}
