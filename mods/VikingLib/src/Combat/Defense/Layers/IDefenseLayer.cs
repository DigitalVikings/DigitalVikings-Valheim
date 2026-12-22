#nullable enable
using System.Collections.Generic;

namespace VikingLib.Combat.Defense.Layers
{
    /// <summary>
    /// Strictly layer-local transaction record passed to <see cref="LayerReactionHandler"/>.
    /// Reactions never inspect upstream or downstream layers.
    /// </summary>
    public readonly struct LayerTransaction
    {
        public string LayerId { get; }
        public string DisplayName { get; }
        public HitVector Incoming { get; }
        public HitVector Kept { get; }
        public HitVector Passed { get; }
        public HitVector Applied { get; }
        public bool BrokePool { get; }
        public HitOrigin Origin { get; }

        public LayerTransaction(
            string layerId,
            string displayName,
            in HitVector incoming,
            in HitVector kept,
            in HitVector passed,
            in HitVector applied,
            bool brokePool,
            in HitOrigin origin)
        {
            LayerId = layerId;
            DisplayName = displayName;
            Incoming = incoming;
            Kept = kept;
            Passed = passed;
            Applied = applied;
            BrokePool = brokePool;
            Origin = origin;
        }
    }

    public delegate void LayerReactionHandler(in LayerTransaction tx);

    /// <summary>
    /// A single layer inside a target's ordered DefenseStack.
    /// Traversed completely agnostically by <see cref="DefenseStackResolver"/>.
    /// </summary>
    public interface IDefenseLayer
    {
        string LayerId { get; }
        string DisplayName { get; }
        int Priority { get; }
        string PoolUnit { get; }
        string TraceSummary { get; }
        IList<IHitVectorTransform> SplitTransforms { get; }
        IList<IHitVectorTransform> ResistanceTransforms { get; }
        IList<LayerReactionHandler> Reactions { get; }

        /// <summary>
        /// Commits the resisted kept vector to this layer's pool (durability, ward capacity, HP, poise).
        /// Returns true if the pool reached 0 / broke on this hit.
        /// Breaking an intermediate pool never alters the already-computed Passed vector.
        /// </summary>
        bool CommitPool(in HitVector applied, in HitOrigin origin);
    }

    /// <summary>
    /// Reusable base implementation of <see cref="IDefenseLayer"/>.
    /// </summary>
    public abstract class DefenseLayerBase : IDefenseLayer
    {
        public string LayerId { get; }
        public string DisplayName { get; }
        public int Priority { get; }
        public string PoolUnit { get; protected set; } = string.Empty;
        public string TraceSummary { get; set; } = string.Empty;
        public IList<IHitVectorTransform> SplitTransforms { get; } = new List<IHitVectorTransform>(4);
        public IList<IHitVectorTransform> ResistanceTransforms { get; } = new List<IHitVectorTransform>(4);
        public IList<LayerReactionHandler> Reactions { get; } = new List<LayerReactionHandler>(2);

        protected DefenseLayerBase(string layerId, string displayName, int priority)
        {
            LayerId = layerId;
            DisplayName = displayName;
            Priority = priority;
        }

        public abstract bool CommitPool(in HitVector applied, in HitOrigin origin);
    }
}
