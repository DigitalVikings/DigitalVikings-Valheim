#nullable enable
using System;
using VikingLib.Combat;
using VikingLib.Combat.Attacks;

namespace VikingWeapons.Families
{
    /// <summary>
    /// Pure-C# snapshot of VikingWeapons tuning parameters (zero Unity/BepInEx dependencies).
    /// Compiled directly by both VikingWeapons (populated from ModConfig at runtime) and
    /// TooltipPreviewer (using the canonical defaults) so preview and game never drift.
    /// </summary>
    public sealed class WeaponFamilyTuning
    {
        // Swords
        public float SwordPrimaryCleave { get; set; } = 0.25f;
        public float SwordDamageMultiplier { get; set; } = 1.10f;
        public float SwordFinisherMultiplier { get; set; } = 2.20f;
        public float SwordSecondaryDamageMultiplier { get; set; } = 3.0f;
        public float SwordSecondaryCleave { get; set; } = 0.25f;
        public bool SwordSecondaryPierce { get; set; } = true;
        public bool SwordRiposteEnabled { get; set; } = true;
        public float SwordRiposteWindowSeconds { get; set; } = 2.5f;
        public float SwordRiposteSpeedMultiplier { get; set; } = 1.4f;
        public float SwordRiposteDamageMultiplier { get; set; } = 1.35f;

        // 1H Axes
        public float AxePrimaryCleave { get; set; } = 0.35f;
        public float AxeFinisherMultiplier { get; set; } = 2.0f;
        public float AxeSecondaryDamageMultiplier { get; set; } = 1.6f;
        public float AxeSecondaryCleave { get; set; } = 0.20f;
        public float AxeSecondaryLogChopMultiplier { get; set; } = 1.4f;

        // 2H Battleaxes
        public bool BattleaxeSecondaryDamageTypeBlunt { get; set; } = true;
        public float BattleaxePrimaryCleave { get; set; } = 0.40f;
        public float BattleaxeDamageMultiplier { get; set; } = 1.10f;
        public float BattleaxeFinisherMultiplier { get; set; } = 2.20f;
        public float BattleaxePrimaryStaggerMultiplier { get; set; } = 1.00f;
        public float BattleaxeSecondaryDamageMultiplier { get; set; } = 0.60f;
        public float BattleaxeSecondaryStaggerMultiplier { get; set; } = 4.00f;

        // 1H Maces / Clubs
        public float ClubPrimaryCleave { get; set; } = 0.375f;
        public float ClubDamageMultiplier { get; set; } = 1.0f;
        public float ClubFinisherMultiplier { get; set; } = 2.0f;
        public float ClubSecondaryDamageMultiplier { get; set; } = 1.5f;
        public float ClubSecondaryCleave { get; set; } = 0.375f;
        public float ClubSecondaryStaggerMultiplier { get; set; } = 2.0f;
        public float ClubSecondaryStaggerDamageMultiplier { get; set; } = 3.0f;

        // 2H Sledges
        public float SledgeSecondaryDamageRatio { get; set; } = 0.6f;

        // Polearms (Atgeirs)
        public bool PolearmSecondarySlashDamage { get; set; } = true;
        public float PolearmSecondaryDamageMultiplier { get; set; } = 2.0f;
        public float PolearmSecondaryCleave { get; set; } = 0.40f;

        // 1H Spears
        public float SpearPrimaryReach { get; set; } = 1.9f;

        // 1H Knives
        public bool KnifePrimarySlashDamage { get; set; } = true;
        public bool KnifeFinisherPierceDamage { get; set; } = true;
        public bool KnifeSecondaryPierceDamage { get; set; } = true;
        public float KnifePrimaryCleave { get; set; } = 0.375f;
        public float KnifeDamageMultiplier { get; set; } = 1.0f;
        public float KnifeFinisherMultiplier { get; set; } = 2.0f;
        public float KnifeSecondaryDamageMultiplier { get; set; } = 3.0f;
        public float KnifeSecondaryCleave { get; set; } = 0.375f;

        // Unarmed / Fist Weapons
        public bool FistSecondaryBluntDamage { get; set; } = true;
        public float FistPrimaryCleave { get; set; } = 0.375f;
        public float FistDamageMultiplier { get; set; } = 1.0f;
        public float FistSecondaryDamageMultiplier { get; set; } = 2.0f;
        public float FistSecondaryCleave { get; set; } = 0.375f;

        // Shields
        public float TowerShieldMovementModifier { get; set; } = -0.25f;

        public static WeaponFamilyTuning CreateDefaults() => new();
    }

