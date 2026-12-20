using System;
using System.Collections.Generic;
using RestedRites.Configuration;
using VikingLib.Stats;

namespace RestedRites.Rites
{
    public delegate IEnumerable<StatModifier> RiteModifierFactory(Player player, float power, object owner);

    public class TrophyRite
    {
        public TrophyId Id { get; }
        public string PrefabName { get; }
        public string[] AlternatePrefabs { get; }
        public string DisplayName { get; }
        public string CreatureName { get; }
        public string Category { get; }
        public float BaseMagnitude => _magnitudeGetter != null ? _magnitudeGetter() : _baseMagnitude;
        private readonly float _baseMagnitude;
        private readonly Func<float>? _magnitudeGetter;
        public string StatUnit { get; }
        public string DescriptionFormat { get; }
        public RiteModifierFactory? ModifierFactory { get; }

        public TrophyRite(
            TrophyId id,
            string prefabName,
            string displayName,
            string creatureName,
            string category,
            Func<float> magnitudeGetter,
            string statUnit,
            string descriptionFormat,
            RiteModifierFactory? modifierFactory = null,
            params string[] alternatePrefabs)
        {
            Id = id;
            PrefabName = prefabName;
            DisplayName = displayName;
            CreatureName = creatureName;
            Category = category;
            _magnitudeGetter = magnitudeGetter;
            _baseMagnitude = 0f;
            StatUnit = statUnit;
            DescriptionFormat = descriptionFormat;
            ModifierFactory = modifierFactory;
            AlternatePrefabs = alternatePrefabs ?? Array.Empty<string>();
        }

        public TrophyRite(
            TrophyId id,
            string prefabName,
            string displayName,
            string creatureName,
            string category,
            float baseMagnitude,
            string statUnit,
            string descriptionFormat,
            RiteModifierFactory? modifierFactory = null,
            params string[] alternatePrefabs)
        {
            Id = id;
            PrefabName = prefabName;
            DisplayName = displayName;
            CreatureName = creatureName;
            Category = category;
            _baseMagnitude = baseMagnitude;
            _magnitudeGetter = null;
            StatUnit = statUnit;
            DescriptionFormat = descriptionFormat;
            ModifierFactory = modifierFactory;
            AlternatePrefabs = alternatePrefabs ?? Array.Empty<string>();
        }

        public float GetCalculatedMagnitude(int playerComfort, int slotIndex = 0)
        {
            return PowerCalculator.CalculatePower(BaseMagnitude, playerComfort, slotIndex);
        }

        public string GetFormattedDescription(int playerComfort, int slotIndex = 0)
        {
            if (Id == TrophyId.SeekerSoldier)
            {
                float baseCd = ModConfig.SeekerSoldier_CooldownSeconds.Value;
                float p = GetCalculatedMagnitude(playerComfort, slotIndex);
                float cd = p > 0.01f ? (baseCd / p) : baseCd;
                float mit = ModConfig.SeekerSoldier_DamageMitigation.Value;
                return $"-{mit:0}% Damage on First Hit ({cd:F0}s CD)";
            }
            if (Id == TrophyId.Abomination)
            {
                float scaledDuration = GetCalculatedMagnitude(playerComfort, slotIndex);
                return $"+{scaledDuration:0.#}% Rested Duration";
            }
            if (Id == TrophyId.Wraith)
            {
                float scaledFall = GetCalculatedMagnitude(playerComfort, slotIndex);
                float baseFall = ModConfig.Wraith_FallDamageReduction.Value > 0.01f ? ModConfig.Wraith_FallDamageReduction.Value : 90f;
                float jumpBonus = ModConfig.Wraith_JumpHeight.Value * (scaledFall / baseFall);
                return $"-{scaledFall:0}% Fall Damage & +{jumpBonus:0}% Jump Height";
            }
            if (Id == TrophyId.Growth)
            {
                float scaledHeavy = GetCalculatedMagnitude(playerComfort, slotIndex);
                float light = ModConfig.Growth_TarProcChanceLight.Value;
                float dur = ModConfig.Growth_TarDuration.Value;
                return $"{scaledHeavy:0}% Heavy / {light:0}% Light Tar Proc Chance ({dur:0}s)";
            }
            if (Id == TrophyId.FrostBlob)
            {
                float scaledHeavy = GetCalculatedMagnitude(playerComfort, slotIndex);
                float light = ModConfig.FrostBlob_ChillProcChanceLight.Value;
                float dur = ModConfig.FrostBlob_ChillDuration.Value;
                return $"{scaledHeavy:0}% Heavy / {light:0}% Light Chill Attack Proc ({dur:0}s)";
            }
            if (Id == TrophyId.Vile)
            {
                float scaledHp = GetCalculatedMagnitude(playerComfort, slotIndex);
                float cdMin = ModConfig.Vile_CooldownSeconds.Value / 60f;
                string cdStr = cdMin >= 1f ? $"{cdMin:0.#}m" : $"{ModConfig.Vile_CooldownSeconds.Value:0}s";
                return $"Survive Lethal Blow with {scaledHp:0}% Max HP ({cdStr} CD)";
            }

            float scaled = GetCalculatedMagnitude(playerComfort, slotIndex);
            string formattedValue = scaled >= 10f ? Math.Round(scaled).ToString("F0") : scaled.ToString("F1");
            return string.Format(DescriptionFormat, formattedValue, StatUnit);
        }

