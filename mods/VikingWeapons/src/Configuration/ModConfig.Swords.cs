using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionSwords = "02 - Swords";

        public static ConfigEntry<bool> SwordOverhaulEnabled = null!;
        public static ConfigEntry<bool> SwordRiposteEnabled = null!;
        public static ConfigEntry<bool> SwordSecondaryPierce = null!;
        public static ConfigEntry<float> SwordRiposteWindowSeconds = null!;
        public static ConfigEntry<float> SwordRiposteSpeedMultiplier = null!;
        public static ConfigEntry<float> SwordRiposteDamageMultiplier = null!;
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
                legacySection: "3. Swords"
            );
            SwordRiposteEnabled = Bind(
                config,
                SectionSwords,
                "SwordRiposteEnabled",
                true,
                "Enables the Duelist Riposte counter-thrust for 1H Swords after executing a successful parry.",
                order: 90,
                legacySection: "3. Swords"
            );
            SwordSecondaryPierce = Bind(
                config,
                SectionSwords,
                "SwordSecondaryPierce",
                true,
                "Converts Sword secondary thrust attack damage to Pierce.",
                order: 85,
                legacySection: "3. Swords"
            );
            SwordRiposteWindowSeconds = Bind(
                config,
                SectionSwords,
                "SwordRiposteWindowSeconds",
                2.5f,
                "Duration in seconds of the riposte window following a successful parry.",
                order: 70,
                legacySection: "3. Swords"
            );
            SwordRiposteSpeedMultiplier = Bind(
                config,
                SectionSwords,
                "SwordRiposteSpeedMultiplier",
                1.4f,
                "Playback speed multiplier for the Sword secondary thrust when executed during a riposte window (1.4x = 40% faster).",
                order: 65,
                legacySection: "3. Swords"
            );
            SwordRiposteDamageMultiplier = Bind(
                config,
                SectionSwords,
                "SwordRiposteDamageMultiplier",
                1.35f,
                "Pierce damage multiplier applied to the Sword secondary thrust during a riposte window (1.35x = +35% Pierce damage).",
                order: 60,
                legacySection: "3. Swords"
            );
            SwordPrimaryCleave = Bind(
                config,
                SectionSwords,
                "SwordPrimaryCleave",
                0.25f,
                "Cleave efficiency factor for Sword primary attacks (reduced from native 100% to 25%).",
                order: 50,
                legacySection: "3. Swords"
            );
            SwordDamageMultiplier = Bind(
                config,
                SectionSwords,
                "SwordDamageMultiplier",
                1.10f,
                "Compensatory base damage step multiplier for Sword primary swings (1.10x).",
                order: 40,
                legacySection: "3. Swords"
            );
            SwordFinisherMultiplier = Bind(
                config,
                SectionSwords,
                "SwordFinisherMultiplier",
                2.20f,
                "Compensatory base damage step multiplier for Sword combo finisher (2.20x).",
                order: 30,
                legacySection: "3. Swords"
            );
            SwordSecondaryDamageMultiplier = Bind(
                config,
                SectionSwords,
                "SwordSecondaryDamageMultiplier",
                3.0f,
                "Damage multiplier for Sword secondary thrust attack (3.0x).",
                order: 20,
                legacySection: "3. Swords"
            );
            SwordSecondaryCleave = Bind(
                config,
                SectionSwords,
                "SwordSecondaryCleave",
                0.25f,
                "Cleave efficiency factor for Sword secondary thrust attack.",
                order: 15,
                legacySection: "3. Swords"
            );
            SwordAttackSpeedMultiplier = Bind(
                config,
                SectionSwords,
                "SwordAttackSpeedMultiplier",
                1.10f,
                "Compensatory attack animation speed multiplier for swords.",
                order: 10,
                legacySection: "3. Swords"
            );
        }
    }
}
