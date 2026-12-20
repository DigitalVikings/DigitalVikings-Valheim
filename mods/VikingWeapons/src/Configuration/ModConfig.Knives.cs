using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionKnives = "09 - Knives & Daggers";

        public static ConfigEntry<bool> KnifeOverhaulEnabled = null!;
        public static ConfigEntry<bool> KnifePrimarySlashDamage = null!;
        public static ConfigEntry<bool> KnifeFinisherPierceDamage = null!;
        public static ConfigEntry<bool> KnifeSecondaryPierceDamage = null!;
        public static ConfigEntry<float> KnifePrimaryCleave = null!;
        public static ConfigEntry<float> KnifeDamageMultiplier = null!;
        public static ConfigEntry<float> KnifeFinisherMultiplier = null!;
        public static ConfigEntry<float> KnifeSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> KnifeSecondaryCleave = null!;

        private static void InitKnives(ConfigFile config)
        {
            KnifeOverhaulEnabled = Bind(
                config,
                SectionKnives,
                "KnifeOverhaulEnabled",
                true,
                "Enables the Knife archetype overhaul.",
                order: 100,
                legacySection: "7. Knives"
            );
            KnifePrimarySlashDamage = Bind(
                config,
                SectionKnives,
                "KnifePrimarySlashDamage",
                true,
                "Converts Knife primary swings 1 and 2 entirely to Slash damage to match slashing animations.",
                order: 90,
                legacySection: "7. Knives"
            );
            KnifeFinisherPierceDamage = Bind(
                config,
                SectionKnives,
                "KnifeFinisherPierceDamage",
                true,
                "Converts Knife combo finisher 3 entirely to Pierce damage to match thrust animation.",
                order: 85,
                legacySection: "7. Knives"
            );
            KnifeSecondaryPierceDamage = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryPierceDamage",
                true,
                "Converts Knife secondary leap attack entirely to Pierce damage to match downward stab animation.",
                order: 80,
                legacySection: "7. Knives"
            );
            KnifePrimaryCleave = Bind(
                config,
                SectionKnives,
                "KnifePrimaryCleave",
                0.375f,
                "Cleave efficiency factor for Knife primary attacks (default 37.5%).",
                order: 60,
                legacySection: "7. Knives"
            );
            KnifeDamageMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeDamageMultiplier",
                1.0f,
                "Base damage step multiplier for Knife primary swings 1 and 2 (1.0x).",
                order: 50,
                legacySection: "7. Knives"
            );
            KnifeFinisherMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeFinisherMultiplier",
                2.0f,
                "Base damage step multiplier for Knife combo finisher thrust 3 (2.0x).",
                order: 40,
                legacySection: "7. Knives"
            );
            KnifeSecondaryDamageMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryDamageMultiplier",
                3.0f,
                "Damage multiplier for Knife secondary leap attack (3.0x).",
                order: 30,
                legacySection: "7. Knives"
            );
            KnifeSecondaryCleave = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryCleave",
                0.375f,
                "Cleave efficiency factor for Knife secondary leap attack.",
                order: 20,
                legacySection: "7. Knives"
            );
        }
    }
}
