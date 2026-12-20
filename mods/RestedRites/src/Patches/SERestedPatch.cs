using System;
using System.Collections.Generic;
using HarmonyLib;
using RestedRites.Configuration;
using RestedRites.Rites;
using RestedRites.Services;
using UnityEngine;
using VikingLib.Stats;

namespace RestedRites.Patches
{
    [HarmonyPatch(typeof(SE_Rested))]
    public static class SERestedPatch
    {
        private static readonly AccessTools.FieldRef<StatusEffect, float> StatusEffectTimeRef =
            AccessTools.FieldRefAccess<StatusEffect, float>("m_time");

        private static readonly Dictionary<SE_Rested, int> RestedComfortMap = new();

        public static int GetComfortLevel(SE_Rested? rested)
        {
            if (!ModConfig.ModEnabled.Value)
            {
                if (rested?.m_character is Player vanillaPlayer)
                {
                    return SE_Rested.CalculateComfortLevel(vanillaPlayer.InShelter(), vanillaPlayer.transform.position);
                }
                if (Player.m_localPlayer != null)
                {
                    return SE_Rested.CalculateComfortLevel(Player.m_localPlayer.InShelter(), Player.m_localPlayer.transform.position);
                }
                return 1;
            }

            if (rested?.m_character is Player player)
            {
                int active = RestedBuffManager.GetActiveComfort(player);
                if (active > 0)
                {
                    return active;
                }
                return 0;
            }

            if (Player.m_localPlayer != null)
            {
                int active = RestedBuffManager.GetActiveComfort(Player.m_localPlayer);
                if (active > 0)
                {
                    return active;
                }
                return 0;
            }

            if (rested != null && RestedComfortMap.TryGetValue(rested, out int cached) && cached > 0)
            {
                return cached;
            }

            return 0;
        }

        public static float CalculateRestedDuration(int comfortLevel)
        {
            int c = Math.Max(1, comfortLevel);
            if (!ModConfig.EnableCustomDuration.Value)
            {
                return 480f + (c - 1) * 60f;
            }

            float baseSeconds = ModConfig.BaseDurationMinutes.Value * 60f;
            float perComfort = ModConfig.DurationPerComfortSeconds.Value;
            return baseSeconds + (c - 1) * perComfort;
        }

        [HarmonyPrefix]
        [HarmonyPatch("UpdateTTL")]
        public static bool UpdateTTL_Prefix(SE_Rested __instance)
        {
            if (!ModConfig.ModEnabled.Value || __instance == null)
            {
                return true;
            }

            var targetPlayer = __instance.m_character as Player ?? Player.m_localPlayer;
            if (targetPlayer == null) return true;

            int liveComfort = Math.Max(targetPlayer.GetComfortLevel(), SE_Rested.CalculateComfortLevel(targetPlayer.InShelter(), targetPlayer.transform.position));
            if (liveComfort < 1) liveComfort = 1;

            // Record this comfort tier in the multi-tier step-down manager
            ComfortBreakdownSnapshot snapshot = ComfortBreakdownRegistry.Evaluate(targetPlayer);
            RestedBuffManager.RecordComfortRest(targetPlayer, liveComfort, snapshot);

            // Active tier is the highest unexpired tier
            int activeComfort = RestedBuffManager.GetHighestActiveComfort(targetPlayer, RestedBuffManager.GetNow(), out float remainingSeconds);
            if (activeComfort < 1) activeComfort = liveComfort;

            RestedComfortMap[__instance] = activeComfort;

            if (RestedBuffManager.TryGetTierData(targetPlayer, activeComfort, out var data) && data.OriginalDuration > 0f)
            {
                __instance.m_ttl = data.OriginalDuration;
                float elapsed = Mathf.Max(0f, data.OriginalDuration - remainingSeconds);
                StatusEffectTimeRef(__instance) = elapsed;
            }
            else
            {
                float newTtl = CalculateRestedDuration(activeComfort);
                __instance.m_ttl = newTtl;
                StatusEffectTimeRef(__instance) = 0f;
            }

            ApplyCustomModifiers(__instance, targetPlayer);
            return false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(SE_Rested.ResetTime))]
        public static void ResetTime_Postfix(SE_Rested __instance)
        {
            ApplyCustomModifiers(__instance, __instance.m_character as Player ?? Player.m_localPlayer);
        }

        private static readonly AccessTools.FieldRef<StatusEffect, GameObject[]> StatusEffectStartEffectInstancesRef =
            AccessTools.FieldRefAccess<StatusEffect, GameObject[]>("m_startEffectInstances");