    /// <summary>
    /// Single-source-of-truth pure-C# builders for all VikingWeapons family attack profiles and passive callouts.
    /// Shared directly by VikingWeapons (runtime) and TooltipPreviewer (offline).
    /// </summary>
    public static class WeaponFamilyProfiles
    {
        public static WeaponAttackProfile BuildSword1H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", t.SwordDamageMultiplier, t.SwordPrimaryCleave);
            profile.AddStep("primary_2", t.SwordDamageMultiplier, t.SwordPrimaryCleave);
            profile.AddStep("primary_3", t.SwordFinisherMultiplier, t.SwordPrimaryCleave);

            var sec = new AttackStepModifiers(t.SwordSecondaryDamageMultiplier, t.SwordSecondaryCleave);
            if (t.SwordSecondaryPierce) sec.OverrideDamageType = DamageType.Pierce;
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildAxe1H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", 1.0f, t.AxePrimaryCleave);
            profile.AddStep("primary_2", 1.0f, t.AxePrimaryCleave);
            profile.AddStep("primary_3", t.AxeFinisherMultiplier, t.AxePrimaryCleave);

            var sec = new AttackStepModifiers(t.AxeSecondaryDamageMultiplier, t.AxeSecondaryCleave)
            {
                OverrideDamageType = DamageType.Slash
            };
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildBattleaxe2H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", t.BattleaxeDamageMultiplier, t.BattleaxePrimaryCleave);
            profile.Steps["primary_1"].StaggerMultiplier = t.BattleaxePrimaryStaggerMultiplier;

            profile.AddStep("primary_2", t.BattleaxeDamageMultiplier, t.BattleaxePrimaryCleave);
            profile.Steps["primary_2"].StaggerMultiplier = t.BattleaxePrimaryStaggerMultiplier;

            profile.AddStep("primary_3", t.BattleaxeFinisherMultiplier, t.BattleaxePrimaryCleave);
            profile.Steps["primary_3"].StaggerMultiplier = t.BattleaxePrimaryStaggerMultiplier;

            var sec = new AttackStepModifiers(t.BattleaxeSecondaryDamageMultiplier, 0.375f);
            if (t.BattleaxeSecondaryDamageTypeBlunt) sec.OverrideDamageType = DamageType.Blunt;
            sec.SetMultiplier(DamageType.Chop, 0f);
            sec.StaggerMultiplier = t.BattleaxeSecondaryStaggerMultiplier;
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildMace1H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", t.ClubDamageMultiplier, t.ClubPrimaryCleave);
            profile.AddStep("primary_2", t.ClubDamageMultiplier, t.ClubPrimaryCleave);
            profile.AddStep("primary_3", t.ClubFinisherMultiplier, t.ClubPrimaryCleave);

            var sec = new AttackStepModifiers(t.ClubSecondaryDamageMultiplier, t.ClubSecondaryCleave)
            {
                StaggerMultiplier = t.ClubSecondaryStaggerMultiplier
            };
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildSledge2H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile { AddsSecondaryToPrefab = true };
            profile.AddStep("primary_1", 1.0f, 1.0f);

