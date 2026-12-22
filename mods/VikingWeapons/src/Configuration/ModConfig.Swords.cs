using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionSwords = "05 - Swords";
        private static readonly string[] LegacySwords = { "02 - Swords", "3. Swords" };

        public static ConfigEntry<bool> SwordOverhaulEnabled = null!;
        public static ConfigEntry<bool> SwordSecondaryPierce = null!;
        public static ConfigEntry<float> SwordPrimaryCleave = null!;
        public static ConfigEntry<float> SwordDamageMultiplier = null!;
        public static ConfigEntry<float> SwordFinisherMultiplier = null!;
        public static ConfigEntry<float> SwordSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> SwordSecondaryCleave = null!;
        public static ConfigEntry<float> SwordAttackSpeedMultiplier = null!;

        private static void InitSwords(ConfigFile config)
        {
            SwordOverhaulEnabled = Bind(
                config,
                SectionSwords,
                "SwordOverhaulEnabled",
                true,
                "Enables the Sword archetype overhaul.",
                order: 100,
                legacySections: LegacySwords
            );
            SwordSecondaryPierce = Bind(
                config,
                SectionSwords,
                "SwordSecondaryPierce",
                true,
                "Converts Sword secondary thrust attack damage to Pierce.",
                order: 85,
                legacySections: LegacySwords
            );
            SwordPrimaryCleave = Bind(
                config,
                SectionSwords,
                "SwordPrimaryCleave",
                0.25f,
                "Cleave efficiency factor for Sword primary attacks (reduced from native 100% to 25%).",
                order: 50,
                isAdvanced: true,
                legacySections: LegacySwords
            );
            SwordDamageMultiplier = Bind(
                config,
                SectionSwords,
                "SwordDamageMultiplier",
                1.10f,
                "Compensatory base damage step multiplier for Sword primary swings (1.10x).",
                order: 40,
                isAdvanced: true,
                legacySections: LegacySwords
            );
            SwordFinisherMultiplier = Bind(
                config,
                SectionSwords,
                "SwordFinisherMultiplier",
                2.20f,
                "Compensatory base damage step multiplier for Sword combo finisher (2.20x).",
                order: 30,
                isAdvanced: true,
                legacySections: LegacySwords
            );
            SwordSecondaryDamageMultiplier = Bind(
                config,
                SectionSwords,
                "SwordSecondaryDamageMultiplier",
                3.0f,
                "Damage multiplier for Sword secondary thrust attack (3.0x).",
                order: 20,
                isAdvanced: true,
                legacySections: LegacySwords
            );
            SwordSecondaryCleave = Bind(
                config,
                SectionSwords,
                "SwordSecondaryCleave",
                0.25f,
                "Cleave efficiency factor for Sword secondary thrust attack.",
                order: 15,
                isAdvanced: true,
                legacySections: LegacySwords
            );
            SwordAttackSpeedMultiplier = Bind(
                config,
                SectionSwords,
                "SwordAttackSpeedMultiplier",
                1.10f,
                "Compensatory attack animation speed multiplier for swords.",
                order: 10,
                isAdvanced: true,
                legacySections: LegacySwords
            );
        }
    }
}
