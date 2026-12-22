using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingWeapons.Configuration;

namespace VikingWeapons.Patches
{
    /// <summary>
    /// Save-safe tabulated Q1 per-piece armor durability (+25% per upgrade level) paired with
    /// VikingWeapons' direct 1:1 (R = 0%) armor durability wear ratio.
    /// Never mutates <c>item.m_shared</c>; intercepts <see cref="ItemDrop.ItemData.GetMaxDurability(int)"/>
    /// and clamps current durability down when equipping or loading existing saves.
    /// </summary>
    [HarmonyPatch]
    public static class ArmorDurabilityPatch
    {
        private const float UpgradeFractionPerLevel = 0.25f;

        private static readonly Dictionary<string, float> _q1DurabilityByPrefab = new(StringComparer.OrdinalIgnoreCase)
        {
            // Meadows
            ["ArmorRagsChest"] = 50f,
            ["ArmorRagsLegs"] = 50f,
            ["HelmetLeather"] = 100f,
            ["ArmorLeatherChest"] = 100f,
            ["ArmorLeatherLegs"] = 100f,
            ["CapeDeerHide"] = 100f,

            // Black Forest
            ["HelmetTrollLeather"] = 200f,
            ["ArmorTrollLeatherChest"] = 200f,
            ["ArmorTrollLeatherLegs"] = 200f,
            ["CapeTrollHide"] = 200f,
            ["HelmetBerserkerHood"] = 250f,
            ["ArmorBerserkerChest"] = 250f,
            ["ArmorBerserkerLegs"] = 250f,
            ["HelmetBronze"] = 300f,
            ["ArmorBronzeChest"] = 300f,
            ["ArmorBronzeLegs"] = 300f,

            // Swamp
            ["HelmetRoot"] = 350f,
            ["ArmorRootChest"] = 350f,
            ["ArmorRootLegs"] = 350f,
            ["HelmetIron"] = 500f,
            ["ArmorIronChest"] = 500f,
            ["ArmorIronLegs"] = 500f,

            // Mountain
            ["HelmetFenring"] = 500f,
            ["ArmorFenringChest"] = 500f,
            ["ArmorFenringLegs"] = 500f,
            ["HelmetDrake"] = 750f,
            ["ArmorWolfChest"] = 750f,
            ["ArmorWolfLegs"] = 750f,
            ["CapeWolf"] = 750f,

            // Plains
            ["HelmetLox"] = 750f,
            ["ArmorLoxChest"] = 750f,
            ["ArmorLoxLegs"] = 750f,
            ["CapeLox"] = 750f,
            ["CapeLinen"] = 750f,
            ["HelmetBerserkerUndead"] = 750f,
            ["ArmorBerserkerUndeadChest"] = 750f,
            ["ArmorBerserkerUndeadLegs"] = 750f,
            ["HelmetPadded"] = 1000f,
            ["ArmorPaddedCuirass"] = 1000f,
            ["ArmorPaddedGreaves"] = 1000f,

            // Mistlands
            ["HelmetMage"] = 750f,
            ["ArmorMageChest"] = 750f,
            ["ArmorMageLegs"] = 750f,
            ["CapeFeather"] = 750f,
            ["HelmetCarapace"] = 1100f,
            ["ArmorCarapaceChest"] = 1100f,
            ["ArmorCarapaceLegs"] = 1100f,

            // Ashlands
            ["HelmetMage_Ashlands"] = 900f,
            ["ArmorMageChest_Ashlands"] = 900f,
            ["ArmorMageLegs_Ashlands"] = 900f,
            ["HelmetAshlandsMediumHood"] = 1100f,
            ["ArmorAshlandsMediumChest"] = 1100f,
            ["ArmorAshlandsMediumlegs"] = 1100f,
            ["CapeAsksvin"] = 1100f,
            ["HelmetFlametal"] = 1400f,
            ["ArmorFlametalChest"] = 1400f,
            ["ArmorFlametalLegs"] = 1400f,
            ["CapeAsh"] = 1400f,

            // Deep North
            ["HelmetDNMage"] = 1200f,
            ["ArmorDeepNorthMageChest"] = 1200f,
            ["ArmorDeepNorthMagelegs"] = 1200f,
            ["CapeDeepNorthMage"] = 1200f,
            ["HelmetDNMediumHood"] = 1400f,
            ["ArmorDeepNorthMediumChest"] = 1400f,
            ["ArmorDeepNorthMediumlegs"] = 1400f,
            ["CapeDeepNorth"] = 1400f,
            ["HelmetDNHeavy"] = 1750f,
            ["ArmorDeepNorthHeavyChest"] = 1750f,
            ["ArmorDeepNorthHeavylegs"] = 1750f
        };

        private static bool IsActive =>
            ModConfig.ModEnabled.Value &&
            ModConfig.EnableCombatOverhaul.Value &&
            ModConfig.OverhaulLayeredDurabilityEnabled.Value;

        public static bool TryGetBaseDurability(ItemDrop.ItemData? item, out float baseDurability)
        {
            baseDurability = 0f;
            if (item?.m_shared == null) return false;

            string? prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : null;
            if (!string.IsNullOrEmpty(prefabName) && _q1DurabilityByPrefab.TryGetValue(prefabName!, out baseDurability))
            {
                return true;
            }

            return false;
        }

        [HarmonyPatch(typeof(ItemDrop.ItemData), nameof(ItemDrop.ItemData.GetMaxDurability), new[] { typeof(int) })]
        [HarmonyPostfix]
        public static void PostfixGetMaxDurability(ItemDrop.ItemData __instance, int quality, ref float __result)
        {
            if (!IsActive) return;
            if (!TryGetBaseDurability(__instance, out float baseDur)) return;

            __result = baseDur * (1f + UpgradeFractionPerLevel * Mathf.Max(0, quality - 1));
        }

        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.EquipItem))]
        [HarmonyPostfix]
        public static void PostfixEquipItem(ItemDrop.ItemData item)
        {
            if (!IsActive || item?.m_shared == null || !item.m_shared.m_useDurability) return;
            if (!TryGetBaseDurability(item, out _)) return;

            float maxDur = item.GetMaxDurability();
            if (item.m_durability > maxDur)
            {
                item.m_durability = maxDur;
            }
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Load))]
        [HarmonyPostfix]
        public static void PostfixPlayerLoad(Player __instance)
        {
            if (!IsActive) return;
            var inv = __instance?.GetInventory();
            if (inv == null) return;

            var items = inv.GetAllItems();
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item?.m_shared == null || !item.m_shared.m_useDurability) continue;
                if (!TryGetBaseDurability(item, out _)) continue;

                float maxDur = item.GetMaxDurability();
                if (item.m_durability > maxDur)
                {
                    item.m_durability = maxDur;
                }
            }
        }
    }
}
