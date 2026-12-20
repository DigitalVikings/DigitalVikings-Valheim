using System;
using System.Collections.Generic;
using VikingWards.Configuration;

namespace VikingWards.Conduits
{
    public sealed class WardRiteDefinition
    {
        private readonly Func<string>? _descriptionFunc;
        private readonly string _staticDescription;

        public string Id { get; }
        public DeityType Deity { get; }
        public int Tier { get; }
        public string Name { get; }
        public string RuneGlyph { get; }
        public string RequiredBossKey { get; }
        public string Description => _descriptionFunc != null ? _descriptionFunc() : _staticDescription;
        public IReadOnlyList<string> QoLFeatures { get; }

        public float FavorCost => ModConfig.GetTierFavorCost(Tier);

        public WardRiteDefinition(
            string id,
            DeityType deity,
            int tier,
            string name,
            string runeGlyph,
            string requiredBossKey,
            string description,
            params string[] qolFeatures)
        {
            Id = id;
            Deity = deity;
            Tier = tier;
            Name = name;
            RuneGlyph = runeGlyph;
            RequiredBossKey = requiredBossKey ?? string.Empty;
            _staticDescription = description;
            _descriptionFunc = null;
            QoLFeatures = qolFeatures ?? Array.Empty<string>();
        }

        public WardRiteDefinition(
            string id,
            DeityType deity,
            int tier,
            string name,
            string runeGlyph,
            string requiredBossKey,
            Func<string> descriptionFunc,
            params string[] qolFeatures)
        {
            Id = id;
            Deity = deity;
            Tier = tier;
            Name = name;
            RuneGlyph = runeGlyph;
            RequiredBossKey = requiredBossKey ?? string.Empty;
            _staticDescription = string.Empty;
            _descriptionFunc = descriptionFunc;
            QoLFeatures = qolFeatures ?? Array.Empty<string>();
        }
    }
}
