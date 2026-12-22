using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.StatusEffects;
using VikingClimate.Configuration;
using VikingClimate.Core;

namespace VikingClimate.Features.Temperature
{
    /// <summary>
    /// Coordinates environmental feels-like assessment, directional conduction,
    /// warm-blooded metabolic recovery, and physiological status tier transitions.
    /// </summary>
    public static class TemperatureSystem
    {
        private static bool _initialized = false;
        private static string? _currentActiveStatusId = null;
        private static float _damageTickTimer = 0f;
        private const float DamageTickInterval = 1.0f; // 1 second between damage ticks

        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;

            VikingWardsBridge.Init();
            SurvivalManager.OnSurvivalTick += HandleSurvivalTick;
            ThermalStatusEffects.Init();
        }

        private static void HandleSurvivalTick(Player player, SurvivalState state, float dt)
        {
            if (!ModConfig.ModEnabled.Value || player == null || player != Player.m_localPlayer) return;

            // 1. Calculate Ambient Feels-Like Temperature and breakdown
            float targetAmbient = AmbientTemperatureCalculator.Calculate(player, dt, out var breakdown);
            bool thorWeatherProtected = !breakdown.IsSubterranean && VikingWardsBridge.IsPlayerProtectedByThorAegis(player);
            state.AmbientTemperature = targetAmbient;
            state.Breakdown = breakdown;
            state.WindChill = breakdown.WindChillDelta;
            state.FireWarmth = breakdown.FireWarmthDelta;
            state.IsInShelter = breakdown.IsSheltered;
            state.IsNearFire = breakdown.FireWarmthDelta > 0.01f;
            state.IsThorAegisProtected = thorWeatherProtected;

            // 2. Active Sleeping in Bed: Equate body temperature directly to bed ambient
            if (player.IsSleeping())
            {
                state.AmbientTemperature = targetAmbient;
                state.BodyWarmth = targetAmbient;
                state.TemperatureVelocity = 0.0f;
                state.ConductionRate = 0.0f;
                state.IsResting = true;
                state.IsReverting = false;
                UpdateThermalStatusTier(player, targetAmbient, dt, preventFreezing: thorWeatherProtected);
                return;
            }

            // 3. Calculate Gear Cold Insulation Rating
            float gearInsulation = GearInsulationRegistry.CalculatePlayerInsulation(player, out bool hasFrostMead);
            state.InsulationRating = gearInsulation;

            // 4. Principled Non-Linear Differential Conduction: dT/dt = Rate * sgn(T_amb - T) * |T_amb - T|^POW
            float ambientFeelsLike = state.AmbientTemperature;
            float currentWarmth = state.BodyWarmth;
            bool isWet = player.GetSEMan() != null && player.GetSEMan().HaveStatusEffect(SEMan.s_statusEffectWet);
            bool isSwimming = player.IsSwimming();

            float comfortMin = ModConfig.ComfortMinTemp.Value; // default 18°C
            float comfortMax = ModConfig.ComfortMaxTemp.Value; // default 26°C
            float comfortMid = (comfortMin + comfortMax) * 0.5f; // 22°C

            // A. Base Conduction Rate
            float baseRate = ModConfig.BaseCoolingRate.Value;

            // B. Wetness Multiplier (Thor Tier 3 Stormcaller's Aegis prevents weather wet accumulation & wet cooling unless in water)
            float wetMult = 1.0f;
            if (isSwimming)
            {
                wetMult = ModConfig.SwimCoolingMultiplier.Value;
            }
            else if (isWet)
            {
                if (thorWeatherProtected && !player.InWater())
                {
                    player.GetSEMan()?.RemoveStatusEffect(SEMan.s_statusEffectWet, quiet: true);
                    wetMult = 1.0f;
                }
                else
                {
                    wetMult = ModConfig.WetCoolingMultiplier.Value;
                }
            }

            // C. Wind Speed & Shelter Multiplier (suppressed by shelter, subterranean cover, or Thor Tier 3 Stormcaller's Aegis)
            float windMult = 1.0f;
            if (!state.IsInShelter && !state.Breakdown.IsSubterranean && !thorWeatherProtected && EnvMan.instance != null)
            {
                windMult = 1.0f + (1.2f * EnvMan.instance.GetWindIntensity());
            }

            // D. Gear Cold Insulation Multiplier (ONLY active when cooling down)
            float insulationMult = 1.0f;
            if (ambientFeelsLike < currentWarmth)
            {
                float effectiveInsulation = gearInsulation;
                if (hasFrostMead) effectiveInsulation = Mathf.Min(0.95f, effectiveInsulation + 0.80f);
                insulationMult = Mathf.Max(0.05f, 1.0f - effectiveInsulation);
            }

            // E. Non-Linear Temperature Delta & Conduction Direction
            float deltaT = ambientFeelsLike - currentWarmth;

            // F. Metabolic Stabilization Multiplier (Fast reversion ONLY when resting; never in the wild)
            bool isResting = (player.GetSEMan() != null && player.GetSEMan().HaveStatusEffect("Resting".GetStableHashCode())) || player.IsSleeping();
            bool movingTowardsComfort;
            if (currentWarmth < comfortMin)
            {
                movingTowardsComfort = deltaT > 0f;
            }
            else if (currentWarmth > comfortMax)
            {
                movingTowardsComfort = deltaT < 0f;
            }
            else
            {
                movingTowardsComfort = (ambientFeelsLike >= comfortMin && ambientFeelsLike <= comfortMax)
                    || Mathf.Abs((currentWarmth + deltaT) - comfortMid) < Mathf.Abs(currentWarmth - comfortMid);
            }

            bool isReverting = isResting && movingTowardsComfort;
            float metabolicMult = isReverting ? ModConfig.ReversionSpeedMultiplier.Value : 1.0f;

            // G. Unit-Interval Clamped Conduction Rate
            float rawRate = baseRate * wetMult * windMult * insulationMult * metabolicMult;
            float rate = Mathf.Clamp01(rawRate);

            // H. Non-Linear Differential Step Integration
            float absDelta = Mathf.Abs(deltaT);
            float velocity = 0.0f;

            if (absDelta < 0.05f)
            {
                // Snap to equilibrium to prevent micro-oscillations near target
                currentWarmth = ambientFeelsLike;
                velocity = 0.0f;
            }
            else
            {
                float alpha = ModConfig.ThermalGradientElasticity.Value;
                float gradient = Mathf.Approximately(alpha, 1.0f) ? absDelta : Mathf.Pow(absDelta, alpha);
                velocity = rate * gradient * Mathf.Sign(deltaT);
                float step = velocity * dt;

                // Guard against mathematical overshoot
                if (deltaT > 0f)
                {
                    currentWarmth = Mathf.Min(ambientFeelsLike, currentWarmth + step);
                }
                else
                {
                    currentWarmth = Mathf.Max(ambientFeelsLike, currentWarmth + step);
                }
            }

            state.BodyWarmth = currentWarmth;
            state.ConductionRate = rate;
            state.TemperatureVelocity = velocity;
            state.IsResting = isResting;
            state.IsReverting = isReverting;
            state.WetMultiplier = wetMult;
            state.WindMultiplier = windMult;
            state.InsulationMultiplier = insulationMult;
            state.HasFrostMead = hasFrostMead;

            // 5. Evaluate and Apply Physiological Status Tiers with Hysteresis
            UpdateThermalStatusTier(player, currentWarmth, dt, preventFreezing: thorWeatherProtected);
        }

