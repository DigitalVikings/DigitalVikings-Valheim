using System;
using UnityEngine;
using VikingFoes.Configuration;
using VikingFoes.Registries;
using VikingLib.Combat;
using VikingLib.Combat.Cleave;
using VikingLib.Combat.Defense;
using VikingLib.Combat.Stagger;

namespace VikingFoes.Integration
{
    /// <summary>
    /// Bridges VikingFoes creature definitions with VikingLib's DamagePipeline, EntityDefenseRegistry, and StaggerManager.
    /// </summary>
    public static class VikingLibIntegration
    {
        private static bool _initialized;

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            // 1. Register creature defenses (resistances & armor) into VikingLib's EntityDefenseRegistry
            RegisterDefenses();

            // 2. Register creature & inanimate object immunities (bloodless, concussion, exposed)
            RegisterImmunities();

            // 3. Register custom poise thresholds into VikingLib's CreatureStaggerTable
            RegisterPoiseProfiles();

            // 4. Register custom cleave ratios into VikingLib's CreatureCleaveTable
            RegisterCleaveProfiles();

            // 5. Wire FlinchManager providers to FoeRegistry
            FlinchManager.FlinchEligibilityProvider = character =>
            {
                string prefab = FoeRegistry.GetCleanPrefabName(character);
                return FoeRegistry.TryGet(prefab, out var def) ? def.CanFlinch : null;
            };
            FlinchManager.FlinchBreakpointsProvider = character =>
            {
                string prefab = FoeRegistry.GetCleanPrefabName(character);
                return FoeRegistry.TryGet(prefab, out var def) ? def.FlinchBreakpoints : null;
            };

            // 6. Register Phase 2 AttackerModifier to convert physical damage types via ctx.ConvertDamage
            DamagePipeline.RegisterAttackerModifier(100, HandleMonsterAttackerModifier);

            // 7. Register Phase 6 PostHitProcs to apply custom on-hit status afflictions via DamagePipeline.ApplyOnHitStatus
            DamagePipeline.RegisterHandler(DamagePhase.PostHitProcs, priority: 50, HandleMonsterPostHitProcs);

            VikingFoesPlugin.Log?.LogInfo("[VikingFoes] Successfully hooked VikingLib DamagePipeline, EntityDefenseRegistry, CreatureStaggerTable, CreatureCleaveTable, and FlinchManager.");
        }

        private static void RegisterDefenses()
        {
            foreach (var def in FoeRegistry.GetAll())
            {
                if (def.Resistances.Count > 0 || def.PhysicalArmor > 0f || def.MagicArmor > 0f)
                {
                    var defenseData = def.ToEntityDefenseData();
                    EntityDefenseRegistry.Register(def.PrefabName, defenseData);
                    foreach (var variant in def.VariantPrefabs)
                    {
                        EntityDefenseRegistry.Register(variant, defenseData);
                    }
                    VikingFoesPlugin.Log?.LogDebug($"[VikingFoes] Registered defense profile for '{def.PrefabName}' (+{def.VariantPrefabs.Count} variants) with {def.Resistances.Count} resistances.");
                }
            }
        }

        private static void RegisterImmunities()
        {
            foreach (var def in FoeRegistry.GetAll())
            {
                RegisterSingleImmunities(def.PrefabName, def);
                foreach (var variant in def.VariantPrefabs)
                {
                    RegisterSingleImmunities(variant, def);
                }
            }

            string[] inanimateSpawners = new[]
            {
                "Greydwarf_spawner",
                "Spawner_GreydwarfNest",
                "BonePileSpawner",
                "BonePileSpawner_swamp",
                "Spawner_BonePile"
            };

            foreach (var obj in inanimateSpawners)
            {
                EntityDefenseRegistry.RegisterBloodless(obj);
                EntityDefenseRegistry.RegisterConcussionImmune(obj);
                EntityDefenseRegistry.RegisterExposeImmune(obj);
            }
            VikingFoesPlugin.Log?.LogDebug($"[VikingFoes] Registered creature immunities and {inanimateSpawners.Length} inanimate spawner prefabs.");
        }

        private static void RegisterSingleImmunities(string prefabName, Core.FoeDefinition def)
        {
            if (def.IsBloodless) EntityDefenseRegistry.RegisterBloodless(prefabName);
            if (def.IsConcussionImmune) EntityDefenseRegistry.RegisterConcussionImmune(prefabName);
            if (def.IsExposeImmune) EntityDefenseRegistry.RegisterExposeImmune(prefabName);
        }

