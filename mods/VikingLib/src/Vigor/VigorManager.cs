using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using UnityEngine;
using VikingLib.Configuration;
using VikingLib.Stats;

namespace VikingLib.Vigor
{
    /// <summary>
    /// Manages VikingLib's normalized long-term stamina pool ("Vigor", 0.0 - 1.0).
    /// <para>
    /// Regenerating short-term stamina depletes Vigor according to <see cref="CharacterStatType.VigorCapacity"/>,
    /// plus a gentle circadian awake drain. Vigor applies Tier-3 curve multipliers to <see cref="CharacterStats.StaminaRegen"/>
    /// and <see cref="CharacterStats.MaxStamina"/> without creating a circular dependency on <c>VigorCapacity</c>.
    /// </para>
    /// </summary>
    public static class VigorManager
    {
        public const string CustomDataKey = "VikingLib_Vigor";
        public static readonly object VigorOwnerKey = new();

        private const float SyncDirtyThreshold = 0.002f;
        private const float PeriodicSaveIntervalSeconds = 10f;

        private sealed class PlayerVigorState
        {
            public float Vigor = 1.0f;
            public bool LoadedFromCustomData;
            public float LastSyncedRegenMult = -1f;
            public float LastSyncedCapMult = -1f;
            public float PersistenceAccumulator;
            public bool Dirty;
            public Bed? RestingBed;
            public bool TryingToSleep;
            public int LayDownFrame = -1;
        }

        private static readonly ConditionalWeakTable<Player, PlayerVigorState> _states = new();

        public static bool IsActive =>
            ModConfig.ModEnabled != null && ModConfig.ModEnabled.Value &&
            ModConfig.EnableCharacterStats != null && ModConfig.EnableCharacterStats.Value &&
            ModConfig.VigorEnabled != null && ModConfig.VigorEnabled.Value;

        public static float GetVigor(Player? player)
        {
            if (player == null || !IsActive) return 1f;
            var state = GetOrLoadState(player);
            return state.Vigor;
        }

        public static void SetVigor(Player? player, float value, bool forceSync = true)
        {
            if (player == null) return;
            var state = GetOrLoadState(player);
            float clamped = Mathf.Clamp01(value);
            if (Mathf.Abs(clamped - state.Vigor) > 0.00001f)
            {
                state.Vigor = clamped;
                state.Dirty = true;
            }

            if (forceSync)
            {
                SyncModifiers(player, force: true);
                SaveToCustomData(player);
            }
        }

        public static void ModifyVigor(Player? player, float delta)
        {
            if (player == null) return;
            SetVigor(player, GetVigor(player) + delta, forceSync: true);
        }

        public static float GetVigorCapacity(Player? player)
        {
            if (player == null) return 0f;
            return CharacterStatManager.GetStat(player, CharacterStatType.VigorCapacity);
        }

        /// <summary>
        /// Evaluates <c>alpha + (1 - alpha) * x^beta</c> for normalized Vigor <paramref name="vigor"/> in [0, 1].
        /// </summary>
        public static float EvaluateCurve(float vigor, float floor, float exponent)
        {
            float alpha = Mathf.Clamp01(floor);
            float beta = Mathf.Max(0.01f, exponent);
            float x = Mathf.Clamp01(vigor);
            return alpha + (1f - alpha) * Mathf.Pow(x, beta);
        }

        public static float GetRegenMultiplier(Player? player)
        {
            if (player == null || !IsActive) return 1f;
            float floor = ModConfig.VigorRegenFloor != null ? ModConfig.VigorRegenFloor.Value : ModConfig.DefaultVigorRegenFloor;
            float exp = ModConfig.VigorRegenExponent != null ? ModConfig.VigorRegenExponent.Value : ModConfig.DefaultVigorRegenExponent;
            return EvaluateCurve(GetVigor(player), floor, exp);
        }

