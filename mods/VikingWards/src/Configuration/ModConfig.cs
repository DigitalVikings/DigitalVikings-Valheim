using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using VikingLib.Configuration;
using VikingWards.Conduits;

namespace VikingWards.Configuration
{
    public static class ModConfig
    {
        // ==========================================
        // 01 - General
        // ==========================================
        public static ConfigEntry<bool> DynamicRadius = null!;
        public static ConfigEntry<float> WardRadius = null!;
        public static ConfigEntry<bool> RequireBossMilestones = null!;
        public static ConfigEntry<float> Tier1FavorCost = null!;
        public static ConfigEntry<float> Tier2FavorCost = null!;
        public static ConfigEntry<float> Tier3FavorCost = null!;
        public static ConfigEntry<float> Tier4FavorCost = null!;
        public static ConfigEntry<float> Tier5FavorCost = null!;
        public static ConfigEntry<float> DeconstructionFavorRefundPercent = null!;
        public static ConfigEntry<float> RefundOverflowGraceSeconds = null!;

        public static float BaseRadius = 32f;

        // ==========================================
        // 02 - Odin Ward (XP Efficiency + Sight/Order QoL)
        // ==========================================
        public static ConfigEntry<float> OdinXpEfficiencyT0 = null!;
        public static ConfigEntry<float> OdinXpEfficiencyT1 = null!;
        public static ConfigEntry<float> OdinXpEfficiencyT2 = null!;
        public static ConfigEntry<float> OdinXpEfficiencyT3 = null!;
        public static ConfigEntry<float> OdinXpEfficiencyT4 = null!;
        public static ConfigEntry<float> OdinXpEfficiencyT5 = null!;

        // ==========================================
        // 03 - Thor Ward (Crafting Speed + Carry Weight + Forge QoL)
        // ==========================================
        public static ConfigEntry<float> ThorCraftSpeedT0 = null!;
        public static ConfigEntry<float> ThorCraftSpeedT1 = null!;
        public static ConfigEntry<float> ThorCraftSpeedT2 = null!;
        public static ConfigEntry<float> ThorCraftSpeedT3 = null!;
        public static ConfigEntry<float> ThorCraftSpeedT4 = null!;
        public static ConfigEntry<float> ThorCraftSpeedT5 = null!;

        public static ConfigEntry<float> ThorCarryWeightT0 = null!;
        public static ConfigEntry<float> ThorCarryWeightT1 = null!;
        public static ConfigEntry<float> ThorCarryWeightT2 = null!;
        public static ConfigEntry<float> ThorCarryWeightT3 = null!;
        public static ConfigEntry<float> ThorCarryWeightT4 = null!;
        public static ConfigEntry<float> ThorCarryWeightT5 = null!;

        // ==========================================
        // 04 - Freya Ward (Food Duration + Regen/Comfort/Harvest)
        // ==========================================
        public static ConfigEntry<float> FreyaFoodDurationT0 = null!;
        public static ConfigEntry<float> FreyaFoodDurationT1 = null!;
        public static ConfigEntry<float> FreyaFoodDurationT2 = null!;
        public static ConfigEntry<float> FreyaFoodDurationT3 = null!;
        public static ConfigEntry<float> FreyaFoodDurationT4 = null!;
        public static ConfigEntry<float> FreyaFoodDurationT5 = null!;
        public static ConfigEntry<float> FreyaBaselineHealthRegenPercent = null!;
        public static ConfigEntry<int> FreyaTier2ComfortBonus = null!;

