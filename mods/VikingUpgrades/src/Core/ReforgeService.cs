#nullable enable
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Equipment;
using VikingUpgrades.Configuration;

namespace VikingUpgrades.Core
{
    /// <summary>
    /// Computes, validates, and consumes material costs for station-based item reforging.
    /// </summary>
    public static class ReforgeService
    {
        public readonly struct ReforgeRequirement
        {
            public readonly ItemDrop ResItem;
            public readonly int Amount;

            public ReforgeRequirement(ItemDrop resItem, int amount)
            {
                ResItem = resItem;
                Amount = amount;
            }
        }

        public static List<ReforgeRequirement> GetReforgeCosts(Recipe? recipe)
        {
            var costs = new List<ReforgeRequirement>();
            if (recipe?.m_resources == null || ModConfig.ReforgeCostMultiplier.Value <= 0.001f)
            {
                return costs;
            }

            float mult = ModConfig.ReforgeCostMultiplier.Value;
            for (int i = 0; i < recipe.m_resources.Length; i++)
            {
                Piece.Requirement req = recipe.m_resources[i];
                if (req == null || req.m_resItem == null || req.m_upgraderResource) continue;

                int baseAmt = req.GetAmount(2);
                if (baseAmt <= 0) continue;

                int scaled = Mathf.Max(1, Mathf.RoundToInt(baseAmt * mult));
                costs.Add(new ReforgeRequirement(req.m_resItem, scaled));
            }

            return costs;
        }

        public static bool CanAffordReforge(Player? player, Recipe? recipe)
        {
            if (player == null) return false;
            if (IsFreeForPlayer(player)) return true;

            var inv = player.GetInventory();
            if (inv == null) return false;

            var costs = GetReforgeCosts(recipe);
            for (int i = 0; i < costs.Count; i++)
            {
                string itemName = costs[i].ResItem.m_itemData.m_shared.m_name;
                if (inv.CountItems(itemName) < costs[i].Amount)
                {
                    return false;
                }
            }

            return true;
        }

        public static void ConsumeReforgeCosts(Player? player, Recipe? recipe)
        {
            if (player == null || IsFreeForPlayer(player)) return;

            var inv = player.GetInventory();
            if (inv == null) return;

            var costs = GetReforgeCosts(recipe);
            for (int i = 0; i < costs.Count; i++)
            {
                string itemName = costs[i].ResItem.m_itemData.m_shared.m_name;
                inv.RemoveItem(itemName, costs[i].Amount);
            }
        }

        public static string FormatCostSummary(Player? player, Recipe? recipe)
        {
            if (player == null || IsFreeForPlayer(player))
            {
                return "Cost: Free";
            }

            var costs = GetReforgeCosts(recipe);
            if (costs.Count == 0)
            {
                return "Cost: Free";
            }

            var inv = player.GetInventory();
            var parts = new List<string>(costs.Count);
            for (int i = 0; i < costs.Count; i++)
            {
                var req = costs[i];
                string rawName = req.ResItem.m_itemData.m_shared.m_name;
                string localized = Localization.instance != null ? Localization.instance.Localize(rawName) : rawName;
                int owned = inv != null ? inv.CountItems(rawName) : 0;
                parts.Add($"{owned}/{req.Amount} {localized}");
            }

            return "Cost: " + string.Join(", ", parts);
        }

        public static bool HasAnyEligibleTrait(ItemDrop.ItemData? item)
        {
            if (item?.m_shared == null) return false;
            ItemArchetype? archetype = EquipmentRegistry.Resolve(item);
            if (archetype == null) return false;

            var all = UpgradeTraitRegistry.GetAll();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsEligible(archetype, item))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsFreeForPlayer(Player player)
        {
            if (ModConfig.ReforgeCostMultiplier.Value <= 0.001f) return true;
            if (player.NoCostCheat()) return true;
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost)) return true;
            return false;
        }
    }
}
