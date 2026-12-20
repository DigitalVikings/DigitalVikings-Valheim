using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class CraftAndBuildModule
    {
        private static readonly AccessTools.FieldRef<Player, Dictionary<string, int>> KnownStationsRef =
            AccessTools.FieldRefAccess<Player, Dictionary<string, int>>("m_knownStations");

        private static readonly AccessTools.FieldRef<InventoryGui, Recipe?> CraftRecipeRef =
            AccessTools.FieldRefAccess<InventoryGui, Recipe?>("m_craftRecipe");

        private static readonly List<Container> ContainerBuffer = new List<Container>(32);
        private static readonly List<(string sharedName, int itemQuality, int deficit)> DeficitBuffer = new List<(string, int, int)>(8);

        private static int _inDoCraftingDepth;
        private static Recipe? _activeCraftRecipe;
        private static bool _suppressRemoveHook;

        private static int SumChestItems(List<Container> containers, string sharedName, int quality, bool leaveOne)
        {
            int total = 0;
            for (int i = 0; i < containers.Count; i++)
            {
                total += ContainerTransactionService.GetAvailableCount(containers[i], sharedName, quality, leaveOne);
            }
            return total;
        }

        private static ItemDrop.ItemData? FindFirstMatchingInContainers(List<Container> containers, string sharedName, int quality, bool leaveOne)
        {
            for (int i = 0; i < containers.Count; i++)
            {
                Container container = containers[i];
                if (ContainerTransactionService.GetAvailableCount(container, sharedName, quality, leaveOne) <= 0)
                {
                    continue;
                }

                Inventory? inv = container.GetInventory();
                if (inv == null)
                {
                    continue;
                }

                ItemDrop.ItemData? found = inv.GetItem(sharedName, quality);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        [HarmonyPatch(typeof(Player), "HaveRequirementItems")]
        internal static class HaveRequirementItemsPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance, Recipe piece, bool discover, int qualityLevel, int amount, ref bool __result)
            {
                if (__result || discover || piece == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.CraftFromContainers, __instance, __instance.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                ContainerRegistry.QueryAccessibleContainers(__instance, __instance.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                if (ContainerBuffer.Count == 0)
                {
                    return;
                }

                CraftingStation? currentStation = __instance.GetCurrentCraftingStation();
                Inventory playerInv = __instance.GetInventory();
                Piece.Requirement[] resources = piece.m_resources;

                for (int i = 0; i < resources.Length; i++)
                {
                    Piece.Requirement req = resources[i];
                    if ((currentStation != null && currentStation.m_upgrader != req.m_upgraderResource)
                        || (currentStation == null && req.m_upgraderResource)
                        || !req.m_resItem)
                    {
                        continue;
                    }

                    int required = req.GetAmount(qualityLevel) * amount;
                    string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
                    int maxQuality = req.m_resItem.m_itemData.m_shared.m_maxQuality;
                    int bestCount = 0;

                    for (int q = 1; q <= maxQuality; q++)
                    {
                        int combined = playerInv.CountItems(sharedName, q) + SumChestItems(ContainerBuffer, sharedName, q, allowance.LeaveOneInChest);
                        if (combined > bestCount)
                        {
                            bestCount = combined;
                        }
                    }

                    if (piece.m_requireOnlyOneIngredient)
                    {
                        if (bestCount >= required)
                        {
                            __result = true;
                            return;
                        }
                    }
                    else if (bestCount < required)
                    {
                        return;
                    }
                }

                if (!piece.m_requireOnlyOneIngredient)
                {
                    __result = true;
                }
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        internal static class DoCraftingPatch
        {
            [HarmonyPrefix]
            private static void Prefix(InventoryGui __instance)
            {
                _inDoCraftingDepth++;
                if (_inDoCraftingDepth == 1)
                {
                    _activeCraftRecipe = CraftRecipeRef(__instance);
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer()
            {
                if (_inDoCraftingDepth > 0)
                {
                    _inDoCraftingDepth--;
                }

                if (_inDoCraftingDepth == 0)
                {
                    _activeCraftRecipe = null;
                }
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.GetFirstRequiredItem))]
        internal static class GetFirstRequiredItemPatch
        {
            [HarmonyPostfix]
            private static void Postfix(
                Player __instance,
                Inventory inventory,
                Recipe recipe,
                int qualityLevel,
                ref int amount,
                ref int extraAmount,
                int craftMultiplier,
                ref ItemDrop.ItemData? __result)
            {
                if (__result != null || recipe == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.CraftFromContainers, __instance, __instance.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                ContainerRegistry.QueryAccessibleContainers(__instance, __instance.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                if (ContainerBuffer.Count == 0)
                {
                    return;
                }

                CraftingStation? currentStation = __instance.GetCurrentCraftingStation();
                Inventory playerInv = __instance.GetInventory();
                Piece.Requirement[] resources = recipe.m_resources;

                for (int i = 0; i < resources.Length; i++)
                {
                    Piece.Requirement req = resources[i];
                    if ((currentStation != null && currentStation.m_upgrader != req.m_upgraderResource)
                        || (currentStation == null && req.m_upgraderResource)
                        || !req.m_resItem)
                    {
                        continue;
                    }

                    int needed = req.GetAmount(qualityLevel) * craftMultiplier;
                    string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
                    int maxQuality = req.m_resItem.m_itemData.m_shared.m_maxQuality;

                    for (int q = 0; q <= maxQuality; q++)
                    {
                        int combined = playerInv.CountItems(sharedName, q) + SumChestItems(ContainerBuffer, sharedName, q, allowance.LeaveOneInChest);
                        if (combined >= needed)
                        {
                            ItemDrop.ItemData? sample = inventory.GetItem(sharedName, q)
                                ?? FindFirstMatchingInContainers(ContainerBuffer, sharedName, q, allowance.LeaveOneInChest);

                            if (sample != null)
                            {
                                amount = needed;
                                extraAmount = req.m_extraAmountOnlyOneIngredient;
                                __result = sample;
                                return;
                            }
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(string), typeof(int), typeof(int), typeof(bool))]
        internal static class InventoryRemoveSingleIngredientPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(
                Inventory __instance,
                string name,
                int amount,
                int itemQuality,
                bool worldLevelBased,
                bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (_suppressRemoveHook
                    || _inDoCraftingDepth == 0
                    || _activeCraftRecipe == null
                    || !_activeCraftRecipe.m_requireOnlyOneIngredient)
                {
                    return true;
                }

                Player? player = Player.m_localPlayer;
                if (player == null || __instance != player.GetInventory())
                {
                    return true;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.CraftFromContainers, player, player.transform.position);
                if (!allowance.Allowed)
                {
                    return true;
                }

                int inPlayer = __instance.CountItems(name, itemQuality, worldLevelBased);
                if (inPlayer >= amount)
                {
                    return true;
                }

                if (inPlayer > 0)
                {
                    _suppressRemoveHook = true;
                    try
                    {
                        __instance.RemoveItem(name, inPlayer, itemQuality, worldLevelBased);
                    }
                    finally
                    {
                        _suppressRemoveHook = false;
                    }
                }

                int deficit = amount - inPlayer;
                if (deficit > 0)
                {
                    ContainerRegistry.QueryAccessibleContainers(player, player.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                    ContainerTransactionService.ConsumeFromContainers(
                        player,
                        ContainerBuffer,
                        name,
                        itemQuality,
                        deficit,
                        allowance.Range,
                        allowance.AllowVehicles,
                        allowance.LeaveOneInChest);
                }

                return false;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
        internal static class HavePieceRequirementsPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance, Piece piece, Player.RequirementMode mode, ref bool __result)
            {
                if (__result || piece == null || __instance != Player.m_localPlayer || mode == Player.RequirementMode.IsKnown)
                {
                    return;
                }

                if (piece.m_craftingStation != null)
                {
                    if (mode == Player.RequirementMode.CanAlmostBuild)
                    {
                        Dictionary<string, int> knownStations = KnownStationsRef(__instance);
                        if (knownStations == null || !knownStations.ContainsKey(piece.m_craftingStation.m_name))
                        {
                            return;
                        }
                    }
                    else if (!CraftingStation.HaveBuildStationInRange(piece.m_craftingStation.m_name, __instance.transform.position)
                        && !ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoWorkbench))
                    {
                        return;
                    }
                }

                if (piece.m_dlc.Length > 0 && !DLCMan.instance.IsDLCInstalled(piece.m_dlc))
                {
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.BuildFromContainers, __instance, __instance.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                ContainerRegistry.QueryAccessibleContainers(__instance, __instance.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                if (ContainerBuffer.Count == 0)
                {
                    return;
                }

                Inventory playerInv = __instance.GetInventory();
                Piece.Requirement[] resources = piece.m_resources;
                for (int i = 0; i < resources.Length; i++)
                {
                    Piece.Requirement req = resources[i];
                    if (!req.m_resItem || req.m_amount <= 0)
                    {
                        continue;
                    }

                    string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
                    int total = playerInv.CountItems(sharedName) + SumChestItems(ContainerBuffer, sharedName, -1, allowance.LeaveOneInChest);

                    if (mode == Player.RequirementMode.CanAlmostBuild)
                    {
                        if (total <= 0)
                        {
                            return;
                        }
                    }
                    else if (mode == Player.RequirementMode.CanBuild)
                    {
                        if (total < req.m_amount)
                        {
                            return;
                        }
                    }
                }

                __result = true;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.ConsumeResources))]
        internal static class ConsumeResourcesPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(
                Player __instance,
                Piece.Requirement[] requirements,
                int qualityLevel,
                int itemQuality,
                int multiplier,
                bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (__instance != Player.m_localPlayer || requirements == null)
                {
                    return true;
                }

                bool isCrafting = _inDoCraftingDepth > 0;
                string featureId = isCrafting ? QoLFeature.CraftFromContainers : QoLFeature.BuildFromContainers;
                FeatureAllowance allowance = FeatureGate.Evaluate(featureId, __instance, __instance.transform.position);
                if (!allowance.Allowed)
                {
                    return true;
                }

                ContainerRegistry.QueryAccessibleContainers(__instance, __instance.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                if (ContainerBuffer.Count == 0)
                {
                    return true;
                }

                CraftingStation? currentStation = __instance.GetCurrentCraftingStation();
                Inventory playerInv = __instance.GetInventory();
                DeficitBuffer.Clear();

                for (int i = 0; i < requirements.Length; i++)
                {
                    Piece.Requirement req = requirements[i];
                    if ((currentStation != null && currentStation.m_upgrader != req.m_upgraderResource)
                        || (currentStation == null && req.m_upgraderResource)
                        || !req.m_resItem)
                    {
                        continue;
                    }

                    int required = req.GetAmount(qualityLevel) * multiplier;
                    if (required <= 0)
                    {
                        continue;
                    }

                    string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
                    int inPlayer = playerInv.CountItems(sharedName, itemQuality);
                    int takeFromPlayer = Math.Min(required, inPlayer);

                    if (takeFromPlayer > 0)
                    {
                        playerInv.RemoveItem(sharedName, takeFromPlayer, itemQuality);
                    }

                    int deficit = required - takeFromPlayer;
                    if (deficit > 0)
                    {
                        DeficitBuffer.Add((sharedName, itemQuality, deficit));
                    }
                }

                if (DeficitBuffer.Count > 0)
                {
                    ContainerTransactionService.ConsumeBatchAcrossContainers(
                        __instance,
                        ContainerBuffer,
                        DeficitBuffer,
                        allowance.Range,
                        allowance.AllowVehicles,
                        allowance.LeaveOneInChest);
                    DeficitBuffer.Clear();
                }

                return false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.SetupRequirement))]
        internal static class SetupRequirementPatch
        {
            [HarmonyPostfix]
            private static void Postfix(
                Transform elementRoot,
                Piece.Requirement req,
                Player player,
                bool craft,
                int quality,
                int craftMultiplier,
                bool __result)
            {
                if (!__result || elementRoot == null || req == null || req.m_resItem == null || player == null || player != Player.m_localPlayer)
                {
                    return;
                }

                string featureId = craft ? QoLFeature.CraftFromContainers : QoLFeature.BuildFromContainers;
                FeatureAllowance allowance = FeatureGate.Evaluate(featureId, player, player.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                ContainerRegistry.QueryAccessibleContainers(player, player.transform.position, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
                if (ContainerBuffer.Count == 0)
                {
                    return;
                }

                string sharedName = req.m_resItem.m_itemData.m_shared.m_name;
                int chestCount = SumChestItems(ContainerBuffer, sharedName, -1, allowance.LeaveOneInChest);
                if (chestCount <= 0)
                {
                    return;
                }

                Transform? amountTransform = elementRoot.Find("res_amount");
                if (amountTransform == null)
                {
                    return;
                }

                TMP_Text? amountText = amountTransform.GetComponent<TMP_Text>();
                if (amountText == null)
                {
                    return;
                }

                int needed = req.GetAmount(quality) * craftMultiplier;
                int playerCount = player.GetInventory().CountItems(sharedName);
                int total = playerCount + chestCount;

                if (total >= needed)
                {
                    amountText.color = Color.white;
                }

                if (ModConfig.ShowContainerResourceTotals.Value)
                {
                    amountText.text = $"{needed} ({total})";
                }
            }
        }
    }
}