        public static string? EvaluateThermalStatusTier(float warmth)
        {
            float minComfort = ModConfig.ComfortMinTemp.Value;
            float maxComfort = ModConfig.ComfortMaxTemp.Value;

            if (warmth < minComfort)
            {
                if (warmth < -12.0f) return ThermalStatusEffects.HypothermiaId;
                if (warmth < 0.0f) return ThermalStatusEffects.NumbingFrostId;
                if (warmth < 8.0f) return ThermalStatusEffects.BitterColdId;
                return ThermalStatusEffects.ChillyId;
            }

            if (warmth > maxComfort)
            {
                if (warmth > 55.0f) return ThermalStatusEffects.CatastrophicScorchingId;
                if (warmth > 45.0f) return ThermalStatusEffects.SevereHyperthermiaId;
                if (warmth > 35.0f) return ThermalStatusEffects.HeatExhaustionId;
                return ThermalStatusEffects.WarmId;
            }

            return null; // Comfort zone
        }

        private static void UpdateThermalStatusTier(Player player, float warmth, float dt, bool preventFreezing = false)
        {
            string? targetStatusId = EvaluateThermalStatusTier(warmth);
            if (preventFreezing &&
                (targetStatusId == ThermalStatusEffects.HypothermiaId || targetStatusId == ThermalStatusEffects.NumbingFrostId))
            {
                targetStatusId = ThermalStatusEffects.BitterColdId;
            }

            // Apply periodic ticking extreme damage if in catastrophic tiers (every 1 second)
            // Uses direct neutral damage to prevent triggering vanilla SE_Frost/SE_Burning debuffs on top of our custom status effects
            if (targetStatusId == ThermalStatusEffects.HypothermiaId)
            {
                if (ModConfig.HypothermiaDamageRate.Value > 0f && player.GetHealth() > 1.0f)
                {
                    _damageTickTimer += dt;
                    if (_damageTickTimer >= DamageTickInterval)
                    {
                        _damageTickTimer = 0f;
                        float damageAmount = ModConfig.HypothermiaDamageRate.Value * DamageTickInterval;
                        HitData hit = new HitData
                        {
                            m_damage = { m_damage = damageAmount },
                            m_point = player.transform.position,
                            m_dir = Vector3.down,
                            m_hitType = HitData.HitType.PlayerHit
                        };
                        player.ApplyDamage(hit, showDamageText: true, triggerEffects: false, HitData.DamageModifier.Normal);
                    }
                }
            }
            else if (targetStatusId == ThermalStatusEffects.CatastrophicScorchingId)
            {
                if (ModConfig.HyperthermiaDamageRate.Value > 0f && player.GetHealth() > 1.0f)
                {
                    _damageTickTimer += dt;
                    if (_damageTickTimer >= DamageTickInterval)
                    {
                        _damageTickTimer = 0f;
                        float damageAmount = ModConfig.HyperthermiaDamageRate.Value * DamageTickInterval;
                        HitData hit = new HitData
                        {
                            m_damage = { m_damage = damageAmount },
                            m_point = player.transform.position,
                            m_dir = Vector3.down,
                            m_hitType = HitData.HitType.PlayerHit
                        };
                        player.ApplyDamage(hit, showDamageText: true, triggerEffects: false, HitData.DamageModifier.Normal);
                    }
                }
            }
            else
            {
                _damageTickTimer = 0f;
            }

            // Transition status effect if tier changed
            if (_currentActiveStatusId != targetStatusId)
            {
                // Remove previous thermal effect
                if (!string.IsNullOrEmpty(_currentActiveStatusId))
                {
                    StatusEffectRegistry.Remove(player, _currentActiveStatusId);
                }

                // Apply new thermal effect
                if (!string.IsNullOrEmpty(targetStatusId))
                {
                    StatusEffectRegistry.Apply(player, targetStatusId);
                }

                _currentActiveStatusId = targetStatusId;
            }

            SurvivalManager.CurrentState.ActiveThermalTierId = _currentActiveStatusId;
        }