        public static float GetMaxStaminaMultiplier(Player? player)
        {
            if (player == null || !IsActive) return 1f;
            float floor = ModConfig.VigorMaxStaminaFloor != null ? ModConfig.VigorMaxStaminaFloor.Value : ModConfig.DefaultVigorMaxStaminaFloor;
            float exp = ModConfig.VigorMaxStaminaExponent != null ? ModConfig.VigorMaxStaminaExponent.Value : ModConfig.DefaultVigorMaxStaminaExponent;
            return EvaluateCurve(GetVigor(player), floor, exp);
        }

        public static bool IsLyingInBed(Player? player)
        {
            if (player == null) return false;
            var state = _states.GetOrCreateValue(player);
            if (!player.IsAttached()) return false;
            return state.RestingBed != null || player.InBed();
        }

        public static bool IsTryingToSleep(Player? player)
        {
            if (player == null) return false;
            var state = _states.GetOrCreateValue(player);
            return state.TryingToSleep || player.InBed();
        }

        public static Bed? GetRestingBed(Player? player)
        {
            if (player == null) return null;
            return _states.TryGetValue(player, out var state) ? state.RestingBed : null;
        }

        public static int GetLayDownFrame(Player? player)
        {
            if (player == null) return -1;
            return _states.TryGetValue(player, out var state) ? state.LayDownFrame : -1;
        }

        public static void SetBedState(Player player, Bed? bed, bool tryingToSleep)
        {
            if (player == null) return;
            var state = _states.GetOrCreateValue(player);
            if (!tryingToSleep && state.RestingBed != bed)
            {
                state.LayDownFrame = Time.frameCount;
            }
            state.RestingBed = bed;
            state.TryingToSleep = tryingToSleep;
        }

        public static void ClearBedState(Player player)
        {
            if (player == null) return;
            if (_states.TryGetValue(player, out var state))
            {
                state.RestingBed = null;
                state.TryingToSleep = false;
                state.LayDownFrame = -1;
            }
        }

        public static void OnConfigChanged()
        {
            var local = Player.m_localPlayer;
            if (local == null) return;
            VanillaFoodAdapter.SyncFood(local);
            SyncModifiers(local, force: true);
        }

        public static void SyncModifiers(Player player, bool force = false)
        {
            if (player == null) return;
            var state = GetOrLoadState(player);

            if (!IsActive)
            {
                if (force || state.LastSyncedRegenMult != -1f || state.LastSyncedCapMult != -1f)
                {
                    CharacterStatManager.RemoveModifiersByOwner(player, VigorOwnerKey);
                    state.LastSyncedRegenMult = -1f;
                    state.LastSyncedCapMult = -1f;
                }
                return;
            }

            float regenFloor = ModConfig.VigorRegenFloor != null ? ModConfig.VigorRegenFloor.Value : ModConfig.DefaultVigorRegenFloor;
            float regenExp = ModConfig.VigorRegenExponent != null ? ModConfig.VigorRegenExponent.Value : ModConfig.DefaultVigorRegenExponent;
            float capFloor = ModConfig.VigorMaxStaminaFloor != null ? ModConfig.VigorMaxStaminaFloor.Value : ModConfig.DefaultVigorMaxStaminaFloor;
            float capExp = ModConfig.VigorMaxStaminaExponent != null ? ModConfig.VigorMaxStaminaExponent.Value : ModConfig.DefaultVigorMaxStaminaExponent;

            float regenMult = EvaluateCurve(state.Vigor, regenFloor, regenExp);
            float capMult = EvaluateCurve(state.Vigor, capFloor, capExp);

            if (!force &&
                Mathf.Abs(regenMult - state.LastSyncedRegenMult) < SyncDirtyThreshold &&
                Mathf.Abs(capMult - state.LastSyncedCapMult) < SyncDirtyThreshold)
            {
                return;
            }

            string label = $"Vigor ({state.Vigor * 100f:F0}%)";
            var mods = new List<StatModifier>(2);

            if (regenMult < 0.9995f)
            {
                mods.Add(StatModifier.Multiplier(CharacterStats.StaminaRegen, regenMult, label, null, VigorOwnerKey));
            }

            if (capMult < 0.9995f)
            {
                mods.Add(StatModifier.Multiplier(CharacterStats.MaxStamina, capMult, label, null, VigorOwnerKey));
            }

            CharacterStatManager.ReplaceModifiersByOwner(player, VigorOwnerKey, mods);
            state.LastSyncedRegenMult = regenMult;
            state.LastSyncedCapMult = capMult;
        }

