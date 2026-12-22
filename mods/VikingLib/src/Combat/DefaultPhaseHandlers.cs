using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Combat.Attacks;
using VikingLib.Combat.Cleave;
using VikingLib.Combat.Roll;
using VikingLib.Combat.Telemetry;
using VikingLib.Configuration;
using VikingLib.Stats;

namespace VikingLib.Combat
{
    /// <summary>
    /// Implements and registers VikingLib's default vanilla-equivalent and core combat phase handlers
    /// (cleave, pickaxe chunk split, proficiencies, crits, stealth ambush, block/parry, armor,
    /// continuous resistances, damage absorption barriers, resource procs, and physical triad lacerations).
    /// </summary>
    public static class DefaultPhaseHandlers
    {
        private static HarmonyLib.AccessTools.FieldRef<Character, float>? _backstabTimeRef;
        internal static HarmonyLib.AccessTools.FieldRef<Character, float> BackstabTimeRef =>
            _backstabTimeRef ??= HarmonyLib.AccessTools.FieldRefAccess<Character, float>("m_backstabTime");

        private sealed class ResourceTriggerCooldowns
        {
            public float LastKillTime = -100f;
            public float LastDamageTakenTime = -100f;
            public float LastCauseStaggerTime = -100f;
        }

        private static readonly ConditionalWeakTable<Character, ResourceTriggerCooldowns> _resourceCooldowns = new();
        private const float ResourceTriggerIcdSeconds = 1.0f;

        private enum ResourceTrigger
        {
            Kill,
            DamageTaken,
            CauseStagger
        }

        private static bool TryConsumeResourceTrigger(Character character, ResourceTrigger trigger)
        {
            var cds = _resourceCooldowns.GetOrCreateValue(character);
            float now = Time.time;
            switch (trigger)
            {
                case ResourceTrigger.Kill:
                    if (now - cds.LastKillTime < ResourceTriggerIcdSeconds) return false;
                    cds.LastKillTime = now;
                    return true;

                case ResourceTrigger.DamageTaken:
                    if (now - cds.LastDamageTakenTime < ResourceTriggerIcdSeconds) return false;
                    cds.LastDamageTakenTime = now;
                    return true;

                case ResourceTrigger.CauseStagger:
                    if (now - cds.LastCauseStaggerTime < ResourceTriggerIcdSeconds) return false;
                    cds.LastCauseStaggerTime = now;
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// Registers all standard default combat handlers into <see cref="DamagePipeline"/>.
        /// </summary>
        public static void RegisterAll()
        {
            // Phase 1 Default: Multi-Target Cleave Scaling & Pickaxe Chunk Split
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 50, ctx =>
            {
                AttackStepModifiers? stepMods = null;
                int targetCount = 1;
                int targetIndex = 0;

                if (WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var attackInfo))
                {
                    stepMods = attackInfo.Profile.GetStep(attackInfo.StepKey);
                    if (attackInfo.TargetCount > 0) targetCount = attackInfo.TargetCount;
                    targetIndex = attackInfo.TargetIndex;
                }
                else if (ctx.Attacker is Humanoid humanoid && !ctx.IsPreview)
                {
                    var weapon = humanoid.GetCurrentWeapon();
                    if (weapon != null)
                    {
                        var profile = WeaponAttackRegistry.GetProfile(weapon);
                        string stepKey = "primary_1";

                        if (DamageRollPipeline.LastRoll != null &&
                            DamageRollPipeline.LastRoll.Attacker == ctx.Attacker &&
                            !string.IsNullOrEmpty(DamageRollPipeline.LastRoll.AttackKey))
                        {
                            stepKey = DamageRollPipeline.LastRoll.AttackKey;
                        }
                        else
                        {
                            var curAtk = HumanoidAttackHelper.GetCurrentAttack(humanoid);
                            if (curAtk != null)
                            {
                                if (HumanoidAttackHelper.IsCurrentAttackSecondary(humanoid))
                                {
                                    stepKey = "secondary";
                                }
                                else
                                {
                                    int chainLevel = HumanoidAttackHelper.GetCurrentAttackChainLevel(curAtk);
                                    int step = chainLevel + 1;
                                    stepKey = $"primary_{step}";
                                }
                            }
                        }

                        stepMods = profile.GetStep(stepKey);
                    }
                }

                if (targetCount < 1) targetCount = 1;
                if (targetIndex < 0) targetIndex = 0;

                // Bow Draw Completion (Tier 3 compounding multiplier on damage and push force)
                if (attackInfo != null && attackInfo.IsBowDraw && !ctx.IsPreview)
                {
                    float drawPct = Mathf.Clamp01(attackInfo.BowDrawPercentage);
                    if (drawPct < 0.995f)
                    {
                        ctx.AddMultiplier(drawPct, $"Bow Draw ({drawPct * 100f:F0}%)");
                        ctx.Hit.m_pushForce *= drawPct;
                    }
                }

                // Dedicated Pickaxe Split: When swinging a pickaxe into multiple rock/ore chunks,
                // divide pickaxe damage evenly between all affected chunks (1/N per chunk).
                if (attackInfo != null && attackInfo.IsPickaxeSpecial && attackInfo.PickaxeChunkCount > 1 && !ctx.IsPreview)
                {
                    float splitMult = 1.0f / attackInfo.PickaxeChunkCount;
                    ctx.AddMultiplier(splitMult, $"Pickaxe Split ({attackInfo.PickaxeChunkCount} chunks: {splitMult * 100f:F1}% damage)");
                }
                else if (targetCount > 1 && !ctx.IsPreview)
                {
                    // Multi-Target Cleave Scaling (Tier 3 Multiplier across all damage types)
                    float cleave = stepMods?.Cleave ?? 0.375f;
                    if (ctx.Attacker != null)
                    {
                        if (!ctx.Attacker.IsPlayer())
                        {
                            cleave = CreatureCleaveTable.GetCleave(ctx.Attacker);
                        }

                        float cleaveEff = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.CleaveEfficiency);
                        if (Mathf.Abs(cleaveEff - 1.0f) > 0.001f)
                        {
                            cleave = Mathf.Clamp01(cleave * cleaveEff);
                        }
                    }
                    float cleaveMult = 1.0f;

                    // Non-player creatures always use Continuous cleave scaling
                    CleaveScalingMode scalingMode = Defense.Layers.CombatRulesRegistry.CleaveMode;
                    if (ctx.Attacker != null && !ctx.Attacker.IsPlayer())
                    {
                        scalingMode = CleaveScalingMode.Continuous;
                    }

                    switch (scalingMode)
                    {
                        case CleaveScalingMode.Continuous:
                            // Continuous formula: 1 / (Cleave + (1 - Cleave) * N)
                            if (cleave >= 1.0f)
                            {
                                cleaveMult = 1.0f;
                                ctx.Trace?.RecordStep(ctx.CurrentPhase, "Combat", $"Multi-Target Cleave ({targetCount} targets, 100%: Unmitigated)", 1.0f);
                            }
                            else
                            {
                                cleaveMult = 1.0f / (cleave + (1.0f - cleave) * targetCount);
                                if (Mathf.Abs(cleaveMult - 1.0f) > 0.001f)
                                {
                                    ctx.AddMultiplier(cleaveMult, $"Multi-Target Cleave ({targetCount} targets, {cleave * 100f:F0}%: {cleaveMult:F2}x)");
                                }
                            }
                            break;

                        case CleaveScalingMode.Geometric:
                            // Blade-sweep geometric falloff: target k takes Cleave^k (Target 0 takes 100%)
                            if (cleave >= 1.0f || targetIndex <= 0)
                            {
                                cleaveMult = 1.0f;
                                if (cleave >= 1.0f)
                                {
                                    ctx.Trace?.RecordStep(ctx.CurrentPhase, "Combat", $"Geometric Cleave ({targetCount} targets, 100%: Unmitigated)", 1.0f);
                                }
                            }
                            else
                            {
                                cleaveMult = Mathf.Pow(cleave, targetIndex);
                                if (Mathf.Abs(cleaveMult - 1.0f) > 0.001f)
                                {
                                    ctx.AddMultiplier(cleaveMult, $"Geometric Cleave (Target #{targetIndex + 1}/{targetCount}, {cleave * 100f:F0}%: {cleaveMult:F2}x)");
                                }
                            }
                            break;

                        case CleaveScalingMode.Vanilla:
                            // Vanilla fallback: If Cleave < 1.0f, apply 4 / (3 * N); if Cleave >= 1.0f, apply 1.0x
                            cleaveMult = cleave >= 1.0f
                                ? 1.0f
                                : 4.0f / (3.0f * targetCount);

                            if (Mathf.Abs(cleaveMult - 1.0f) > 0.001f)
                            {
                                ctx.AddMultiplier(cleaveMult, $"Vanilla Multi-Target ({targetCount} targets: {cleaveMult:F2}x)");
                            }
                            break;
                    }
                }
            });

