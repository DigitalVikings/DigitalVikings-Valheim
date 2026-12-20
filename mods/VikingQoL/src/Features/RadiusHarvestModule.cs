using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class RadiusHarvestModule
    {
        private static readonly List<Pickable> PickableBuffer = new List<Pickable>(64);
        private static bool _isSweeping;

        private static bool IsHarvestModifierHeld()
        {
            return ModConfig.IsShortcutHeld(ModConfig.RadiusHarvestShortcut.Value, ModConfig.RadiusHarvestRequireModifier.Value);
        }

        [HarmonyPatch(typeof(Player), "Interact")]
        internal static class PlayerInteractPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Player __instance, GameObject go, bool hold, bool __runOriginal, out Pickable? __state)
            {
                __state = null;

                if (!__runOriginal || _isSweeping || hold || __instance == null || __instance != Player.m_localPlayer || go == null)
                {
                    return;
                }

                if (__instance.InAttack() || __instance.InDodge() || !IsHarvestModifierHeld())
                {
                    return;
                }

                Pickable? pickable = go.GetComponentInParent<Pickable>();
                if (pickable == null || !pickable || !pickable.CanBePicked())
                {
                    return;
                }

                if (!PrivateArea.CheckAccess(pickable.transform.position, 0f, false))
                {
                    return;
                }

                __state = pickable;
            }

            [HarmonyPostfix]
            private static void Postfix(Player __instance, bool alt, Pickable? __state)
            {
                if (__state == null || _isSweeping || __instance == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                Vector3 origin = __state.transform.position;
                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.RadiusHarvest, __instance, origin);
                if (!allowance.Allowed)
                {
                    return;
                }

                float radius = Mathf.Clamp(allowance.Range, 1f, 20f);
                string targetKey = PickableRegistry.GetItemKey(__state);
                PickableRegistry.QueryMatchingInRadius(origin, radius, targetKey, PickableBuffer);

                if (PickableBuffer.Count == 0)
                {
                    return;
                }

                _isSweeping = true;
                int harvestedCount = 0;
                try
                {
                    for (int i = 0; i < PickableBuffer.Count; i++)
                    {
                        Pickable candidate = PickableBuffer[i];
                        if (candidate == null || !candidate || candidate == __state)
                        {
                            continue;
                        }

                        if (!candidate.CanBePicked())
                        {
                            continue;
                        }

                        ZNetView? nview = candidate.GetComponent<ZNetView>();
                        if (nview == null || !nview.IsValid())
                        {
                            continue;
                        }

                        if (!PrivateArea.CheckAccess(candidate.transform.position, 0f, false))
                        {
                            continue;
                        }

                        candidate.Interact(__instance, false, alt);
                        harvestedCount++;
                    }
                }
                finally
                {
                    _isSweeping = false;
                    PickableBuffer.Clear();
                }

                if (harvestedCount > 0)
                {
                    __instance.Message(MessageHud.MessageType.TopLeft, $"Harvested {harvestedCount + 1} nearby {__state.GetHoverName()}.");
                }
            }
        }
    }
}
