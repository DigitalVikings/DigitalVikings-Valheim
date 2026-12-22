#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;
using VikingLib.Combat.Telemetry;
using VikingLib.Equipment;

namespace VikingLib.Combat.Defense.Layers
{
    public sealed class DefenseStack
    {
        public IReadOnlyList<IDefenseLayer> Layers { get; }

        public DefenseStack(IReadOnlyList<IDefenseLayer> layers)
        {
            Layers = layers;
        }
    }

    public sealed class DefenseStackBuilder
    {
        private readonly List<IDefenseLayer> _layers = new(4);

        public void AddLayer(IDefenseLayer layer)
        {
            if (layer == null) return;
            _layers.Add(layer);
        }

        public IDefenseLayer? GetLayer(string layerId)
        {
            for (int i = 0; i < _layers.Count; i++)
            {
                if (string.Equals(_layers[i].LayerId, layerId, StringComparison.OrdinalIgnoreCase))
                {
                    return _layers[i];
                }
            }
            return null;
        }

        public DefenseStack Build()
        {
            _layers.Sort((a, b) => a.Priority.CompareTo(b.Priority));
            return new DefenseStack(_layers);
        }
    }

    /// <summary>
    /// Optional per-item or per-family defense profile overrides registered by downstream mods
    /// (for example Tower Shield Push absorption or material-specific elemental durability wear).
    /// </summary>
    public sealed class ItemDefenseProfile
    {
        public ChannelScaleTransform? SplitScaleOverride { get; set; }
        public ChannelScaleTransform? ResistanceScaleOverride { get; set; }
        public float? WearAtFullBlockOverride { get; set; }
        public bool? CanParryOverride { get; set; }
    }

    /// <summary>
    /// Central registry for layer contributors, item defense profiles, kinetic impact overrides,
    /// and parry eligibility overrides.
    /// </summary>
    public static class DefenseStackRegistry
    {
        public delegate void LayerContributorDelegate(IDestructible target, DamageContext ctx, HitOrigin origin, DefenseStackBuilder builder);

        private sealed class ContributorEntry
        {
            public string OwnerId;
            public LayerContributorDelegate Callback;

            public ContributorEntry(string ownerId, LayerContributorDelegate callback)
            {
                OwnerId = ownerId;
                Callback = callback;
            }
        }

        private static readonly List<ContributorEntry> _contributors = new();
        private static readonly Dictionary<string, Func<ItemDrop.ItemData, ItemDefenseProfile>> _itemProfiles = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Optional provider for downstream mods (such as VikingFoes) to supply tabulated
        /// kinetic impact force for enemy attacks. Return null to fall back to HitData.m_pushForce.
        /// </summary>
        public static Func<Character?, HitData, float?>? KineticImpactProvider { get; set; }

        /// <summary>
        /// Optional provider for downstream mods (such as VikingWeapons) to override parry eligibility
        /// (for example allowing a specific Tower Shield to parry). Return null to use VikingLib defaults.
        /// </summary>
        public static Func<Humanoid, ItemDrop.ItemData, bool?>? CanParryProvider { get; set; }

        public static void RegisterLayerContributor(string ownerId, LayerContributorDelegate contributor)
        {
            if (string.IsNullOrWhiteSpace(ownerId) || contributor == null) return;
            _contributors.Add(new ContributorEntry(ownerId, contributor));
        }

        public static void UnregisterOwner(string ownerId)
        {
            if (string.IsNullOrWhiteSpace(ownerId)) return;
            _contributors.RemoveAll(c => string.Equals(c.OwnerId, ownerId, StringComparison.OrdinalIgnoreCase));
        }

        public static void RegisterItemDefenseProfile(string prefabOrFamilyId, Func<ItemDrop.ItemData, ItemDefenseProfile> provider)
        {
            if (string.IsNullOrWhiteSpace(prefabOrFamilyId) || provider == null) return;
            _itemProfiles[prefabOrFamilyId.Trim()] = provider;
        }

        public static ItemDefenseProfile? ResolveItemProfile(ItemDrop.ItemData? item)
        {
            if (item == null) return null;

            string prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : string.Empty;
            if (!string.IsNullOrEmpty(prefabName) && _itemProfiles.TryGetValue(prefabName, out var byPrefab))
            {
                return byPrefab(item);
            }

            var family = EquipmentRegistry.Resolve(item);
            if (family != null && _itemProfiles.TryGetValue(family.Id, out var byFamily))
            {
                return byFamily(item);
            }

            return null;
        }

