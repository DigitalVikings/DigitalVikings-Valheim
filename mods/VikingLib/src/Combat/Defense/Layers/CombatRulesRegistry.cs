#nullable enable
using System;
using System.Collections.Generic;
using VikingLib.Configuration;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Declarative nullable override bundle allowing downstream mods (such as VikingWeapons)
    /// to opt into opinionated combat rules on top of VikingLib's hardcoded vanilla-faithful defaults.
    /// </summary>
    public sealed class CombatRulesOverride
    {
        public BlockMitigationModel? BlockModel { get; set; }
        public ArmorMitigationModel? ArmorModel { get; set; }
        public float? ArmorScaleConstant { get; set; }
        public float? ElementalArmorAbsorptionRatio { get; set; }
        public CleaveScalingMode? CleaveMode { get; set; }
        public bool? TerrainReducesCleaveDamage { get; set; }
        public bool? StaggerOverhaulEnabled { get; set; }
        public bool? EnemyPhysicalInflictsStagger { get; set; }
        public bool? EnableSlashBleed { get; set; }
        public float? SlashBleedPercent { get; set; }
        public BleedRefreshModel? BleedRefreshMode { get; set; }
        public float? BleedMaxDpsAbsolute { get; set; }
        public float? BleedMaxDpsMaxHealthRatio { get; set; }
        public bool? EnablePierceExposed { get; set; }
        public bool? FlinchEnabled { get; set; }
        public float? ExposedPierceMultiplier { get; set; }
        public float? ExposedDurationSeconds { get; set; }
        public float? UnawarePierceMultiplier { get; set; }
        public float? BlockImpactToPoiseRatio { get; set; }
        public float? StaggerLingerSeconds { get; set; }
        public float? StaggerDecayRate { get; set; }
        public float? StaggerDropoffSeconds { get; set; }
        public float? StaggerThresholdMultiplier { get; set; }
        public float? CreatureStaggerCoefficient { get; set; }
        public float? StaggerDurationSeconds { get; set; }
        public bool? ShieldPoiseRetaliationEnabled { get; set; }
        public float? ShieldBlockPoiseRatio { get; set; }
        public float? ShieldParryPoiseMultiplier { get; set; }
        public float? WeaponParryPoiseMultiplier { get; set; }
        public bool? ParryStanceEnabled { get; set; }
        public bool? LayeredDurabilityEnabled { get; set; }
        public float? ShieldWearAtFullBlock { get; set; }
        public float? WeaponBlockWearMultiplier { get; set; }
        public float? ArmorHardHitsToBreak { get; set; }
        public float? ArmorWearRatio { get; set; }
        public bool? WorldObjectToolWearEnabled { get; set; }
        public PoisonModel? PoisonMode { get; set; }
        public float? PoisonStackDurationSeconds { get; set; }
        public float? PoisonTickIntervalSeconds { get; set; }
    }

    /// <summary>
    /// Resolves effective combat rules with precedence:
    /// Registered downstream mod overrides (last non-null wins) -&gt; hardcoded vanilla-faithful defaults.
    /// </summary>
    public static class CombatRulesRegistry
    {
        private sealed class Entry
        {
            public string OwnerId;
            public CombatRulesOverride Rules;

            public Entry(string ownerId, CombatRulesOverride rules)
            {
                OwnerId = ownerId;
                Rules = rules;
            }
        }

        private static readonly List<Entry> _overrides = new();
        private static readonly object _lock = new();

        public static void RegisterOverride(string ownerId, CombatRulesOverride rules)
        {
            if (string.IsNullOrWhiteSpace(ownerId) || rules == null) return;
            lock (_lock)
            {
                _overrides.RemoveAll(e => string.Equals(e.OwnerId, ownerId, StringComparison.OrdinalIgnoreCase));
                _overrides.Add(new Entry(ownerId, rules));
            }
        }

        public static void UnregisterOverride(string ownerId)
        {
            if (string.IsNullOrWhiteSpace(ownerId)) return;
            lock (_lock)
            {
                _overrides.RemoveAll(e => string.Equals(e.OwnerId, ownerId, StringComparison.OrdinalIgnoreCase));
            }
        }

        public static IReadOnlyList<string> GetActiveOverrideOwners()
        {
            lock (_lock)
            {
                var list = new List<string>(_overrides.Count);
                for (int i = 0; i < _overrides.Count; i++)
                {
                    list.Add(_overrides[i].OwnerId);
                }
                return list;
            }
        }

        private static T Resolve<T>(Func<CombatRulesOverride, T?> selector, T fallback) where T : struct
        {
            lock (_lock)
            {
                for (int i = _overrides.Count - 1; i >= 0; i--)
                {
                    T? val = selector(_overrides[i].Rules);
                    if (val.HasValue) return val.Value;
                }
            }
            return fallback;
        }

        public static BlockMitigationModel BlockModel =>
            Resolve(r => r.BlockModel, BlockMitigationModel.VanillaPiecewise);

        public static ArmorMitigationModel ArmorModel =>
            Resolve(r => r.ArmorModel, ArmorMitigationModel.VanillaPiecewise);

        public static float ArmorScaleConstant =>
            Resolve(r => r.ArmorScaleConstant, 60.0f);

        public static float ElementalArmorAbsorptionRatio =>
            Resolve(r => r.ElementalArmorAbsorptionRatio, 1.0f);

        public static CleaveScalingMode CleaveMode =>
            Resolve(r => r.CleaveMode, CleaveScalingMode.Vanilla);

        public static bool TerrainReducesCleaveDamage =>
            Resolve(r => r.TerrainReducesCleaveDamage, true);

        public static bool StaggerOverhaulEnabled =>
            Resolve(r => r.StaggerOverhaulEnabled, false);

        public static bool EnemyPhysicalInflictsStagger =>
            Resolve(r => r.EnemyPhysicalInflictsStagger, true);

        public static bool EnableSlashBleed =>
            Resolve(r => r.EnableSlashBleed, true);

        public static float SlashBleedPercent =>
            Resolve(r => r.SlashBleedPercent, 0.25f);

        public static BleedRefreshModel BleedRefreshMode =>
            Resolve(r => r.BleedRefreshMode, BleedRefreshModel.SeverityGatedRefresh);

        public static float BleedMaxDpsAbsolute =>
            Resolve(r => r.BleedMaxDpsAbsolute, 100.0f);

        public static float BleedMaxDpsMaxHealthRatio =>
            Resolve(r => r.BleedMaxDpsMaxHealthRatio, 0.05f);

        public static bool EnablePierceExposed =>
            Resolve(r => r.EnablePierceExposed, true);

        public static bool FlinchEnabled =>
            Resolve(r => r.FlinchEnabled, true);

        public static float ExposedPierceMultiplier =>
            Resolve(r => r.ExposedPierceMultiplier, 1.5f);

        public static float ExposedDurationSeconds =>
            Resolve(r => r.ExposedDurationSeconds, 4.0f);

        public static float UnawarePierceMultiplier =>
            Resolve(r => r.UnawarePierceMultiplier, 2.0f);

        public static float BlockImpactToPoiseRatio =>
            Resolve(r => r.BlockImpactToPoiseRatio, 0.35f);

        public static float StaggerLingerSeconds =>
            Resolve(r => r.StaggerLingerSeconds, 8.0f);

        public static float StaggerDecayRate =>
            Resolve(r => r.StaggerDecayRate, 0.15f);

        public static float StaggerDropoffSeconds =>
            Resolve(r => r.StaggerDropoffSeconds, 30.0f);

        public static float StaggerThresholdMultiplier =>
            Resolve(r => r.StaggerThresholdMultiplier, 1.0f);

        public static float CreatureStaggerCoefficient =>
            Resolve(r => r.CreatureStaggerCoefficient, 6.0f);

        public static float StaggerDurationSeconds =>
            Resolve(r => r.StaggerDurationSeconds, 5.0f);

        public static bool ShieldPoiseRetaliationEnabled =>
            Resolve(r => r.ShieldPoiseRetaliationEnabled, true);

        public static float ShieldBlockPoiseRatio =>
            Resolve(r => r.ShieldBlockPoiseRatio, 0.15f);

        public static float ShieldParryPoiseMultiplier =>
            Resolve(r => r.ShieldParryPoiseMultiplier, 0.5f);

        public static float WeaponParryPoiseMultiplier =>
            Resolve(r => r.WeaponParryPoiseMultiplier, 0.35f);

        public static bool ParryStanceEnabled =>
            Resolve(r => r.ParryStanceEnabled, true);

        public static bool LayeredDurabilityEnabled =>
            Resolve(r => r.LayeredDurabilityEnabled, false);

        public static float ShieldWearAtFullBlock =>
            Resolve(r => r.ShieldWearAtFullBlock, 2.0f);

        public static float WeaponBlockWearMultiplier =>
            Resolve(r => r.WeaponBlockWearMultiplier, 2.0f);

        public static float ArmorHardHitsToBreak =>
            Resolve(r => r.ArmorHardHitsToBreak, 50.0f);

        public static float? ArmorWearRatio
        {
            get
            {
                lock (_lock)
                {
                    for (int i = _overrides.Count - 1; i >= 0; i--)
                    {
                        float? val = _overrides[i].Rules.ArmorWearRatio;
                        if (val.HasValue) return val.Value;
                    }
                }
                return null;
            }
        }

        public static bool WorldObjectToolWearEnabled =>
            Resolve(r => r.WorldObjectToolWearEnabled, false);

        public static PoisonModel PoisonMode =>
            Resolve(r => r.PoisonMode, PoisonModel.VanillaStrongestWins);

        public static float PoisonStackDurationSeconds =>
            Resolve(r => r.PoisonStackDurationSeconds, 10.0f);

        public static float PoisonTickIntervalSeconds =>
            Resolve(r => r.PoisonTickIntervalSeconds, 1.0f);
    }
}
