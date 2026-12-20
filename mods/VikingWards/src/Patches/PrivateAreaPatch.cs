using System.Text;
using HarmonyLib;
using UnityEngine;
using VikingWards.Configuration;
using VikingWards.Conduits;
using VikingWards.Effects;
using VikingWards.Integration;
using VikingWards.UI;

namespace VikingWards.Patches
{
    [HarmonyPatch(typeof(PrivateArea))]
    public static class PrivateAreaPatch
    {
        public static bool TryOpenHoveredWard(Player player)
        {
            if (player == null) return false;
            GameObject? hover = player.GetHoverObject();
            PrivateArea? ward = hover != null ? hover.GetComponentInParent<PrivateArea>() : null;
            if (ward == null) return false;

            WardSlateDialog.Open(ward, player);
            return true;
        }

        [HarmonyPatch("Awake")]
        [HarmonyPostfix]
        public static void Awake_Postfix(PrivateArea __instance)
        {
            WardConduitManager.ApplyVisualAndRadius(__instance);
        }

        [HarmonyPatch(nameof(PrivateArea.GetHoverText))]
        [HarmonyPostfix]
        public static void GetHoverText_Postfix(PrivateArea __instance, ref string __result)
        {
            if (__instance == null) return;

            var god = WardConduitManager.GetActiveGod(__instance);
            int count = WardConduitManager.GetUnlockedCountForDeity(__instance, god);
            float radius = WardConduitManager.CalculateRadius(__instance);

            var sb = new StringBuilder(__result);
            sb.AppendLine();
            sb.AppendLine();
            if (god == DeityType.None)
            {
                sb.AppendLine("<color=#A0A0A0>Divine Conduit: Unconsecrated</color>");
            }
            else
            {
                string godColorHex = ColorUtility.ToHtmlStringRGB(ModConfig.GetDeityColor(god));
                string baselineDesc = ModConfig.GetDeityBaselineDescription(god);
                sb.AppendLine($"<color=#{godColorHex}>Patron Deity: {god} (Tier {count}/5 | Radius: {radius:F0}m)</color>");
                sb.AppendLine($"<color=#{godColorHex}>{baselineDesc}</color>");
            }

            string keyLabel = VikingHomageBridge.GetHotkeyLabel();
            sb.Append($"[<color=yellow><b>{keyLabel}</b></color>] Commune with the Gods");
            __result = sb.ToString();
        }

        [HarmonyPatch("SetEnabled")]
        [HarmonyPrefix]
        public static bool SetEnabled_Prefix(PrivateArea __instance, bool enabled)
        {
            if (enabled && WardConduitManager.CheckOverlapWithOtherActiveWards(__instance))
            {
                if (Player.m_localPlayer != null)
                {
                    Player.m_localPlayer.Message(MessageHud.MessageType.Center, "Cannot activate ward: Divine boundary overlaps another active ward!");
                }
                return false;
            }
            return true;
        }

        [HarmonyPatch("UpdateStatus")]
        [HarmonyPostfix]
        public static void UpdateStatus_Postfix(PrivateArea __instance)
        {
            WardConduitManager.ApplyVisualAndRadius(__instance);
            if (Player.m_localPlayer != null)
            {
                WardStatSyncService.UpdatePlayerStats(Player.m_localPlayer);
            }
        }

        [HarmonyPatch("OnDestroy")]
        [HarmonyPostfix]
        public static void OnDestroy_Postfix()
        {
            if (Player.m_localPlayer != null)
            {
                WardStatSyncService.UpdatePlayerStats(Player.m_localPlayer);
            }
        }
    }

    [HarmonyPatch(typeof(Piece), nameof(Piece.DropResources))]
    public static class PieceDropResourcesRefundPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Piece __instance)
        {
            if (__instance == null || Player.m_localPlayer == null) return;
            PrivateArea? ward = __instance.GetComponent<PrivateArea>();
            if (ward != null)
            {
                WardConduitManager.RefundWardFavor(ward, Player.m_localPlayer);
            }
        }
    }
}
