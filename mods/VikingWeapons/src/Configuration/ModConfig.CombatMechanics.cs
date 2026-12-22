using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionCombatMechanics = "02 - Combat Mechanics";
        private const string LegacySectionCombatOverhaul = "12 - Combat Overhaul";

        public static ConfigEntry<bool> EnableCombatOverhaul = null!;
        public static ConfigEntry<bool> OverhaulStaggerEnabled = null!;
        public static ConfigEntry<bool> OverhaulSlashBleedEnabled = null!;
        public static ConfigEntry<bool> OverhaulPierceExposedEnabled = null!;
        public static ConfigEntry<bool> OverhaulFlinchEnabled = null!;
        public static ConfigEntry<CleaveScalingMode> OverhaulCleaveMode = null!;
        public static ConfigEntry<PoisonModel> OverhaulPoisonModel = null!;
        public static ConfigEntry<float> OverhaulPoisonStackDuration = null!;

        private static void InitCombatMechanics(ConfigFile config)
        {
            EnableCombatOverhaul = Bind(
                config,
                SectionCombatMechanics,
                "EnableCombatOverhaul",
                true,
                "Master toggle registering the DigitalVikings Combat Overhaul preset into VikingLib's CombatRulesRegistry.",
                order: 100,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulStaggerEnabled = Bind(
                config,
                SectionCombatMechanics,
                "StaggerOverhaulEnabled",
                true,
                "Enables decoupled Blunt poise/stagger, Slash bleed, Pierce Exposed openings, and pure crowd-control stagger (1.0x damage).",
                order: 95,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulSlashBleedEnabled = Bind(
                config,
                SectionCombatMechanics,
                "EnableSlashBleed",
                true,
                "Player slash attacks apply post-mitigation bleed instead of poise damage.",
                order: 92,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulPierceExposedEnabled = Bind(
                config,
                SectionCombatMechanics,
                "EnablePierceExposed",
                true,
                "Missed enemy attacks, parries, and full staggers apply Exposed; melee and ranged Pierce consume it for a deterministic critical hit.",
                order: 91,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulFlinchEnabled = Bind(
                config,
                SectionCombatMechanics,
                "FlinchEnabled",
                true,
                "Crossing creature HP pain breakpoints (75%, 50%, 25%) mid-attack cleanly interrupts their active swing.",
                order: 90,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulCleaveMode = Bind(
                config,
                SectionCombatMechanics,
                "CleaveScalingMode",
                CleaveScalingMode.Geometric,
                "Multi-target cleave scaling formula registered into VikingLib.",
                order: 70,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulPoisonModel = Bind(
                config,
                SectionCombatMechanics,
                "PoisonModel",
                PoisonModel.MultiSliceStacking,
                "Poison damage-over-time stacking behavior (MultiSliceStacking = independent stacking venom slices; VanillaStrongestWins = overwrite only if stronger).",
                order: 60,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
            OverhaulPoisonStackDuration = Bind(
                config,
                SectionCombatMechanics,
                "PoisonStackDuration",
                10.0f,
                "Duration applied to each stacking poison slice when PoisonModel is MultiSliceStacking (s).",
                order: 59,
                acceptableValues: new AcceptableValueRange<float>(2.0f, 30.0f),
                isAdvanced: true,
                legacySections: new[] { LegacySectionCombatOverhaul }
            );
        }
    }
}
