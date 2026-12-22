using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionFists = "13 - Fists & Claws";
        private static readonly string[] LegacyFists = { "10 - Fists & Claws", "8. Fists & Claws" };

        public static ConfigEntry<bool> FistOverhaulEnabled = null!;
        public static ConfigEntry<bool> FistSecondaryBluntDamage = null!;
        public static ConfigEntry<float> FistPrimaryAttackSpeedMultiplier = null!;
        public static ConfigEntry<float> FistSecondaryAttackSpeedMultiplier = null!;
        public static ConfigEntry<float> FistPrimaryCleave = null!;
        public static ConfigEntry<float> FistDamageMultiplier = null!;
        public static ConfigEntry<float> FistSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> FistSecondaryCleave = null!;

        private static void InitFists(ConfigFile config)
        {
            FistOverhaulEnabled = Bind(
                config,
                SectionFists,
                "FistOverhaulEnabled",
                true,
                "Enables the Fist/Claw weapon profile overhaul.",
                order: 100,
                legacySections: LegacyFists
            );
            FistSecondaryBluntDamage = Bind(
                config,
                SectionFists,
                "FistSecondaryBluntDamage",
                true,
                "Converts Fist secondary kick damage to Blunt.",
                order: 85,
                legacySections: LegacyFists
            );
            FistPrimaryAttackSpeedMultiplier = Bind(
                config,
                SectionFists,
                "FistPrimaryAttackSpeedMultiplier",
                1.15f,
                "Attack animation playback speed multiplier for Fist/Claw primary combo attacks (1.15x = 15% faster).",
                order: 60,
                isAdvanced: true,
                legacySections: LegacyFists
            );
            FistSecondaryAttackSpeedMultiplier = Bind(
                config,
                SectionFists,
                "FistSecondaryAttackSpeedMultiplier",
                1.2f,
                "Attack animation playback speed multiplier for Fist/Claw secondary kick attack.",
                order: 50,
                isAdvanced: true,
                legacySections: LegacyFists
            );
            FistPrimaryCleave = Bind(
                config,
                SectionFists,
                "FistPrimaryCleave",
                0.375f,
                "Cleave efficiency factor for Fist weapon primary attacks (default 37.5%).",
                order: 40,
                isAdvanced: true,
                legacySections: LegacyFists
            );
            FistDamageMultiplier = Bind(
                config,
                SectionFists,
                "FistDamageMultiplier",
                1.0f,
                "Base damage step multiplier for Fist primary swings 1 and 2 (1.0x).",
                order: 30,
                isAdvanced: true,
                legacySections: LegacyFists
            );
            FistSecondaryDamageMultiplier = Bind(
                config,
                SectionFists,
                "FistSecondaryDamageMultiplier",
                2.0f,
                "Base damage multiplier for Fist/Claw secondary kick attack (2.0x to deliver 2x primary hit damage).",
                order: 20,
                isAdvanced: true,
                legacySections: LegacyFists
            );
            FistSecondaryCleave = Bind(
                config,
                SectionFists,
                "FistSecondaryCleave",
                0.375f,
                "Cleave efficiency factor for Fist secondary kick attack.",
                order: 10,
                isAdvanced: true,
                legacySections: LegacyFists
            );
        }
    }
}