        public static void Tick(Player player, float dt, float gainedStamina)
        {
            if (player == null) return;
            var state = GetOrLoadState(player);

            if (!IsActive)
            {
                SyncModifiers(player);
                return;
            }

            if (player.IsDead() || player.InIntro() || player.IsTeleporting() || player.IsSleeping())
            {
                return;
            }

            // Validate resting bed attachment
            if (state.RestingBed != null && (!player.IsAttached() || state.RestingBed == null))
            {
                state.RestingBed = null;
                state.TryingToSleep = false;
                state.LayDownFrame = -1;
            }

            float prevVigor = state.Vigor;

            if (IsLyingInBed(player))
            {
                float recRate = ModConfig.BedRestRecoveryPerSecond != null ? ModConfig.BedRestRecoveryPerSecond.Value : ModConfig.DefaultBedRestRecoveryPerSecond;
                state.Vigor = Mathf.Clamp01(state.Vigor + recRate * dt);
            }
            else
            {
                float cap = Mathf.Max(1f, GetVigorCapacity(player));
                float drainRegen = gainedStamina > 0f ? (gainedStamina / cap) : 0f;

                float daySec = (EnvMan.instance != null && EnvMan.instance.m_dayLengthSec > 10f)
                    ? EnvMan.instance.m_dayLengthSec
                    : 1800f;
                float circadianRate = ModConfig.CircadianDrainPerDay != null ? ModConfig.CircadianDrainPerDay.Value : ModConfig.DefaultCircadianDrainPerDay;
                float drainCircadian = (circadianRate / daySec) * dt;

                state.Vigor = Mathf.Clamp01(state.Vigor - drainRegen - drainCircadian);
            }

            if (Mathf.Abs(state.Vigor - prevVigor) > 0.00001f)
            {
                state.Dirty = true;
            }

            SyncModifiers(player);

            state.PersistenceAccumulator += dt;
            if (state.Dirty && state.PersistenceAccumulator >= PeriodicSaveIntervalSeconds)
            {
                SaveToCustomData(player);
            }
        }

        public static void LoadFromCustomData(Player player)
        {
            if (player == null) return;
            var state = _states.GetOrCreateValue(player);
            state.LoadedFromCustomData = true;
            state.Vigor = 1.0f;

            if (player.m_customData != null &&
                player.m_customData.TryGetValue(CustomDataKey, out string raw) &&
                !string.IsNullOrWhiteSpace(raw) &&
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                state.Vigor = Mathf.Clamp01(parsed);
            }

            state.Dirty = false;
            state.PersistenceAccumulator = 0f;
        }

        public static void SaveToCustomData(Player player)
        {
            if (player?.m_customData == null) return;
            var state = GetOrLoadState(player);
            player.m_customData[CustomDataKey] = state.Vigor.ToString("F4", CultureInfo.InvariantCulture);
            state.Dirty = false;
            state.PersistenceAccumulator = 0f;
        }

        public static void OnSleepWakeUp(Player player)
        {
            if (player == null) return;
            ClearBedState(player);
            SetVigor(player, 1.0f, forceSync: true);
        }

        public static void OnDeath(Player player)
        {
            if (player == null) return;
            ClearBedState(player);
            if (!IsActive) return;

            float tax = ModConfig.DeathVigorTax != null ? ModConfig.DeathVigorTax.Value : ModConfig.DefaultDeathVigorTax;
            float current = GetVigor(player);
            SetVigor(player, Mathf.Clamp01(current - tax), forceSync: true);
        }

        private static PlayerVigorState GetOrLoadState(Player player)
        {
            var state = _states.GetOrCreateValue(player);
            if (!state.LoadedFromCustomData)
            {
                LoadFromCustomData(player);
            }
            return state;
        }
    }
}
