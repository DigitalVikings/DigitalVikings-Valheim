using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using VikingLib.Combat;
using VikingLib.Configuration;

namespace VikingLib.Patches
{
    /// <summary>
    /// Intercepts Character combat damage via RPC_Damage to execute VikingLib's DamagePipeline.
    /// Neutralizes vanilla Valheim's native backstab and stagger double-mitigation.
    /// </summary>
    [HarmonyPatch(typeof(Character), "RPC_Damage")]
    public static class CharacterCombatPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Character __instance, HitData hit, out DamageContext? __state)
        {
            __state = null;

            if (hit == null || __instance == null) return;

            // Only evaluate calculations on the authoritative network owner of the target
            if (!__instance.IsOwner()) return;

            // Honor vanilla death and immunity states
            if (__instance.GetHealth() <= 0f || __instance.IsDead() || __instance.IsTeleporting() || __instance.InCutscene())
                return;

            if (hit.m_dodgeable && __instance.IsDodgeInvincible())
            {
                Character? attacker = hit.GetAttacker();
                DamagePipeline.RaiseDodge(__instance, attacker, hit);

                // Dodging an enemy attack leaves the attacker Exposed to Pierce
                if (Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled &&
                    Combat.Defense.Layers.CombatRulesRegistry.EnablePierceExposed &&
                    __instance.IsPlayer() &&
                    attacker != null &&
                    !attacker.IsPlayer() &&
                    !attacker.IsDead() &&
                    Combat.Defense.EntityDefenseRegistry.CanBeExposed(attacker))
                {
                    StatusEffects.StatusEffectRegistry.Apply(
                        attacker,
                        StatusEffects.CanonicalStatusEffects.ExposedId,
                        customDuration: Combat.Defense.Layers.CombatRulesRegistry.ExposedDurationSeconds);
                }
                return;
            }

            // Execute the VikingLib pipeline
            __state = DamagePipeline.ProcessCharacterHit(__instance, hit);
            __state.TargetHealthBeforeHit = __instance.GetHealth();

            if (__state.IsCancelled)
            {
                hit.m_damage = default;
            }

            // Neutralize vanilla's secondary backstab multiplication at IL_0396 in RPC_Damage
            hit.m_backstabBonus = 1.0f;
        }

        /// <summary>
        /// Neutralizes vanilla Valheim's hardcoded 2.0x stagger multiplier (ldc.r4 2) at IL_03DF in RPC_Damage,
        /// since VikingLib's DamagePipeline Phase 1 already evaluates and audits stagger vulnerability.
        /// </summary>
        public static float GetVanillaStaggerMultiplier()
        {
            return 1.0f;
        }

        /// <summary>
        /// Controls whether vanilla Valheim's native stagger critical block (2.0x damage and crit sound/VFX)
        /// in RPC_Damage should trigger. When VikingLib's stagger overhaul is active, stagger is pure crowd
        /// control: it does not grant bonus damage or play crit feedback. Genuine critical hits from VikingLib
        /// stats or ambush strikes are handled in Postfix via DamageFlags.CriticalHit.
        /// </summary>
        public static bool ShouldTriggerVanillaStaggerCrit(Character? target)
        {
            if (target == null) return false;
            if (Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
            {
                return false;
            }

            return target.IsStaggering();
        }

        /// <summary>
        /// Neutralizes vanilla Valheim's secondary resistance calculation in RPC_Damage,
        /// since VikingLib's DamagePipeline Phase 3 already evaluated and applied granular resistances.
        /// Still computes significantModifier for damage text display without mutating hit.m_damage.
        /// </summary>
        public static void SafeApplyResistance(HitData hit, HitData.DamageModifiers modifiers, out HitData.DamageModifier significantModifier)
        {
            var clone = hit.Clone();
            clone.ApplyResistance(modifiers, out significantModifier);
        }

        /// <summary>
        /// Neutralizes vanilla Valheim's quadratic armor calculation in RPC_Damage,
        /// since VikingLib's DamagePipeline Phase 3 already evaluated and applied granular Linear EHP mitigation.
        /// </summary>
        public static void SafeApplyArmor(HitData hit, float ac)
        {
            // Intentionally suppressed: VikingLib's Defense Stack owns armor mitigation.
        }

        /// <summary>
        /// Suppresses vanilla world difficulty multiplication inside Character.ApplyDamage while
        /// periodic DoT ticks (Bleed, Poison) are applying pre-mitigated damage.
        /// </summary>
        [System.ThreadStatic]
        internal static bool SuppressApplyDamageDifficulty;

        /// <summary>
        /// Neutralizes vanilla HitData.ApplyModifier calls inside RPC_Damage and ApplyDamage
        /// while VikingLib's DamagePipeline is active (since difficulty, backstab, and stagger
        /// multipliers are already applied inside DamagePipeline Phase 1).
        /// </summary>
        public static void SafeApplyPipelineModifier(HitData hit, float mod)
        {
            if (DamagePipeline.IsActive || SuppressApplyDamageDifficulty)
            {
                return;
            }
            hit.ApplyModifier(mod);
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> TranspileRpcDamage(IEnumerable<CodeInstruction> instructions)
        {
            var isStaggeringMethod = AccessTools.Method(typeof(Character), nameof(Character.IsStaggering));
            var shouldTriggerHelper = AccessTools.Method(typeof(CharacterCombatPatch), nameof(ShouldTriggerVanillaStaggerCrit));
            var applyModMethod = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyModifier), new[] { typeof(float) });
            var safeApplyModMethod = AccessTools.Method(typeof(CharacterCombatPatch), nameof(SafeApplyPipelineModifier));
            var applyResistanceMethod = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyResistance),
                new[] { typeof(HitData.DamageModifiers), typeof(HitData.DamageModifier).MakeByRefType() });
            var safeResistanceMethod = AccessTools.Method(typeof(CharacterCombatPatch), nameof(SafeApplyResistance));
            var applyArmorMethod = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyArmor), new[] { typeof(float) });
            var safeArmorMethod = AccessTools.Method(typeof(CharacterCombatPatch), nameof(SafeApplyArmor));

            var list = new List<CodeInstruction>(instructions);
            for (int i = 0; i < list.Count; i++)
            {
                // 1. Replace Character.IsStaggering() call with ShouldTriggerVanillaStaggerCrit(this)
                // Returning false skips both the 2.0x damage modifier and vanilla's m_critHitEffects.Create(...)
                if (list[i].Calls(isStaggeringMethod))
                {
                    var newInst = new CodeInstruction(OpCodes.Call, shouldTriggerHelper);
                    newInst.labels.AddRange(list[i].labels);
                    newInst.blocks.AddRange(list[i].blocks);
                    list[i] = newInst;
                }

                // 2. Neutralize vanilla HitData.ApplyModifier calls (difficulty, backstab, stagger) while DamagePipeline is active
                if (list[i].Calls(applyModMethod))
                {
                    var newInst = new CodeInstruction(OpCodes.Call, safeApplyModMethod);
                    newInst.labels.AddRange(list[i].labels);
                    newInst.blocks.AddRange(list[i].blocks);
                    list[i] = newInst;
                }

                // 3. Neutralize vanilla ApplyResistance to avoid double resistance reduction
                if (list[i].Calls(applyResistanceMethod))
                {
                    var newInst = new CodeInstruction(OpCodes.Call, safeResistanceMethod);
                    newInst.labels.AddRange(list[i].labels);
                    newInst.blocks.AddRange(list[i].blocks);
                    list[i] = newInst;
                }

                // 4. Neutralize vanilla ApplyArmor to avoid double armor mitigation
                if (list[i].Calls(applyArmorMethod))
                {
                    var newInst = new CodeInstruction(OpCodes.Call, safeArmorMethod);
                    newInst.labels.AddRange(list[i].labels);
                    newInst.blocks.AddRange(list[i].blocks);
                    list[i] = newInst;
                }
            }
            return list;
        }

        [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> TranspileApplyDamage(IEnumerable<CodeInstruction> instructions)
        {
            var applyModMethod = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyModifier), new[] { typeof(float) });
            var safeApplyModMethod = AccessTools.Method(typeof(CharacterCombatPatch), nameof(SafeApplyPipelineModifier));

            var list = new List<CodeInstruction>(instructions);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Calls(applyModMethod))
                {
                    var newInst = new CodeInstruction(OpCodes.Call, safeApplyModMethod);
                    newInst.labels.AddRange(list[i].labels);
                    newInst.blocks.AddRange(list[i].blocks);
                    list[i] = newInst;
                }
            }
            return list;
        }

        [HarmonyPostfix]
        public static void Postfix(Character __instance, HitData hit, DamageContext? __state)
        {
            if (__state == null) return;

            // Spawn native critical strike visual and sound effects if hit was a critical strike or Exposed Vital Strike
            if (__state.Flags.HasFlag(DamageFlags.CriticalHit) || __state.Flags.HasFlag(DamageFlags.ExposedStrike))
            {
                Character? attacker = hit.GetAttacker();
                __instance.m_critHitEffects.Create(hit.m_point, Quaternion.identity, __instance.transform, 1f, -1,
                    attacker?.GetZDOID() ?? ZDOID.None);
            }

            // Evaluate pain-based Flinch breakpoints (75%, 50%, 25% by default) before finalizing telemetry
            Combat.Stagger.FlinchManager.OnDirectDamageApplied(__state, __state.TargetHealthBeforeHit);

            DamagePipeline.FinalizeHit(__state);
        }
    }

    /// <summary>
    /// Intercepts Character.AddStaggerDamage to enforce the blunt-only poise buildup,
    /// trigger decoupled stagger / artificial stun via StaggerManager, and track CausedStagger telemetry.
    /// </summary>
    [HarmonyPatch(typeof(Character), "AddStaggerDamage")]
    public static class CharacterAddStaggerDamagePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Character __instance, float damage, Vector3 forceDirection, HitData hit, ref bool __result)
        {
            if (__instance == null)
            {
                return true;
            }

            // Only evaluate on the authoritative network owner
            if (!__instance.IsOwner())
            {
                __result = false;
                return false;
            }

            if (__instance.GetHealth() <= 0f || __instance.IsDead())
            {
                __result = false;
                return false;
            }

            var curCtx = DamagePipeline.CurrentContext;
            if (curCtx != null && curCtx.BlockHandledStagger && curCtx.Target == __instance && hit != null)
            {
                // TerminalLayer already evaluated defender stagger for this hit; prevent double-stagger
                __result = false;
                return false;
            }

            if (!Combat.Stagger.StaggerManager.CanBeStaggered(__instance))
            {
                __result = false;
                return false;
            }

            Character? attacker = hit?.GetAttacker();
            float poiseAmount;
            if (hit != null)
            {
                if (!Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled)
                {
                    // Vanilla-faithful stagger damage: Blunt + Slash + Pierce + Lightning
                    poiseAmount = hit.m_damage.GetTotalStaggerDamage() * hit.m_staggerMultiplier;
                }
                else
                {
                    bool isEnemyAttacker = attacker == null || !attacker.IsPlayer();

                    if (isEnemyAttacker && Combat.Defense.Layers.CombatRulesRegistry.EnemyPhysicalInflictsStagger)
                    {
                        // Non-player enemies inflict poise damage with all physical damage types (Blunt, Slash, Pierce)
                        poiseAmount = hit.m_damage.GetTotalPhysicalDamage() * hit.m_staggerMultiplier;
                    }
                    else
                    {
                        // Player attacks: blunt always inflicts poise; slash/pierce inflict poise only if their respective triad perk is disabled
                        float amount = hit.m_damage.m_blunt;

                        if (!Combat.Defense.Layers.CombatRulesRegistry.EnableSlashBleed)
                        {
                            amount += hit.m_damage.m_slash;
                        }

                        if (!Combat.Defense.Layers.CombatRulesRegistry.EnablePierceExposed)
                        {
                            amount += hit.m_damage.m_pierce;
                        }

                        poiseAmount = amount * hit.m_staggerMultiplier;
                    }
                }
            }
            else
            {
                poiseAmount = damage;
            }

            if (poiseAmount <= 0.001f)
            {
                __result = false;
                return false;
            }

            float prevPoise = Combat.Stagger.StaggerManager.GetCurrentPoise(__instance);
            bool brokePoise = Combat.Stagger.StaggerManager.AddPoiseDamage(__instance, poiseAmount, forceDirection, attacker);

            var ctx = DamagePipeline.CurrentContext;
            if (ctx != null)
            {
                float threshold = Combat.Stagger.StaggerManager.GetEffectiveThreshold(__instance);
                string targetName = __instance.GetHoverName();

                if (hit != null && ctx.Target == __instance)
                {
                    float currentPoise = Combat.Stagger.StaggerManager.GetCurrentPoise(__instance);
                    if (brokePoise)
                    {
                        ctx.CausedStagger = true;
                    }

                    if (ctx.Trace != null)
                    {
                        var poiseRec = ctx.PoiseRecord ?? new Combat.Telemetry.PoiseTraceRecord();
                        poiseRec.TargetName = targetName;
                        poiseRec.EffectiveThreshold = threshold;
                        poiseRec.PreviousPoise = prevPoise;
                        poiseRec.CurrentPoise = currentPoise;
                        poiseRec.BrokePoise = brokePoise;
                        poiseRec.FinalPoiseDamage = poiseAmount;

                        float basePoise = hit.m_damage.m_blunt;
                        bool isEnemyAttacker = attacker == null || !attacker.IsPlayer();
                        if (isEnemyAttacker && Combat.Defense.Layers.CombatRulesRegistry.EnemyPhysicalInflictsStagger)
                        {
                            basePoise = hit.m_damage.GetTotalPhysicalDamage();
                        }
                        else
                        {
                            if (!Combat.Defense.Layers.CombatRulesRegistry.EnableSlashBleed) basePoise += hit.m_damage.m_slash;
                            if (!Combat.Defense.Layers.CombatRulesRegistry.EnablePierceExposed) basePoise += hit.m_damage.m_pierce;
                        }
                        poiseRec.BasePoiseDamage = basePoise;

                        // Refresh weapon stagger multiplier in case an archetype override adjusted it after priority 75
                        if (hit.m_staggerMultiplier > 0f && System.Math.Abs(hit.m_staggerMultiplier - 1.0f) > 0.001f && poiseRec.MultiplierSources.Count == 0)
                        {
                            poiseRec.MultiplierProduct *= hit.m_staggerMultiplier;
                            string srcName = !string.IsNullOrEmpty(ctx.Trace.WeaponName) ? ctx.Trace.WeaponName : "Weapon";
                            if (!string.IsNullOrEmpty(ctx.Trace.AttackDisplayName)) srcName += $" [{ctx.Trace.AttackDisplayName}]";
                            poiseRec.MultiplierSources.Add($"x{hit.m_staggerMultiplier:F2} ('{srcName} Multiplier')");
                        }

                        ctx.Trace.RecordPoise(poiseRec);
                    }
                }
                else if (hit == null)
                {
                    if (brokePoise)
                    {
                        ctx.Trace?.RecordStep(DamagePhase.TargetDefenses, "Guard Broken",
                            $"Block overwhelmed by {poiseAmount:F1} Poise damage -> STAGGERED ({targetName} poise broken: {threshold:F1}/{threshold:F1})", poiseAmount);
                    }
                    else
                    {
                        float currentPoise = Combat.Stagger.StaggerManager.GetCurrentPoise(__instance);
                        ctx.Trace?.RecordStep(DamagePhase.TargetDefenses, "Block Poise Absorbed",
                            $"Absorbed {poiseAmount:F1} Block Poise damage ({currentPoise:F1}/{threshold:F1} [{(currentPoise / threshold):P0}])", poiseAmount);
                    }
                }
            }

            __result = brokePoise;
            return false; // Skip vanilla linear clamp and native Stagger call
        }

        [HarmonyPostfix]
        public static void Postfix(Character __instance, bool __result)
        {
            // Fallback for vanilla mode: flag CausedStagger if vanilla broke poise
            if (__result && (!Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled))
            {
                var ctx = DamagePipeline.CurrentContext;
                if (ctx != null && ctx.Target == __instance)
                {
                    ctx.CausedStagger = true;
                }
            }
        }
    }

    /// <summary>
    /// Replaces vanilla linear poise decay with VikingLib's 3.0s linger window,
    /// 15%/s exponential decay, and artificial stun countdown.
    /// </summary>
    [HarmonyPatch(typeof(Character), "UpdateStagger")]
    public static class CharacterUpdateStaggerPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Character __instance, float dt)
        {
            if (__instance == null)
            {
                return true;
            }

            Combat.Stagger.StaggerManager.Update(__instance, dt);
            Combat.Stagger.FlinchManager.Update(__instance, dt);
            return false;
        }
    }

    /// <summary>
    /// Overrides Character.GetStaggerTreshold with StaggerManager.GetEffectiveThreshold
    /// across both Vanilla and Overhaul modes.
    /// </summary>
    [HarmonyPatch(typeof(Character), "GetStaggerTreshold")]
    public static class CharacterGetStaggerTresholdPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Character __instance, ref float __result)
        {
            if (__instance == null) return;

            __result = Combat.Stagger.StaggerManager.GetEffectiveThreshold(__instance);
        }
    }

    /// <summary>
    /// Feeds VikingLib's poise percentage (or remaining stagger duration while staggered)
    /// into Character.GetStaggerPercentage so Hud.UpdateStagger always mirrors StaggerManager.
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.GetStaggerPercentage))]
    public static class CharacterGetStaggerPercentagePatch
    {
        [HarmonyPostfix]
        public static void Postfix(Character __instance, ref float __result)
        {
            if (__instance == null)
                return;

            __result = Combat.Stagger.StaggerManager.IsStaggering(__instance)
                ? Combat.Stagger.StaggerManager.GetStaggerFraction(__instance)
                : Combat.Stagger.StaggerManager.GetPoisePercentage(__instance);
        }
    }

    /// <summary>
    /// Hooks Character.IsStaggering to report true while undergoing a stagger or artificial stun
    /// under VikingLib's uniform configurable duration, universally locking out movement, attacks,
    /// dodging, and jumps across the entire game engine.
    /// </summary>
    [HarmonyPatch(typeof(Character), nameof(Character.IsStaggering))]
    public static class CharacterIsStaggeringPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Character __instance, ref bool __result)
        {
            if (__result || __instance == null) return;

            if (Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled &&
                Combat.Stagger.StaggerManager.IsStaggering(__instance))
            {
                __result = true;
            }
        }
    }

    /// <summary>
    /// Guarantees that native stagger animations always trigger their animator clip
    /// and face the proper deflection direction without being suppressed by extended stagger timers.
    /// </summary>
    [HarmonyPatch(typeof(Character), "RPC_Stagger")]
    public static class CharacterRPC_StaggerPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Character __instance, long sender, Vector3 forceDirection)
        {
            if (!Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled || __instance == null)
                return true;

            if (forceDirection.magnitude > 0.01f)
            {
                forceDirection.y = 0f;
                if (forceDirection.sqrMagnitude > 0.0001f)
                {
                    __instance.transform.rotation = Quaternion.LookRotation(-forceDirection);
                }
            }

            var zanim = Stats.CharacterStatsHelper.GetZAnim(__instance);
            if (zanim != null)
            {
                zanim.SetSpeed(1f);
                zanim.SetTrigger("stagger");
            }

            return false;
        }
    }

    /// <summary>
    /// Resets poise and restores animator playback speed when a character dies.
    /// </summary>
    [HarmonyPatch(typeof(Character), "OnDeath")]
    public static class CharacterOnDeathPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Character __instance)
        {
            if (__instance != null)
            {
                Combat.Stagger.StaggerManager.Reset(__instance);
                Combat.Stagger.FlinchManager.Reset(__instance);
            }
        }
    }

    /// <summary>
    /// Resets poise and restores animator playback speed when a player dies (Player overrides Character.OnDeath).
    /// </summary>
    [HarmonyPatch(typeof(Player), "OnDeath")]
    public static class PlayerOnDeathPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Player __instance)
        {
            if (__instance != null)
            {
                Combat.Stagger.StaggerManager.Reset(__instance);
                Combat.Stagger.FlinchManager.Reset(__instance);
                Combat.Block.GuardStaminaManager.Reset(__instance);
            }
        }
    }

    /// <summary>
    /// Resets poise and cleans up state when a character is destroyed or despawns.
    /// </summary>
    [HarmonyPatch(typeof(Character), "OnDestroy")]
    public static class CharacterOnDestroyPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Character __instance)
        {
            if (__instance != null)
            {
                Combat.Stagger.StaggerManager.Reset(__instance);
                Combat.Stagger.FlinchManager.Reset(__instance);
                if (__instance is Player player)
                {
                    Combat.Block.GuardStaminaManager.Reset(player);
                }
            }
        }
    }

    /// <summary>
    /// Pauses monster AI updates while staggered, artificially stunned, or briefly flinching.
    /// </summary>
    [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.UpdateAI))]
    public static class BaseAIUpdateAIPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(BaseAI __instance)
        {
            if (!Combat.Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled || __instance == null)
                return true;

            var character = Stats.CharacterStatsHelper.GetCharacter(__instance);
            if (character != null &&
                (Combat.Stagger.StaggerManager.IsStaggering(character) || character.IsStaggering()))
            {
                __instance.StopMoving();
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Prevents players from raising or maintaining guard while at 0 stamina when GuardStaminaEnabled is active.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.IsBlocking))]
    public static class HumanoidIsBlockingPatch
    {
        [HarmonyPostfix]
        public static void Postfix(Humanoid __instance, ref bool __result)
        {
            if (!__result || __instance == null) return;
            if (!Combat.Block.GuardStaminaManager.CanMaintainOrRaiseGuard(__instance))
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Drives GuardStaminaManager Raise/Hold/Lower transitions and SE_ParryStance buff from Humanoid.UpdateBlock.
    /// </summary>
    [HarmonyPatch(typeof(Humanoid), "UpdateBlock")]
    public static class HumanoidUpdateBlockPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Humanoid __instance, out bool __state)
        {
            __state = __instance != null && Stats.CharacterStatsHelper.GetInternalBlockingState(__instance);
        }

        [HarmonyPostfix]
        public static void Postfix(Humanoid __instance, float dt, bool __state)
        {
            if (__instance == null) return;
            bool nowBlocking = Stats.CharacterStatsHelper.GetInternalBlockingState(__instance);
            Combat.Block.GuardStaminaManager.UpdateGuard(__instance, __state, nowBlocking, dt);
        }
    }
}
