using System;
using System.Collections.Generic;

namespace VikingClimate.Features.Temperature
{
    /// <summary>
    /// Comprehensive insulation registry covering Valheim equipment, armors, cloaks, and resistance meads.
    /// Padded armor (quilted linen) is intentionally valued higher than cold conductive metals (bronze/iron).
    /// </summary>
    public static class GearInsulationRegistry
    {
        /// <summary>
        /// Calculates the total cold insulation rating of the player's equipped gear (0.0 to 0.90 cap).
        /// Gathers equipped items across both the inventory and humanoid equipment slots to ensure robustness.
        /// </summary>
        public static float CalculatePlayerInsulation(Player player, out bool hasFrostResistanceMead)
        {
            hasFrostResistanceMead = false;
            if (player == null) return 0.0f;

            float totalInsulation = 0.0f;
            var equippedSet = new HashSet<ItemDrop.ItemData>();

            var inventory = player.GetInventory();
            if (inventory != null)
            {
                var equipped = inventory.GetEquippedItems();
                for (int i = 0; i < equipped.Count; i++)
                {
                    if (equipped[i]?.m_shared != null && IsInsulatingArmorSlot(equipped[i].m_shared.m_itemType))
                    {
                        equippedSet.Add(equipped[i]);
                    }
                }
            }

            foreach (var item in equippedSet)
            {
                string cleanPrefab = item.m_dropPrefab != null ? item.m_dropPrefab.name.Replace("(Clone)", "").Trim() : string.Empty;
                string cleanShared = item.m_shared != null ? item.m_shared.m_name : string.Empty;
                string queryName = !string.IsNullOrEmpty(cleanPrefab) ? cleanPrefab : cleanShared;

                totalInsulation += GetItemInsulation(queryName, item.m_shared);
            }

            // Check for Frost Resistance Mead or active frost-resist status effect
            var seMan = player.GetSEMan();
            if (seMan != null)
            {
                if (seMan.HaveStatusEffect("Potion_frostresist".GetStableHashCode()) ||
                    seMan.HaveStatusEffect("FrostResist".GetStableHashCode()) ||
                    seMan.HaveStatusEffect("MeadFrostResist".GetStableHashCode()))
                {
                    hasFrostResistanceMead = true;
                }
                else
                {
                    // Generic fallback: check active status effects for any frost resistance modifier (modded meads/buffs)
                    var activeEffects = seMan.GetStatusEffects();
                    for (int i = 0; i < activeEffects.Count; i++)
                    {
                        if (activeEffects[i] is SE_Stats seStats && seStats.m_mods != null)
                        {
                            for (int m = 0; m < seStats.m_mods.Count; m++)
                            {
                                var mod = seStats.m_mods[m];
                                if (mod.m_type == HitData.DamageType.Frost &&
                                    (mod.m_modifier == HitData.DamageModifier.Resistant || mod.m_modifier == HitData.DamageModifier.VeryResistant))
                                {
                                    hasFrostResistanceMead = true;
                                    break;
                                }
                            }
                            if (hasFrostResistanceMead) break;
                        }
                    }
                }
            }

            return Math.Min(0.90f, totalInsulation);
        }

        public static bool IsInsulatingArmorSlot(ItemDrop.ItemData.ItemType itemType)
            => itemType == ItemDrop.ItemData.ItemType.Helmet ||
               itemType == ItemDrop.ItemData.ItemType.Chest ||
               itemType == ItemDrop.ItemData.ItemType.Legs ||
               itemType == ItemDrop.ItemData.ItemType.Shoulder;

        public static float GetItemInsulation(string name, ItemDrop.ItemData.SharedData? shared)
        {
            if (string.IsNullOrEmpty(name) && shared == null) return 0.0f;

            InsulationSlot slot = shared != null
                ? shared.m_itemType switch
                {
                    ItemDrop.ItemData.ItemType.Helmet => InsulationSlot.Helmet,
                    ItemDrop.ItemData.ItemType.Chest => InsulationSlot.Chest,
                    ItemDrop.ItemData.ItemType.Legs => InsulationSlot.Legs,
                    ItemDrop.ItemData.ItemType.Shoulder => InsulationSlot.Shoulder,
                    _ => InsulationSlot.Other
                }
                : InsulationSlot.Chest;

            if (shared != null && slot == InsulationSlot.Other) return 0.0f;

            string? localized = (Localization.instance != null && shared != null && !string.IsNullOrEmpty(shared.m_name))
                ? Localization.instance.Localize(shared.m_name)
                : null;

            bool hasFrostResist = false;
            if (shared?.m_damageModifiers != null)
            {
                foreach (var mod in shared.m_damageModifiers)
                {
                    if (mod.m_type == HitData.DamageType.Frost &&
                        (mod.m_modifier == HitData.DamageModifier.Resistant || mod.m_modifier == HitData.DamageModifier.VeryResistant))
                    {
                        hasFrostResist = true;
                        break;
                    }
                }
            }

            return GearInsulationDatabase.GetInsulation(name, shared?.m_name, localized, slot, hasFrostResist);
        }
    }
}
