using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingLib.Stats;
using VikingLib.StatusEffects;
using VikingWards.Configuration;
using VikingWards.Conduits;

namespace VikingWards.Effects
{
    public static class WardStatSyncService
    {
        public const string OwnerKey = "VikingWards";
        public const string BitingFettersId = "SE_VW_BitingFetters";

        private static readonly int s_bitingFettersHash = BitingFettersId.GetStableHashCode();
        private static readonly AccessTools.FieldRef<StatusEffect, float> s_statusEffectTimeRef =
            AccessTools.FieldRefAccess<StatusEffect, float>("m_time");
        private const float BitingFettersDuration = 1.5f;
        private static bool s_statusEffectsRegistered;

        public static void RegisterStatusEffects()
        {
            if (s_statusEffectsRegistered) return;
            s_statusEffectsRegistered = true;

            float defaultSlow = Mathf.Clamp((ModConfig.TyrTier4EnemySlowPercent?.Value ?? 40f) / 100f, 0f, 0.95f);

            StatusEffectBuilder.Create(BitingFettersId)
                .WithName("Biting Fetters")
                .WithTooltip("Bound by Tyr's iron runes; movement speed is reduced.")
                .WithIcon(StatusEffectIconFactory.GetCrippleIcon())
                .AsMultiSlice(SliceAggregationMode.Max, maxSlices: 1, defaultSliceValue: defaultSlow, defaultDuration: BitingFettersDuration)
                .WithSliceMultiplier(CharacterStats.JogSpeed, slow => Mathf.Clamp(1.0f - slow, 0.05f, 1.0f), "Tyr Biting Fetters")
                .WithSliceMultiplier(CharacterStats.SwimSpeed, slow => Mathf.Clamp(1.0f - slow, 0.05f, 1.0f), "Tyr Biting Fetters")
                .WithSliceIconFormat(SliceIconFormat.NegativePercent)
                .BuildAndRegister();
        }

        public static void ApplyOrRefreshBitingFetters(Character character, float slowFraction)
        {
            if (character == null || character.IsDead()) return;

            float clampedSlow = Mathf.Clamp(slowFraction, 0f, 0.95f);
            if (clampedSlow <= 0.001f) return;

            if (!s_statusEffectsRegistered)
            {
                RegisterStatusEffects();
            }

            var seman = character.GetSEMan();
            if (seman == null) return;

            var existing = seman.GetStatusEffect(s_bitingFettersHash);
            if (existing is VikingStatusEffect vse &&
                vse.Slices.Count == 1 &&
                Mathf.Abs(vse.TotalSliceValue - clampedSlow) < 0.001f)
            {
                vse.Slices[0].DurationRemaining = BitingFettersDuration;
                s_statusEffectTimeRef(vse) = 0f;
                return;
            }

            StatusEffectRegistry.ApplySlice(character, BitingFettersId, clampedSlow, BitingFettersDuration);
        }

        public static void UpdatePlayerStats(Player player)
        {
            if (player == null) return;

            var mods = new List<StatModifier>();

            // --- THOR: Scaling Carry Weight (T0-T5) ---
            int thorTier = WardConduitManager.GetHighestActiveTier(player, DeityType.Thor);
            if (thorTier >= 0)
            {
                float carry = ModConfig.GetThorCarryWeight(thorTier);
                if (carry > 0f)
                {
                    mods.Add(StatModifier.Flat(CharacterStats.MaxCarryWeight, carry, "Thor Carry Weight", owner: OwnerKey));
                }
            }

            // --- FREYA: +100% Health Regen (T0+) ---
            int freyaTier = WardConduitManager.GetHighestActiveTier(player, DeityType.Freya);
            if (freyaTier >= 0)
            {
                float regen = (ModConfig.FreyaBaselineHealthRegenPercent?.Value ?? 100f) / 100f;
                if (regen > 0f)
                {
                    mods.Add(StatModifier.Increased(CharacterStats.HealthRegen, regen, "Freya Health Regen", owner: OwnerKey));
                }
            }

            // --- HEIMDALL: Scaling Move Speed (T0-T5) + Stamina Regen (T4+) ---
            int heimdallTier = WardConduitManager.GetHighestActiveTier(player, DeityType.Heimdall);
            if (heimdallTier >= 0)
            {
                float speed = ModConfig.GetHeimdallMoveSpeed(heimdallTier) / 100f;
                if (speed > 0f)
                {
                    mods.Add(StatModifier.Increased(CharacterStats.JogSpeed, speed, "Heimdall Move Speed", owner: OwnerKey));
                }

                if (heimdallTier >= 4)
                {
                    float stamRegen = (ModConfig.HeimdallTier4StaminaRegenPercent?.Value ?? 20f) / 100f;
                    if (stamRegen > 0f)
                    {
                        mods.Add(StatModifier.Increased(CharacterStats.StaminaRegen, stamRegen, "Heimdall Stamina Regen", owner: OwnerKey));
                    }
                }
            }

            // --- TYR: Scaling Armor Efficiency (T0-T5) + Attack Stamina Efficiency (T2+) ---
            int tyrTier = WardConduitManager.GetHighestActiveTier(player, DeityType.Tyr);
            if (tyrTier >= 0)
            {
                float armorEff = ModConfig.GetTyrArmorEfficiency(tyrTier) / 100f;
                if (armorEff > 0f)
                {
                    mods.Add(StatModifier.Increased(CharacterStats.ArmorEfficiency, armorEff, "Tyr Armor Efficiency", owner: OwnerKey));
                }

                if (tyrTier >= 2)
                {
                    float atkEff = (ModConfig.TyrTier2AttackStaminaEfficiencyPercent?.Value ?? 50f) / 100f;
                    if (atkEff > 0f)
                    {
                        mods.Add(StatModifier.Increased(CharacterStats.MeleeStaminaEfficiency, atkEff, "Tyr Attack Endurance", owner: OwnerKey));
                        mods.Add(StatModifier.Increased(CharacterStats.RangedStaminaEfficiency, atkEff, "Tyr Attack Endurance", owner: OwnerKey));
                    }
                }
            }

            CharacterStatManager.ReplaceModifiersByOwner(player, OwnerKey, mods);
        }
    }
}
