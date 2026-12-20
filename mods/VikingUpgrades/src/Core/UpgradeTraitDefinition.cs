#nullable enable
using System;
using VikingLib.Equipment;

namespace VikingUpgrades.Core
{
    /// <summary>
    /// Immutable definition of an upgrade trait that can be forged into eligible equipment.
    /// </summary>
    public sealed class UpgradeTraitDefinition
    {
        public UpgradeTraitDefinition(
            string id,
            string displayName,
            string description,
            Func<ItemArchetype, ItemDrop.ItemData, bool> isEligible,
            Func<ItemDrop.ItemData, int, string> formatEffect,
            int maxStacks = 3,
            float weight = 1f,
            string? iconId = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? throw new ArgumentNullException(nameof(displayName));
            Description = description ?? string.Empty;
            IsEligible = isEligible ?? throw new ArgumentNullException(nameof(isEligible));
            FormatEffect = formatEffect ?? throw new ArgumentNullException(nameof(formatEffect));
            MaxStacks = maxStacks < 1 ? 1 : maxStacks;
            Weight = weight <= 0f ? 1f : weight;
            IconId = iconId;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public int MaxStacks { get; }
        public float Weight { get; }
        public string? IconId { get; }
        public Func<ItemArchetype, ItemDrop.ItemData, bool> IsEligible { get; }
        public Func<ItemDrop.ItemData, int, string> FormatEffect { get; }
    }
}
