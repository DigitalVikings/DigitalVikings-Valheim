using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class InventorySortingModule
    {
        private static readonly Action<Inventory, bool, bool>? InventoryChangedDelegate = CreateInventoryChangedDelegate();
        private static readonly Func<Player, bool>? TakeInputDelegate = CreateTakeInputDelegate();

        private static Button? _sortPlayerButton;
        private static Button? _sortChestButton;

        private static Action<Inventory, bool, bool>? CreateInventoryChangedDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Inventory), "Changed", new[] { typeof(bool), typeof(bool) });
            return method != null
                ? (Action<Inventory, bool, bool>)Delegate.CreateDelegate(typeof(Action<Inventory, bool, bool>), method)
                : null;
        }

        private static Func<Player, bool>? CreateTakeInputDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Player), "TakeInput");
            return method != null
                ? (Func<Player, bool>)Delegate.CreateDelegate(typeof(Func<Player, bool>), method)
                : null;
        }

        public static void EnsureButtonsCreated(InventoryGui gui)
        {
            if (gui == null || !gui)
            {
                return;
            }

            if (_sortPlayerButton == null && gui.m_player != null)
            {
                _sortPlayerButton = InventoryUiHelper.CreateActionButton(
                    gui,
                    gui.m_player,
                    "VQoL_SortPlayerButton",
                    "Sort",
                    new Vector2(236f, 6f),
                    88f,
                    () => TrySortPlayerInventory(Player.m_localPlayer),
                    anchorAbove: true);
            }

            if (_sortChestButton == null && gui.m_container != null)
            {
                _sortChestButton = InventoryUiHelper.CreateActionButton(
                    gui,
                    gui.m_container,
                    "VQoL_SortChestButton",
                    "Sort",
                    new Vector2(8f, -32f),
                    88f,
                    () => TrySortOpenContainer(Player.m_localPlayer));
            }
        }

        public static void RefreshButtons()
        {
            Player? player = Player.m_localPlayer;
            bool allowed = player != null
                && ModConfig.ShowSortButtons.Value
                && FeatureGate.Evaluate(QoLFeature.InventorySorting, player, player.transform.position).Allowed;

            if (allowed && InventoryGui.instance != null)
            {
                EnsureButtonsCreated(InventoryGui.instance);
            }

            if (_sortPlayerButton != null)
            {
                _sortPlayerButton.gameObject.SetActive(allowed);
            }

            if (_sortChestButton != null)
            {
                bool chestOpen = InventoryUiHelper.GetOpenContainer(InventoryGui.instance) != null;
                _sortChestButton.gameObject.SetActive(allowed && chestOpen);
            }
        }

        public static void DestroyButtons()
        {
            if (_sortPlayerButton != null)
            {
                UnityEngine.Object.Destroy(_sortPlayerButton.gameObject);
                _sortPlayerButton = null;
            }

            if (_sortChestButton != null)
            {
                UnityEngine.Object.Destroy(_sortChestButton.gameObject);
                _sortChestButton = null;
            }
        }

        public static void TrySortPlayerInventory(Player? player)
        {
            if (player == null || !player)
            {
                return;
            }

            FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.InventorySorting, player, player.transform.position);
            if (!allowance.Allowed)
            {
                return;
            }

            Inventory inv = player.GetInventory();
            List<ItemDrop.ItemData> allItems = inv.GetAllItems();
            if (allItems.Count <= 1)
            {
                return;
            }

            int width = Math.Max(1, inv.GetWidth());
            int height = Math.Max(1, inv.GetHeight());
            bool protectHotbar = ModConfig.ProtectHotbar.Value;

            var pinned = new List<ItemDrop.ItemData>(allItems.Count);
            var movable = new List<ItemDrop.ItemData>(allItems.Count);
            var occupied = new bool[width, height];

            for (int i = 0; i < allItems.Count; i++)
            {
                ItemDrop.ItemData item = allItems[i];
                if (item == null || item.m_stack <= 0)
                {
                    continue;
                }

                Vector2i p = item.m_gridPos;
                bool outOfBounds = p.x < 0 || p.y < 0 || p.x >= width || p.y >= height;
                bool isHotbar = protectHotbar && p.y == 0;
                bool isFav = ItemFavoritingModule.IsSlotFavorited(player, p);
                bool isSpecialSlot = EquipmentSlotsCompat.IsProtectedSpecialSlot(inv, p);

                if (outOfBounds || isHotbar || isFav || isSpecialSlot)
                {
                    pinned.Add(item);
                    if (!outOfBounds)
                    {
                        occupied[p.x, p.y] = true;
                    }
                }
                else
                {
                    movable.Add(item);
                }
            }

            if (movable.Count == 0)
            {
                return;
            }

            ContainerTransactionService.MergeAndSortItemList(movable, ModConfig.SortCriteria.Value);

            var primarySlots = new List<Vector2i>(width * height);
            var fallbackSlots = new List<Vector2i>(width * height);
            int regularHeight = EquipmentSlotsCompat.GetRegularInventoryHeight(inv);
            int startY = protectHotbar ? 1 : 0;

            for (int y = startY; y < regularHeight; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (occupied[x, y])
                    {
                        continue;
                    }

                    var slot = new Vector2i(x, y);
                    if (EquipmentSlotsCompat.IsProtectedSpecialSlot(inv, slot))
                    {
                        continue;
                    }
                    if (ItemFavoritingModule.IsSlotFavorited(player, slot))
                    {
                        fallbackSlots.Add(slot);
                    }
                    else
                    {
                        primarySlots.Add(slot);
                    }
                }
            }

            if (primarySlots.Count < movable.Count)
            {
                primarySlots.AddRange(fallbackSlots);
            }

            allItems.Clear();
            allItems.AddRange(pinned);

            for (int i = 0; i < movable.Count; i++)
            {
                ItemDrop.ItemData item = movable[i];
                if (i < primarySlots.Count)
                {
                    item.m_gridPos = primarySlots[i];
                }
                allItems.Add(item);
            }

            InventoryChangedDelegate?.Invoke(inv, true, false);
            if (InventoryGui.instance != null)
            {
                InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
            }
        }

        public static void TrySortOpenContainer(Player? player)
        {
            if (player == null || !player)
            {
                return;
            }

            FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.InventorySorting, player, player.transform.position);
            if (!allowance.Allowed)
            {
                return;
            }

            Container? open = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            if (open == null)
            {
                return;
            }

            if (ContainerTransactionService.SortContainer(player, open, ModConfig.SortCriteria.Value, allowance.Range, allowVehicles: true))
            {
                if (InventoryGui.instance != null)
                {
                    InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
                }
            }
        }

        private static bool CanProcessShortcutOutsideBlockingUi(Player player)
        {
            if ((Chat.instance != null && Chat.instance.HasFocus()) || RecipeSearchModule.IsSearchFocused())
            {
                return false;
            }

            if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible())
            {
                return false;
            }

            if (InventoryGui.IsVisible())
            {
                return true;
            }

            return TakeInputDelegate != null && TakeInputDelegate(player);
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        internal static class InventoryGuiAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                DestroyButtons();
                EnsureButtonsCreated(__instance);
                RefreshButtons();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                RefreshButtons();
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

                KeyboardShortcut sortKey = ModConfig.SortHotkey.Value;
                if (sortKey.MainKey == KeyCode.None || !sortKey.IsDown())
                {
                    return;
                }

                if (!CanProcessShortcutOutsideBlockingUi(__instance))
                {
                    return;
                }

                if (InventoryGui.IsVisible() && InventoryUiHelper.GetOpenContainer(InventoryGui.instance) != null)
                {
                    TrySortOpenContainer(__instance);
                }
                else
                {
                    TrySortPlayerInventory(__instance);
                }
            }
        }
    }
}
