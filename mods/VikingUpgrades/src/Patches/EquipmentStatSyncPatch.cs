#nullable enable
using HarmonyLib;
using UnityEngine;
using VikingLib.Stats;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;

namespace VikingUpgrades.Patches
{
    /// <summary>
    /// Synchronizes forged upgrade traits from equipped gear into VikingLib's <see cref="CharacterStatManager"/>.
    /// </summary>
    [HarmonyPatch(typeof(VanillaEquipmentAdapter), nameof(VanillaEquipmentAdapter.SyncEquipment))]
    internal static class EquipmentStatSyncPatch
    {
        public static readonly object UpgradeOwnerKey = new();

        [HarmonyPostfix]
        private static void PostfixSyncEquipment(Humanoid humanoid)
        {
            if (humanoid == null) return;

            CharacterStatManager.RemoveModifiersByOwner(humanoid, UpgradeOwnerKey);
            if (!ModConfig.ModEnabled.Value) return;

            var items = CharacterStatsHelper.GetEquippedItems(humanoid);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item?.m_shared == null) continue;

                var traitCounts = ItemUpgradeData.GetTraitStackCounts(item);
                if (traitCounts.Count == 0) continue;

                string itemName = string.IsNullOrEmpty(item.m_shared.m_name) ? "Equipment" : item.m_shared.m_name;
                if (itemName.StartsWith("$") && Localization.instance != null)
                {
                    itemName = Localization.instance.Localize(itemName);
                }

                foreach (var kvp in traitCounts)
                {
                    string traitId = kvp.Key;
                    int stacks = kvp.Value;
                    var def = UpgradeTraitRegistry.GetById(traitId);
                    string source = def != null ? $"{itemName} ({def.DisplayName})" : $"{itemName} ({traitId})";

                    switch (traitId.ToLowerInvariant())
                    {
                        case "sweeping_arc":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.CleaveEfficiency, 0.15f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "balanced_grip":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.MeleeStaminaEfficiency, 0.08f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "steady_aim":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.RangedStaminaEfficiency, 0.08f * stacks, source, null, UpgradeOwnerKey));
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.BowDrawStaminaEfficiency, 0.08f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "eitr_conduit":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.AttackEitrEfficiency, 0.08f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "lightened_haft":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.ToolStaminaEfficiency, 0.08f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "agile_buckling":
                        case "tailored_fit":
                            if (item.m_shared.m_movementModifier < 0f)
                            {
                                float refund = Mathf.Abs(item.m_shared.m_movementModifier) * Mathf.Min(1f, 0.25f * stacks);
                                CharacterStatManager.AddModifier(humanoid,
                                    StatModifier.Increased(CharacterStatType.JogSpeed, refund, source, null, UpgradeOwnerKey));
                            }
                            break;

                        case "counterpoise":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Increased(CharacterStatType.ParryPoiseMultiplier, 0.20f * stacks, source, null, UpgradeOwnerKey));
                            break;

                        case "ward_fire":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Multiplier(CharacterStatType.ResistanceFire, 0.85f, source, null, UpgradeOwnerKey));
                            break;

                        case "ward_frost":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Multiplier(CharacterStatType.ResistanceFrost, 0.85f, source, null, UpgradeOwnerKey));
                            break;

                        case "ward_lightning":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Multiplier(CharacterStatType.ResistanceLightning, 0.85f, source, null, UpgradeOwnerKey));
                            break;

                        case "ward_poison":
                            CharacterStatManager.AddModifier(humanoid,
                                StatModifier.Multiplier(CharacterStatType.ResistancePoison, 0.85f, source, null, UpgradeOwnerKey));
                            break;
                    }
                }
            }
        }
    }
}
