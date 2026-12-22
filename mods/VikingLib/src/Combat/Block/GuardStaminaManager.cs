#nullable enable
using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Combat.Defense.Layers;
using VikingLib.Configuration;
using VikingLib.Stats;
using VikingLib.StatusEffects;

namespace VikingLib.Combat.Block
{
    /// <summary>
    /// Provider delegate allowing downstream mods (such as VikingWeapons) to supply
    /// Raise Guard upfront stamina cost and Hold Guard continuous drain per blocker.
    /// Returning false leaves the blocker on vanilla hit-time stamina drain.
    /// </summary>
    public delegate bool GuardStaminaCostDelegate(
        Humanoid humanoid,
        ItemDrop.ItemData? blocker,
        out float raiseCost,
        out float holdDrainPerSecond);

    /// <summary>
    /// Vanilla-neutral guard lifecycle hook managing optional Raise/Hold stamina drain via
    /// <see cref="CostProvider"/> and the short-lived <see cref="CanonicalStatusEffects.ParryStanceId"/> buff.
    /// Opinionated weight-class policy lives in downstream mods (such as VikingWeapons).
    /// </summary>
    public static class GuardStaminaManager
    {
        private sealed class GuardState
        {
            public float LastEmptyFlashTime = -100f;
        }

        private static readonly ConditionalWeakTable<Humanoid, GuardState> _states = new();
        private const float EmptyFlashCooldownSeconds = 0.6f;

        /// <summary>
        /// Optional cost provider registered by downstream mods (default null = vanilla hit-time drain).
        /// </summary>
        public static GuardStaminaCostDelegate? CostProvider { get; set; }

        public static bool IsActiveFor(Humanoid? humanoid, ItemDrop.ItemData? blocker) =>
            humanoid != null &&
            CostProvider != null &&
            CostProvider(humanoid, blocker, out _, out _);

        /// <summary>
        /// Gates raising or maintaining guard when a <see cref="CostProvider"/> is active for this blocker.
        /// Players at 0 stamina cannot raise or hold their guard.
        /// </summary>
        public static bool CanMaintainOrRaiseGuard(Humanoid humanoid)
        {
            if (humanoid == null) return false;
            if (humanoid is not Player player) return true;
            if (!IsActiveFor(humanoid, CharacterStatsHelper.GetCurrentBlocker(humanoid))) return true;

            if (player.GetStamina() <= 0.001f)
            {
                var state = _states.GetOrCreateValue(humanoid);
                if (player == Player.m_localPlayer && Time.time - state.LastEmptyFlashTime >= EmptyFlashCooldownSeconds)
                {
                    state.LastEmptyFlashTime = Time.time;
                    Hud.instance?.StaminaBarEmptyFlash();
                }
                return false;
            }

            return true;
        }

        /// <summary>
        /// Handles Raise edge (optional upfront cost + SE_ParryStance), Hold tick (optional continuous drain),
        /// and Lower edge (clears SE_ParryStance). Called from Humanoid.UpdateBlock Postfix.
        /// </summary>
        public static void UpdateGuard(Humanoid humanoid, bool wasBlocking, bool isBlocking, float dt)
        {
            if (humanoid == null) return;
            var nview = CharacterStatsHelper.GetNView(humanoid);
            if (nview != null && nview.IsValid() && !nview.IsOwner()) return;

            ItemDrop.ItemData? blocker = CharacterStatsHelper.GetCurrentBlocker(humanoid);
            float raiseCost = 0f;
            float holdDrain = 0f;
            bool hasCosts = CostProvider != null && CostProvider(humanoid, blocker, out raiseCost, out holdDrain);

            if (!wasBlocking && isBlocking)
            {
                if (hasCosts && raiseCost > 0.001f && humanoid is Player raisePlayer)
                {
                    raisePlayer.UseStamina(raiseCost);
                }

                if (CombatRulesRegistry.ParryStanceEnabled && DefenseStackRegistry.CanBlockerParry(humanoid, blocker))
                {
                    float parryWindow = CharacterStatManager.GetStat(humanoid, CharacterStatType.ParryWindow);
                    if (parryWindow <= 0.001f) parryWindow = 0.25f;
                    StatusEffectRegistry.Apply(humanoid, CanonicalStatusEffects.ParryStanceId, customDuration: parryWindow);
                }
            }
            else if (isBlocking && hasCosts && holdDrain > 0.0001f && humanoid is Player holdPlayer && dt > 0f)
            {
                float drain = holdDrain * dt;
                ref float stamina = ref CharacterStatsHelper.GetPlayerStaminaRef(holdPlayer);
                stamina = Mathf.Max(0f, stamina - drain);
                nview?.GetZDO()?.Set(ZDOVars.s_stamina, stamina);
            }
            else if (wasBlocking && !isBlocking)
            {
                StatusEffectRegistry.Remove(humanoid, CanonicalStatusEffects.ParryStanceId);
            }
        }

        public static void Reset(Character? character)
        {
            if (character is Humanoid humanoid)
            {
                _states.Remove(humanoid);
                if (humanoid.IsOwner())
                {
                    StatusEffectRegistry.Remove(humanoid, CanonicalStatusEffects.ParryStanceId);
                }
            }
        }
    }
}
