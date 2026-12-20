using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingFoes.Configuration
{
    public static class ModConfig
    {
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;
        public static ConfigEntry<bool> EnableThematicDamageTypes { get; private set; } = null!;
        public static ConfigEntry<bool> EnableResistanceOverrides { get; private set; } = null!;
        public static ConfigEntry<bool> EnableHealthOverrides { get; private set; } = null!;
        public static ConfigEntry<bool> EnableMonsterBleed { get; private set; } = null!;
        public static ConfigEntry<float> BatDamageMultiplier { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            bool migratedAny = false;

            ModEnabled = ConfigHelper.Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of VikingFoes.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: "1 - General"
            );

            EnableThematicDamageTypes = ConfigHelper.Bind(
                config,
                "02 - Features",
                "EnableThematicDamageTypes",
                true,
                "Enables thematic physical damage type overrides (e.g. Boar deals Slashing, Greydwarf Brute deals Bludgeoning, Serpent deals Piercing).",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: true,
                legacySections: "2 - Features"
            );

            EnableResistanceOverrides = ConfigHelper.Bind(
                config,
                "02 - Features",
                "EnableResistanceOverrides",
                true,
                "Enables continuous resistance overrides registered into VikingLib (e.g. Boar is 1.25x weak to Pierce).",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                isAdminOnly: true,
                legacySections: "2 - Features"
            );

            EnableHealthOverrides = ConfigHelper.Bind(
                config,
                "02 - Features",
                "EnableHealthOverrides",
                true,
                "Enables creature base health overrides (e.g. Boar base HP increased from 10 to 13).",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                isAdminOnly: true,
                legacySections: "2 - Features"
            );

            EnableMonsterBleed = ConfigHelper.Bind(
                config,
                "02 - Features",
                "EnableMonsterBleed",
                false,
                "Enables creature attacks inflicting bleeding lacerations over time (e.g. Boar, Serpent, Wolf).",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                isAdminOnly: true,
                legacySections: "2 - Features"
            );

            BatDamageMultiplier = ConfigHelper.Bind(
                config,
                "03 - Creature Balance",
                "BatDamageMultiplier",
                0.75f,
                "Outgoing damage multiplier for Frost Cave Bats (x multiplier; 0.75 = 75% of vanilla damage, 1.0 = 100% vanilla damage).",
                order: 70,
                acceptableValues: new AcceptableValueRange<float>(0.25f, 2.0f),
                isAdminOnly: true
            );

            ConfigHelper.SaveIfMigrated(config, migratedAny);
        }
    }
}
