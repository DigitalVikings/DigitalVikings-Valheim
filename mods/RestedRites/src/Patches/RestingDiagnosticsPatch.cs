using System.Collections.Generic;
using HarmonyLib;
using RestedRites.Configuration;
using UnityEngine;

namespace RestedRites.Patches
{
    [HarmonyPatch(typeof(Player))]
    public static class RestingDiagnosticsPatch
    {
        private static readonly AccessTools.FieldRef<Player, float> NearFireTimerRef =
            AccessTools.FieldRefAccess<Player, float>("m_nearFireTimer");

        [HarmonyPrefix]
        [HarmonyPatch("UpdateEnvStatusEffects")]
        public static void UpdateEnvStatusEffects_Prefix(Player __instance, out bool __state)
        {
            __state = false;
            if (!ModConfig.ModEnabled.Value || !ModConfig.LogRestingTransitions.Value || __instance != Player.m_localPlayer)
            {
                return;
            }

            var seMan = __instance.GetSEMan();
            __state = seMan != null && seMan.HaveStatusEffect(SEMan.s_statusEffectResting);
        }

        [HarmonyPostfix]
        [HarmonyPatch("UpdateEnvStatusEffects")]
        public static void UpdateEnvStatusEffects_Postfix(Player __instance, bool __state)
        {
            if (!__state || !ModConfig.ModEnabled.Value || !ModConfig.LogRestingTransitions.Value || __instance != Player.m_localPlayer)
            {
                return;
            }

            var seMan = __instance.GetSEMan();
            if (seMan == null || seMan.HaveStatusEffect(SEMan.s_statusEffectResting))
            {
                // Still resting
                return;
            }

            // Player just transitioned from resting to not resting!
            DiagnoseRestingLoss(__instance, seMan);
        }

        private static void DiagnoseRestingLoss(Player player, SEMan seMan)
        {
            var reasons = new List<string>();

            // 1. Nearby Fire
            float nearFireTimer = NearFireTimerRef(player);
            if (nearFireTimer >= 0.25f && !seMan.HaveStatusEffect(SEMan.s_statusEffectCampFire))
            {
                reasons.Add("No nearby fire (distance to burning fireplace exceeded or fire extinguished)");
            }

            // 2. Shelter & Sitting
            bool inShelter = player.InShelter();
            bool isSitting = player.IsSitting();
            if (!inShelter && !isSitting)
            {
                reasons.Add("Insufficient shelter / No roof (not sheltered and not sitting)");
            }

            // 3. Enemies Sensing Player
            if (player.IsSensed())
            {
                reasons.Add("Enemies nearby (hostile creature alerted or sensing player)");
            }

            // 4. Environmental Debuffs
            bool isInsideWarmCozy = EffectArea.IsPointInsideArea(player.transform.position, EffectArea.Type.WarmCozyArea, 1f) != null;
            if (seMan.HaveStatusEffect(SEMan.s_statusEffectWet) && !isInsideWarmCozy)
            {
                reasons.Add("Environmental debuff: Wet (and outside warm cozy area)");
            }
            if (seMan.HaveStatusEffect(SEMan.s_statusEffectCold))
            {
                reasons.Add("Environmental debuff: Cold");
            }
            if (seMan.HaveStatusEffect(SEMan.s_statusEffectFreezing))
            {
                reasons.Add("Environmental debuff: Freezing");
            }
            if (seMan.HaveStatusEffect(SEMan.s_statusEffectBurning))
            {
                reasons.Add("Environmental debuff: Burning");
            }
            if (seMan.HaveStatusEffect(SEMan.s_statusEffectSmoked))
            {
                reasons.Add("Environmental debuff: Smoked / Smoke inhalation");
            }

            // 5. Player Actions / State
            if (player.IsSwimming())
            {
                reasons.Add("Player motion: Swimming in water");
            }
            if (player.InAttack())
            {
                reasons.Add("Player action: Attacking");
            }
            if (player.InDodge())
            {
                reasons.Add("Player action: Dodging");
            }
            if (player.IsDead())
            {
                reasons.Add("Player died");
            }

            string reasonText = reasons.Count > 0 ? string.Join("; ", reasons) : "Unknown condition changed";
            RestedRitesPlugin.Log.LogInfo($"Player lost Resting status. Reason: {reasonText}");
        }
    }
}
