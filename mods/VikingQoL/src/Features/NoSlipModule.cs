using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class NoSlipModule
    {
        [HarmonyPatch(typeof(Character), "GetSlideAngle")]
        internal static class CharacterGetSlideAnglePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Character __instance, ref float __result)
            {
                Player? localPlayer = Player.m_localPlayer;
                if (__instance == null || localPlayer == null || __instance != localPlayer)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.NoSlip, localPlayer, localPlayer.transform.position).Allowed)
                {
                    return;
                }

                Collider? groundCollider = __instance.GetLastGroundCollider();
                bool isBuiltStructure = groundCollider != null && groundCollider.GetComponentInParent<Piece>() != null;

                if (isBuiltStructure)
                {
                    if (ModConfig.NoSlipStructures.Value)
                    {
                        __result = Mathf.Max(__result, ModConfig.NoSlipStructureAngle.Value);
                    }
                }
                else if (ModConfig.NoSlipNaturalSlopes.Value)
                {
                    __result = Mathf.Max(__result, ModConfig.NoSlipTerrainAngle.Value);
                }
            }
        }
    }
}
