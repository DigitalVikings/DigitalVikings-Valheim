using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using VikingQoL.API;

namespace VikingQoL.Features
{
    public static class AutoEquipShieldModule
    {
        private static readonly AccessTools.FieldRef<Humanoid, ItemDrop.ItemData?>? LeftItemRef = CreateItemFieldRef("m_leftItem");
        private static readonly AccessTools.FieldRef<Humanoid, ItemDrop.ItemData?>? RightItemRef = CreateItemFieldRef("m_rightItem");
        private static bool _isAutoEquipping;
        private static int _equipDepth;

        private static AccessTools.FieldRef<Humanoid, ItemDrop.ItemData?>? CreateItemFieldRef(string fieldName)
        {
            FieldInfo? f = AccessTools.Field(typeof(Humanoid), fieldName);
            return f != null ? AccessTools.FieldRefAccess<Humanoid, ItemDrop.ItemData?>(fieldName) : null;
        }

        private static ItemDrop.ItemData? FindBestShield(Player player)
        {
            Inventory? inv = player.GetInventory();
            if (inv == null)
            {
                return null;
            }

            List<ItemDrop.ItemData> items = inv.GetAllItems();
            float skillFactor = player.GetSkillFactor(Skills.SkillType.Blocking);

            ItemDrop.ItemData? best = null;
            bool bestFav = false;
            float bestScore = -1f;

            for (int i = 0; i < items.Count; i++)
            {
                ItemDrop.ItemData candidate = items[i];
                if (candidate == null || candidate.m_shared == null)
                {
                    continue;
                }

                if (candidate.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield)
                {
                    continue;
                }

                if (candidate.m_shared.m_useDurability && candidate.m_durability <= 0f)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(candidate.m_shared.m_dlc) && DLCMan.instance != null && !DLCMan.instance.IsDLCInstalled(candidate.m_shared.m_dlc))
                {
                    continue;
                }

                bool isFav = ItemFavoritingModule.IsSlotFavorited(player, candidate.m_gridPos);
                float blockPower = candidate.GetBlockPower(candidate.m_quality, skillFactor);
                float parryFactor = candidate.m_shared.m_timedBlockBonus > 1.01f ? candidate.m_shared.m_timedBlockBonus : 1f;
                float score = blockPower * (1f + (parryFactor - 1f) * 0.25f);

                bool isBetter = false;
                if (best == null)
                {
                    isBetter = true;
                }
                else if (isFav != bestFav)
                {
                    isBetter = isFav;
                }
                else if (score > bestScore + 0.01f)
                {
                    isBetter = true;
                }
                else if (score >= bestScore - 0.01f)
                {
                    if (candidate.m_quality != best.m_quality)
                    {
                        isBetter = candidate.m_quality > best.m_quality;
                    }
                    else
                    {
                        isBetter = candidate.m_durability > best.m_durability;
                    }
                }

                if (isBetter)
                {
                    best = candidate;
                    bestFav = isFav;
                    bestScore = score;
                }
            }

            return best;
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        internal static class HumanoidEquipItemPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Humanoid __instance, out bool __state)
            {
                __state = __instance == Player.m_localPlayer;
                if (__state)
                {
                    _equipDepth++;
                }
            }

            [HarmonyFinalizer]
            private static void Finalizer(bool __state)
            {
                if (__state && _equipDepth > 0)
                {
                    _equipDepth--;
                }
            }

            [HarmonyPostfix]
            private static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool triggerEquipEffects, bool __result)
            {
                if (!__result || _isAutoEquipping || !triggerEquipEffects || FejdStartup.instance != null)
                {
                    return;
                }

                if (__instance is not Player player || player != Player.m_localPlayer || item?.m_shared == null)
                {
                    return;
                }

                if (item.m_shared.m_itemType != ItemDrop.ItemData.ItemType.OneHandedWeapon)
                {
                    return;
                }

                if (LeftItemRef != null && LeftItemRef(player) != null)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.AutoEquipShield, player, player.transform.position).Allowed)
                {
                    return;
                }

                ItemDrop.ItemData? bestShield = FindBestShield(player);
                if (bestShield == null)
                {
                    return;
                }

                _isAutoEquipping = true;
                try
                {
                    player.EquipItem(bestShield, triggerEquipEffects: true);
                }
                finally
                {
                    _isAutoEquipping = false;
                }
            }
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.UnequipItem))]
        internal static class HumanoidUnequipItemPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Humanoid __instance, ItemDrop.ItemData item, bool triggerEquipEffects)
            {
                if (_equipDepth > 0 || _isAutoEquipping || !triggerEquipEffects || FejdStartup.instance != null)
                {
                    return;
                }

                if (__instance is not Player player || player != Player.m_localPlayer || item?.m_shared == null)
                {
                    return;
                }

                if (item.m_shared.m_itemType != ItemDrop.ItemData.ItemType.OneHandedWeapon)
                {
                    return;
                }

                if (RightItemRef != null && RightItemRef(player) != null)
                {
                    return;
                }

                ItemDrop.ItemData? leftItem = LeftItemRef != null ? LeftItemRef(player) : null;
                if (leftItem?.m_shared == null || leftItem.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Shield)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.AutoEquipShield, player, player.transform.position).Allowed)
                {
                    return;
                }

                _isAutoEquipping = true;
                try
                {
                    player.UnequipItem(leftItem, triggerEquipEffects: true);
                }
                finally
                {
                    _isAutoEquipping = false;
                }
            }
        }
    }
}
