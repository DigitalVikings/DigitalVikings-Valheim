using BepInEx.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionShields = "11 - Shields";

        public static ConfigEntry<bool> ShieldOverhaulEnabled = null!;
        public static ConfigEntry<bool> ShieldPoiseRetaliationEnabled = null!;
        public static ConfigEntry<float> TowerShieldMovementModifier = null!;
        public static ConfigEntry<float> ShieldBlockPoiseRatio = null!;
        public static ConfigEntry<float> ShieldParryPoiseMultiplier = null!;

        private static void InitShields(ConfigFile config)
        {
            ShieldOverhaulEnabled = Bind(
                config,
                SectionShields,
                "ShieldOverhaulEnabled",
                true,
                "Enables shield adjustments, including movement speed penalty calibrations for Tower Shields and retaliatory poise mechanics.",
                order: 100,
                legacySection: "9. Shields"
            );
            ShieldPoiseRetaliationEnabled = Bind(
                config,
                SectionShields,
                "ShieldPoiseRetaliationEnabled",
                true,
                "If true, blocking attacks with any shield retaliates with poise damage against the attacker (tower shields build up poise steadily over repeated blocks; non-tower shields retaliate modestly on block and burst heavily on timed parry).",
                order: 90,
                legacySection: "9. Shields"
            );
            TowerShieldMovementModifier = Bind(
                config,
                SectionShields,
                "TowerShieldMovementModifier",
                -0.25f,
                "Movement speed modifier applied while carrying a Tower Shield (default -0.25 = -25% speed, compensating for steady block poise retaliation and massive defense).",
                order: 70,
                legacySection: "9. Shields"
            );
            ShieldBlockPoiseRatio = Bind(
                config,
                SectionShields,
                "ShieldBlockPoiseRatio",
                0.15f,
                "Ratio of shield block power converted to retaliatory poise damage when successfully blocking an attack with any shield.",
                order: 60,
                legacySection: "9. Shields"
            );
            ShieldParryPoiseMultiplier = Bind(
                config,
                SectionShields,
                "ShieldParryPoiseMultiplier",
                2.5f,
                "Multiplier applied to shield block power when executing a timed parry with parry-capable shields (amplified further by the shield's timed block bonus and parry poise stat).",
                order: 50,
                legacySection: "9. Shields"
            );
        }
    }
}
