using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionSpears = "11 - Spears";
        private static readonly string[] LegacySpears = { "08 - Spears", "5. Spears" };

        public static ConfigEntry<bool> SpearOverhaulEnabled = null!;
        public static ConfigEntry<bool> SpearModelFlipEnabled = null!;
        public static ConfigEntry<bool> SpearModelFlipArmorStand = null!;
        public static ConfigEntry<string> SpearPrimaryAnimation = null!;
        public static ConfigEntry<float> SpearPokeSpeedMultiplier = null!;
        public static ConfigEntry<float> SpearPrimaryReach = null!;
        public static ConfigEntry<float> SpearPrimaryHeight = null!;
        public static ConfigEntry<float> SpearModelFlipAngleX = null!;
        public static ConfigEntry<float> SpearModelFlipAngleY = null!;
        public static ConfigEntry<float> SpearModelFlipAngleZ = null!;
        public static ConfigEntry<float> SpearModelPositionOffsetX = null!;
        public static ConfigEntry<float> SpearModelPositionOffsetY = null!;
        public static ConfigEntry<float> SpearModelPositionOffsetZ = null!;

        private static void InitSpears(ConfigFile config)
        {
            SpearOverhaulEnabled = Bind(
                config,
                SectionSpears,
                "SpearOverhaulEnabled",
                true,
                "Enables the Spear archetype overhaul.",
                order: 100,
                legacySections: LegacySpears
            );
            SpearModelFlipEnabled = Bind(
                config,
                SectionSpears,
                "SpearModelFlipEnabled",
                true,
                "Flips equipped 1H spears 180 degrees in the hand so the spearhead points forward during thrusts.",
                order: 85,
                legacySections: LegacySpears
            );
            SpearModelFlipArmorStand = Bind(
                config,
                SectionSpears,
                "SpearModelFlipArmorStand",
                false,
                "Whether to apply the spear flip to armor stands (default false keeps spears upright on stands).",
                order: 80,
                legacySections: LegacySpears
            );
            SpearPrimaryAnimation = Bind(
                config,
                SectionSpears,
                "SpearPrimaryAnimation",
                "sword_secondary",
                "Primary attack animation trigger ('sword_secondary' for forward poke, 'knife_stab', or 'spear_poke').",
                order: 70,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearPokeSpeedMultiplier = Bind(
                config,
                SectionSpears,
                "SpearPokeSpeedMultiplier",
                0.45f,
                "Playback speed multiplier for the forward spear poke animation (default 0.45x provides a balanced, natural thrust cadence).",
                order: 65,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearPrimaryReach = Bind(
                config,
                SectionSpears,
                "SpearPrimaryReach",
                1.9f,
                "Attack range (reach in meters) for spear primary poke (native spear reach is 1.9m).",
                order: 60,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearPrimaryHeight = Bind(
                config,
                SectionSpears,
                "SpearPrimaryHeight",
                1.0f,
                "Vertical attack height in meters for spear primary poke (1.0m matches waist/chest underhand thrust; native overhand was 1.5m).",
                order: 55,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelFlipAngleX = Bind(
                config,
                SectionSpears,
                "SpearModelFlipAngleX",
                180f,
                "Euler X rotation offset applied to equipped spears.",
                order: 40,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelFlipAngleY = Bind(
                config,
                SectionSpears,
                "SpearModelFlipAngleY",
                0f,
                "Euler Y rotation offset applied to equipped spears.",
                order: 35,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelFlipAngleZ = Bind(
                config,
                SectionSpears,
                "SpearModelFlipAngleZ",
                0f,
                "Euler Z rotation offset applied to equipped spears.",
                order: 30,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelPositionOffsetX = Bind(
                config,
                SectionSpears,
                "SpearModelPositionOffsetX",
                0f,
                "Local X position offset applied to equipped spears.",
                order: 25,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelPositionOffsetY = Bind(
                config,
                SectionSpears,
                "SpearModelPositionOffsetY",
                0f,
                "Local Y position offset applied to equipped spears.",
                order: 20,
                isAdvanced: true,
                legacySections: LegacySpears
            );
            SpearModelPositionOffsetZ = Bind(
                config,
                SectionSpears,
                "SpearModelPositionOffsetZ",
                0f,
                "Local Z position offset applied to equipped spears.",
                order: 15,
                isAdvanced: true,
                legacySections: LegacySpears
            );
        }
    }
}
