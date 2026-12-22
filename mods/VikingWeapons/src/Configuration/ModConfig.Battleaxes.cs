using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionBattleaxes = "07 - Battleaxes (2H)";
        private static readonly string[] LegacyBattleaxes = { "04 - Battleaxes (2H)", "2. Battleaxes" };

        public static ConfigEntry<bool> BattleaxeOverhaulEnabled = null!;
        public static ConfigEntry<bool> BattleaxeSecondaryDamageTypeBlunt = null!;
        public static ConfigEntry<float> BattleaxePrimaryCleave = null!;
        public static ConfigEntry<float> BattleaxeDamageMultiplier = null!;
        public static ConfigEntry<float> BattleaxeFinisherMultiplier = null!;
        public static ConfigEntry<float> BattleaxePrimaryStaggerMultiplier = null!;
        public static ConfigEntry<float> BattleaxePrimaryKnockbackMultiplier = null!;
        public static ConfigEntry<float> BattleaxeSecondaryDamageMultiplier = null!;
        public static ConfigEntry<float> BattleaxeSecondaryStaggerMultiplier = null!;
        public static ConfigEntry<float> BattleaxeSecondaryKnockbackMultiplier = null!;

        private static void InitBattleaxes(ConfigFile config)
        {
            BattleaxeOverhaulEnabled = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeOverhaulEnabled",
                true,
                "Enables the Battleaxe archetype overhaul.",
                order: 100,
                legacySections: LegacyBattleaxes
            );
            BattleaxeSecondaryDamageTypeBlunt = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeSecondaryDamageTypeBlunt",
                true,
                "Converts Battleaxe secondary attack damage to Blunt.",
                order: 85,
                legacySections: LegacyBattleaxes
            );
            BattleaxePrimaryCleave = Bind(
                config,
                SectionBattleaxes,
                "BattleaxePrimaryCleave",
                0.40f,
                "Cleave efficiency factor for Battleaxe primary attacks (default 40%).",
                order: 80,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxeDamageMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeDamageMultiplier",
                1.10f,
                "Base damage step multiplier for Battleaxe primary swings (1.10x).",
                order: 75,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxeFinisherMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeFinisherMultiplier",
                2.20f,
                "Base damage step multiplier for Battleaxe combo finisher (2.20x).",
                order: 70,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxePrimaryStaggerMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxePrimaryStaggerMultiplier",
                1.00f,
                "Stagger multiplier for Battleaxe primary swings relative to damage dealt (default 1.00x; slash does not inflict stagger).",
                order: 65,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxePrimaryKnockbackMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxePrimaryKnockbackMultiplier",
                1.00f,
                "Force multiplier for Battleaxe primary swings relative to weapon base attack force (default 1.00x).",
                order: 60,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxeSecondaryDamageMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeSecondaryDamageMultiplier",
                0.60f,
                "Damage multiplier for Battleaxe secondary attack push jab (0.60x).",
                order: 55,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxeSecondaryStaggerMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeSecondaryStaggerMultiplier",
                4.00f,
                "Stagger multiplier for Battleaxe secondary attack push jab relative to damage dealt (default 4.00x).",
                order: 50,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
            BattleaxeSecondaryKnockbackMultiplier = Bind(
                config,
                SectionBattleaxes,
                "BattleaxeSecondaryKnockbackMultiplier",
                2.00f,
                "Force multiplier for Battleaxe secondary attack push jab relative to weapon base attack force (default 2.00x delivers 140 push force).",
                order: 45,
                isAdvanced: true,
                legacySections: LegacyBattleaxes
            );
        }
    }
}
