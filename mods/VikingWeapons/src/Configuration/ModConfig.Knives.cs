using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionKnives = "12 - Knives & Daggers";
        private static readonly string[] LegacyKnives = { "09 - Knives & Daggers", "7. Knives" };

        public static ConfigEntry<bool> KnifeOverhaulEnabled = null!;
        public static ConfigEntry<bool> KnifePrimarySlashDamage = null!;
        public static ConfigEntry<bool> KnifeFinisherPierceDamage = null!;
        public static ConfigEntry<bool> KnifeSecondaryPierceDamage = null!;
        public static ConfigEntry<float> KnifePrimaryCleave = null!;
        public static ConfigEntry<float> KnifeDamageMultiplier = null!;
        public static ConfigEntry<float> KnifeFinisherMultiplier = null!;
        public static ConfigEntry<float> KnifeSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> KnifeSecondaryCleave = null!;
        public static ConfigEntry<float> KnifePrimaryStaminaMultiplier = null!;
        public static ConfigEntry<float> KnifeSecondaryUnawareMultiplier = null!;

        private static void InitKnives(ConfigFile config)
        {
            KnifeOverhaulEnabled = Bind(
                config,
                SectionKnives,
                "KnifeOverhaulEnabled",
                true,
                "Enables the Knife archetype overhaul.",
                order: 100,
                legacySections: LegacyKnives
            );
            KnifePrimarySlashDamage = Bind(
                config,
                SectionKnives,
                "KnifePrimarySlashDamage",
                true,
                "Converts Knife primary swings 1 and 2 entirely to Slash damage to match slashing animations.",
                order: 90,
                legacySections: LegacyKnives
            );
            KnifeFinisherPierceDamage = Bind(
                config,
                SectionKnives,
                "KnifeFinisherPierceDamage",
                true,
                "Converts Knife combo finisher 3 entirely to Pierce damage to match thrust animation.",
                order: 85,
                legacySections: LegacyKnives
            );
            KnifeSecondaryPierceDamage = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryPierceDamage",
                true,
                "Converts Knife secondary leap attack entirely to Pierce damage to match downward stab animation.",
                order: 80,
                legacySections: LegacyKnives
            );
            KnifePrimaryCleave = Bind(
                config,
                SectionKnives,
                "KnifePrimaryCleave",
                0.375f,
                "Cleave efficiency factor for Knife primary attacks (default 37.5%).",
                order: 60,
                isAdvanced: true,
                legacySections: LegacyKnives
            );
            KnifeDamageMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeDamageMultiplier",
                1.0f,
                "Base damage step multiplier for Knife primary swings 1 and 2 (1.0x).",
                order: 50,
                isAdvanced: true,
                legacySections: LegacyKnives
            );
            KnifeFinisherMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeFinisherMultiplier",
                2.0f,
                "Base damage step multiplier for Knife combo finisher thrust 3 (2.0x).",
                order: 40,
                isAdvanced: true,
                legacySections: LegacyKnives
            );
            KnifeSecondaryDamageMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryDamageMultiplier",
                3.0f,
                "Damage multiplier for Knife secondary leap attack (3.0x).",
                order: 30,
                isAdvanced: true,
                legacySections: LegacyKnives
            );
            KnifeSecondaryCleave = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryCleave",
                0.375f,
                "Cleave efficiency factor for Knife secondary leap attack.",
                order: 20,
                isAdvanced: true,
                legacySections: LegacyKnives
            );
            KnifePrimaryStaminaMultiplier = Bind(
                config,
                SectionKnives,
                "KnifePrimaryStaminaMultiplier",
                0.7f,
                "Multiplier applied to Knife primary attack stamina costs (0.5 = 50% lower cost for low-stamina flurry swings).",
                order: 75,
                legacySections: LegacyKnives
            );
            KnifeSecondaryUnawareMultiplier = Bind(
                config,
                SectionKnives,
                "KnifeSecondaryUnawareMultiplier",
                6.0f,
                "Damage multiplier when the Knife secondary leap attack strikes an unalerted/unaware enemy (6.0 = 600% damage).",
                order: 70,
                legacySections: LegacyKnives
            );
        }
    }
}