        private static void RegisterPoiseProfiles()
        {
            foreach (var def in FoeRegistry.GetAll())
            {
                if (def.PoiseThreshold.HasValue)
                {
                    CreatureStaggerTable.Register(
                        def.PrefabName,
                        def.PoiseThreshold.Value,
                        def.StaggerDurationMultiplier,
                        def.HasNativeAnimation
                    );
                    foreach (var variant in def.VariantPrefabs)
                    {
                        CreatureStaggerTable.Register(
                            variant,
                            def.PoiseThreshold.Value,
                            def.StaggerDurationMultiplier,
                            def.HasNativeAnimation
                        );
                    }
                    VikingFoesPlugin.Log?.LogDebug($"[VikingFoes] Registered poise profile for '{def.PrefabName}': Poise={def.PoiseThreshold.Value}, DurationMult={def.StaggerDurationMultiplier}x, NativeAnim={def.HasNativeAnimation}");
                }
            }
        }

        private static void RegisterCleaveProfiles()
        {
            foreach (var def in FoeRegistry.GetAll())
            {
                if (def.Cleave.HasValue)
                {
                    CreatureCleaveTable.Register(def.PrefabName, def.Cleave.Value);
                    foreach (var variant in def.VariantPrefabs)
                    {
                        CreatureCleaveTable.Register(variant, def.Cleave.Value);
                    }
                    VikingFoesPlugin.Log?.LogDebug($"[VikingFoes] Registered cleave profile for '{def.PrefabName}': Cleave={def.Cleave.Value * 100f:F0}%");
                }
            }
        }

        private static void HandleMonsterAttackerModifier(DamageContext ctx)
        {
            if (ModConfig.ModEnabled != null && !ModConfig.ModEnabled.Value) return;
            if (ctx.Attacker == null || ctx.Attacker.IsPlayer()) return;

            string prefab = FoeRegistry.GetCleanPrefabName(ctx.Attacker);
            if (!FoeRegistry.TryGet(prefab, out var def)) return;

            if (def.PhysicalDamageOverride.HasValue
                && (ModConfig.EnableThematicDamageTypes == null || ModConfig.EnableThematicDamageTypes.Value))
            {
                DamageType targetType = def.PhysicalDamageOverride.Value;
                DamageType[] physTypes = new[] { DamageType.Blunt, DamageType.Slash, DamageType.Pierce };

                foreach (var pt in physTypes)
                {
                    if (pt != targetType && ctx.GetDamage(pt) > 0.001f)
                    {
                        ctx.ConvertDamage(pt, targetType, 1.0f, $"{prefab} {targetType} Strike");
                    }
                }
            }

            float? damageMultiplier = def.DamageMultiplier;
            if (string.Equals(prefab, "Bat", StringComparison.OrdinalIgnoreCase) && ModConfig.BatDamageMultiplier != null)
            {
                damageMultiplier = ModConfig.BatDamageMultiplier.Value;
            }

            if (damageMultiplier.HasValue && Math.Abs(damageMultiplier.Value - 1.0f) > 0.0001f)
            {
                ctx.AddMultiplier(damageMultiplier.Value, $"{prefab} Damage Scaling");
            }
        }

        private static void HandleMonsterPostHitProcs(DamageContext ctx)
        {
            if (ModConfig.ModEnabled != null && !ModConfig.ModEnabled.Value) return;
            if (ctx.IsCancelled || ctx.IsPreview) return;
            if (ctx.Attacker == null || ctx.Attacker.IsPlayer() || ctx.Target == null) return;

            string prefab = FoeRegistry.GetCleanPrefabName(ctx.Attacker);
            if (!FoeRegistry.TryGet(prefab, out var def) || def.OnHitAfflictions.Count == 0) return;

            foreach (var affliction in def.OnHitAfflictions)
            {
                if (string.Equals(affliction.EffectNameOrId, VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, StringComparison.OrdinalIgnoreCase)
                    && (ModConfig.EnableMonsterBleed == null || !ModConfig.EnableMonsterBleed.Value))
                {
                    continue;
                }

                if (affliction.Chance < 1.0f && UnityEngine.Random.value > affliction.Chance) continue;

                bool applied = DamagePipeline.ApplyOnHitStatus(
                    ctx.Target,
                    affliction.EffectNameOrId,
                    affliction.Value,
                    affliction.Duration,
                    ctx.Attacker
                );

                if (applied)
                {
                    ctx.Trace?.RecordStep(ctx.CurrentPhase, "VikingFoes", $"{prefab} inflicted {affliction.EffectNameOrId} ({affliction.Duration:F1}s)", affliction.Value);
                }
            }
        }
    }
}
