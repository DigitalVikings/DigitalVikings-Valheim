using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionSledges = "06 - Sledges (2H)";

        public static ConfigEntry<bool> SledgeSecondaryEnabled = null!;
        public static ConfigEntry<float> SledgeSecondaryDamageRatio = null!;

        private static void InitSledges(ConfigFile config)
        {
            SledgeSecondaryEnabled = Bind(
                config,
                SectionSledges,
                "SledgeSecondaryEnabled",
                true,
                "Enables the fast defensive Haft Jab secondary attack for 2H Sledgehammers.",
                order: 100,
                legacySection: "7. Sledges"
            );
            SledgeSecondaryDamageRatio = Bind(
                config,
                SectionSledges,
                "SledgeSecondaryDamageRatio",
                0.6f,
                "Damage multiplier for the Sledgehammer secondary haft jab (0.6x base damage).",
                order: 90,
                legacySection: "7. Sledges"
            );
        }
    }
}
