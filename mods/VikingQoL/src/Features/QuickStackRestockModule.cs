using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class QuickStackRestockModule
    {
        private static readonly Func<Player, bool>? TakeInputDelegate = CreateTakeInputDelegate();
        private static readonly List<Container> ContainerBuffer = new List<Container>(32);

        private static Button? _quickStackButton;
        private static Button? _restockButton;

        private static Func<Player, bool>? CreateTakeInputDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Player), "TakeInput");
            return method != null
                ? (Func<Player, bool>)Delegate.CreateDelegate(typeof(Func<Player, bool>), method)
                : null;
        }

        public static void EnsureInventoryButtonsCreated(InventoryGui gui)
        {
            if (gui == null || !gui || gui.m_player == null)
            {
                return;
            }

            if (_quickStackButton == null)
            {
                _quickStackButton = InventoryUiHelper.CreateActionButton(
                    gui,
                    gui.m_player,
                    "VQoL_QuickStackButton",
                    "Quick Stack",
                    new Vector2(8f, 6f),
                    108f,
                    () => TryQuickStack(Player.m_localPlayer),
                    anchorAbove: true);
            }

            if (_restockButton == null)
            {
                _restockButton = InventoryUiHelper.CreateActionButton(
                    gui,
                    gui.m_player,
                    "VQoL_RestockButton",
                    "Restock",
                    new Vector2(122f, 6f),
                    108f,
                    () => TryRestock(Player.m_localPlayer),
                    anchorAbove: true);
            }
        }

        public static void RefreshInventoryButtons()
        {
            Player? player = Player.m_localPlayer;
            Vector3 origin = player != null ? player.transform.position : Vector3.zero;
            bool showButtons = ModConfig.ShowInventoryButtons.Value && player != null;

            bool quickStackActive = showButtons && FeatureGate.Evaluate(QoLFeature.QuickStack, player, origin).Allowed;
            bool restockActive = showButtons && FeatureGate.Evaluate(QoLFeature.Restock, player, origin).Allowed;

            if ((quickStackActive || restockActive) && InventoryGui.instance != null)
            {
                EnsureInventoryButtonsCreated(InventoryGui.instance);
            }

            if (_quickStackButton != null)
            {
                _quickStackButton.gameObject.SetActive(quickStackActive);
            }

            if (_restockButton != null)
            {
                _restockButton.gameObject.SetActive(restockActive);
            }
        }

        public static void DestroyInventoryButtons()
        {
            if (_quickStackButton != null)
            {
                UnityEngine.Object.Destroy(_quickStackButton.gameObject);
                _quickStackButton = null;
            }

            if (_restockButton != null)
            {
                UnityEngine.Object.Destroy(_restockButton.gameObject);
                _restockButton = null;
            }
        }

        public static void TryQuickStack(Player? player)
        {
            if (player == null || !player)
            {
                return;
            }

            FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.QuickStack, player, player.transform.position);
            if (!allowance.Allowed)
            {
                return;
            }

            ContainerRegistry.QueryAccessibleContainers(player, player.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
            if (ContainerBuffer.Count == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, "No nearby containers in range.");
                return;
            }

            Inventory playerInv = player.GetInventory();
            List<ItemDrop.ItemData> allPlayerItems = playerInv.GetAllItems();
            bool protectHotbar = ModConfig.ProtectHotbar.Value;

            var candidates = new List<ItemDrop.ItemData>(allPlayerItems.Count);
            for (int i = 0; i < allPlayerItems.Count; i++)
            {
                ItemDrop.ItemData item = allPlayerItems[i];
                if (item == null || item.m_stack <= 0)
                {
                    continue;
                }

                if (player.IsItemEquiped(item))
                {
                    continue;
                }

                if (protectHotbar && item.m_gridPos.y == 0)
                {
                    continue;
                }

                if (ItemFavoritingModule.IsSlotFavorited(player, item.m_gridPos)
                    || EquipmentSlotsCompat.IsProtectedSpecialSlot(playerInv, item.m_gridPos))
                {
                    continue;
                }

                candidates.Add(item);
            }

            if (candidates.Count == 0)
            {
                return;
            }

            var remainingPerItem = new Dictionary<ItemDrop.ItemData, int>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                remainingPerItem[candidates[i]] = candidates[i].m_stack;
            }

            Container? openChest = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            if (openChest != null)
            {
                int openIdx = ContainerBuffer.IndexOf(openChest);
                if (openIdx > 0)
                {
                    ContainerBuffer.RemoveAt(openIdx);
                    ContainerBuffer.Insert(0, openChest);
                }
            }

            int totalStacked = 0;

            for (int c = 0; c < ContainerBuffer.Count; c++)
            {
                Container container = ContainerBuffer[c];
                if (ContainerRegistry.IsInUseByOtherPlayer(container) || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
                {
                    continue;
                }

                Inventory? chestInv = container.GetInventory();
                if (chestInv == null)
                {
                    continue;
                }

                int emptySlots = Math.Max(0, chestInv.GetEmptySlots());
                var batchForChest = new List<(ItemDrop.ItemData item, int amount)>();

                for (int i = 0; i < candidates.Count; i++)
                {
                    ItemDrop.ItemData item = candidates[i];
                    if (!remainingPerItem.TryGetValue(item, out int remaining) || remaining <= 0)
                    {
                        continue;
                    }

                    if (!chestInv.ContainsItemByName(item.m_shared.m_name))
                    {
                        continue;
                    }

                    int stackSpace = chestInv.FindFreeStackSpace(item.m_shared.m_name, item.m_worldLevel);
                    int maxNewStackRoom = emptySlots * Math.Max(1, item.m_shared.m_maxStackSize);
                    int capacity = stackSpace + maxNewStackRoom;
                    if (capacity <= 0)
                    {
                        continue;
                    }

                    int sendAmount = Math.Min(remaining, capacity);
                    batchForChest.Add((item, sendAmount));

                    int overflowIntoNewSlots = Math.Max(0, sendAmount - stackSpace);
                    if (overflowIntoNewSlots > 0)
                    {
                        int maxStack = Math.Max(1, item.m_shared.m_maxStackSize);
                        int slotsUsed = (overflowIntoNewSlots + maxStack - 1) / maxStack;
                        emptySlots = Math.Max(0, emptySlots - slotsUsed);
                    }

                    remainingPerItem[item] = remaining - sendAmount;
                }

                if (batchForChest.Count > 0)
                {
                    totalStacked += ContainerTransactionService.DepositBatchToContainer(
                        player,
                        container,
                        batchForChest,
                        allowance.Range,
                        allowance.AllowVehicles);
                }
            }

            if (totalStacked > 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, $"Quick-stacked {totalStacked} item(s).");
                if (InventoryGui.instance != null)
                {
                    InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
                }
            }
            else
            {
                player.Message(MessageHud.MessageType.TopLeft, "No matching container stacks found.");
            }
        }

        public static void TryRestock(Player? player)
        {
            if (player == null || !player)
            {
                return;
            }

            FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.Restock, player, player.transform.position);
            if (!allowance.Allowed)
            {
                return;
            }

            ContainerRegistry.QueryAccessibleContainers(player, player.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
            if (ContainerBuffer.Count == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, "No nearby containers in range.");
                return;
            }

            Inventory playerInv = player.GetInventory();
            List<ItemDrop.ItemData> allPlayerItems = playerInv.GetAllItems();

            var neededByKey = new Dictionary<(string sharedName, int quality, int worldLevel), int>();
            var orderedKeys = new List<(string sharedName, int quality, int worldLevel)>();

            for (int i = 0; i < allPlayerItems.Count; i++)
            {
                ItemDrop.ItemData item = allPlayerItems[i];
                if (item == null || item.m_shared.m_maxStackSize <= 1 || item.m_stack >= item.m_shared.m_maxStackSize)
                {
                    continue;
                }

                int deficit = item.m_shared.m_maxStackSize - item.m_stack;
                var key = (item.m_shared.m_name, item.m_quality, (int)item.m_worldLevel);
                if (!neededByKey.TryGetValue(key, out int existing))
                {
                    orderedKeys.Add(key);
                }
                neededByKey[key] = existing + deficit;
            }

            if (orderedKeys.Count == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, "All stacks are already full.");
                return;
            }

            bool leaveOne = ModConfig.LeaveOneInChestOnRestock.Value;
            int totalRestocked = 0;

            for (int c = 0; c < ContainerBuffer.Count; c++)
            {
                Container container = ContainerBuffer[c];
                if (ContainerRegistry.IsInUseByOtherPlayer(container) || !ContainerLoadGuard.EnsureLoadedForReadOrWrite(container))
                {
                    continue;
                }

                Inventory? chestInv = container.GetInventory();
                if (chestInv == null)
                {
                    continue;
                }

                var withdrawSpecs = new List<TxItemSpec>();

                for (int k = 0; k < orderedKeys.Count; k++)
                {
                    (string sharedName, int quality, int worldLevel) key = orderedKeys[k];
                    int remainingNeed = neededByKey[key];
                    if (remainingNeed <= 0)
                    {
                        continue;
                    }

                    int available = ContainerTransactionService.GetAvailableCount(container, key.sharedName, key.quality);
                    if (leaveOne)
                    {
                        available = Math.Max(0, available - 1);
                    }

                    if (available <= 0)
                    {
                        continue;
                    }

                    int pullAmount = Math.Min(remainingNeed, available);
                    neededByKey[key] = remainingNeed - pullAmount;

                    withdrawSpecs.Add(new TxItemSpec
                    {
                        PrefabName = string.Empty,
                        SharedName = key.sharedName,
                        Amount = pullAmount,
                        Quality = key.quality,
                        WorldLevel = key.worldLevel,
                        CrafterName = string.Empty
                    });
                }

                if (withdrawSpecs.Count > 0)
                {
                    totalRestocked += ContainerTransactionService.WithdrawBatchFromContainer(
                        player,
                        container,
                        withdrawSpecs,
                        allowance.Range,
                        allowance.AllowVehicles,
                        leaveOne);
                }
            }

            if (totalRestocked > 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, $"Restocked {totalRestocked} item(s).");
                if (InventoryGui.instance != null)
                {
                    InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
                }
            }
            else
            {
                player.Message(MessageHud.MessageType.TopLeft, "No restock items found nearby.");
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        internal static class InventoryGuiAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                DestroyInventoryButtons();

                _quickStackButton = InventoryUiHelper.CreateActionButton(
                    __instance,
                    __instance.m_player,
                    "VQoL_QuickStackButton",
                    "Quick Stack",
                    new Vector2(8f, 6f),
                    108f,
                    () => TryQuickStack(Player.m_localPlayer),
                    anchorAbove: true);

                _restockButton = InventoryUiHelper.CreateActionButton(
                    __instance,
                    __instance.m_player,
                    "VQoL_RestockButton",
                    "Restock",
                    new Vector2(122f, 6f),
                    108f,
                    () => TryRestock(Player.m_localPlayer),
                    anchorAbove: true);

                RefreshInventoryButtons();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                RefreshInventoryButtons();
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdateHotkeyPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (__instance != Player.m_localPlayer)
                {
                    return;
                }

                ContainerTransactionService.TickTimeouts();

                if (TakeInputDelegate == null || !TakeInputDelegate(__instance))
                {
                    return;
                }

                KeyboardShortcut quickStackKey = ModConfig.QuickStackHotkey.Value;
                if (quickStackKey.MainKey != KeyCode.None && quickStackKey.IsDown())
                {
                    TryQuickStack(__instance);
                }

                KeyboardShortcut restockKey = ModConfig.RestockHotkey.Value;
                if (restockKey.MainKey != KeyCode.None && restockKey.IsDown())
                {
                    TryRestock(__instance);
                }
            }
        }
    }
}
