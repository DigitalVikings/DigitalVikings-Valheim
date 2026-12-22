using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionArmorDurability = "04 - Armor & Durability";

        public static ConfigEntry<ArmorMitigationModel> OverhaulArmorModel = null!;
        public static ConfigEntry<bool> OverhaulLayeredDurabilityEnabled = null!;
        public static ConfigEntry<bool> OverhaulWorldObjectToolWearEnabled = null!;
        public static ConfigEntry<float> OverhaulArmorScaleConstant = null!;
        public static ConfigEntry<float> OverhaulElementalArmorAbsorptionRatio = null!;

        public static ConfigEntry<float> OverhaulShieldWearAtFullBlock = null!;
        public static ConfigEntry<float> OverhaulWeaponBlockWearMultiplier = null!;
        public static ConfigEntry<float> OverhaulArmorHardHitsToBreak = null!;

        private static void InitArmorDurability(ConfigFile config)
        {
            OverhaulArmorModel = Bind(
                config,
                SectionArmorDurability,
                "ArmorMitigationModel",
                ArmorMitigationModel.LinearEHP,
                "Armor formula registered into VikingLib (LinearEHP = asymptotic effective health scaling; VanillaPiecewise = native threshold curve).",
                order: 100,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulLayeredDurabilityEnabled = Bind(
                config,
                SectionArmorDurability,
                "LayeredDurabilityEnabled",
                true,
                "Replaces flat block wear and random-piece armor wear with normalized proportional durability wear.",
                order: 95,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulWorldObjectToolWearEnabled = Bind(
                config,
                SectionArmorDurability,
                "WorldObjectToolWearEnabled",
                true,
                "Enables reverse durability wear reactions across creatures, trees, rocks, destructibles, and build pieces, including Too-Hard wear and metallic clink SFX.",
                order: 92,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulArmorScaleConstant = Bind(
                config,
                SectionArmorDurability,
                "ArmorScaleConstant",
                60.0f,
                "Armor scale constant K for LinearEHP mode (armor). 60 armor grants +100% effective HP.",
                order: 70,
                acceptableValues: new AcceptableValueRange<float>(1.0f, 500.0f),
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulElementalArmorAbsorptionRatio = Bind(
                config,
                SectionArmorDurability,
                "ElementalArmorAbsorptionRatio",
                0.0f,
                "Ratio of body armor applied to elemental/magic damage (0.0 = Physical-only armor, 1.0 = vanilla parity).",
                order: 68,
                acceptableValues: new AcceptableValueRange<float>(0.0f, 1.0f),
                legacySections: new[] { LegacySectionCombatOverhaul }
            );

            // Advanced tuning
            OverhaulShieldWearAtFullBlock = Bind(
                config,
                SectionArmorDurability,
                "ShieldWearAtFullBlock",
                2.0f,
                "Normalized durability cost when a shield absorbs 100% of its Block Power (durability).",
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(0.1f, 25.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulWeaponBlockWearMultiplier = Bind(
                config,
                SectionArmorDurability,
                "WeaponBlockWearMultiplier",
                2.0f,
                "Durability wear multiplier when blocking with a weapon instead of a shield (x).",
                order: 49,
                acceptableValues: new AcceptableValueRange<float>(0.5f, 10.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulArmorHardHitsToBreak = Bind(
                config,
                SectionArmorDurability,
                "ArmorHardHitsToBreak",
                50.0f,
                "Approximate number of full-strength hits required to break un-tabulated armor pieces proportionally when using the fallback durability heuristic (hits).",
                order: 48,
                acceptableValues: new AcceptableValueRange<float>(5.0f, 500.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
        }
    }
}
