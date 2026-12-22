#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Configuration;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// 1. Diagonal per-channel multiplier transform: y_c = w_c * x_c.
    /// Used for masking (0), percentage absorption, resistances (&lt;1), immunities (0), and weaknesses (&gt;1).
    /// </summary>
    public sealed class ChannelScaleTransform : IHitVectorTransform
    {
        public string Name { get; }
        private readonly float[] _weights = new float[HitChannelExtensions.ChannelCount];

        public ChannelScaleTransform(string name, float defaultWeight = 1f)
        {
            Name = name;
            for (int i = 0; i < _weights.Length; i++) _weights[i] = defaultWeight;
        }

        public float GetWeight(HitChannel channel) => _weights[(int)channel];

        public ChannelScaleTransform SetWeight(HitChannel channel, float weight)
        {
            _weights[(int)channel] = weight;
            return this;
        }

        public ChannelScaleTransform SetMask(HitChannelMask mask, float weight)
        {
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                if (mask.Contains((HitChannel)i)) _weights[i] = weight;
            }
            return this;
        }

        public ChannelScaleTransform MultiplyMask(HitChannelMask mask, float factor)
        {
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                if (mask.Contains((HitChannel)i)) _weights[i] *= factor;
            }
            return this;
        }

        public static ChannelScaleTransform Identity(string name = "Identity") => new(name, 1f);

        public static ChannelScaleTransform ZeroChannels(HitChannelMask mask, string name = "ZeroMask") =>
            new ChannelScaleTransform(name, 1f).SetMask(mask, 0f);

        public static ChannelScaleTransform ScaleGroup(HitChannelMask mask, float factor, string name = "ScaleGroup") =>
            new ChannelScaleTransform(name, 1f).SetMask(mask, factor);

        public static ChannelScaleTransform FromDamageModifiers(HitData.DamageModifiers mods, string name = "DamageModifiers")
        {
            var t = new ChannelScaleTransform(name, 1f);
            t.SetWeight(HitChannel.Blunt, EntityDefenseRegistry.ToFloatMultiplier(mods.m_blunt));
            t.SetWeight(HitChannel.Slash, EntityDefenseRegistry.ToFloatMultiplier(mods.m_slash));
            t.SetWeight(HitChannel.Pierce, EntityDefenseRegistry.ToFloatMultiplier(mods.m_pierce));
            t.SetWeight(HitChannel.Chop, EntityDefenseRegistry.ToFloatMultiplier(mods.m_chop));
            t.SetWeight(HitChannel.Pickaxe, EntityDefenseRegistry.ToFloatMultiplier(mods.m_pickaxe));
            t.SetWeight(HitChannel.Fire, EntityDefenseRegistry.ToFloatMultiplier(mods.m_fire));
            t.SetWeight(HitChannel.Frost, EntityDefenseRegistry.ToFloatMultiplier(mods.m_frost));
            t.SetWeight(HitChannel.Lightning, EntityDefenseRegistry.ToFloatMultiplier(mods.m_lightning));
            t.SetWeight(HitChannel.Poison, EntityDefenseRegistry.ToFloatMultiplier(mods.m_poison));
            t.SetWeight(HitChannel.Spirit, EntityDefenseRegistry.ToFloatMultiplier(mods.m_spirit));
            return t;
        }

        public ChannelScaleTransform Compose(ChannelScaleTransform other, string? name = null)
        {
            var result = new ChannelScaleTransform(name ?? $"{Name}*{other.Name}", 1f);
            for (int i = 0; i < _weights.Length; i++)
            {
                result._weights[i] = _weights[i] * other._weights[i];
            }
            return result;
        }

        public HitVector Apply(in HitVector input)
        {
            HitVector output = default;
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                output[ch] = input[ch] * _weights[i];
            }
            return output;
        }

        public string Describe() => Name;
    }

    public enum ChannelFlatMode : byte
    {
        Cap = 0,
        Subtract = 1
    }

    /// <summary>
    /// 2. Per-channel flat cap (min(x_c, m)) or flat subtract (max(0, x_c - f)) on a channel mask.
    /// </summary>
    public sealed class ChannelFlatTransform : IHitVectorTransform
    {
        public string Name { get; }
        public ChannelFlatMode Mode { get; }
        public HitChannelMask Mask { get; }
        public float Amount { get; }

        public ChannelFlatTransform(string name, ChannelFlatMode mode, HitChannelMask mask, float amount)
        {
            Name = name;
            Mode = mode;
            Mask = mask;
            Amount = Mathf.Max(0f, amount);
        }

        public HitVector Apply(in HitVector input)
        {
            HitVector output = input;
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (!Mask.Contains(ch)) continue;
                float x = input[ch];
                output[ch] = Mode == ChannelFlatMode.Cap
                    ? Mathf.Min(x, Amount)
                    : Mathf.Max(0f, x - Amount);
            }
            return output;
        }

        public string Describe() =>
            Mode == ChannelFlatMode.Cap ? $"{Name} (cap {Amount:F1})" : $"{Name} (-{Amount:F1})";
    }

    /// <summary>
    /// 3. Shared group budget with proportional spillover:
    /// scales all channels in Group by min(1, Budget / sum_{c in Group} x_c).
    /// </summary>
    public sealed class GroupBudgetCapTransform : IHitVectorTransform
    {
        public string Name { get; }
        public HitChannelMask Group { get; }
        public float Budget { get; }

        public GroupBudgetCapTransform(string name, HitChannelMask group, float budget)
        {
            Name = name;
            Group = group;
            Budget = Mathf.Max(0f, budget);
        }

        public HitVector Apply(in HitVector input)
        {
            HitVector output = input;
            float sum = input.SumMask(Group);
            if (sum <= 1e-6f || sum <= Budget)
            {
                return output;
            }

            float scale = Budget / sum;
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (Group.Contains(ch))
                {
                    output[ch] = input[ch] * scale;
                }
            }
            return output;
        }

        public string Describe() => $"{Name} (budget {Budget:F1})";
    }

    /// <summary>
    /// 4. Armor / piecewise block curve transform outputting the KEPT (absorbed) vector.
    /// Supports both per-channel LinearEHP / VanillaPiecewise (for ArmorLayer) and
    /// group-total VanillaPiecewise (for vanilla BlockingToolLayer parity).
    /// </summary>
    public sealed class ArmorCurveTransform : IHitVectorTransform
    {
        public string Name { get; }
        public HitChannelMask Group { get; }
        public ArmorMitigationModel Model { get; }
        public float ScaleConstant { get; }
        public bool EvaluateGroupTotal { get; }

        private readonly float[] _armor = new float[HitChannelExtensions.ChannelCount];
        private readonly float[] _bonusEfficiency = new float[HitChannelExtensions.ChannelCount];
        private readonly float _penetrationFlat;
        private readonly float _penetrationPercent;

        public ArmorCurveTransform(
            string name,
            HitChannelMask group,
            ArmorMitigationModel model,
            float scaleConstant,
            float uniformArmor = 0f,
            float penetrationFlat = 0f,
            float penetrationPercent = 0f,
            bool evaluateGroupTotal = false)
        {
            Name = name;
            Group = group;
            Model = model;
            ScaleConstant = Mathf.Max(1f, scaleConstant);
            _penetrationFlat = Mathf.Max(0f, penetrationFlat);
            _penetrationPercent = Mathf.Clamp01(penetrationPercent);
            EvaluateGroupTotal = evaluateGroupTotal;

            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                if (group.Contains((HitChannel)i))
                {
                    _armor[i] = Mathf.Max(0f, uniformArmor);
                }
            }
        }

        public ArmorCurveTransform SetChannelArmor(HitChannel channel, float armor, float bonusEfficiency = 0f)
        {
            int idx = (int)channel;
            _armor[idx] = Mathf.Max(0f, armor);
            _bonusEfficiency[idx] = bonusEfficiency;
            return this;
        }

        public HitVector Apply(in HitVector input)
        {
            HitVector output = input;

            if (EvaluateGroupTotal)
            {
                float sum = input.SumMask(Group);
                if (sum <= 1e-6f) return output;

                // Use first active channel in mask for group rating (e.g. shield block power)
                float rating = 0f;
                for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
                {
                    if (Group.Contains((HitChannel)i) && _armor[i] > 0f)
                    {
                        rating = _armor[i];
                        break;
                    }
                }

                float keptTotal = ComputeKept(sum, rating, 0f);
                float ratio = Mathf.Clamp01(keptTotal / sum);
                for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
                {
                    var ch = (HitChannel)i;
                    if (Group.Contains(ch))
                    {
                        output[ch] = input[ch] * ratio;
                    }
                }
                return output;
            }

            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (!Group.Contains(ch)) continue;

                float x = input[ch];
                if (x <= 1e-6f) continue;

                float a = _armor[i];
                if (a <= 0f)
                {
                    output[ch] = 0f;
                    continue;
                }

                output[ch] = ComputeKept(x, a, _bonusEfficiency[i]);
            }

            return output;
        }

        private float ComputeKept(float incoming, float rawArmor, float bonusEff)
        {
            float effectiveArmor = Mathf.Max(0f, rawArmor * (1f - _penetrationPercent) - _penetrationFlat);
            if (effectiveArmor <= 0.001f) return 0f;

            float passed;
            if (Model == ArmorMitigationModel.LinearEHP)
            {
                float totalEff = (effectiveArmor / ScaleConstant) + bonusEff;
                float denom = Mathf.Max(0.01f, 1f + totalEff);
                passed = incoming / denom;
            }
            else
            {
                float scaledArmor = effectiveArmor * Mathf.Max(0f, 1f + bonusEff);
                if (scaledArmor <= 0.001f)
                {
                    passed = incoming;
                }
                else if (incoming < 2f * scaledArmor)
                {
                    passed = (incoming * incoming) / (4f * scaledArmor);
                }
                else
                {
                    passed = incoming - scaledArmor;
                }
            }

            passed = Mathf.Clamp(passed, 0f, incoming);
            return incoming - passed;
        }

        public string Describe() =>
            Model == ArmorMitigationModel.LinearEHP
                ? $"{Name} (LinearEHP K={ScaleConstant:F0})"
                : $"{Name} (VanillaPiecewise)";
    }

    /// <summary>
    /// 5. Wraps an inner split transform so a secondary channel (e.g. Stagger) follows
    /// the fraction of a reference damage group kept by the inner transform, without
    /// counting the secondary channel inside the inner transform's budget/armor math.
    /// </summary>
    public sealed class ProportionalFollowSplitTransform : IHitVectorTransform
    {
        public string Name { get; }
        public IHitVectorTransform Inner { get; }
        public HitChannelMask ReferenceGroup { get; }
        public HitChannel FollowChannel { get; }

        public ProportionalFollowSplitTransform(
            IHitVectorTransform inner,
            HitChannelMask referenceGroup,
            HitChannel followChannel,
            string? name = null)
        {
            Inner = inner;
            ReferenceGroup = referenceGroup;
            FollowChannel = followChannel;
            Name = name ?? $"{inner.Name}+Follow({followChannel})";
        }

        public HitVector Apply(in HitVector input)
        {
            float inRef = input.SumMask(ReferenceGroup);
            HitVector output = Inner.Apply(in input);
            if (inRef > 1e-6f && input[FollowChannel] > 1e-6f)
            {
                float ratio = Mathf.Clamp01(output.SumMask(ReferenceGroup) / inRef);
                output[FollowChannel] = input[FollowChannel] * ratio;
            }
            return output;
        }

        public string Describe() => $"{Inner.Describe()} + Follow({FollowChannel})";
    }

    /// <summary>
    /// 6. Resistance transform that scales channels in a mask so their sum equals
    /// min(sum, targetTotal), expressing flat durability wear cleanly inside a layer's
    /// Taken vector while preserving Absorbed + Taken + Passed == Incoming.
    /// </summary>
    public sealed class TargetTotalWearTransform : IHitVectorTransform
    {
        public string Name { get; }
        public HitChannelMask Mask { get; }
        public float TargetTotal { get; }

        public TargetTotalWearTransform(string name, HitChannelMask mask, float targetTotal)
        {
            Name = name;
            Mask = mask;
            TargetTotal = Mathf.Max(0f, targetTotal);
        }

        public HitVector Apply(in HitVector input)
        {
            HitVector output = default;
            float sum = input.SumMask(Mask);
            if (sum <= 1e-6f || TargetTotal <= 1e-6f)
            {
                return output;
            }

            float scale = Mathf.Min(1f, TargetTotal / sum);
            for (int i = 0; i < HitChannelExtensions.ChannelCount; i++)
            {
                var ch = (HitChannel)i;
                if (Mask.Contains(ch))
                {
                    output[ch] = input[ch] * scale;
                }
            }
            return output;
        }

        public string Describe() => $"{Name} (target {TargetTotal:F2})";
    }

    /// <summary>
    /// Evaluates composed Split and Resistance transform pipelines with loud crash-guard clamps.
    /// Clamps never hide bugs silently: any violation beyond <see cref="ClampEpsilon"/> logs a warning.
    /// </summary>
    public static class TransformPipeline
    {
        public const float ClampEpsilon = 1e-4f;

        public static HitVector EvaluateSplit(
            in HitVector incoming,
            IList<IHitVectorTransform> transforms,
            string layerId)
        {
            HitVector current = incoming;
            for (int i = 0; i < transforms.Count; i++)
            {
                current = transforms[i].Apply(in current);
            }

            for (int c = 0; c < HitChannelExtensions.ChannelCount; c++)
            {
                var ch = (HitChannel)c;
                float raw = current[ch];
                float upper = Mathf.Max(0f, incoming[ch]);
                if (raw < -ClampEpsilon || raw > upper + ClampEpsilon)
                {
                    string lastName = transforms.Count > 0 ? transforms[transforms.Count - 1].Name : "Identity";
                    VikingLibPlugin.Log?.LogWarning(
                        $"[DefenseStack] Split clamp fired on layer '{layerId}' (transform '{lastName}') channel {ch}: raw={raw:F4} outside [0, {upper:F4}]");
                }
                current[ch] = Mathf.Clamp(raw, 0f, upper);
            }

            return current;
        }

        public static HitVector EvaluateResistance(
            in HitVector kept,
            IList<IHitVectorTransform> transforms,
            string layerId)
        {
            HitVector current = kept;
            for (int i = 0; i < transforms.Count; i++)
            {
                current = transforms[i].Apply(in current);
            }

            for (int c = 0; c < HitChannelExtensions.ChannelCount; c++)
            {
                var ch = (HitChannel)c;
                float raw = current[ch];
                if (raw < -ClampEpsilon)
                {
                    string lastName = transforms.Count > 0 ? transforms[transforms.Count - 1].Name : "Identity";
                    VikingLibPlugin.Log?.LogWarning(
                        $"[DefenseStack] Resistance clamp fired on layer '{layerId}' (transform '{lastName}') channel {ch}: raw={raw:F4} < 0");
                }
                current[ch] = Mathf.Max(0f, raw);
            }

            return current;
        }
    }
}
