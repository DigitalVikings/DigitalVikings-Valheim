using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Combat.Attacks;
using VikingLib.Configuration;
using VikingLib.Stats;

namespace VikingLib.Combat.Stagger
{
    /// <summary>
    /// Simple pain-based attack interruption (Flinch) system driven by crossing HP breakpoints (75%, 50%, 25% by default).
    /// When a flinch-eligible creature crosses a breakpoint while mid-attack, its active swing is cleanly aborted and
    /// crossfaded back to locomotion/idle without triggering a stagger clip or altering animator playback speed.
    /// Unused breakpoints are consumed when crossed.
    /// </summary>
    public static class FlinchManager
    {
        private sealed class FlinchState
        {
            public bool Initialized;
            public float LowestHpFraction = 1f;
            public int LastIdleStateHash;
        }

        private static readonly int s_animatorTagAttack = ZSyncAnimation.GetHash("attack");
        private static readonly int s_animatorTagStagger = ZSyncAnimation.GetHash("stagger");
        private static readonly int s_stateMovement = Animator.StringToHash("Movement");
        private static readonly int s_stateIdle = Animator.StringToHash("Idle");
        private static readonly float[] DefaultBreakpoints = { 0.75f, 0.50f, 0.25f };
        private static readonly ConditionalWeakTable<Character, FlinchState> _states = new();

        /// <summary>
        /// Optional extension hook for downstream mods (e.g. VikingFoes) to override whether a creature can flinch.
        /// Return null to use VikingLib's default heuristic (HasNativeAnimation &amp;&amp; !IsBoss).
        /// </summary>
        public static Func<Character, bool?>? FlinchEligibilityProvider { get; set; }

        /// <summary>
        /// Optional extension hook for downstream mods (e.g. VikingFoes) to supply custom HP breakpoints (descending in (0, 1)).
        /// Return null to use VikingLib's default breakpoints (0.75, 0.50, 0.25).
        /// </summary>
        public static Func<Character, float[]?>? FlinchBreakpointsProvider { get; set; }

        public static bool CanFlinch(Character? target)
        {
            if (target == null || !Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled ||
                !Defense.Layers.CombatRulesRegistry.FlinchEnabled)
                return false;

            if (target.IsDead() || target.IsPlayer() || target.IsBoss())
                return false;

            if (FlinchEligibilityProvider != null)
            {
                try
                {
                    bool? custom = FlinchEligibilityProvider(target);
                    if (custom.HasValue) return custom.Value;
                }
                catch { }
            }

            return CreatureStaggerTable.GetProfile(target).HasNativeAnimation;
        }

        public static float[] GetBreakpoints(Character target)
        {
            if (FlinchBreakpointsProvider != null)
            {
                try
                {
                    var custom = FlinchBreakpointsProvider(target);
                    if (custom != null && custom.Length > 0) return custom;
                }
                catch { }
            }

            return DefaultBreakpoints;
        }

        /// <summary>
        /// Evaluates whether a direct hit crossed one or more HP pain breakpoints.
        /// If crossed while the creature is actively attacking, aborts the attack and crossfades back to idle/movement.
        /// Breakpoints are always consumed when crossed.
        /// </summary>
        public static void OnDirectDamageApplied(DamageContext ctx, float hpBefore)
        {
            if (ctx == null || ctx.IsPreview || ctx.IsCancelled || ctx.IsKillingBlow) return;
            if (ctx.Flags.HasFlag(DamageFlags.DoT)) return;

            var target = ctx.Target;
            if (target == null || !target.IsOwner() || !CanFlinch(target)) return;

            float maxHp = target.GetMaxHealth();
            float hpAfter = target.GetHealth();
            if (maxHp <= 0.001f || hpAfter <= 0f) return;

            float fracBefore = Mathf.Clamp01(hpBefore / maxHp);
            float fracAfter = Mathf.Clamp01(hpAfter / maxHp);

            var state = _states.GetOrCreateValue(target);
            if (!state.Initialized)
            {
                state.LowestHpFraction = fracBefore;
                state.Initialized = true;
            }

            if (fracAfter >= state.LowestHpFraction) return;

            float[] breakpoints = GetBreakpoints(target);
            float? crossedBp = null;
            for (int i = 0; i < breakpoints.Length; i++)
            {
                float bp = breakpoints[i];
                if (bp < state.LowestHpFraction && fracAfter <= bp)
                {
                    crossedBp = bp;
                }
            }

            // Always consume crossed breakpoints even if the creature is not attacking
            state.LowestHpFraction = fracAfter;

            if (!crossedBp.HasValue || StaggerManager.IsStaggering(target)) return;

            if (target is not Humanoid humanoid || !humanoid.InAttack()) return;

            var curAtk = HumanoidAttackHelper.GetCurrentAttack(humanoid);
            curAtk?.Abort();
            curAtk?.Stop();

            var baseAI = target.GetBaseAI();
            baseAI?.ChargeStop();
            baseAI?.StopMoving();

            var anim = CharacterStatsHelper.GetAnimator(target);
            if (anim != null)
            {
                int exitHash = state.LastIdleStateHash;
                if (exitHash == 0)
                {
                    if (anim.HasState(0, s_stateMovement)) exitHash = s_stateMovement;
                    else if (anim.HasState(0, s_stateIdle)) exitHash = s_stateIdle;
                }

                if (exitHash != 0)
                {
                    anim.CrossFadeInFixedTime(exitHash, 0.12f, 0);
                }
            }

            ctx.TriggeredFlinch = true;
            ctx.Trace?.RecordStep(
                DamagePhase.PostHitProcs,
                "Flinch Interrupt",
                $"Crossed {crossedBp.Value * 100f:F0}% HP breakpoint mid-attack -> Interrupted swing",
                crossedBp.Value);
        }

        /// <summary>
        /// Lightweight tracker capturing the creature's most recent non-attack, non-stagger animator state hash
        /// for clean attack-interrupt crossfades. Only runs for characters already tracked in <see cref="_states"/>.
        /// </summary>
        public static void Update(Character character, float dt)
        {
            if (character == null || !_states.TryGetValue(character, out var state)) return;
            if (character is not Humanoid humanoid || humanoid.InAttack() || StaggerManager.IsStaggering(character))
                return;

            var anim = CharacterStatsHelper.GetAnimator(character);
            if (anim == null) return;

            var curInfo = anim.GetCurrentAnimatorStateInfo(0);
            if (curInfo.tagHash != s_animatorTagAttack && curInfo.tagHash != s_animatorTagStagger)
            {
                state.LastIdleStateHash = curInfo.fullPathHash;
            }
        }

        public static void Reset(Character? character)
        {
            if (character != null)
            {
                _states.Remove(character);
            }
        }
    }
}
