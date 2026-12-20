using System;
using HarmonyLib;
using UnityEngine;
using VikingWards.Configuration;
using VikingWards.Conduits;
using VikingWards.Effects;

namespace VikingWards.Patches
{
    // 1. Odin T0-T5: Scaling XP Efficiency
    [HarmonyPatch(typeof(Skills), nameof(Skills.RaiseSkill))]
    public static class SkillsWardPatch
    {
        [HarmonyPrefix]
        public static void RaiseSkill_Prefix(Skills __instance, ref float factor)
        {
            var player = __instance.GetComponent<Player>();
            if (player == null) return;

            int tier = WardConduitManager.GetHighestActiveTier(player, DeityType.Odin);
            if (tier >= 0)
            {
                float xpBonus = ModConfig.GetOdinXpEfficiency(tier) / 100f;
                factor *= (1.0f + xpBonus);
            }
        }
    }

    // 2. Thor T0-T5: Scaling Crafting Speed
    [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
    public static class InventoryGuiWardPatch
    {
        [HarmonyPrefix]
        public static void UpdateRecipe_Prefix(Player player, ref float dt)
        {
            if (player == null) return;

            int tier = WardConduitManager.GetHighestActiveTier(player, DeityType.Thor);
            if (tier >= 0)
            {
                float speedBonus = ModConfig.GetThorCraftSpeed(tier) / 100f;
                if (speedBonus > 0f)
                {
                    dt *= (1.0f + speedBonus);
                }
            }
        }
    }

    // 3. Freya T0-T5: Scaling Food Duration Efficiency
    [HarmonyPatch(typeof(Player), "UpdateFood")]
    public static class PlayerFoodWardPatch
    {
        [HarmonyPrefix]
        public static void UpdateFood_Prefix(Player __instance, ref float dt, bool forceUpdate)
        {
            if (forceUpdate || __instance == null) return;

            int tier = WardConduitManager.GetHighestActiveTier(__instance, DeityType.Freya);
            if (tier >= 0)
            {
                float efficiency = ModConfig.GetFreyaFoodDurationEfficiency(tier) / 100f;
                if (efficiency > 0f)
                {
                    dt /= (1.0f + efficiency);
                }
            }
        }
    }

    // 4. Freya T2+: +2 Base Comfort
    [HarmonyPatch(typeof(SE_Rested), nameof(SE_Rested.CalculateComfortLevel), new Type[] { typeof(Player) })]
    public static class SERestedWardPatch
    {
        [HarmonyPostfix]
        public static void CalculateComfortLevel_Postfix(Player player, ref int __result)
        {
            if (player != null && WardConduitManager.GetHighestActiveTier(player, DeityType.Freya) >= 2)
            {
                __result += ModConfig.FreyaTier2ComfortBonus?.Value ?? 2;
            }
        }
    }

    // 5. Heimdall T4+: Reduced Creature Detection Radius
    [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.CanSeeTarget), new Type[] { typeof(Character) })]
    public static class BaseAIWardPatch
    {
        [HarmonyPostfix]
        public static void CanSeeTarget_Postfix(BaseAI __instance, Character target, ref bool __result)
        {
            if (__result && target is Player player && WardConduitManager.GetHighestActiveTier(player, DeityType.Heimdall) >= 4)
            {
                float dist = Vector3.Distance(__instance.transform.position, player.transform.position);
                float reduction = Mathf.Clamp01((ModConfig.HeimdallTier4DetectionReductionPercent?.Value ?? 50f) / 100f);
                if (dist > (__instance.m_viewRange * (1f - reduction)))
                {
                    __result = false;
                }
            }
        }
    }

    // 6. Tyr T4+: Hostile Movement Speed Slow (Biting Fetters)
    [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
    public static class MonsterAIWardPatch
    {
        private static readonly AccessTools.FieldRef<BaseAI, Character> s_characterRef =
            AccessTools.FieldRefAccess<BaseAI, Character>("m_character");

        private static readonly AccessTools.FieldRef<BaseAI, ZNetView> s_nviewRef =
            AccessTools.FieldRefAccess<BaseAI, ZNetView>("m_nview");

        [HarmonyPrefix]
        public static void UpdateAI_Prefix(MonsterAI __instance)
        {
            if (__instance == null) return;
            var nview = s_nviewRef(__instance);
            if (nview == null || !nview.IsValid() || !nview.IsOwner()) return;

            var character = s_characterRef(__instance);
            if (character == null || character.IsDead() || character.IsTamed() || character.IsPlayer()) return;

            if (WardConduitManager.GetHighestActiveTierAtPosition(__instance.transform.position, DeityType.Tyr) >= 4)
            {
                float slowFraction = Mathf.Clamp01((ModConfig.TyrTier4EnemySlowPercent?.Value ?? 40f) / 100f);
                if (slowFraction > 0f)
                {
                    WardStatSyncService.ApplyOrRefreshBitingFetters(character, slowFraction);
                }
            }
        }
    }
}
