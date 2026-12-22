using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionAxes = "06 - Axes (1H)";
        private static readonly string[] LegacyAxes = { "03 - Axes (1H)", "1. Axes" };

        public static ConfigEntry<bool> AxeOverhaulEnabled = null!;
        public static ConfigEntry<bool> AxeSecondarySpeedEnabled = null!;
        public static ConfigEntry<float> AxePrimaryCleave = null!;
        public static ConfigEntry<float> AxeFinisherMultiplier = null!;
        public static ConfigEntry<float> AxeSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> AxeSecondaryCleave = null!;
        public static ConfigEntry<float> AxeSecondarySpeedMultiplier = null!;
        public static ConfigEntry<float> AxeSecondaryLogChopMultiplier = null!;

        private static void InitAxes(ConfigFile config)
        {
            AxeOverhaulEnabled = Bind(
                config,
                SectionAxes,
                "AxeOverhaulEnabled",
                true,
                "Enables the 1H Axe archetype overhaul.",
                order: 100,
                legacySections: LegacyAxes
            );
            AxeSecondarySpeedEnabled = Bind(
                config,
                SectionAxes,
                "AxeSecondarySpeedEnabled",
                true,
                "Speeds up the 1H Axe secondary uppercut attack.",
                order: 90,
                legacySections: LegacyAxes
            );
            AxePrimaryCleave = Bind(
                config,
                SectionAxes,
                "AxePrimaryCleave",
                0.35f,
                "Cleave efficiency factor for 1H Axe primary attacks (default 35%).",
                order: 70,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
            AxeFinisherMultiplier = Bind(
                config,
                SectionAxes,
                "AxeFinisherMultiplier",
                2.0f,
                "Base damage step multiplier for 1H Axe combo finisher (2.0x).",
                order: 60,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
            AxeSecondaryDamageMultiplier = Bind(
                config,
                SectionAxes,
                "AxeSecondaryDamageMultiplier",
                1.6f,
                "Base damage step multiplier for 1H Axe secondary uppercut.",
                order: 50,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
            AxeSecondaryCleave = Bind(
                config,
                SectionAxes,
                "AxeSecondaryCleave",
                0.20f,
                "Cleave efficiency factor for 1H Axe secondary attack (default 20%).",
                order: 40,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
            AxeSecondarySpeedMultiplier = Bind(
                config,
                SectionAxes,
                "AxeSecondarySpeedMultiplier",
                1.2f,
                "Playback speed multiplier for Axe secondary attack.",
                order: 30,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
            AxeSecondaryLogChopMultiplier = Bind(
                config,
                SectionAxes,
                "AxeSecondaryLogChopMultiplier",
                1.4f,
                "Chop damage multiplier applied to 1H Axe secondary overhead chop against felled trees and fallen logs.",
                order: 20,
                isAdvanced: true,
                legacySections: LegacyAxes
            );
        }
    }
}