        public static float ResolveKineticImpact(Character? attacker, HitData? hit)
        {
            if (hit == null) return 0f;
            if (KineticImpactProvider != null)
            {
                try
                {
                    float? custom = KineticImpactProvider(attacker, hit);
                    if (custom.HasValue) return Mathf.Max(0f, custom.Value);
                }
                catch { }
            }
            return Mathf.Max(0f, hit.m_pushForce);
        }

        public static bool CanBlockerParry(Humanoid humanoid, ItemDrop.ItemData? blocker)
        {
            if (humanoid == null || blocker?.m_shared == null) return false;

            if (CanParryProvider != null)
            {
                try
                {
                    bool? custom = CanParryProvider(humanoid, blocker);
                    if (custom.HasValue) return custom.Value;
                }
                catch { }
            }

            var profile = ResolveItemProfile(blocker);
            if (profile?.CanParryOverride.HasValue == true)
            {
                return profile.CanParryOverride.Value;
            }

            // Vanilla-faithful default: parry eligibility is determined purely by m_timedBlockBonus > 1.0.
            // Downstream mods (e.g. VikingWeapons) override family rules via CanParryProvider.
            return blocker.m_shared.m_timedBlockBonus > 1.0f;
        }

        public static DefenseStack BuildStack(IDestructible target, DamageContext ctx, in HitOrigin origin)
        {
            var builder = new DefenseStackBuilder();
            for (int i = 0; i < _contributors.Count; i++)
            {
                try
                {
                    _contributors[i].Callback(target, ctx, origin, builder);
                }
                catch (Exception ex)
                {
                    VikingLibPlugin.Log?.LogError($"[DefenseStack] Layer contributor '{_contributors[i].OwnerId}' threw: {ex}");
                }
            }
            return builder.Build();
        }
    }

    /// <summary>
    /// 100%-agnostic DefenseStack traversal engine.
    /// Zero concrete layer type checks: sequentially splits, resists, commits pools,
    /// and then fires strictly layer-local reactions (unless Origin.IsReaction is true).
    /// </summary>
    public static class DefenseStackResolver
    {
        public static HitVector Resolve(
            DefenseStack stack,
            in HitVector initial,
            in HitOrigin origin,
            DamageTrace? trace = null)
        {
            int count = stack.Layers.Count;
            if (count == 0) return initial;

            var transactions = new List<LayerTransaction>(count);
            HitVector current = initial;
            if (trace != null)
            {
                trace.DefenseStackInputVector = initial;
                trace.DefenseStackInput = initial.ToVectorString();
            }

            for (int i = 0; i < count; i++)
            {
                IDefenseLayer layer = stack.Layers[i];
                HitVector kept = TransformPipeline.EvaluateSplit(in current, layer.SplitTransforms, layer.LayerId);
                HitVector passed = current - kept;
                HitVector applied = TransformPipeline.EvaluateResistance(in kept, layer.ResistanceTransforms, layer.LayerId);
                bool brokePool = layer.CommitPool(in applied, in origin);

                var tx = new LayerTransaction(
                    layer.LayerId,
                    layer.DisplayName,
                    in current,
                    in kept,
                    in passed,
                    in applied,
                    brokePool,
                    in origin);
                transactions.Add(tx);

                trace?.RecordLayer(new LayerTraceRecord
                {
                    LayerId = layer.LayerId,
                    DisplayName = layer.DisplayName,
                    PoolUnit = layer.PoolUnit,
                    TraceSummary = layer.TraceSummary,
                    IsTerminal = i == count - 1,
                    Mitigated = kept - applied,
                    Absorbed = applied,
                    Penetrated = passed,
                    BrokePool = brokePool
                });

                current = passed;
            }

            if (!origin.IsReaction)
            {
                for (int i = 0; i < transactions.Count; i++)
                {
                    var tx = transactions[i];
                    var reactions = stack.Layers[i].Reactions;
                    for (int r = 0; r < reactions.Count; r++)
                    {
                        try
                        {
                            reactions[r](in tx);
                        }
                        catch (Exception ex)
                        {
                            VikingLibPlugin.Log?.LogError($"[DefenseStack] Reaction on layer '{tx.LayerId}' threw: {ex}");
                        }
                    }
                }
            }

            return current;
        }
    }
}