        // ==========================================
        // 05 - Heimdall Ward (Move Speed + Storage/Portal/Stealth)
        // ==========================================
        public static ConfigEntry<float> HeimdallMoveSpeedT0 = null!;
        public static ConfigEntry<float> HeimdallMoveSpeedT1 = null!;
        public static ConfigEntry<float> HeimdallMoveSpeedT2 = null!;
        public static ConfigEntry<float> HeimdallMoveSpeedT3 = null!;
        public static ConfigEntry<float> HeimdallMoveSpeedT4 = null!;
        public static ConfigEntry<float> HeimdallMoveSpeedT5 = null!;
        public static ConfigEntry<bool> HeimdallRequireWardForPortalRecharge = null!;
        public static ConfigEntry<float> HeimdallTier4DetectionReductionPercent = null!;
        public static ConfigEntry<float> HeimdallTier4StaminaRegenPercent = null!;

        // ==========================================
        // 06 - Tyr Ward (Armor Efficiency + Combat)
        // ==========================================
        public static ConfigEntry<float> TyrArmorEfficiencyT0 = null!;
        public static ConfigEntry<float> TyrArmorEfficiencyT1 = null!;
        public static ConfigEntry<float> TyrArmorEfficiencyT2 = null!;
        public static ConfigEntry<float> TyrArmorEfficiencyT3 = null!;
        public static ConfigEntry<float> TyrArmorEfficiencyT4 = null!;
        public static ConfigEntry<float> TyrArmorEfficiencyT5 = null!;
        public static ConfigEntry<float> TyrTier2AttackStaminaEfficiencyPercent = null!;
        public static ConfigEntry<float> TyrTier4EnemySlowPercent = null!;

