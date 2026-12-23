using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class RefuelFromContainersModule
    {
        private static string LocalizeName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
            {
                return string.Empty;
            }

            return Localization.instance != null ? Localization.instance.Localize(rawName) : rawName;
        }

        [HarmonyPatch(typeof(Fireplace), "Interact")]
        internal static class FireplaceInteractPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Fireplace __instance, bool __runOriginal, Humanoid user, bool hold, bool alt, ref bool __result)
            {
                if (!__runOriginal || __instance == null || !__instance.m_canRefill || __instance.m_infiniteFuel)
                {
                    return true;
                }

                if (user is not Player player || player != Player.m_localPlayer || alt)
                {
                    return true;
                }

                if (__instance.m_fuelItem?.m_itemData?.m_shared == null)
                {
                    return true;
                }

                ZNetView? nview = __instance.GetComponent<ZNetView>();
                ZDO? zdo = nview?.GetZDO();
                if (nview == null || !nview.IsValid() || zdo == null)
                {
                    return true;
                }

                // Let vanilla handle toggle-off when allowed.
                float currentFuel = zdo.GetFloat(ZDOVars.s_fuel);
                if (__instance.m_canTurnOff && !hold && currentFuel > 0f)
                {
                    return true;
                }

                // Let vanilla consume from the player's own inventory first (matching Craft/Build).
                string fuelSharedName = __instance.m_fuelItem.m_itemData.m_shared.m_name;
                Inventory? inventory = player.GetInventory();
                if (inventory != null && inventory.HaveItem(fuelSharedName))
                {
                    return true;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.RefuelFromContainers, player, __instance.transform.position);
                if (!allowance.Allowed)
                {
                    return true;
                }

                if (!PrivateArea.CheckAccess(__instance.transform.position))
                {
                    return true;
                }

                if (Mathf.CeilToInt(currentFuel) >= (int)__instance.m_maxFuel)
                {
                    return true;
                }

                int dispatched = StationQuickFillModule.DispatchSingleItemFill(
                    player,
                    __instance.transform.position,
                    allowance,
                    fuelSharedName,
                    1,
                    payloads =>
                    {
                        if (nview == null || !nview || !nview.IsValid())
                        {
                            ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                            return;
                        }

                        ZDO? liveZdo = nview.GetZDO();
                        int delivered = 0;
                        var overflow = new List<TxItemSpec>();

                        for (int i = 0; i < payloads.Count; i++)
                        {
                            TxItemSpec spec = payloads[i];
                            int room = liveZdo != null
                                ? Mathf.Max(0, (int)__instance.m_maxFuel - Mathf.CeilToInt(liveZdo.GetFloat(ZDOVars.s_fuel)) - delivered)
                                : 0;
                            int accept = Mathf.Min(spec.Amount, room);

                            for (int k = 0; k < accept; k++)
                            {
                                nview.InvokeRPC("RPC_AddFuel");
                            }
                            delivered += accept;

                            int leftover = spec.Amount - accept;
                            if (leftover > 0)
                            {
                                overflow.Add(spec.WithAmount(leftover));
                            }
                        }

                        if (overflow.Count > 0)
                        {
                            ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                        }

                        if (delivered > 0)
                        {
                            player.Message(
                                MessageHud.MessageType.Center,
                                Localization.instance != null
                                    ? Localization.instance.Localize("$msg_fireadding", fuelSharedName)
                                    : $"Added {LocalizeName(fuelSharedName)}");
                        }
                    });

                if (dispatched > 0)
                {
                    __result = true;
                    return false;
                }

                // Nothing found in nearby chests; let vanilla show "$msg_outof".
                return true;
            }
        }
    }
}