        public static void ResetStatusOnDeath(Player player)
        {
            _damageTickTimer = 0f;
            if (!string.IsNullOrEmpty(_currentActiveStatusId))
            {
                StatusEffectRegistry.Remove(player, _currentActiveStatusId);
                _currentActiveStatusId = null;
            }
            SurvivalManager.CurrentState.ActiveThermalTierId = null;
        }

        public static void OnPlayerRespawnReset(Player player, float targetWarmth)
        {
            ResetStatusOnDeath(player);

            var state = SurvivalManager.CurrentState;
            state.BodyWarmth = targetWarmth;
            state.AmbientTemperature = targetWarmth;
            state.SaveToPlayer(player);

            VikingClimatePlugin.Log.LogInfo($"[TemperatureSystem] Reset player '{player.GetPlayerName()}' temperature to {targetWarmth:F1}°C upon respawn.");
        }

        public static Color GetTemperatureColor(float warmth)
        {
            float minComfort = ModConfig.ComfortMinTemp.Value;
            float maxComfort = ModConfig.ComfortMaxTemp.Value;

            if (warmth < minComfort)
            {
                if (warmth < -12.0f) return new Color(0.25f, 0.32f, 0.71f); // Hypothermia: Deep Indigo
                if (warmth < 0.0f) return new Color(0.26f, 0.65f, 0.96f);   // Numbing Frost: Ice Blue
                if (warmth < 8.0f) return new Color(0.30f, 0.82f, 0.88f);   // Bitter Cold: Cyan
                return new Color(0.50f, 0.87f, 0.92f);                      // Chilly: Soft Sky Cyan
            }

            if (warmth > maxComfort)
            {
                if (warmth > 55.0f) return new Color(0.94f, 0.33f, 0.31f);  // Catastrophic Scorching: Crimson
                if (warmth > 45.0f) return new Color(1.00f, 0.44f, 0.26f);  // Severe Hyperthermia: Deep Orange-Red
                if (warmth > 35.0f) return new Color(1.00f, 0.65f, 0.15f);  // Heat Exhaustion: Vivid Orange
                return new Color(1.00f, 0.93f, 0.35f);                      // Warm: Warm Amber-Yellow
            }

            return new Color(0.51f, 0.78f, 0.52f);                          // Comfort: Pleasant Green
        }

        public static string GetTemperatureColorHex(float warmth)
        {
            float minComfort = ModConfig.ComfortMinTemp.Value;
            float maxComfort = ModConfig.ComfortMaxTemp.Value;

            if (warmth < minComfort)
            {
                if (warmth < -12.0f) return "#3F51B5"; // Hypothermia
                if (warmth < 0.0f) return "#42A5F5";   // Numbing Frost
                if (warmth < 8.0f) return "#4DD0E1";   // Bitter Cold
                return "#80DEEA";                      // Chilly
            }

            if (warmth > maxComfort)
            {
                if (warmth > 55.0f) return "#EF5350";  // Catastrophic Scorching
                if (warmth > 45.0f) return "#FF7043";  // Severe Hyperthermia
                if (warmth > 35.0f) return "#FFA726";  // Heat Exhaustion
                return "#FFEE58";                      // Warm
            }

            return "#81C784";                          // Comfort
        }
    }
}