        public static void Init(ConfigFile config)
        {
            // [01 - General]
            DynamicRadius = Bind(config, "01 - General", "DynamicRadius", false, "If true, ward radius scales dynamically with consecrated tiers (32m to 68m). If false, uses WardRadius.", 100);
            WardRadius = Bind(config, "01 - General", "WardRadius", 45f, "Radius of the consecrated ward zone in meters (m).", 90, new AcceptableValueRange<float>(32f, 68f));
            RequireBossMilestones = Bind(config, "01 - General", "RequireBossMilestones", true, "If true, Tiers 1-5 require defeating Eikthyr, The Elder, Bonemass, Moder, and Yagluth respectively.", 85);

            Tier1FavorCost = Bind(config, "01 - General", "Tier1FavorCost", 100f, "VikingHomage Favor required to consecrate Tier 1.", 70, new AcceptableValueRange<float>(1f, 10000f));
            Tier2FavorCost = Bind(config, "01 - General", "Tier2FavorCost", 200f, "VikingHomage Favor required to consecrate Tier 2.", 69, new AcceptableValueRange<float>(1f, 10000f));
            Tier3FavorCost = Bind(config, "01 - General", "Tier3FavorCost", 400f, "VikingHomage Favor required to consecrate Tier 3.", 68, new AcceptableValueRange<float>(1f, 10000f));
            Tier4FavorCost = Bind(config, "01 - General", "Tier4FavorCost", 800f, "VikingHomage Favor required to consecrate Tier 4.", 67, new AcceptableValueRange<float>(1f, 10000f));
            Tier5FavorCost = Bind(config, "01 - General", "Tier5FavorCost", 1600f, "VikingHomage Favor required to consecrate Tier 5.", 66, new AcceptableValueRange<float>(1f, 10000f));

            DeconstructionFavorRefundPercent = Bind(config, "01 - General", "DeconstructionFavorRefundPercent", 100f, "Percentage of spent Favor refunded to the player when dismantling a ward (%).", 50, new AcceptableValueRange<float>(0f, 100f));
            RefundOverflowGraceSeconds = Bind(config, "01 - General", "RefundOverflowGraceSeconds", 180f, "Grace period in seconds (s) before refunded Favor above the player's cap is clamped back down.", 45, new AcceptableValueRange<float>(30f, 600f));

            // [02 - Odin Ward]
            OdinXpEfficiencyT0 = Bind(config, "02 - Odin Ward", "XpEfficiencyT0", 10f, "XP efficiency bonus at Tier 0 (%).", 100, new AcceptableValueRange<float>(0f, 200f));
            OdinXpEfficiencyT1 = Bind(config, "02 - Odin Ward", "XpEfficiencyT1", 25f, "XP efficiency bonus at Tier 1 (%).", 95, new AcceptableValueRange<float>(0f, 200f));
            OdinXpEfficiencyT2 = Bind(config, "02 - Odin Ward", "XpEfficiencyT2", 35f, "XP efficiency bonus at Tier 2 (%).", 90, new AcceptableValueRange<float>(0f, 200f));
            OdinXpEfficiencyT3 = Bind(config, "02 - Odin Ward", "XpEfficiencyT3", 50f, "XP efficiency bonus at Tier 3 (%).", 85, new AcceptableValueRange<float>(0f, 200f));
            OdinXpEfficiencyT4 = Bind(config, "02 - Odin Ward", "XpEfficiencyT4", 65f, "XP efficiency bonus at Tier 4 (%).", 80, new AcceptableValueRange<float>(0f, 200f));
            OdinXpEfficiencyT5 = Bind(config, "02 - Odin Ward", "XpEfficiencyT5", 80f, "XP efficiency bonus at Tier 5 (%).", 75, new AcceptableValueRange<float>(0f, 200f));

            // [03 - Thor Ward]
            ThorCraftSpeedT0 = Bind(config, "03 - Thor Ward", "CraftSpeedT0", 15f, "Crafting speed bonus at Tier 0 (%).", 100, new AcceptableValueRange<float>(0f, 300f));
            ThorCraftSpeedT1 = Bind(config, "03 - Thor Ward", "CraftSpeedT1", 30f, "Crafting speed bonus at Tier 1 (%).", 95, new AcceptableValueRange<float>(0f, 300f));
            ThorCraftSpeedT2 = Bind(config, "03 - Thor Ward", "CraftSpeedT2", 45f, "Crafting speed bonus at Tier 2 (%).", 90, new AcceptableValueRange<float>(0f, 300f));
            ThorCraftSpeedT3 = Bind(config, "03 - Thor Ward", "CraftSpeedT3", 60f, "Crafting speed bonus at Tier 3 (%).", 85, new AcceptableValueRange<float>(0f, 300f));
            ThorCraftSpeedT4 = Bind(config, "03 - Thor Ward", "CraftSpeedT4", 75f, "Crafting speed bonus at Tier 4 (%).", 80, new AcceptableValueRange<float>(0f, 300f));
            ThorCraftSpeedT5 = Bind(config, "03 - Thor Ward", "CraftSpeedT5", 90f, "Crafting speed bonus at Tier 5 (%).", 75, new AcceptableValueRange<float>(0f, 300f));

            ThorCarryWeightT0 = Bind(config, "03 - Thor Ward", "CarryWeightT0", 30f, "Carry weight bonus at Tier 0 (kg).", 60, new AcceptableValueRange<float>(0f, 500f));
            ThorCarryWeightT1 = Bind(config, "03 - Thor Ward", "CarryWeightT1", 60f, "Carry weight bonus at Tier 1 (kg).", 55, new AcceptableValueRange<float>(0f, 500f));
            ThorCarryWeightT2 = Bind(config, "03 - Thor Ward", "CarryWeightT2", 90f, "Carry weight bonus at Tier 2 (kg).", 50, new AcceptableValueRange<float>(0f, 500f));
            ThorCarryWeightT3 = Bind(config, "03 - Thor Ward", "CarryWeightT3", 120f, "Carry weight bonus at Tier 3 (kg).", 45, new AcceptableValueRange<float>(0f, 500f));
            ThorCarryWeightT4 = Bind(config, "03 - Thor Ward", "CarryWeightT4", 150f, "Carry weight bonus at Tier 4 (kg).", 40, new AcceptableValueRange<float>(0f, 500f));
            ThorCarryWeightT5 = Bind(config, "03 - Thor Ward", "CarryWeightT5", 180f, "Carry weight bonus at Tier 5 (kg).", 35, new AcceptableValueRange<float>(0f, 500f));

            // [04 - Freya Ward]
            FreyaFoodDurationT0 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT0", 15f, "Food duration efficiency at Tier 0 (%).", 100, new AcceptableValueRange<float>(0f, 300f));
            FreyaFoodDurationT1 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT1", 30f, "Food duration efficiency at Tier 1 (%).", 95, new AcceptableValueRange<float>(0f, 300f));
            FreyaFoodDurationT2 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT2", 45f, "Food duration efficiency at Tier 2 (%).", 90, new AcceptableValueRange<float>(0f, 300f));
            FreyaFoodDurationT3 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT3", 60f, "Food duration efficiency at Tier 3 (%).", 85, new AcceptableValueRange<float>(0f, 300f));
            FreyaFoodDurationT4 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT4", 75f, "Food duration efficiency at Tier 4 (%).", 80, new AcceptableValueRange<float>(0f, 300f));
            FreyaFoodDurationT5 = Bind(config, "04 - Freya Ward", "FoodDurationEfficiencyT5", 90f, "Food duration efficiency at Tier 5 (%).", 75, new AcceptableValueRange<float>(0f, 300f));
            FreyaBaselineHealthRegenPercent = Bind(config, "04 - Freya Ward", "BaselineHealthRegenPercent", 100f, "Health regeneration bonus inside a Freya ward at Tier 0+ (%).", 60, new AcceptableValueRange<float>(0f, 500f));
            FreyaTier2ComfortBonus = Bind(config, "04 - Freya Ward", "Tier2ComfortBonus", 2, "Flat Comfort bonus inside a Freya ward at Tier 2+.", 50, new AcceptableValueRange<int>(0, 20));

            // [05 - Heimdall Ward]
            HeimdallMoveSpeedT0 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT0", 10f, "Movement speed bonus at Tier 0 (%).", 100, new AcceptableValueRange<float>(0f, 150f));
            HeimdallMoveSpeedT1 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT1", 20f, "Movement speed bonus at Tier 1 (%).", 95, new AcceptableValueRange<float>(0f, 150f));
            HeimdallMoveSpeedT2 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT2", 30f, "Movement speed bonus at Tier 2 (%).", 90, new AcceptableValueRange<float>(0f, 150f));
            HeimdallMoveSpeedT3 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT3", 40f, "Movement speed bonus at Tier 3 (%).", 85, new AcceptableValueRange<float>(0f, 150f));
            HeimdallMoveSpeedT4 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT4", 50f, "Movement speed bonus at Tier 4 (%).", 80, new AcceptableValueRange<float>(0f, 150f));
            HeimdallMoveSpeedT5 = Bind(config, "05 - Heimdall Ward", "MoveSpeedT5", 60f, "Movement speed bonus at Tier 5 (%).", 75, new AcceptableValueRange<float>(0f, 150f));
            HeimdallRequireWardForPortalRecharge = Bind(config, "05 - Heimdall Ward", "RequireWardForPortalRecharge", true, "If true, XpandedPortal portals do not recharge unless inside an active Tier 2+ Heimdall ward (base recharge rate is divided evenly among portals in the ward, with no bonus regen).", 60);
            HeimdallTier4DetectionReductionPercent = Bind(config, "05 - Heimdall Ward", "Tier4DetectionReductionPercent", 50f, "Creature detection radius reduction inside a Tier 4+ Heimdall ward (%).", 50, new AcceptableValueRange<float>(0f, 95f));
            HeimdallTier4StaminaRegenPercent = Bind(config, "05 - Heimdall Ward", "Tier4StaminaRegenPercent", 20f, "Stamina regeneration bonus inside a Tier 4+ Heimdall ward (%).", 45, new AcceptableValueRange<float>(0f, 200f));

            // [06 - Tyr Ward]
            TyrArmorEfficiencyT0 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT0", 15f, "Armor efficiency bonus at Tier 0 (%).", 100, new AcceptableValueRange<float>(0f, 200f));
            TyrArmorEfficiencyT1 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT1", 30f, "Armor efficiency bonus at Tier 1 (%).", 95, new AcceptableValueRange<float>(0f, 200f));
            TyrArmorEfficiencyT2 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT2", 45f, "Armor efficiency bonus at Tier 2 (%).", 90, new AcceptableValueRange<float>(0f, 200f));
            TyrArmorEfficiencyT3 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT3", 60f, "Armor efficiency bonus at Tier 3 (%).", 85, new AcceptableValueRange<float>(0f, 200f));
            TyrArmorEfficiencyT4 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT4", 75f, "Armor efficiency bonus at Tier 4 (%).", 80, new AcceptableValueRange<float>(0f, 200f));
            TyrArmorEfficiencyT5 = Bind(config, "06 - Tyr Ward", "ArmorEfficiencyT5", 90f, "Armor efficiency bonus at Tier 5 (%).", 75, new AcceptableValueRange<float>(0f, 200f));
            TyrTier2AttackStaminaEfficiencyPercent = Bind(config, "06 - Tyr Ward", "Tier2AttackStaminaEfficiencyPercent", 50f, "Attack stamina efficiency bonus inside a Tier 2+ Tyr ward (%).", 60, new AcceptableValueRange<float>(0f, 200f));
            TyrTier4EnemySlowPercent = Bind(config, "06 - Tyr Ward", "Tier4EnemySlowPercent", 40f, "Hostile creature movement speed slow inside a Tier 4+ Tyr ward (%).", 50, new AcceptableValueRange<float>(0f, 90f));
        }