        public string GetBaseDescription()
        {
            if (Id == TrophyId.SeekerSoldier)
            {
                float baseCd = ModConfig.SeekerSoldier_CooldownSeconds.Value;
                float mit = ModConfig.SeekerSoldier_DamageMitigation.Value;
                return $"-{mit:0}% Damage on First Hit ({baseCd:F0}s CD)";
            }
            if (Id == TrophyId.Abomination)
            {
                float bonusPct = ModConfig.Abomination_DurationBonusPercent.Value;
                return $"+{bonusPct:0.#}% Rested Duration";
            }
            if (Id == TrophyId.Wraith)
            {
                float fall = ModConfig.Wraith_FallDamageReduction.Value;
                float jump = ModConfig.Wraith_JumpHeight.Value;
                return $"-{fall:0}% Fall Damage & +{jump:0}% Jump Height";
            }
            if (Id == TrophyId.Growth)
            {
                float heavy = ModConfig.Growth_TarProcChanceHeavy.Value;
                float light = ModConfig.Growth_TarProcChanceLight.Value;
                float dur = ModConfig.Growth_TarDuration.Value;
                return $"{heavy:0}% Heavy / {light:0}% Light Tar Proc Chance ({dur:0}s)";
            }
            if (Id == TrophyId.FrostBlob)
            {
                float heavy = ModConfig.FrostBlob_ChillProcChanceHeavy.Value;
                float light = ModConfig.FrostBlob_ChillProcChanceLight.Value;
                float dur = ModConfig.FrostBlob_ChillDuration.Value;
                return $"{heavy:0}% Heavy / {light:0}% Light Chill Attack Proc ({dur:0}s)";
            }
            if (Id == TrophyId.Vile)
            {
                float hp = ModConfig.Vile_HealPercent.Value;
                float cdMin = ModConfig.Vile_CooldownSeconds.Value / 60f;
                string cdStr = cdMin >= 1f ? $"{cdMin:0.#}m" : $"{ModConfig.Vile_CooldownSeconds.Value:0}s";
                return $"Survive Lethal Blow with {hp:0}% Max HP ({cdStr} CD)";
            }

            float val = BaseMagnitude;
            string formattedValue = val >= 10f ? Math.Round(val).ToString("F0") : val.ToString("F1");
            return string.Format(DescriptionFormat, formattedValue, StatUnit);
        }

        public IEnumerable<StatModifier> CreateModifiers(Player player, int playerComfort, object owner)
        {
            return CreateModifiers(player, playerComfort, 0, owner);
        }

        public IEnumerable<StatModifier> CreateModifiers(Player player, int playerComfort, int slotIndex, object owner)
        {
            if (ModifierFactory == null) yield break;
            float power = GetCalculatedMagnitude(playerComfort, slotIndex);
            foreach (var mod in ModifierFactory(player, power, owner))
            {
                yield return mod;
            }
        }
    }
}
