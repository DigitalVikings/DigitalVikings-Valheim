using System;
using System.Collections.Generic;
using VikingLib.Combat;
using VikingLib.Combat.Defense;

namespace VikingFoes.Core
{
    /// <summary>
    /// Declarative combat and stat override definition for a creature prefab.
    /// </summary>
    public class FoeDefinition
    {
        public string PrefabName { get; }

        /// <summary>
        /// Variant prefab names that share this foe's combat immunities, defenses, poise, cleave, and flinch rules.
        /// </summary>
        public List<string> VariantPrefabs { get; } = new();

        /// <summary>
        /// True if this creature is bloodless and immune to bleed status effects.
        /// </summary>
        public bool IsBloodless { get; set; }

        /// <summary>
        /// True if this creature is immune to concussion/poise stagger buildup.
        /// </summary>
        public bool IsConcussionImmune { get; set; }

        /// <summary>
        /// True if this creature is immune to Exposed weak-point openings.
        /// </summary>
        public bool IsExposeImmune { get; set; }

        /// <summary>
        /// Optional explicit flinch eligibility override (null = use VikingLib default heuristic).
        /// </summary>
        public bool? CanFlinch { get; set; }

        /// <summary>
        /// Optional custom HP breakpoints for pain flinching (null = use VikingLib defaults 0.75, 0.50, 0.25).
        /// </summary>
        public float[]? FlinchBreakpoints { get; set; }

        /// <summary>
        /// Optional base health override at Level 1 (0 stars).
        /// If null, creature uses vanilla base health.
        /// </summary>
        public float? OverrideBaseHealth { get; set; }

        /// <summary>
        /// Optional physical damage type override (e.g. Slashing for Boar, Bludgeoning for Brute, Piercing for Serpent).
        /// When set, the creature's outgoing physical damage is converted to this type.
        /// </summary>
        public DamageType? PhysicalDamageOverride { get; set; }

        /// <summary>
        /// Optional outgoing damage multiplier (e.g. 0.75f for 25% damage reduction).
        /// Applied as a Tier 3 multiplier in VikingLib's DamagePipeline AttackerModifiers phase.
        /// </summary>
        public float? DamageMultiplier { get; set; }

        /// <summary>
        /// Continuous float damage resistance multipliers (e.g. Pierce = 1.25f for 25% extra pierce damage taken).
        /// Registered directly into VikingLib's EntityDefenseRegistry.
        /// </summary>
        public Dictionary<DamageType, float> Resistances { get; } = new();

        /// <summary>
        /// Base physical armor (default 0f).
        /// </summary>
        public float PhysicalArmor { get; set; } = 0f;

        /// <summary>
        /// Base elemental/magic armor (default 0f).
        /// </summary>
        public float MagicArmor { get; set; } = 0f;

        /// <summary>
        /// Optional decoupled poise threshold for CreatureStaggerTable.
        /// If null, creature uses VikingLib's calibrated defaults or synthesized curve.
        /// </summary>
        public float? PoiseThreshold { get; set; }

        /// <summary>
        /// Stagger duration multiplier (default 1.0f).
        /// </summary>
        public float StaggerDurationMultiplier { get; set; } = 1.0f;

        /// <summary>
        /// Whether this creature has native Unity stagger animation clips (false triggers artificial stun).
        /// </summary>
        public bool HasNativeAnimation { get; set; } = true;

        /// <summary>
        /// Optional multi-target cleave ratio (e.g. 1.0f for 100% cleave, meaning unmitigated damage across all targets).
        /// If null, creature uses VikingLib's default table (bosses & large behemoths receive 100%, others receive 0.375f).
        /// </summary>
        public float? Cleave { get; set; }

        /// <summary>
        /// Status afflictions inflicted by this foe upon striking a target.
        /// Applied via DamagePipeline.ApplyOnHitStatus.
        /// </summary>
        public List<FoeStatusAffliction> OnHitAfflictions { get; } = new();

        public FoeDefinition(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName))
                throw new ArgumentException("PrefabName cannot be null or whitespace", nameof(prefabName));

            PrefabName = prefabName.Trim();
        }

        public FoeDefinition SetBaseHealth(float health)
        {
            OverrideBaseHealth = health;
            return this;
        }

        public FoeDefinition SetPhysicalDamageType(DamageType type)
        {
            PhysicalDamageOverride = type;
            return this;
        }

        public FoeDefinition SetDamageMultiplier(float multiplier)
        {
            DamageMultiplier = Math.Max(0f, multiplier);
            return this;
        }

        public FoeDefinition SetResistance(DamageType type, float multiplier)
        {
            Resistances[type] = multiplier;
            return this;
        }

        public FoeDefinition SetPoiseThreshold(float threshold, float durationMultiplier = 1.0f, bool hasNativeAnimation = true)
        {
            PoiseThreshold = threshold;
            StaggerDurationMultiplier = durationMultiplier;
            HasNativeAnimation = hasNativeAnimation;
            return this;
        }

        public FoeDefinition SetCleave(float cleave)
        {
            Cleave = Math.Max(0f, Math.Min(1.0f, cleave));
            return this;
        }

        public FoeDefinition AddOnHitAffliction(string effectNameOrId, float value, float duration, float chance = 1.0f)
        {
            OnHitAfflictions.Add(new FoeStatusAffliction(effectNameOrId, value, duration, chance));
            return this;
        }

        public FoeDefinition WithVariants(params string[] variants)
        {
            if (variants == null) return this;
            foreach (var v in variants)
            {
                if (!string.IsNullOrWhiteSpace(v))
                {
                    VariantPrefabs.Add(v.Trim());
                }
            }
            return this;
        }

        public FoeDefinition SetBloodless(bool value = true)
        {
            IsBloodless = value;
            return this;
        }

        public FoeDefinition SetConcussionImmune(bool value = true)
        {
            IsConcussionImmune = value;
            return this;
        }

        public FoeDefinition SetExposeImmune(bool value = true)
        {
            IsExposeImmune = value;
            return this;
        }

        public FoeDefinition SetFlinchImmune()
        {
            CanFlinch = false;
            return this;
        }

        public FoeDefinition SetCanFlinch(bool value)
        {
            CanFlinch = value;
            return this;
        }

        public FoeDefinition SetFlinchBreakpoints(params float[] breakpoints)
        {
            FlinchBreakpoints = breakpoints;
            return this;
        }

        /// <summary>
        /// Converts this definition into a VikingLib EntityDefenseData instance for EntityDefenseRegistry.
        /// </summary>
        public EntityDefenseData ToEntityDefenseData()
        {
            var data = new EntityDefenseData(PhysicalArmor, MagicArmor);
            foreach (var kvp in Resistances)
            {
                data.Resistances[kvp.Key] = kvp.Value;
            }
            return data;
        }
    }

    /// <summary>
    /// Declarative status affliction triggered when a foe lands a hit.
    /// Evaluated in Phase 6 (PostHitProcs) via DamagePipeline.ApplyOnHitStatus.
    /// </summary>
    public class FoeStatusAffliction
    {
        public string EffectNameOrId { get; }
        public float Value { get; }
        public float Duration { get; }
        public float Chance { get; }

        public FoeStatusAffliction(string effectNameOrId, float value, float duration, float chance = 1.0f)
        {
            if (string.IsNullOrWhiteSpace(effectNameOrId))
                throw new ArgumentException("EffectNameOrId cannot be null or whitespace", nameof(effectNameOrId));

            EffectNameOrId = effectNameOrId.Trim();
            Value = value;
            Duration = duration;
            Chance = Math.Max(0f, Math.Min(1.0f, chance));
        }
    }
}