        private static ConfigEntry<T> Bind<T>(ConfigFile config, string section, string key, T defaultValue, string description, int order, AcceptableValueBase? acceptableValues = null)
        {
            return ConfigHelper.Bind(config, section, key, defaultValue, description, order: order, acceptableValues: acceptableValues, isAdminOnly: true);
        }

        public static float GetTierFavorCost(int tier) => tier switch
        {
            1 => Tier1FavorCost?.Value ?? 100f,
            2 => Tier2FavorCost?.Value ?? 200f,
            3 => Tier3FavorCost?.Value ?? 400f,
            4 => Tier4FavorCost?.Value ?? 800f,
            5 => Tier5FavorCost?.Value ?? 1600f,
            _ => 0f
        };

        public static float GetOdinXpEfficiency(int tier) => tier switch
        {
            <= 0 => OdinXpEfficiencyT0?.Value ?? 10f,
            1 => OdinXpEfficiencyT1?.Value ?? 25f,
            2 => OdinXpEfficiencyT2?.Value ?? 35f,
            3 => OdinXpEfficiencyT3?.Value ?? 50f,
            4 => OdinXpEfficiencyT4?.Value ?? 65f,
            _ => OdinXpEfficiencyT5?.Value ?? 80f
        };

        public static float GetThorCraftSpeed(int tier) => tier switch
        {
            <= 0 => ThorCraftSpeedT0?.Value ?? 15f,
            1 => ThorCraftSpeedT1?.Value ?? 30f,
            2 => ThorCraftSpeedT2?.Value ?? 45f,
            3 => ThorCraftSpeedT3?.Value ?? 60f,
            4 => ThorCraftSpeedT4?.Value ?? 75f,
            _ => ThorCraftSpeedT5?.Value ?? 90f
        };

