using System;
using VikingLib.Combat.Block;
using VikingLib.Combat.Defense.Layers;
using VikingLib.Equipment;
using VikingWeapons.Configuration;

namespace VikingWeapons.Combat
{
    /// <summary>
    /// Registers the opinionated DigitalVikings Combat Overhaul preset into VikingLib's
    /// vanilla-faithful <see cref="CombatRulesRegistry"/>, <see cref="GuardStaminaManager"/>,
    /// and <see cref="DefenseStackRegistry"/>.
    /// </summary>
    public static class CombatOverhaulPreset
    {
        public static void Apply()
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.EnableCombatOverhaul.Value)
            {
                Unregister();
                return;
            }

            var preset = new CombatRulesOverride
            {
                BlockModel = ModConfig.OverhaulBlockModel.Value,
                ArmorModel = ModConfig.OverhaulArmorModel.Value,
                ArmorScaleConstant = ModConfig.OverhaulArmorScaleConstant.Value,
                ElementalArmorAbsorptionRatio = ModConfig.OverhaulElementalArmorAbsorptionRatio.Value,
                CleaveMode = ModConfig.OverhaulCleaveMode.Value,
                StaggerOverhaulEnabled = ModConfig.OverhaulStaggerEnabled.Value,
                EnableSlashBleed = ModConfig.OverhaulSlashBleedEnabled.Value,
                EnablePierceExposed = ModConfig.OverhaulPierceExposedEnabled.Value,
                FlinchEnabled = ModConfig.OverhaulFlinchEnabled.Value,
                ParryStanceEnabled = ModConfig.OverhaulParryStanceEnabled.Value,
                ShieldPoiseRetaliationEnabled = ModConfig.OverhaulShieldPoiseRetaliationEnabled.Value,
                ShieldBlockPoiseRatio = ModConfig.OverhaulShieldBlockPoiseRatio.Value,
                ShieldParryPoiseMultiplier = ModConfig.OverhaulShieldParryPoiseMultiplier.Value,
                WeaponParryPoiseMultiplier = ModConfig.OverhaulWeaponParryPoiseMultiplier.Value,
                LayeredDurabilityEnabled = ModConfig.OverhaulLayeredDurabilityEnabled.Value,
                ShieldWearAtFullBlock = ModConfig.OverhaulShieldWearAtFullBlock.Value,
                WeaponBlockWearMultiplier = ModConfig.OverhaulWeaponBlockWearMultiplier.Value,
                ArmorHardHitsToBreak = ModConfig.OverhaulArmorHardHitsToBreak.Value,
                ArmorWearRatio = ModConfig.OverhaulLayeredDurabilityEnabled.Value ? 1.0f : (float?)null,
                WorldObjectToolWearEnabled = ModConfig.OverhaulWorldObjectToolWearEnabled.Value,
                PoisonMode = ModConfig.OverhaulPoisonModel.Value,
                PoisonStackDurationSeconds = ModConfig.OverhaulPoisonStackDuration.Value
            };

            CombatRulesRegistry.RegisterOverride(VikingWeaponsPlugin.ModGUID, preset);

            GuardStaminaManager.CostProvider = ModConfig.OverhaulGuardStaminaEnabled.Value
                ? ResolveGuardStaminaCosts
                : null;

            DefenseStackRegistry.CanParryProvider = ResolveCanParry;
        }

        public static void Unregister()
        {
            CombatRulesRegistry.UnregisterOverride(VikingWeaponsPlugin.ModGUID);
            GuardStaminaManager.CostProvider = null;
            DefenseStackRegistry.CanParryProvider = null;
        }

        private static bool ResolveGuardStaminaCosts(
            Humanoid humanoid,
            ItemDrop.ItemData? blocker,
            out float raiseCost,
            out float holdDrainPerSecond)
        {
            var family = blocker != null ? EquipmentRegistry.Resolve(blocker) : null;
            string id = family?.Id ?? string.Empty;

            if (id == EquipmentIds.Knife1H || id == EquipmentIds.DualKnives ||
                id == EquipmentIds.FistWeapon || id == EquipmentIds.Unarmed ||
                id == EquipmentIds.Buckler)
            {
                raiseCost = ModConfig.OverhaulGuardRaiseLight.Value;
                holdDrainPerSecond = ModConfig.OverhaulGuardHoldLight.Value;
                return true;
            }

            if (id == EquipmentIds.Greatsword2H || id == EquipmentIds.Battleaxe2H ||
                id == EquipmentIds.Sledge2H || id == EquipmentIds.Polearm ||
                id == EquipmentIds.TowerShield || id == EquipmentIds.Pickaxe)
            {
                raiseCost = ModConfig.OverhaulGuardRaiseHeavy.Value;
                holdDrainPerSecond = ModConfig.OverhaulGuardHoldHeavy.Value;
                return true;
            }

            raiseCost = ModConfig.OverhaulGuardRaiseMedium.Value;
            holdDrainPerSecond = ModConfig.OverhaulGuardHoldMedium.Value;
            return true;
        }

        private static bool? ResolveCanParry(Humanoid humanoid, ItemDrop.ItemData blocker)
        {
            var family = EquipmentRegistry.Resolve(blocker);
            if (family != null && string.Equals(family.Id, EquipmentIds.TowerShield, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return null;
        }
    }
}
