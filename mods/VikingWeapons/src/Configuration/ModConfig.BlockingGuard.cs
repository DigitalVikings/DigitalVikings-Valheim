using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionBlockingGuard = "03 - Blocking & Guard";
        private const string LegacySectionShields = "11 - Shields";
        private const string LegacySectionShieldsOld = "9. Shields";

        public static ConfigEntry<bool> ShieldOverhaulEnabled = null!;
        public static ConfigEntry<BlockMitigationModel> OverhaulBlockModel = null!;
        public static ConfigEntry<bool> OverhaulParryStanceEnabled = null!;
        public static ConfigEntry<bool> OverhaulGuardStaminaEnabled = null!;
        public static ConfigEntry<bool> OverhaulShieldPoiseRetaliationEnabled = null!;
        public static ConfigEntry<float> TowerShieldMovementModifier = null!;

        public static ConfigEntry<float> OverhaulShieldBlockPoiseRatio = null!;
        public static ConfigEntry<float> OverhaulShieldParryPoiseMultiplier = null!;
        public static ConfigEntry<float> OverhaulWeaponParryPoiseMultiplier = null!;
        public static ConfigEntry<float> OverhaulGuardRaiseLight = null!;
        public static ConfigEntry<float> OverhaulGuardRaiseMedium = null!;
        public static ConfigEntry<float> OverhaulGuardRaiseHeavy = null!;
        public static ConfigEntry<float> OverhaulGuardHoldLight = null!;
        public static ConfigEntry<float> OverhaulGuardHoldMedium = null!;
        public static ConfigEntry<float> OverhaulGuardHoldHeavy = null!;

        private static void InitBlockingGuard(ConfigFile config)
        {
            ShieldOverhaulEnabled = Bind(
                config,
                SectionBlockingGuard,
                "ShieldOverhaulEnabled",
                true,
                "Enables shield archetype adjustments, including movement speed penalty calibrations for Tower Shields.",
                order: 100,
                legacySections: new[] { LegacySectionShields, LegacySectionShieldsOld }
            );
            OverhaulBlockModel = Bind(
                config,
                SectionBlockingGuard,
                "BlockMitigationModel",
                BlockMitigationModel.Linear,
                "Block formula registered into VikingLib (Linear = GroupBudgetCap with proportional spillover; VanillaPiecewise = native threshold curve).",
                order: 95,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulParryStanceEnabled = Bind(
                config,
                SectionBlockingGuard,
                "ParryStanceEnabled",
                true,
                "Raising a parry-capable guard (Tower Shields excluded by default) grants the short-lived SE_ParryStance buff.",
                order: 92,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardStaminaEnabled = Bind(
                config,
                SectionBlockingGuard,
                "GuardStaminaEnabled",
                true,
                "Replaces hit-time block stamina drain with upfront Raise Guard cost and continuous Hold Guard drain (pausing regen while held).",
                order: 90,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulShieldPoiseRetaliationEnabled = Bind(
                config,
                SectionBlockingGuard,
                "ShieldPoiseRetaliationEnabled",
                true,
                "Allows passive shield blocks to deal retaliatory poise damage back to melee attackers.",
                order: 88,
                legacySections: new[] { LegacySectionShields, LegacySectionShieldsOld }
            );
            TowerShieldMovementModifier = Bind(
                config,
                SectionBlockingGuard,
                "TowerShieldMovementModifier",
                -0.25f,
                "Movement speed modifier applied while carrying a Tower Shield (default -0.25 = -25% speed).",
                order: 70,
                legacySections: new[] { LegacySectionShields, LegacySectionShieldsOld }
            );

            // Advanced tuning
            OverhaulShieldBlockPoiseRatio = Bind(
                config,
                SectionBlockingGuard,
                "ShieldBlockPoiseRatio",
                0.15f,
                "Fraction of effective shield block power dealt as retaliatory poise damage on a passive melee block (x).",
                order: 65,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 2.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionShields, LegacySectionShieldsOld }
            );
            OverhaulShieldParryPoiseMultiplier = Bind(
                config,
                SectionBlockingGuard,
                "ShieldParryPoiseMultiplier",
                0.5f,
                "Multiplier applied to shield parry power when calculating retaliatory poise damage on a timed parry (x).",
                order: 64,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 5.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionShields, LegacySectionShieldsOld }
            );
            OverhaulWeaponParryPoiseMultiplier = Bind(
                config,
                SectionBlockingGuard,
                "WeaponParryPoiseMultiplier",
                0.35f,
                "Multiplier applied to weapon parry power when calculating retaliatory poise damage on a timed parry (x).",
                order: 63,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 5.0f),
                isAdvanced: true
            );
            OverhaulGuardRaiseLight = Bind(
                config,
                SectionBlockingGuard,
                "GuardRaiseStaminaLight",
                2.0f,
                "Upfront stamina cost to raise guard with light blockers (stamina).",
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 50.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardRaiseMedium = Bind(
                config,
                SectionBlockingGuard,
                "GuardRaiseStaminaMedium",
                4.0f,
                "Upfront stamina cost to raise guard with medium blockers (stamina).",
                order: 49,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 50.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardRaiseHeavy = Bind(
                config,
                SectionBlockingGuard,
                "GuardRaiseStaminaHeavy",
                8.0f,
                "Upfront stamina cost to raise guard with heavy blockers (stamina).",
                order: 48,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 50.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardHoldLight = Bind(
                config,
                SectionBlockingGuard,
                "GuardHoldStaminaLight",
                1.0f,
                "Continuous stamina drain while holding guard with light blockers (stamina/s).",
                order: 45,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 20.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardHoldMedium = Bind(
                config,
                SectionBlockingGuard,
                "GuardHoldStaminaMedium",
                2.0f,
                "Continuous stamina drain while holding guard with medium blockers (stamina/s).",
                order: 44,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 20.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulGuardHoldHeavy = Bind(
                config,
                SectionBlockingGuard,
                "GuardHoldStaminaHeavy",
                3.0f,
                "Continuous stamina drain while holding guard with heavy blockers (stamina/s).",
                order: 43,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 20.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
        }
    }
}