        public static float GetThorCarryWeight(int tier) => tier switch
        {
            <= 0 => ThorCarryWeightT0?.Value ?? 30f,
            1 => ThorCarryWeightT1?.Value ?? 60f,
            2 => ThorCarryWeightT2?.Value ?? 90f,
            3 => ThorCarryWeightT3?.Value ?? 120f,
            4 => ThorCarryWeightT4?.Value ?? 150f,
            _ => ThorCarryWeightT5?.Value ?? 180f
        };

        public static float GetFreyaFoodDurationEfficiency(int tier) => tier switch
        {
            <= 0 => FreyaFoodDurationT0?.Value ?? 15f,
            1 => FreyaFoodDurationT1?.Value ?? 30f,
            2 => FreyaFoodDurationT2?.Value ?? 45f,
            3 => FreyaFoodDurationT3?.Value ?? 60f,
            4 => FreyaFoodDurationT4?.Value ?? 75f,
            _ => FreyaFoodDurationT5?.Value ?? 90f
        };

        public static float GetHeimdallMoveSpeed(int tier) => tier switch
        {
            <= 0 => HeimdallMoveSpeedT0?.Value ?? 10f,
            1 => HeimdallMoveSpeedT1?.Value ?? 20f,
            2 => HeimdallMoveSpeedT2?.Value ?? 30f,
            3 => HeimdallMoveSpeedT3?.Value ?? 40f,
            4 => HeimdallMoveSpeedT4?.Value ?? 50f,
            _ => HeimdallMoveSpeedT5?.Value ?? 60f
        };