            // Phase 2 Default: Global Offensive Proficiencies & Combat Archetypes
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 75, ctx =>
            {
                if (ctx.Attacker == null) return;

                // A. Specific Damage Type Proficiencies
                if (ctx.GetDamage(DamageType.Slash) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageSlashing, DamageType.Slash);
                if (ctx.GetDamage(DamageType.Blunt) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageBlunt, DamageType.Blunt);
                if (ctx.GetDamage(DamageType.Pierce) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePiercing, DamageType.Pierce);
                if (ctx.GetDamage(DamageType.Chop) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageChop, DamageType.Chop);
                if (ctx.GetDamage(DamageType.Pickaxe) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePickaxe, DamageType.Pickaxe);
                if (ctx.GetDamage(DamageType.Fire) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageFire, DamageType.Fire);
                if (ctx.GetDamage(DamageType.Frost) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageFrost, DamageType.Frost);
                if (ctx.GetDamage(DamageType.Lightning) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageLightning, DamageType.Lightning);
                if (ctx.GetDamage(DamageType.Poison) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePoison, DamageType.Poison);
                if (ctx.GetDamage(DamageType.Spirit) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageSpirit, DamageType.Spirit);

                // B. Group Damage Proficiencies
                if (ctx.GetTotalPhysicalDamage() > 0f)
                {
                    if (ctx.GetDamage(DamageType.Slash) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePhysical, DamageType.Slash);
                    if (ctx.GetDamage(DamageType.Blunt) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePhysical, DamageType.Blunt);
                    if (ctx.GetDamage(DamageType.Pierce) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamagePhysical, DamageType.Pierce);
                }

                if (ctx.GetTotalElementalDamage() > 0f)
                {
                    if (ctx.GetDamage(DamageType.Fire) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageElemental, DamageType.Fire);
                    if (ctx.GetDamage(DamageType.Frost) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageElemental, DamageType.Frost);
                    if (ctx.GetDamage(DamageType.Lightning) > 0f) ApplyStatTraceToContext(ctx, CharacterStatType.DamageElemental, DamageType.Lightning);
                }

                // C. Delivery & Grip Archetypes (Melee, Ranged, Magic, 1H, 2H)
                if (ctx.Flags.HasFlag(DamageFlags.Melee))
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageMelee);

