#nullable enable
using HarmonyLib;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;

namespace VikingUpgrades.Patches
{
    /// <summary>
    /// Overrides vanilla per-level item scaling when <see cref="ModConfig.ReplaceVanillaUpgradeScaling"/>
    /// is enabled and applies forged stat traits (damage, armor, block power, durability).
    /// </summary>
    [HarmonyPatch(typeof(ItemDrop.ItemData))]
    internal static class ItemStatsPatch
    {
        [HarmonyPatch(nameof(ItemDrop.ItemData.GetDamage), typeof(int), typeof(float))]
        [HarmonyPostfix]
        private static void PostfixGetDamage(ItemDrop.ItemData __instance, int quality, float worldLevel, ref HitData.DamageTypes __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance?.m_shared == null) return;

            int damageStacks =
                ItemUpgradeData.GetTraitStacks(__instance, "honed_edge") +
                ItemUpgradeData.GetTraitStacks(__instance, "heavy_draw") +
                ItemUpgradeData.GetTraitStacks(__instance, "arcane_focus");

            if (ModConfig.ReplaceVanillaUpgradeScaling.Value)
            {
                HitData.DamageTypes damages = __instance.m_shared.m_damages;
                if (damageStacks > 0)
                {
                    damages.Add(__instance.m_shared.m_damagesPerLevel, damageStacks);
                }
                if (worldLevel > 0f && Game.instance != null)
                {
                    damages.IncreaseEqually(worldLevel * (float)Game.instance.m_worldLevelGearBaseDamage, seperateUtilityDamage: true);
                }
                __result = damages;
            }
            else if (damageStacks > 0)
            {
                __result.Add(__instance.m_shared.m_damagesPerLevel, damageStacks);
            }
        }

        [HarmonyPatch(nameof(ItemDrop.ItemData.GetArmor), typeof(int), typeof(float))]
        [HarmonyPostfix]
        private static void PostfixGetArmor(ItemDrop.ItemData __instance, int quality, float worldLevel, ref float __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance?.m_shared == null) return;

            int armorStacks = ItemUpgradeData.GetTraitStacks(__instance, "reinforced_plating");

            if (ModConfig.ReplaceVanillaUpgradeScaling.Value)
            {
                float worldBonus = (worldLevel > 0f && Game.instance != null)
                    ? worldLevel * (float)Game.instance.m_worldLevelGearBaseAC
                    : 0f;
                __result = __instance.m_shared.m_armor + armorStacks * __instance.m_shared.m_armorPerLevel + worldBonus;
            }
            else if (armorStacks > 0)
            {
                __result += armorStacks * __instance.m_shared.m_armorPerLevel;
            }
        }

        [HarmonyPatch(nameof(ItemDrop.ItemData.GetBaseBlockPower), typeof(int))]
        [HarmonyPostfix]
        private static void PostfixGetBaseBlockPower(ItemDrop.ItemData __instance, int quality, ref float __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance?.m_shared == null) return;

            int rimStacks = ItemUpgradeData.GetTraitStacks(__instance, "reinforced_rim");
            int parryGuardStacks = ItemUpgradeData.GetTraitStacks(__instance, "parry_guard");

            if (ModConfig.ReplaceVanillaUpgradeScaling.Value)
            {
                __result = __instance.m_shared.m_blockPower + rimStacks * __instance.m_shared.m_blockPowerPerLevel;
            }
            else if (rimStacks > 0)
            {
                __result += rimStacks * __instance.m_shared.m_blockPowerPerLevel;
            }

            if (parryGuardStacks > 0)
            {
                __result *= 1f + 0.15f * parryGuardStacks;
            }
        }

        [HarmonyPatch(nameof(ItemDrop.ItemData.GetMaxDurability), typeof(int))]
        [HarmonyPostfix]
        private static void PostfixGetMaxDurability(ItemDrop.ItemData __instance, int quality, ref float __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance?.m_shared == null) return;

            int durStacks =
                ItemUpgradeData.GetTraitStacks(__instance, "tempered_steel") +
                ItemUpgradeData.GetTraitStacks(__instance, "reinforced_limbs") +
                ItemUpgradeData.GetTraitStacks(__instance, "runed_binding") +
                ItemUpgradeData.GetTraitStacks(__instance, "stalwart_frame") +
                ItemUpgradeData.GetTraitStacks(__instance, "hardened_weave") +
                ItemUpgradeData.GetTraitStacks(__instance, "enduring_craft");

            float baseDur = ModConfig.ReplaceVanillaUpgradeScaling.Value
                ? __instance.m_shared.m_maxDurability
                : __result;

            __result = baseDur * (1f + 0.35f * durStacks);
        }
    }
}
