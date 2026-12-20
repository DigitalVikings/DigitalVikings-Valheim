#nullable enable
using System.Collections.Generic;
using VikingLib.UI.Tooltip.Model;
using VikingUpgrades.Configuration;
using VikingUpgrades.Core;

namespace VikingUpgrades.Tooltips
{
    /// <summary>
    /// Displays forged upgrade traits and pending upgrade picks on item tooltips.
    /// </summary>
    public sealed class UpgradeTooltipContributor : TooltipContributorBase<ItemDrop.ItemData>
    {
        public override int Priority => 40;

        public override bool CanContribute(ITooltipContext context)
        {
            if (!ModConfig.ModEnabled.Value) return false;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item == null) return false;

            return ItemUpgradeData.GetTraits(item).Count > 0 || ItemUpgradeData.GetPendingPicks(item) > 0;
        }

        protected override void Contribute(TooltipDocument document, ItemDrop.ItemData item, ITooltipContext context)
        {
            var stackCounts = ItemUpgradeData.GetTraitStackCounts(item);
            if (stackCounts.Count > 0)
            {
                var lines = new List<string>(stackCounts.Count);
                foreach (var kvp in stackCounts)
                {
                    var def = UpgradeTraitRegistry.GetById(kvp.Key);
                    if (def == null)
                    {
                        lines.Add(kvp.Value > 1 ? $"{kvp.Key} (x{kvp.Value})" : kvp.Key);
                        continue;
                    }

                    string name = kvp.Value > 1 ? $"{def.DisplayName} (x{kvp.Value})" : def.DisplayName;
                    string effect = def.FormatEffect(item, kvp.Value);
                    lines.Add($"{name}: {effect}");
                }

                document.AddCallout(
                    title: "Forged Upgrades",
                    body: string.Join("\n", lines),
                    tag: "Traits",
                    tone: TooltipTone.Positive,
                    visibility: TooltipVisibility.Always,
                    order: 55,
                    iconId: "keystone");
            }

            int pending = ItemUpgradeData.GetPendingPicks(item);
            if (pending > 0)
            {
                string pickWord = pending == 1 ? "upgrade trait" : "upgrade traits";
                document.AddCallout(
                    title: "Unchosen Upgrade",
                    body: $"This item has {pending} pending {pickWord} ready to be tempered.",
                    tag: "Forge",
                    tone: TooltipTone.Accent,
                    visibility: TooltipVisibility.Always,
                    order: 56,
                    iconId: "keystone");
            }
        }
    }
}