        public static float GetTyrArmorEfficiency(int tier) => tier switch
        {
            <= 0 => TyrArmorEfficiencyT0?.Value ?? 15f,
            1 => TyrArmorEfficiencyT1?.Value ?? 30f,
            2 => TyrArmorEfficiencyT2?.Value ?? 45f,
            3 => TyrArmorEfficiencyT3?.Value ?? 60f,
            4 => TyrArmorEfficiencyT4?.Value ?? 75f,
            _ => TyrArmorEfficiencyT5?.Value ?? 90f
        };

        public static float GetWardRadius(int runeCount = 0)
        {
            if (DynamicRadius != null && DynamicRadius.Value)
            {
                return GetRadiusForRuneCount(runeCount);
            }
            return WardRadius?.Value ?? 45f;
        }

        public static float GetRadiusForRuneCount(int count) => count switch
        {
            <= 0 => 32f,
            1 => 38f,
            2 => 44f,
            3 => 50f,
            4 => 58f,
            _ => 68f
        };

        public static string GetDeityBaselineTitle(DeityType deity) => deity switch
        {
            DeityType.Odin => "Allfather's Foresight",
            DeityType.Thor => "Forge of Bilskirnir",
            DeityType.Freya => "Sylvan Hearth",
            DeityType.Heimdall => "Bifrost Watch",
            DeityType.Tyr => "Garrison Stance",
            _ => "Unconsecrated"
        };

        public static string GetDeityBaselineDescription(DeityType deity) => deity switch
        {
            DeityType.Odin => $"+{GetOdinXpEfficiency(0):F0}% XP Efficiency & Chest Visibility",
            DeityType.Thor => $"+{GetThorCraftSpeed(0):F0}% Crafting Speed, +{GetThorCarryWeight(0):F0} kg Carry Weight & Auto-Repair Gear",
            DeityType.Freya => $"+{GetFreyaFoodDurationEfficiency(0):F0}% Food Duration Efficiency & +{FreyaBaselineHealthRegenPercent.Value:F0}% Health Regen",
            DeityType.Heimdall => $"+{GetHeimdallMoveSpeed(0):F0}% Movement Speed, Quick Stack & Restock",
            DeityType.Tyr => $"+{GetTyrArmorEfficiency(0):F0}% Armor Efficiency & Auto-Repair Gear",
            _ => "No baseline blessing active."
        };

        public static Color GetDeityColor(DeityType deity) => deity switch
        {
            DeityType.Odin => new Color(0.35f, 0.65f, 1.00f, 1f),
            DeityType.Thor => new Color(1.00f, 0.82f, 0.15f, 1f),
            DeityType.Freya => new Color(0.35f, 0.90f, 0.55f, 1f),
            DeityType.Heimdall => new Color(0.75f, 0.88f, 1.00f, 1f),
            DeityType.Tyr => new Color(0.95f, 0.25f, 0.25f, 1f),
            _ => Color.white
        };
    }
}
