using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class AutoRepairGearModule
    {
        private static readonly Func<InventoryGui, ItemDrop.ItemData, bool>? CanRepairDelegate =
            CreateCanRepairDelegate();

        private static readonly Action<InventoryGui>? UpdateRepairDelegate =
            CreateUpdateRepairDelegate();

        private static readonly Action<InventoryGui, bool>? UpdateCraftingPanelDelegate =
            CreateUpdateCraftingPanelDelegate();

        private static readonly List<ItemDrop.ItemData> WornItemsBuffer = new List<ItemDrop.ItemData>(32);

        private static Func<InventoryGui, ItemDrop.ItemData, bool>? CreateCanRepairDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(InventoryGui), "CanRepair", new[] { typeof(ItemDrop.ItemData) });
            return m != null ? (Func<InventoryGui, ItemDrop.ItemData, bool>)Delegate.CreateDelegate(typeof(Func<InventoryGui, ItemDrop.ItemData, bool>), m) : null;
        }

        private static Action<InventoryGui>? CreateUpdateRepairDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(InventoryGui), "UpdateRepair");
            return m != null ? (Action<InventoryGui>)Delegate.CreateDelegate(typeof(Action<InventoryGui>), m) : null;
        }

        private static Action<InventoryGui, bool>? CreateUpdateCraftingPanelDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel", new[] { typeof(bool) });
            return m != null ? (Action<InventoryGui, bool>)Delegate.CreateDelegate(typeof(Action<InventoryGui, bool>), m) : null;
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                if (__instance == null || CanRepairDelegate == null)
                {
                    return;
                }

                Player? localPlayer = Player.m_localPlayer;
                if (localPlayer == null || !localPlayer)
                {
                    return;
                }

                CraftingStation? station = localPlayer.GetCurrentCraftingStation();
                if (station == null || !station.m_canRepair || !station.CheckUsable(localPlayer, showMessage: false))
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.AutoRepairGear, localPlayer, station.transform.position).Allowed)
                {
                    return;
                }

                WornItemsBuffer.Clear();
                localPlayer.GetInventory().GetWornItems(WornItemsBuffer);

                int repairedCount = 0;
                string? lastItemName = null;

                for (int i = 0; i < WornItemsBuffer.Count; i++)
                {
                    ItemDrop.ItemData item = WornItemsBuffer[i];
                    if (item == null || !CanRepairDelegate(__instance, item))
                    {
                        continue;
                    }

                    float maxDurability = item.GetMaxDurability();
                    if (maxDurability > 0f)
                    {
                        localPlayer.RaiseSkill(Skills.SkillType.Crafting, 1f - item.m_durability / maxDurability);
                    }

                    item.m_durability = maxDurability;
                    repairedCount++;
                    lastItemName = item.m_shared.m_name;
                }

                WornItemsBuffer.Clear();

                if (repairedCount <= 0)
                {
                    return;
                }

                station.m_repairItemDoneEffects.Create(station.transform.position, Quaternion.identity);

                UpdateRepairDelegate?.Invoke(__instance);
                UpdateCraftingPanelDelegate?.Invoke(__instance, false);

                if (ModConfig.AutoRepairShowMessage.Value)
                {
                    if (repairedCount == 1 && !string.IsNullOrEmpty(lastItemName) && Localization.instance != null)
                    {
                        localPlayer.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize("$msg_repaired", lastItemName));
                    }
                    else
                    {
                        localPlayer.Message(MessageHud.MessageType.TopLeft, $"Auto-repaired {repairedCount} items.");
                    }
                }
            }
        }
    }
}
