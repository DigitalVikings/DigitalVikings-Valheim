#nullable enable
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using VikingSkills.Configuration;
using VikingSkills.Data;

namespace VikingSkills.Patches
{
    /// <summary>
    /// Awards XP for Tenacity (blocked-hit tracking) and Endurance (cumulative stamina spent).
    /// </summary>
    [HarmonyPatch]
    public static class BodySkillXpPatch
    {
        private static readonly ConditionalWeakTable<HitData, object> _blockedHits = new();
        private static readonly object _marker = new();
        private static float _staminaSpendAccumulator;

        public static bool WasBlocked(HitData? hit) =>
            hit != null && _blockedHits.TryGetValue(hit, out _);

        [HarmonyPatch(typeof(Humanoid), "BlockAttack")]
        [HarmonyPostfix]
        private static void PostfixBlockAttack(Humanoid __instance, HitData hit, bool __result)
        {
            if (__instance == Player.m_localPlayer && __result && hit != null)
            {
                _blockedHits.GetValue(hit, _ => _marker);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UseStamina))]
        [HarmonyPostfix]
        private static void PostfixUseStamina(Player __instance, float v)
        {
            if (!ModConfig.ModEnabled.Value) return;
            if (__instance != Player.m_localPlayer || v <= 0f) return;
            if (BodySkills.Endurance == Skills.SkillType.None) return;

            _staminaSpendAccumulator += v;
            const float step = 25f;
            while (_staminaSpendAccumulator >= step)
            {
                _staminaSpendAccumulator -= step;
                __instance.RaiseSkill(BodySkills.Endurance, ModConfig.EnduranceXpPer25Stamina.Value);
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.OnSpawned))]
        [HarmonyPostfix]
        private static void PostfixOnSpawned(Player __instance)
        {
            if (__instance == Player.m_localPlayer)
            {
                _staminaSpendAccumulator = 0f;
            }
        }
    }
}
