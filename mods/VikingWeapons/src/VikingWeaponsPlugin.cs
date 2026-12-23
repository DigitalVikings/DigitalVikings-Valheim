using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using VikingLib.Combat.Attacks;
using VikingLib.Equipment;
using VikingLib.Prefabs;
using VikingWeapons.Combat;
using VikingWeapons.Configuration;
using VikingWeapons.Families;

namespace VikingWeapons
{
    [BepInPlugin(ModGUID, ModName, ModVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [BepInDependency("com.digitalvikings.vikinglib", BepInDependency.DependencyFlags.HardDependency)]
    public class VikingWeaponsPlugin : BaseUnityPlugin
    {
        public const string ModGUID = "com.digitalvikings.vikingweapons";
        public const string ModName = "VikingWeapons";
        public const string ModVersion = "0.5.0";

        public static VikingWeaponsPlugin Instance { get; private set; } = null!;
        public static ManualLogSource Log { get; private set; } = null!;

        private Harmony _harmony = null!;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            ModConfig.Init(Config);

            _harmony = new Harmony(ModGUID);
            _harmony.PatchAll();

            WeaponFamilyOverhauls.RegisterAll();
            CombatOverhaulPreset.Apply();

            Log.LogInfo($"{ModName} v{ModVersion} initialized successfully.");
        }

        private void OnDestroy()
        {
            CombatOverhaulPreset.Unregister();
            WeaponFamilyOverhauls.UnregisterAll();
            EquipmentRegistry.ClearFamilyOverrides(ModGUID);
            WeaponAttackRegistry.ClearOverrides(ModGUID);
            PrefabModifierRegistry.UnregisterOwner(ModGUID);
            PrefabModifierRegistry.ReapplyAll();
            _harmony.UnpatchSelf();
        }
    }
}