        [HarmonyPostfix]
        [HarmonyPatch(nameof(SE_Rested.Setup))]
        public static void Setup_Postfix(SE_Rested __instance, Character character)
        {
            ApplyCustomModifiers(__instance, character as Player ?? Player.m_localPlayer);

            // Eliminate lingering purple mist particles on gaining the Rested buff
            var instances = StatusEffectStartEffectInstancesRef(__instance);
            if (instances != null)
            {
                for (int i = 0; i < instances.Length; i++)
                {
                    if (instances[i] != null)
                    {
                        UnityEngine.Object.Destroy(instances[i]);
                    }
                }
                StatusEffectStartEffectInstancesRef(__instance) = Array.Empty<GameObject>();
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(SE_Rested.UpdateStatusEffect), typeof(float))]
        public static void UpdateStatusEffect_Postfix(SE_Rested __instance, float dt)
        {
            var player = __instance.m_character as Player ?? Player.m_localPlayer;
            if (player != null)
            {
                RestedBuffManager.Update(__instance, player, dt);
                if (RestedBuffManager.GetActiveComfort(player) > 0)
                {
                    ApplyCustomModifiers(__instance, player);
                }
            }
        }

        public static void OnRestedStop(SE_Rested rested)
        {
            if (rested != null)
            {
                RestedComfortMap.Remove(rested);
                if (rested.m_character is Player player)
                {
                    RestedBuffManager.Clear(player);
                }
                else if (Player.m_localPlayer != null)
                {
                    RestedBuffManager.Clear(Player.m_localPlayer);
                }
            }

            if (Player.m_localPlayer != null)
            {
                RestedRitesStatAdapter.SyncPlayer(Player.m_localPlayer);
            }
        }

        public static int GetPlayerComfort(Player? player)
        {
            if (player == null) return 1;

            var rested = player.GetSEMan()?.GetStatusEffect(StringExtensionMethods.GetStableHashCode("Rested")) as SE_Rested;
            if (rested != null)
            {
                return GetComfortLevel(rested);
            }

            return SE_Rested.CalculateComfortLevel(player.InShelter(), player.transform.position);
        }

        public static void ReapplyCustomModifiers(Player? player)
        {
            if (player == null) return;
            var rested = player.GetSEMan()?.GetStatusEffect(StringExtensionMethods.GetStableHashCode("Rested")) as SE_Rested;
            if (rested != null)
            {
                ApplyCustomModifiers(rested, player);
            }
            else
            {
                RestedRitesStatAdapter.SyncPlayer(player);
            }
        }

        public static void ApplyCustomModifiers(SE_Rested rested, Player? player)
        {
            if (!ModConfig.ModEnabled.Value || rested == null)
            {
                return;
            }

            // 1. Synchronize VikingLib 3-Tier Stats
            RestedRitesStatAdapter.SyncPlayer(player);

            if (player == null) return;

            int playerComfort = GetComfortLevel(rested);
            if (playerComfort <= 0)
            {
                rested.m_name = Localization.instance != null ? Localization.instance.Localize("$se_rested_name") : "Rested";
                return;
            }
            var activeEntries = AttunementManager.GetActiveEntries(player, playerComfort);

            // 2. Baseline Rested Buff Regeneration & Skill XP Isolation
            if (ModConfig.EnableBaselineRestedBuff.Value)
            {
                rested.m_healthRegenMultiplier = ModConfig.BaselineHealthRegen.Value;
                rested.m_staminaRegenMultiplier = ModConfig.BaselineStaminaRegen.Value;
                rested.m_eitrRegenMultiplier = ModConfig.BaselineEitrRegen.Value;
            }
            else
            {
                rested.m_healthRegenMultiplier = 1.0f;
                rested.m_staminaRegenMultiplier = 1.0f;
                rested.m_eitrRegenMultiplier = 1.0f;
            }

            // Dvergr's Wisdom or Baseline Skill XP
            if (AttunementManager.TryGetActivePower(player, TrophyId.Dvergr, out float dvergrXpBonus))
            {
                rested.m_raiseSkill = Skills.SkillType.All;
                rested.m_raiseSkillModifier = dvergrXpBonus * 0.01f;
            }
            else if (ModConfig.EnableBaselineRestedBuff.Value)
            {
                rested.m_raiseSkill = Skills.SkillType.All;
                rested.m_raiseSkillModifier = ModConfig.BaselineSkillXP.Value - 1f;
            }
            else
            {
                rested.m_raiseSkill = Skills.SkillType.None;
                rested.m_raiseSkillModifier = 0.0f;
            }

            // 3. Update HUD display name with ACTIVE rites only
            var names = new List<string>();
            foreach (var entry in activeEntries)
            {
                if (RiteDatabase.TryGetRite(entry.PrefabName, out TrophyRite rite))
                {
                    names.Add(rite.CreatureName);
                }
            }

            int comfort = GetComfortLevel(rested);
            string baseName = Localization.instance != null ? Localization.instance.Localize("$se_rested_name") : "Rested";
            if (names.Count > 0)
            {
                rested.m_name = $"{baseName} {comfort} ({string.Join(", ", names)})";
            }
            else
            {
                rested.m_name = $"{baseName} {comfort}";
            }
        }

