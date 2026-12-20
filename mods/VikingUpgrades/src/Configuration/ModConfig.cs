#nullable enable
using System.Collections.Generic;
using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingUpgrades.Configuration
{
    public static class ModConfig
    {
        public const string SectionGeneral = "01 - General";

        public static ConfigEntry<bool> ModEnabled = null!;
        public static ConfigEntry<int> ChoiceCount = null!;
        public static ConfigEntry<bool> ReplaceVanillaUpgradeScaling = null!;
        public static ConfigEntry<bool> AllowReforge = null!;
        public static ConfigEntry<float> ReforgeCostMultiplier = null!;

        private static Dictionary<ConfigDefinition, string>? s_orphanedEntries;
        private static bool s_migratedAny;

        public static void Init(ConfigFile config)
        {
            s_orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            s_migratedAny = false;

            ModEnabled = ConfigHelper.Bind(
                config,
                SectionGeneral,
                "ModEnabled",
                true,
                "Master toggle for VikingUpgrades.",
                s_orphanedEntries,
                ref s_migratedAny,
                order: 100,
                isAdminOnly: true);

            ChoiceCount = ConfigHelper.Bind(
                config,
                SectionGeneral,
                "ChoiceCount",
                3,
                "Number of upgrade trait choices offered per upgrade level (1 = random roll, 3 = draft, 0 = choose from all eligible traits).",
                s_orphanedEntries,
                ref s_migratedAny,
                order: 90,
                acceptableValues: new AcceptableValueRange<int>(0, 12),
                isAdminOnly: true);

            ReplaceVanillaUpgradeScaling = ConfigHelper.Bind(
                config,
                SectionGeneral,
                "ReplaceVanillaUpgradeScaling",
                true,
                "Replaces vanilla per-level damage, armor, block power, and durability bonuses with chosen upgrade traits.",
                s_orphanedEntries,
                ref s_migratedAny,
                order: 85,
                isAdminOnly: true);

            AllowReforge = ConfigHelper.Bind(
                config,
                SectionGeneral,
                "AllowReforge",
                true,
                "Allows reforging upgraded equipment at its crafting station to reset all rolled traits and pick them again.",
                s_orphanedEntries,
                ref s_migratedAny,
                order: 80,
                isAdminOnly: true);

            ReforgeCostMultiplier = ConfigHelper.Bind(
                config,
                SectionGeneral,
                "ReforgeCostMultiplier",
                0.5f,
                "Material cost multiplier for reforging an item, based on its Level 2 upgrade recipe (0 = free, 0.5 = half, 1.0 = full Level 2 upgrade cost).",
                s_orphanedEntries,
                ref s_migratedAny,
                order: 75,
                acceptableValues: new AcceptableValueRange<float>(0f, 2f),
                isAdminOnly: true);

            ConfigHelper.SaveIfMigrated(config, s_migratedAny);
            s_orphanedEntries = null;

            config.SettingChanged += (_, _) =>
            {
                if (Player.m_localPlayer != null)
                {
                    VikingLib.Stats.VanillaEquipmentAdapter.SyncEquipment(Player.m_localPlayer);
                }
            };
        }
    }
}
