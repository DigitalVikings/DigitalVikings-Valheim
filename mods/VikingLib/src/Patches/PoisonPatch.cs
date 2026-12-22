using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using VikingLib.Combat.Defense.Layers;
using VikingLib.Configuration;

namespace VikingLib.Patches
{
    /// <summary>
    /// Extends vanilla <see cref="SE_Poison"/> in place so <c>MultiSliceStacking</c> mode tracks
    /// independent overlapping venom slices while preserving native <c>SEMan.s_statusEffectPoison</c>
    /// identity, VFX, SFX, icons, and network sync. In <c>VanillaStrongestWins</c> mode, vanilla code
    /// runs completely untouched.
    /// </summary>
    [HarmonyPatch(typeof(SE_Poison))]
    public static class PoisonPatch
    {
        private sealed class PoisonSlice
        {
            public float RemainingDamage;
            public float DamagePerTick;
            public float TickInterval;
            public float RemainingTime;
            public float Timer;
        }

        private sealed class PoisonStackState
        {
            public readonly List<PoisonSlice> Slices = new();

            public float GetMaxRemainingTime()
            {
                float max = 0f;
                for (int i = 0; i < Slices.Count; i++)
                {
                    if (Slices[i].RemainingTime > max) max = Slices[i].RemainingTime;
                }
                return max;
            }

            public float GetTotalRemainingDamage()
            {
                float total = 0f;
                for (int i = 0; i < Slices.Count; i++)
                {
                    total += Mathf.Max(0f, Slices[i].RemainingDamage);
                }
                return total;
            }
        }

        private static readonly ConditionalWeakTable<SE_Poison, PoisonStackState> _states = new();
        private static readonly AccessTools.FieldRef<StatusEffect, float> _timeRef =
            AccessTools.FieldRefAccess<StatusEffect, float>("m_time");

        public static bool TryGetRemainingDamage(SE_Poison? se, out float remainingDamage)
        {
            remainingDamage = 0f;
            if (se == null) return false;
            if (!_states.TryGetValue(se, out var state) || state.Slices.Count == 0) return false;
            remainingDamage = state.GetTotalRemainingDamage();
            return remainingDamage > 0.001f;
        }

        [HarmonyPatch(nameof(SE_Poison.AddDamage))]
        [HarmonyPrefix]
        public static bool PrefixAddDamage(SE_Poison __instance, float damage, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (CombatRulesRegistry.PoisonMode != PoisonModel.MultiSliceStacking) return true;
            if (__instance == null || damage <= 0.001f) return false;

            float tickInterval = Mathf.Max(0.25f, CombatRulesRegistry.PoisonTickIntervalSeconds);
            float duration = Mathf.Max(tickInterval, CombatRulesRegistry.PoisonStackDurationSeconds);
            int ticks = Mathf.Max(1, Mathf.RoundToInt(duration / tickInterval));
            float alignedDuration = ticks * tickInterval;

            var state = _states.GetOrCreateValue(__instance);
            state.Slices.Add(new PoisonSlice
            {
                RemainingDamage = damage,
                DamagePerTick = damage / ticks,
                TickInterval = tickInterval,
                RemainingTime = alignedDuration,
                Timer = tickInterval
            });

            __instance.m_ttl = _timeRef(__instance) + state.GetMaxRemainingTime();
            return false;
        }

        [HarmonyPatch(nameof(SE_Poison.UpdateStatusEffect))]
        [HarmonyPrefix]
        public static bool PrefixUpdateStatusEffect(SE_Poison __instance, float dt, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (__instance == null) return true;
            if (!_states.TryGetValue(__instance, out var state) || state.Slices.Count == 0) return true;

            ref float time = ref _timeRef(__instance);
            time += dt;

            float totalTickDamage = 0f;
            for (int i = state.Slices.Count - 1; i >= 0; i--)
            {
                var slice = state.Slices[i];
                slice.RemainingTime -= dt;
                slice.Timer -= dt;

                while (slice.Timer <= 0f && slice.RemainingDamage > 0.001f)
                {
                    slice.Timer += slice.TickInterval;
                    float tick = Mathf.Min(slice.DamagePerTick, slice.RemainingDamage);
                    slice.RemainingDamage -= tick;
                    totalTickDamage += tick;
                }

                if (slice.RemainingTime <= 0f || slice.RemainingDamage <= 0.001f)
                {
                    state.Slices.RemoveAt(i);
                }
            }

            if (totalTickDamage > 0.001f && __instance.m_character != null && !__instance.m_character.IsDead())
            {
                var hitData = new HitData
                {
                    m_point = __instance.m_character.GetCenterPoint(),
                    m_hitType = HitData.HitType.Poisoned
                };
                hitData.m_damage.m_poison = totalTickDamage;

                bool prevSuppress = CharacterCombatPatch.SuppressApplyDamageDifficulty;
                CharacterCombatPatch.SuppressApplyDamageDifficulty = true;
                try
                {
                    __instance.m_character.ApplyDamage(hitData, showDamageText: true, triggerEffects: false);
                }
                finally
                {
                    CharacterCombatPatch.SuppressApplyDamageDifficulty = prevSuppress;
                }

                var fx = __instance.m_tickEffect?.Create(__instance.m_character.transform.position, __instance.m_character.transform.rotation);
                if (fx != null)
                {
                    var zdoid = __instance.m_character.GetZDOID();
                    for (int i = 0; i < fx.Length; i++)
                    {
                        var zsfx = fx[i] != null ? fx[i].GetComponent<ZSFX>() : null;
                        if (zsfx != null)
                        {
                            zsfx.SetSoundEffectCreator(zdoid);
                        }
                    }
                }
            }

            float maxRemaining = state.GetMaxRemainingTime();
            __instance.m_ttl = maxRemaining > 0f ? time + maxRemaining : time;
            return false;
        }
    }
}