            var sec = new AttackStepModifiers(t.SledgeSecondaryDamageRatio, 0.375f)
            {
                OverrideDamageType = DamageType.Blunt,
                StaminaCost = 12f,
                StaggerMultiplier = 3.0f,
                AngleDegrees = 30f,
                ReachMeters = 2.5f,
                IsRanged = false,
                TraitLabel = "Haft Jab",
                TraitValue = $"{t.SledgeSecondaryDamageRatio:0.#}x Blunt"
            };
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildPolearm(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", 1.0f, 0.375f);
            profile.AddStep("primary_2", 1.0f, 0.375f);
            profile.AddStep("primary_3", 2.0f, 0.375f);

            var sec = new AttackStepModifiers(t.PolearmSecondaryDamageMultiplier, t.PolearmSecondaryCleave)
            {
                // PolearmOverhaul removes vanilla's 6x stagger on secondary spin in favor of massive knockback + Slash cleave
                StaggerMultiplier = 1.0f
            };
            if (t.PolearmSecondarySlashDamage) sec.OverrideDamageType = DamageType.Slash;
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildSpear1H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            var p1 = new AttackStepModifiers(1.0f, 0.375f);
            if (t.SpearPrimaryReach > 0f) p1.ReachMeters = t.SpearPrimaryReach;
            profile.Steps["primary_1"] = p1;

            var sec = new AttackStepModifiers(1.5f, 0f)
            {
                IsRanged = true
            };
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildKnife1H(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            var p1 = new AttackStepModifiers(t.KnifeDamageMultiplier, t.KnifePrimaryCleave);
            if (t.KnifePrimarySlashDamage) p1.OverrideDamageType = DamageType.Slash;
            profile.Steps["primary_1"] = p1;

            var p2 = new AttackStepModifiers(t.KnifeDamageMultiplier, t.KnifePrimaryCleave);
            if (t.KnifePrimarySlashDamage) p2.OverrideDamageType = DamageType.Slash;
            profile.Steps["primary_2"] = p2;

            var p3 = new AttackStepModifiers(t.KnifeFinisherMultiplier, t.KnifePrimaryCleave);
            if (t.KnifeFinisherPierceDamage) p3.OverrideDamageType = DamageType.Pierce;
            profile.Steps["primary_3"] = p3;

            var sec = new AttackStepModifiers(t.KnifeSecondaryDamageMultiplier, t.KnifeSecondaryCleave);
            if (t.KnifeSecondaryPierceDamage) sec.OverrideDamageType = DamageType.Pierce;
            profile.Steps["secondary"] = sec;
            return profile;
        }

        public static WeaponAttackProfile BuildUnarmedOrFist(WeaponFamilyTuning t)
        {
            var profile = new WeaponAttackProfile();
            profile.AddStep("primary_1", t.FistDamageMultiplier, t.FistPrimaryCleave);
            profile.AddStep("primary_2", t.FistDamageMultiplier, t.FistPrimaryCleave);

            var kick = new AttackStepModifiers(t.FistSecondaryDamageMultiplier, t.FistSecondaryCleave);
            if (t.FistSecondaryBluntDamage) kick.OverrideDamageType = DamageType.Blunt;
            profile.Steps["secondary"] = kick;
            return profile;
        }

        public static WeaponAttackProfile? TryBuildForFamily(string familyId, WeaponFamilyTuning t) =>
            (familyId ?? string.Empty).ToLowerInvariant() switch
            {
                "sword_1h" => BuildSword1H(t),
                "axe_1h" => BuildAxe1H(t),
                "battleaxe_2h" => BuildBattleaxe2H(t),
                "mace_1h" => BuildMace1H(t),
                "sledge_2h" => BuildSledge2H(t),
                "polearm" => BuildPolearm(t),
                "spear_1h" => BuildSpear1H(t),
                "knife_1h" => BuildKnife1H(t),
                "unarmed" or "fist_weapon" => BuildUnarmedOrFist(t),
                _ => null
            };

        public static (string Title, string Body, string? TargetAttack)? TryGetPassiveCallout(string familyId, WeaponFamilyTuning t) =>
            (familyId ?? string.Empty).ToLowerInvariant() switch
            {
                "sword_1h" when t.SwordRiposteEnabled => (
                    "Parry Riposte",
                    BuildRiposteBody(t),
                    "Secondary"),
                "axe_1h" when t.AxeSecondaryLogChopMultiplier > 1.01f => (
                    "Timber Cleave",
                    $"Deals {t.AxeSecondaryLogChopMultiplier:0.#}x chop damage to fallen logs.",
                    "Secondary"),
                "mace_1h" when t.ClubSecondaryStaggerDamageMultiplier > 1.01f => (
                    "Stagger Executioner",
                    $"Deals {t.ClubSecondaryStaggerDamageMultiplier:0.#}x damage to staggered targets.",
                    "Secondary"),
                _ => null
            };

        private static string BuildRiposteBody(WeaponFamilyTuning t)
        {
            int spdPct = (int)Math.Round((t.SwordRiposteSpeedMultiplier - 1f) * 100f, MidpointRounding.AwayFromZero);
            bool hasDmg = t.SwordRiposteDamageMultiplier > 1.001f;
            if (spdPct > 0 && hasDmg)
                return $"Parrying opens a {t.SwordRiposteWindowSeconds:0.#}s window for a +{spdPct}% faster, {t.SwordRiposteDamageMultiplier:0.##}x Pierce secondary thrust.";
            if (spdPct > 0)
                return $"Parrying opens a {t.SwordRiposteWindowSeconds:0.#}s window for a +{spdPct}% faster secondary thrust.";
            if (hasDmg)
                return $"Parrying opens a {t.SwordRiposteWindowSeconds:0.#}s window for a {t.SwordRiposteDamageMultiplier:0.##}x Pierce secondary thrust.";
            return $"Parrying opens a {t.SwordRiposteWindowSeconds:0.#}s window for a riposte secondary thrust.";
        }
    }
}
