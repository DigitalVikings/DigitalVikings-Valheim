using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionPolearms = "07 - Polearms (Atgeir)";

        public static ConfigEntry<bool> PolearmOverhaulEnabled = null!;
        public static ConfigEntry<bool> PolearmSecondarySlashDamage = null!;
        public static ConfigEntry<float> PolearmSecondaryKnockbackMultiplier = null!;
        public static ConfigEntry<float> PolearmSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> PolearmSecondaryCleave = null!;

        private static void InitPolearms(ConfigFile config)
        {
            PolearmOverhaulEnabled = Bind(
                config,
                SectionPolearms,
                "PolearmOverhaulEnabled",
                true,
                "Enables the Polearm (Atgeir) archetype overhaul.",
                order: 100,
                legacySection: "6. Polearms"
            );
            PolearmSecondarySlashDamage = Bind(
                config,
                SectionPolearms,
                "PolearmSecondarySlashDamage",
                true,
                "Converts Atgeir secondary spin attack damage to Slash.",
                order: 90,
                legacySection: "6. Polearms"
            );
            PolearmSecondaryKnockbackMultiplier = Bind(
                config,
                SectionPolearms,
                "PolearmSecondaryKnockbackMultiplier",
                1.0f,
                "Knockback multiplier applied to the Atgeir secondary 360-spin attack relative to vanilla spin knockback.",
                order: 70,
                legacySection: "6. Polearms"
            );
            PolearmSecondaryDamageMultiplier = Bind(
                config,
                SectionPolearms,
                "PolearmSecondaryDamageMultiplier",
                2.0f,
                "Base damage step multiplier for Atgeir secondary 360-spin (2.0x base damage).",
                order: 60,
                legacySection: "6. Polearms"
            );
            PolearmSecondaryCleave = Bind(
                config,
                SectionPolearms,
                "PolearmSecondaryCleave",
                0.40f,
                "Cleave efficiency factor for Atgeir secondary 360-spin (reduced from native 100% to 40%).",
                order: 50,
                legacySection: "6. Polearms"
            );
        }
    }
}