        public static string FormatRestedTooltip(SE_Rested rested)
        {
            var sb = new System.Text.StringBuilder();

            // 1. Vanilla baseline stats (only if baseline buff is enabled)
            if (ModConfig.EnableBaselineRestedBuff.Value)
            {
                float hpBonus = (ModConfig.BaselineHealthRegen.Value - 1f) * 100f;
                float staBonus = (ModConfig.BaselineStaminaRegen.Value - 1f) * 100f;
                float eitrBonus = (ModConfig.BaselineEitrRegen.Value - 1f) * 100f;
                float xpBonus = (ModConfig.BaselineSkillXP.Value - 1f) * 100f;

                string hpLabel = Localization.instance != null ? Localization.instance.Localize("$se_healthregen") : "Health regen";
                string staLabel = Localization.instance != null ? Localization.instance.Localize("$se_staminaregen") : "Stamina regen";
                string eitrLabel = Localization.instance != null ? Localization.instance.Localize("$se_eitrregen") : "Eitr regen";
                string xpLabel = Localization.instance != null ? Localization.instance.Localize("$se_skillgain") : "Skill improvement";

                if (Math.Abs(hpBonus) > 0.01f) sb.Append($"{hpLabel}: +{hpBonus:0}%\n");
                if (Math.Abs(staBonus) > 0.01f) sb.Append($"{staLabel}: +{staBonus:0}%\n");
                if (Math.Abs(eitrBonus) > 0.01f) sb.Append($"{eitrLabel}: +{eitrBonus:0}%\n");
                if (Math.Abs(xpBonus) > 0.01f) sb.Append($"{xpLabel}: +{xpBonus:0}%\n");
            }

            // 2. Duration (Remaining and Total)
            float rem = Mathf.Max(0f, rested.GetRemaningTime());
            int remMin = Mathf.FloorToInt(rem / 60f);
            int remSec = Mathf.FloorToInt(rem % 60f);
            string remStr = remMin > 0 ? $"{remMin}m {remSec:D2}s" : $"{remSec}s";

            float total = rested.m_ttl;
            int totalMin = Mathf.FloorToInt(total / 60f);
            int totalSec = Mathf.FloorToInt(total % 60f);
            string totalStr = totalMin > 0 && totalSec == 0 ? $"{totalMin}m" : (totalMin > 0 ? $"{totalMin}m {totalSec:D2}s" : $"{totalSec}s");

            string remLabel = Localization.instance != null ? Localization.instance.Localize("$se_ttl") : "Remaining";
            sb.Append($"{remLabel}: {remStr} (Total: {totalStr})");

            return sb.ToString().TrimEnd();
        }
    }

    [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.IsDone))]
    public static class StatusEffectIsDonePatch
    {
        [HarmonyPostfix]
        public static void Postfix(StatusEffect __instance, ref bool __result)
        {
            if (!__result && ModConfig.ModEnabled.Value && __instance is SE_Rested rested)
            {
                var player = rested.m_character as Player ?? Player.m_localPlayer;
                if (player != null && RestedBuffManager.GetActiveComfort(player) <= 0)
                {
                    __result = true;
                }
            }
        }
    }

    [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))]
    public static class SEStatsTooltipPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(SE_Stats __instance, ref string __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance is not SE_Rested rested)
            {
                return true;
            }

            var player = rested.m_character as Player ?? Player.m_localPlayer;
            if (player != null && RestedBuffManager.GetActiveComfort(player) <= 0)
            {
                __result = "";
                return false;
            }

            __result = SERestedPatch.FormatRestedTooltip(rested);
            return false;
        }
    }

    [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.GetTooltipString))]
    public static class StatusEffectTooltipPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(StatusEffect __instance, ref string __result)
        {
            if (!ModConfig.ModEnabled.Value || __instance is not SE_Rested rested)
            {
                return true;
            }

            var player = rested.m_character as Player ?? Player.m_localPlayer;
            if (player != null && RestedBuffManager.GetActiveComfort(player) <= 0)
            {
                __result = "";
                return false;
            }

            __result = SERestedPatch.FormatRestedTooltip(rested);
            return false;
        }
    }

    [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.Stop))]
    public static class StatusEffectStopPatch
    {
        [HarmonyPostfix]
        public static void Postfix(StatusEffect __instance)
        {
            if (__instance is SE_Rested rested)
            {
                SERestedPatch.OnRestedStop(rested);
            }
        }
    }

    [HarmonyPatch(typeof(SEMan))]
    public static class SEManPatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(SEMan.AddStatusEffect), typeof(StatusEffect), typeof(bool), typeof(int), typeof(float), typeof(short))]
        public static void AddStatusEffect_StatusEffect_Postfix(StatusEffect __result, Character ___m_character)
        {
            if (__result is SE_Rested rested && (___m_character as Player ?? Player.m_localPlayer) is Player player)
            {
                SERestedPatch.ApplyCustomModifiers(rested, player);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(SEMan.AddStatusEffect), typeof(int), typeof(bool), typeof(int), typeof(float), typeof(short))]
        public static void AddStatusEffect_Int_Postfix(StatusEffect __result, Character ___m_character)
        {
            if (__result is SE_Rested rested && (___m_character as Player ?? Player.m_localPlayer) is Player player)
            {
                SERestedPatch.ApplyCustomModifiers(rested, player);
            }
        }
    }
}
