using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionClubs = "05 - Clubs & Maces";

        public static ConfigEntry<bool> ClubOverhaulEnabled = null!;
        public static ConfigEntry<bool> ClubSecondarySpeedEnabled = null!;
        public static ConfigEntry<float> ClubPrimaryCleave = null!;
        public static ConfigEntry<float> ClubDamageMultiplier = null!;
        public static ConfigEntry<float> ClubFinisherMultiplier = null!;
        public static ConfigEntry<float> ClubSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> ClubSecondaryCleave = null!;
        public static ConfigEntry<float> ClubSecondaryStaggerMultiplier = null!;
        public static ConfigEntry<float> ClubSecondaryStaggerDamageMultiplier = null!;
        public static ConfigEntry<float> ClubSecondarySpeedMultiplier = null!;

        private static void InitClubs(ConfigFile config)
        {
            ClubOverhaulEnabled = Bind(
                config,
                SectionClubs,
                "ClubOverhaulEnabled",
                true,
                "Enables the 1H Club/Mace archetype overhaul.",
                order: 100,
                legacySection: "4. Clubs"
            );
            ClubSecondarySpeedEnabled = Bind(
                config,
                SectionClubs,
                "ClubSecondarySpeedEnabled",
                false,
                "Speeds up Club/Mace secondary attack to reduce enemy interruption (default false to keep vanilla uppercut timing).",
                order: 90,
                legacySection: "4. Clubs"
            );
            ClubPrimaryCleave = Bind(
                config,
                SectionClubs,
                "ClubPrimaryCleave",
                0.375f,
                "Cleave efficiency factor for Club/Mace primary attacks.",
                order: 70,
                legacySection: "4. Clubs"
            );
            ClubDamageMultiplier = Bind(
                config,
                SectionClubs,
                "ClubDamageMultiplier",
                1.0f,
                "Base damage step multiplier for Club/Mace primary swings 1 and 2 (1.0x).",
                order: 60,
                legacySection: "4. Clubs"
            );
            ClubFinisherMultiplier = Bind(
                config,
                SectionClubs,
                "ClubFinisherMultiplier",
                2.0f,
                "Base damage step multiplier for Club/Mace combo finisher (2.0x).",
                order: 50,
                legacySection: "4. Clubs"
            );
            ClubSecondaryDamageMultiplier = Bind(
                config,
                SectionClubs,
                "ClubSecondaryDamageMultiplier",
                1.5f,
                "Base damage multiplier for Club/Mace secondary uppercut (rebalanced from 2.5x to 1.5x).",
                order: 40,
                legacySection: "4. Clubs"
            );
            ClubSecondaryCleave = Bind(
                config,
                SectionClubs,
                "ClubSecondaryCleave",
                0.375f,
                "Cleave efficiency factor for Club/Mace secondary uppercut.",
                order: 30,
                legacySection: "4. Clubs"
            );
            ClubSecondaryStaggerMultiplier = Bind(
                config,
                SectionClubs,
                "ClubSecondaryStaggerMultiplier",
                2.0f,
                "Stagger multiplier for Club/Mace secondary uppercut (2.0x). Combined with 1.5x damage, deals 3.0x stagger poise.",
                order: 20,
                legacySection: "4. Clubs"
            );
            ClubSecondaryStaggerDamageMultiplier = Bind(
                config,
                SectionClubs,
                "ClubSecondaryStaggerDamageMultiplier",
                3.0f,
                "Conditional damage multiplier for Club/Mace secondary attack against staggered targets.",
                order: 15,
                legacySection: "4. Clubs"
            );
            ClubSecondarySpeedMultiplier = Bind(
                config,
                SectionClubs,
                "ClubSecondarySpeedMultiplier",
                1.0f,
                "Playback speed multiplier for Club/Mace secondary attack.",
                order: 10,
                legacySection: "4. Clubs"
            );
        }
    }
}