                    ItemDrop.ItemData? wep = null;
                    if (WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var atkInfo)) wep = atkInfo.Weapon;
                    if (wep == null && ctx.Attacker is Humanoid humWep) wep = humWep.GetCurrentWeapon();

                    if (wep?.m_shared != null)
                    {
                        bool isTwoHanded = wep.m_shared.m_itemType is ItemDrop.ItemData.ItemType.TwoHandedWeapon
                                           or ItemDrop.ItemData.ItemType.TwoHandedWeaponLeft;
                        if (isTwoHanded)
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageTwoHanded);
                        }
                        else
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageOneHanded);
                        }
                    }
                }
                else if (ctx.Flags.HasFlag(DamageFlags.Ranged))
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageRanged);
                }

                if (ctx.Flags.HasFlag(DamageFlags.Magic) || ctx.GetTotalElementalDamage() > 0f)
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageMagic);
                }

                // D. Chain Step Techniques (Combo Finisher & Secondary)
                WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var attackInfo);
                string stepKey = attackInfo?.StepKey ?? "";

                bool isSecondary = stepKey.Equals("secondary", StringComparison.OrdinalIgnoreCase) ||
                                   (ctx.Attacker is Humanoid hum && HumanoidAttackHelper.IsCurrentAttackSecondary(hum));

                if (isSecondary)
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageSecondaryAttack);
                }

                bool isFinisher = stepKey.EndsWith("_3", StringComparison.OrdinalIgnoreCase) ||
                                  (attackInfo != null && attackInfo.DisplayName.IndexOf("Finisher", StringComparison.OrdinalIgnoreCase) >= 0);

                if (isFinisher)
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageComboFinisher);
                }

                // E. Weapon Skill Damage Archetypes
                var skillType = ctx.Hit.m_skill;
                if (skillType == Skills.SkillType.None && ctx.Attacker is Humanoid attackerHum)
                {
                    var wep = attackerHum.GetCurrentWeapon();
                    if (wep?.m_shared != null) skillType = wep.m_shared.m_skillType;
                }

                var wepDamageStat = CharacterStatManager.GetWeaponDamageStat(skillType);
                if (wepDamageStat.HasValue)
                {
                    ApplyStatTraceToContext(ctx, wepDamageStat.Value);
                }

                // F. Stagger Power (Offensive Poise Damage)
                if (ctx.Target != null && ctx.Target is Character targetChar && Combat.Stagger.StaggerManager.CanBeStaggered(targetChar))
                {
                    bool overhaulStagger = Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled;
                    bool canBuildPoise;
                    if (!overhaulStagger)
                    {
                        float vanillaBase = ctx.GetDamage(DamageType.Blunt) + ctx.GetDamage(DamageType.Slash) +
                                            ctx.GetDamage(DamageType.Pierce) + ctx.GetDamage(DamageType.Lightning);
                        canBuildPoise = vanillaBase > 0.001f && ctx.Hit.m_staggerMultiplier > 0f;
                    }
                    else
                    {
                        float bluntDmg = ctx.GetDamage(DamageType.Blunt);
                        float slashDmg = ctx.GetDamage(DamageType.Slash);
                        float pierceDmg = ctx.GetDamage(DamageType.Pierce);
                        bool isMonsterWithPhysStagger = ctx.Attacker != null && !ctx.Attacker.IsPlayer() && Defense.Layers.CombatRulesRegistry.EnemyPhysicalInflictsStagger;
                        canBuildPoise = bluntDmg > 0.001f
                                        || (isMonsterWithPhysStagger && ctx.GetTotalPhysicalDamage() > 0.001f)
                                        || (!isMonsterWithPhysStagger && !Defense.Layers.CombatRulesRegistry.EnableSlashBleed && slashDmg > 0.001f)
                                        || (!isMonsterWithPhysStagger && !Defense.Layers.CombatRulesRegistry.EnablePierceExposed && pierceDmg > 0.001f);
                    }

                    if (canBuildPoise)
                    {
                        var poiseRec = new PoiseTraceRecord
                        {
                            TargetName = targetChar.GetHoverName(),
                            EffectiveThreshold = Combat.Stagger.StaggerManager.GetEffectiveThreshold(targetChar),
                            PreviousPoise = Combat.Stagger.StaggerManager.GetCurrentPoise(targetChar)
                        };

                        if (ctx.Attacker != null)
                        {
                            var stagTrace = CharacterStatManager.GetTrace(ctx.Attacker, CharacterStatType.StaggerDamage);
                            foreach (var flat in stagTrace.FlatModifiers)
                            {
                                poiseRec.FlatSum += flat.Value;
                                poiseRec.FlatSources.Add($"+{flat.Value:F1} ('{flat.Source}')");
                            }
                            foreach (var inc in stagTrace.IncreasedModifiers)
                            {
                                poiseRec.IncreasedSum += inc.Value;
                                poiseRec.IncreasedSources.Add($"+{inc.Value * 100:F0}% ('{inc.Source}')");
                            }
                            foreach (var mult in stagTrace.Multipliers)
                            {
                                poiseRec.MultiplierProduct *= mult.Value;
                                poiseRec.MultiplierSources.Add($"x{mult.Value:F2} ('{mult.Source}')");
                            }
                        }

                        // Native attack secondary or weapon trait multiplier
                        if (ctx.Hit.m_staggerMultiplier > 0f && Math.Abs(ctx.Hit.m_staggerMultiplier - 1.0f) > 0.001f)
                        {
                            poiseRec.MultiplierProduct *= ctx.Hit.m_staggerMultiplier;
                            string srcName = !string.IsNullOrEmpty(ctx.Trace?.WeaponName) ? ctx.Trace.WeaponName : "Weapon";
                            if (!string.IsNullOrEmpty(ctx.Trace?.AttackDisplayName)) srcName += $" [{ctx.Trace.AttackDisplayName}]";
                            poiseRec.MultiplierSources.Add($"x{ctx.Hit.m_staggerMultiplier:F2} ('{srcName} Base Multiplier')");
                        }

                        float staggerPower = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.StaggerDamage);
                        if (Mathf.Abs(staggerPower - 1f) > 0.001f)
                        {
                            ctx.Hit.m_staggerMultiplier *= staggerPower;
                        }

                        ctx.PoiseRecord = poiseRec;
                    }
                }

                // F2. Knockback Dealt (Push Force)
                if (!ctx.IsPreview && ctx.Hit.m_pushForce > 0f)
                {
                    float knockback = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.KnockbackDealt);
                    if (Mathf.Abs(knockback - 1f) > 0.001f)
                    {
                        ctx.Hit.m_pushForce *= Mathf.Max(0f, knockback);
                        ctx.Trace?.RecordStep(DamagePhase.AttackerModifiers, "Knockback Dealt", $"Push force scaled by {knockback:F2}x (Total: {ctx.Hit.m_pushForce:F1})", knockback);
                    }
                }

                // G. Situational & Target Context Modifiers (Live Combat Only)
                if (!ctx.IsPreview)
                {
                    if (ctx.Target != null)
                    {
                        if (ctx.Target.IsBoss())
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageAgainstBosses);
                        }

                        if (Combat.Stagger.StaggerManager.IsStaggering(ctx.Target) || (!Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled && ctx.Target.IsStaggering()))
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageAgainstStaggered);
                        }

                        if (ctx.Target.IsFlying())
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageAgainstAirborne);
                        }

                        float targetHpPct = ctx.Target.GetHealthPercentage();
                        if (targetHpPct <= 0.35f)
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageExecute);
                        }
                        else if (targetHpPct >= 0.90f)
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageFirstStrike);
                        }
                    }

                    if (ctx.Attacker != null)
                    {
                        float attackerHpPct = ctx.Attacker.GetHealthPercentage();
                        if (attackerHpPct <= 0.35f)
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageBerserk);
                        }
                        else if (attackerHpPct >= 0.90f)
                        {
                            ApplyStatTraceToContext(ctx, CharacterStatType.DamageFlawless);
                        }
                    }

                    // Environmental & Positional Contexts
                    if (EnvMan.instance != null && EnvMan.IsNight())
                    {
                        ApplyStatTraceToContext(ctx, CharacterStatType.DamageAtNight);
                    }

                    if (ctx.Attacker != null && !ctx.Attacker.IsOnGround())
                    {
                        ApplyStatTraceToContext(ctx, CharacterStatType.DamageWhileAirborne);
                    }

                    if (ctx.Target != null && IsAfflicted(ctx.Target))
                    {
                        ApplyStatTraceToContext(ctx, CharacterStatType.DamageAgainstAfflicted);
                    }
                }
            });

            // Phase 1: Physical Triad - Exposed Vital Strike (Zero-RNG, melee & ranged Pierce)
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 80, ApplyPierceExposed);

            // Phase 1: World Combat Difficulty Modifiers (owned inside pipeline so logs and armor curves stay exact)
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 90, ctx =>
            {
                if (ctx.IsPreview || ctx.IsCancelled || ctx.Target == null || Game.instance == null) return;

                if (ctx.Attacker != null && !ctx.Attacker.IsPlayer())
                {
                    float enemyScale = Game.instance.GetDifficultyDamageScalePlayer(ctx.Target.transform.position) * Game.m_enemyDamageRate;
                    if (Mathf.Abs(enemyScale - 1f) > 0.001f)
                    {
                        ctx.AddMultiplier(enemyScale, "World Enemy Difficulty");
                    }
                }

                if (!ctx.Target.IsPlayer())
                {
                    float playerScale = Game.instance.GetDifficultyDamageScaleEnemy(ctx.Target.transform.position) * Game.m_playerDamageRate;
                    if (Mathf.Abs(playerScale - 1f) > 0.001f)
                    {
                        ctx.AddMultiplier(playerScale, "World Player Difficulty");
                    }
                }
                else
                {
                    float takenScale = Game.m_localDamgeTakenRate;
                    if (Mathf.Abs(takenScale - 1f) > 0.001f)
                    {
                        ctx.AddMultiplier(takenScale, "World Damage Taken Rate");
                    }
                }
            });

            // Phase 2 Default: Stealth Sneak Attack and Vanilla Stagger Punish (deterministic; no RNG crits)
            DamagePipeline.RegisterHandler(DamagePhase.AttackerModifiers, priority: 100, ctx =>
            {
                if (ctx.IsPreview) return;

                // 1. Check Stagger Punish (Full Stagger only when overhaul is active, never brief Flinch)
                bool isStaggered = ctx.Target != null && !ctx.Target.IsPlayer() &&
                    (Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled
                        ? Combat.Stagger.StaggerManager.IsStaggering(ctx.Target)
                        : ctx.Target.IsStaggering());
                if (isStaggered)
                {
                    ctx.Flags |= DamageFlags.StaggerBonus;
                    if (!Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
                    {
                        ctx.Flags |= DamageFlags.CriticalHit;
                        ctx.AddMultiplier(2.0f, "Stagger Punish (2.0x)");
                    }
                }

                // 2. Check Stealth Sneak Attack / Unaware Ambush
                bool isSneakAttack = false;
                var baseAI = ctx.Target?.GetBaseAI();
                bool isTargetUnalerted = ctx.Target != null && baseAI != null && !baseAI.IsAlerted() &&
                                         (Time.time - BackstabTimeRef(ctx.Target) > 300f);

                if (Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
                {
                    if (isTargetUnalerted && ctx.Target != null)
                    {
                        WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var atkInfo);
                        AttackStepModifiers? stepMods = atkInfo?.Profile?.GetStep(atkInfo.StepKey);
                        string stepKey = atkInfo?.StepKey ?? "";
                        bool isSecondary = stepKey.Equals("secondary", StringComparison.OrdinalIgnoreCase) ||
                                           (ctx.Attacker is Humanoid hum && HumanoidAttackHelper.IsCurrentAttackSecondary(hum));
                        bool isKnifeSecondary = ctx.Hit.m_skill == Skills.SkillType.Knives && isSecondary;

                        if (stepMods?.UnawareMultiplier.HasValue == true)
                        {
                            float ambushMult = stepMods.UnawareMultiplier.Value;
                            if (ambushMult > 1.001f)
                            {
                                isSneakAttack = true;
                                ctx.Flags |= DamageFlags.Backstab | DamageFlags.CriticalHit;
                                BackstabTimeRef(ctx.Target) = Time.time;
                                ctx.AddMultiplier(ambushMult, $"Unaware Ambush ({ambushMult:F1}x)");
                            }
                        }
                        else if (isKnifeSecondary)
                        {
                            isSneakAttack = true;
                            ctx.Flags |= DamageFlags.Backstab | DamageFlags.CriticalHit;
                            BackstabTimeRef(ctx.Target) = Time.time;
                            ctx.AddMultiplier(6.0f, "Unaware Ambush (Knife Secondary: 6.0x)");
                        }
                        else if (ctx.GetDamage(DamageType.Pierce) > 0.001f)
                        {
                            float pierceUnaware = Defense.Layers.CombatRulesRegistry.UnawarePierceMultiplier;
                            if (pierceUnaware > 1.001f)
                            {
                                isSneakAttack = true;
                                ctx.Flags |= DamageFlags.Backstab | DamageFlags.CriticalHit;
                                BackstabTimeRef(ctx.Target) = Time.time;
                                ctx.AddMultiplier(pierceUnaware, $"Unaware Ambush (Pierce: {pierceUnaware:F1}x)", DamageType.Pierce);
                            }
                        }
                        // Non-pierce unaware hits deal 1.0x (no bonus damage, no crit).
                    }
                }
                else if (isTargetUnalerted && ctx.Target != null && ctx.Hit.m_backstabBonus > 1f)
                {
                    isSneakAttack = true;
                    ctx.Flags |= DamageFlags.Backstab | DamageFlags.CriticalHit;
                    BackstabTimeRef(ctx.Target) = Time.time;
                    ctx.AddMultiplier(ctx.Hit.m_backstabBonus, $"Sneak Attack ({ctx.Hit.m_backstabBonus:F1}x)");
                }

                // 3. Apply Sneak Attack Proficiencies
                if (isSneakAttack)
                {
                    ApplyStatTraceToContext(ctx, CharacterStatType.DamageSneak);
                }
            });

            // Phase 2 Default B: Defensive Procs & Resource Recovery On Damage Taken (3x3 Matrix with 1s ICD)
            DamagePipeline.RegisterHandler(DamagePhase.TargetDefenses, priority: 100, ctx =>
            {
                if (ctx.IsPreview || ctx.Target == null || ctx.IsCancelled) return;
                if (ctx.GetTotalDamage() <= 0.001f) return;

                float hp = CharacterStatManager.GetStat(ctx.Target, CharacterStatType.HealthOnDamageTaken);
                float stam = CharacterStatManager.GetStat(ctx.Target, CharacterStatType.StaminaOnDamageTaken);
                float eitr = CharacterStatManager.GetStat(ctx.Target, CharacterStatType.EitrOnDamageTaken);

                if ((hp > 0f || stam > 0f || eitr > 0f) && TryConsumeResourceTrigger(ctx.Target, ResourceTrigger.DamageTaken))
                {
                    if (hp > 0f)
                    {
                        ctx.Target.Heal(hp);
                        ctx.Trace?.RecordStep(DamagePhase.TargetDefenses, "Health On Damage Taken", $"Restored +{hp:F1} HP to defender", hp);
                    }
                    if (stam > 0f) RestoreDefenderResource(ctx, stam, "Stamina On Damage Taken", stamina: true);
                    if (eitr > 0f) RestoreDefenderResource(ctx, eitr, "Eitr On Damage Taken", stamina: false);
                }

                // Status Effect Charge Consumption (DamageTaken)
                if (ctx.Target != null && !ctx.IsPreview)
                {
                    StatusEffects.StatusEffectRegistry.ConsumeCharges(ctx.Target, StatusEffects.ChargeConsumeTrigger.DamageTaken);
                }
            });

            // Phase 3 Default: Unified Agnostic DefenseStack Traversal across ALL IDestructibles
            DamagePipeline.RegisterHandler(DamagePhase.Mitigation, priority: 100, ctx =>
            {
                if (ctx.IsPreview || ctx.IsCancelled || ctx.DestructibleTarget == null) return;

                ItemDrop.ItemData? sourceWeapon = null;
                string sourcePrefabId = string.Empty;
                bool isReaction = ctx.Flags.HasFlag(DamageFlags.IsReaction) || ctx.Flags.HasFlag(DamageFlags.IsReflected);
                Defense.Layers.HitDelivery delivery = ctx.Flags.HasFlag(DamageFlags.Ranged)
                    ? Defense.Layers.HitDelivery.Ranged
                    : (ctx.Flags.HasFlag(DamageFlags.AreaOfEffect)
                        ? Defense.Layers.HitDelivery.Area
                        : (ctx.Flags.HasFlag(DamageFlags.DoT)
                            ? Defense.Layers.HitDelivery.Status
                            : Defense.Layers.HitDelivery.Melee));

                if (WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var atkInfo))
                {
                    sourceWeapon = atkInfo.Weapon;
                    sourcePrefabId = atkInfo.WeaponPrefabId;
                    if (atkInfo.IsReaction) isReaction = true;
                    if (atkInfo.Delivery != 0) delivery = (Defense.Layers.HitDelivery)atkInfo.Delivery;
                }
                else if (ctx.Attacker is Humanoid attackerHum)
                {
                    sourceWeapon = attackerHum.GetCurrentWeapon();
                    if (sourceWeapon?.m_dropPrefab != null) sourcePrefabId = sourceWeapon.m_dropPrefab.name;
                }

                if (isReaction) delivery = Defense.Layers.HitDelivery.Reaction;

                float staggerIn = 0f;
                if (ctx.Target != null)
                {
                    if (atkInfo != null && atkInfo.ReactionStagger > 0.001f)
                    {
                        staggerIn = atkInfo.ReactionStagger;
                    }
                    else if (Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
                    {
                        bool isEnemyAttacker = ctx.Attacker == null || !ctx.Attacker.IsPlayer();
                        if (ctx.Target is Humanoid hum && hum.IsBlocking() && ctx.Hit.m_blockable)
                        {
                            staggerIn = Defense.Layers.DefenseStackRegistry.ResolveKineticImpact(ctx.Attacker, ctx.Hit);
                        }
                        else if (isEnemyAttacker && Defense.Layers.CombatRulesRegistry.EnemyPhysicalInflictsStagger)
                        {
                            staggerIn = ctx.GetTotalPhysicalDamage() * ctx.Hit.m_staggerMultiplier;
                        }
                        else
                        {
                            float amt = ctx.GetDamage(DamageType.Blunt);
                            if (!Defense.Layers.CombatRulesRegistry.EnableSlashBleed) amt += ctx.GetDamage(DamageType.Slash);
                            if (!Defense.Layers.CombatRulesRegistry.EnablePierceExposed) amt += ctx.GetDamage(DamageType.Pierce);
                            staggerIn = amt * ctx.Hit.m_staggerMultiplier;
                        }
                    }
                    else
                    {
                        float vanillaAmt = ctx.GetDamage(DamageType.Blunt) + ctx.GetDamage(DamageType.Slash) +
                                           ctx.GetDamage(DamageType.Pierce) + ctx.GetDamage(DamageType.Lightning);
                        staggerIn = vanillaAmt * Mathf.Max(0f, ctx.Hit.m_staggerMultiplier);
                    }
                }

                var origin = new Defense.Layers.HitOrigin(
                    ctx.Attacker,
                    sourceWeapon,
                    sourcePrefabId,
                    delivery,
                    ctx.Hit.m_toolTier,
                    isReaction,
                    ctx.Hit,
                    ctx.Hit.m_point,
                    ctx.Hit.m_dir);

                var initial = Defense.Layers.HitVector.FromDamageContext(ctx, staggerIn, Mathf.Max(0f, ctx.Hit.m_pushForce));
                var stack = Defense.Layers.DefenseStackRegistry.BuildStack(ctx.DestructibleTarget, ctx, in origin);
                Defense.Layers.DefenseStackResolver.Resolve(stack, in initial, in origin, ctx.Trace);
                ctx.FlushMitigationTrace();
            });

            // Phase 6 Default: Kill & Stagger Resource Restores (3x3 Matrix with 1s ICD)
            DamagePipeline.RegisterHandler(DamagePhase.PostHitProcs, priority: 100, ctx =>
            {
                if (ctx.IsPreview || ctx.Attacker == null) return;

                // A. On-Kill Resource Restores (Health, Stamina, Eitr)
                if (ctx.IsKillingBlow)
                {
                    float hp = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.HealthOnKill);
                    float stam = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.StaminaOnKill);
                    float eitr = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.EitrOnKill);

                    if ((hp > 0f || stam > 0f || eitr > 0f) && TryConsumeResourceTrigger(ctx.Attacker, ResourceTrigger.Kill))
                    {
                        if (hp > 0f)
                        {
                            ctx.Attacker.Heal(hp);
                            ctx.Trace?.RecordStep(DamagePhase.PostHitProcs, "Health On Kill", $"Restored +{hp:F1} HP on kill", hp);
                        }
                        if (stam > 0f) RestoreAttackerResource(ctx, stam, "Stamina On Kill", stamina: true);
                        if (eitr > 0f) RestoreAttackerResource(ctx, eitr, "Eitr On Kill", stamina: false);
                    }
                }

                // B. On-CauseStagger Resource Restores (Health, Stamina, Eitr)
                if (ctx.CausedStagger && !ctx.IsKillingBlow)
                {
                    float hp = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.HealthOnCauseStagger);
                    float stam = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.StaminaOnCauseStagger);
                    float eitr = CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.EitrOnCauseStagger);

                    if ((hp > 0f || stam > 0f || eitr > 0f) && TryConsumeResourceTrigger(ctx.Attacker, ResourceTrigger.CauseStagger))
                    {
                        if (hp > 0f)
                        {
                            ctx.Attacker.Heal(hp);
                            ctx.Trace?.RecordStep(DamagePhase.PostHitProcs, "Health On Cause Stagger", $"Restored +{hp:F1} HP on cause stagger", hp);
                        }
                        if (stam > 0f) RestoreAttackerResource(ctx, stam, "Stamina On Cause Stagger", stamina: true);
                        if (eitr > 0f) RestoreAttackerResource(ctx, eitr, "Eitr On Cause Stagger", stamina: false);
                    }
                }

                // C. Status Effect Offensive Charge Consumption
                if (ctx.Flags.HasFlag(DamageFlags.Melee))
                {
                    StatusEffects.StatusEffectRegistry.ConsumeCharges(ctx.Attacker, StatusEffects.ChargeConsumeTrigger.MeleeHitDelivered);
                }
                if (ctx.Flags.HasFlag(DamageFlags.Ranged))
                {
                    StatusEffects.StatusEffectRegistry.ConsumeCharges(ctx.Attacker, StatusEffects.ChargeConsumeTrigger.RangedHitDelivered);
                }
                StatusEffects.StatusEffectRegistry.ConsumeCharges(ctx.Attacker, StatusEffects.ChargeConsumeTrigger.AnyHitDelivered);

                // D. Physical Triad - Post-Mitigation Slash Bleed
                ApplySlashBleed(ctx);

                // E. Attack Step On-Hit Status Effects
                ApplyStepOnHitStatusEffect(ctx);
            });
        }

        /// <summary>
        /// Evaluates and applies any configured on-hit status effect defined on the attack step.
        /// </summary>
        public static void ApplyStepOnHitStatusEffect(DamageContext ctx)
        {
            if (ctx == null || ctx.Target == null || ctx.IsPreview || ctx.IsCancelled || ctx.IsKillingBlow) return;

            if (WeaponAttackRegistry.TryGetHitAttack(ctx.Hit, out var atkInfo) && atkInfo.Profile != null)
            {
                var step = atkInfo.Profile.GetStep(atkInfo.StepKey);
                if (!string.IsNullOrEmpty(step.OnHitStatusEffect))
                {
                    var applied = StatusEffects.StatusEffectRegistry.ApplySlice(
                        ctx.Target,
                        step.OnHitStatusEffect,
                        step.StatusEffectValue,
                        duration: step.StatusEffectDuration,
                        source: ctx.Attacker);

                    if (applied != null)
                    {
                        ctx.Trace?.RecordStep(DamagePhase.PostHitProcs, "Attack Step Status Effect",
                            $"Applied {step.OnHitStatusEffect} (val: {step.StatusEffectValue:F1}) for {step.StatusEffectDuration:F1}s", step.StatusEffectValue);
                    }
                }
            }
        }

        /// <summary>
        /// Evaluates and consumes the Exposed debuff on a target when struck by player Pierce damage (melee or ranged),
        /// applying the deterministic Exposed Vital Strike multiplier (zero RNG).
        /// </summary>
        public static void ApplyPierceExposed(DamageContext ctx)
        {
            if (ctx == null || ctx.IsPreview || ctx.IsCancelled) return;
            if (!Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled || !Defense.Layers.CombatRulesRegistry.EnablePierceExposed) return;
            if (ctx.Target == null || ctx.Attacker == null || !ctx.Attacker.IsPlayer()) return;

            if (ctx.GetDamage(DamageType.Pierce) <= 0.001f) return;

            var seman = ctx.Target.GetSEMan();
            if (seman == null) return;

            int exposedHash = StatusEffects.CanonicalStatusEffects.ExposedId.GetStableHashCode();
            if (!seman.HaveStatusEffect(exposedHash)) return;

            StatusEffects.StatusEffectRegistry.Remove(ctx.Target, StatusEffects.CanonicalStatusEffects.ExposedId);

            float mult = Defense.Layers.CombatRulesRegistry.ExposedPierceMultiplier;
            if (mult > 1.001f)
            {
                ctx.AddMultiplier(mult, "Exposed Vital Strike", DamageType.Pierce);
            }
            ctx.Flags |= DamageFlags.ExposedStrike;
        }

        /// <summary>
        /// Evaluates post-mitigation slash damage and inflicts a Multi-Slice Bleed status effect slice over 10s.
        /// Only player attacks inflict bleed lacerations; non-player enemies do not bleed the player.
        /// </summary>
        public static void ApplySlashBleed(DamageContext ctx)
        {
            if (ctx == null || !Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled || !Defense.Layers.CombatRulesRegistry.EnableSlashBleed ||
                ctx.Target == null || ctx.IsPreview || ctx.IsCancelled || ctx.IsKillingBlow) return;

            // Only player attacks inflict slash bleed lacerations (enemies do not bleed the player)
            if (ctx.Attacker == null || !ctx.Attacker.IsPlayer()) return;

            float finalSlash = ctx.GetDamage(DamageType.Slash);
            if (finalSlash > 0.01f && Defense.EntityDefenseRegistry.CanBleed(ctx.Target))
            {
                float slashBleedPercent = Defense.Layers.CombatRulesRegistry.SlashBleedPercent;
                if (ctx.Attacker != null)
                {
                    slashBleedPercent += CharacterStatManager.GetStat(ctx.Attacker, CharacterStatType.SlashBleedPercent);
                }

                if (slashBleedPercent > 0.001f)
                {
                    float bleedAmount = finalSlash * slashBleedPercent;
                    var applied = StatusEffects.StatusEffectRegistry.ApplySlice(
                        ctx.Target,
                        StatusEffects.CanonicalStatusEffects.BleedId,
                        bleedAmount,
                        duration: 10f,
                        source: ctx.Attacker);

                    if (applied != null)
                    {
                        ctx.Trace?.RecordStep(DamagePhase.PostHitProcs, "Slash Bleed Laceration",
                            $"Applied {bleedAmount:F1} Bleed over 10s ({slashBleedPercent * 100f:F0}% of {finalSlash:F1} post-mitigation slash, {Defense.Layers.CombatRulesRegistry.BleedRefreshMode})", bleedAmount);
                    }
                }
            }
        }

        private static void RestoreAttackerResource(DamageContext ctx, float amount, string label, bool stamina)
        {
            if (amount <= 0f || ctx.Attacker is not Player player || !player.IsOwner()) return;

            if (stamina) player.AddStamina(amount);
            else player.AddEitr(amount);

            ctx.Trace?.RecordStep(DamagePhase.PostHitProcs, label, $"Restored +{amount:F1} {(stamina ? "stamina" : "eitr")}", amount);
        }

        private static void RestoreDefenderResource(DamageContext ctx, float amount, string label, bool stamina)
        {
            if (amount <= 0f || ctx.Target is not Player player || !player.IsOwner()) return;

            if (stamina) player.AddStamina(amount);
            else player.AddEitr(amount);

            ctx.Trace?.RecordStep(DamagePhase.TargetDefenses, label, $"Restored +{amount:F1} {(stamina ? "stamina" : "eitr")}", amount);
        }

        private static void ApplyStatTraceToContext(DamageContext ctx, CharacterStatType statType, DamageType? targetDamageType = null)
        {
            if (ctx.Attacker == null) return;
            var trace = CharacterStatManager.GetTrace(ctx.Attacker, statType);

            if (trace.FlatModifiers.Count == 0 && trace.IncreasedModifiers.Count == 0 && trace.Multipliers.Count == 0)
                return;

            foreach (var flat in trace.FlatModifiers)
            {
                ctx.AddFlat(flat.Value, flat.Source, targetDamageType);
            }
            foreach (var inc in trace.IncreasedModifiers)
            {
                ctx.AddIncreasedPercent(inc.Value, inc.Source, targetDamageType);
            }
            foreach (var mult in trace.Multipliers)
            {
                ctx.AddMultiplier(mult.Value, mult.Source, targetDamageType);
            }
        }

        private static bool IsAfflicted(Character? target)
        {
            if (target == null) return false;
            if (target.IsStaggering()) return true;

            var seman = target.GetSEMan();
            if (seman == null) return false;

            if (seman.HaveStatusEffect(SEMan.s_statusEffectBurning) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectPoison) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectFrost) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectLightning) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectSpirit) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectTared) ||
                seman.HaveStatusEffect(SEMan.s_statusEffectFreezing))
            {
                return true;
            }

            var list = seman.GetStatusEffects();
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var se = list[i];
                    if (se is SE_Stats stats && (stats.m_speedModifier < 0f || stats.m_healthRegenMultiplier < 1f || stats.m_staminaRegenMultiplier < 1f))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
