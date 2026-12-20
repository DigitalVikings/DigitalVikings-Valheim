#nullable enable
using System.Linq;
using UnityEngine;
using VikingClimate.Configuration;
using VikingClimate.Features.Temperature;
using VikingLib.UI.Tooltip.Model;

namespace VikingClimate.UI
{
    /// <summary>
    /// Enriches wearable armor tooltips in-game with real VikingClimate cold insulation pills,
    /// mirroring VikingLib's TooltipPreviewer 1:1 via <see cref="GearInsulationDatabase"/>.
    /// </summary>
    public sealed class ClimateTooltipContributor : ITooltipContributor
    {
        public int Priority => 110;

        public bool CanContribute(ITooltipContext context)
        {
            if (context == null || !ModConfig.ModEnabled.Value) return false;
            return context.TryGetSubject<ItemDrop.ItemData>(out var item)
                && item?.m_shared != null
                && GearInsulationRegistry.IsInsulatingArmorSlot(item.m_shared.m_itemType);
        }

        public void Contribute(TooltipDocument document, ITooltipContext context)
        {
            if (document == null || context == null || !ModConfig.ModEnabled.Value) return;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item?.m_shared == null) return;
            if (!GearInsulationRegistry.IsInsulatingArmorSlot(item.m_shared.m_itemType)) return;

            string prefabName = item.m_dropPrefab != null
                ? item.m_dropPrefab.name.Replace("(Clone)", string.Empty).Trim()
                : item.m_shared.m_name ?? string.Empty;

            float insul = GearInsulationRegistry.GetItemInsulation(prefabName, item.m_shared);
            int insulPct = Mathf.RoundToInt(insul * 100f);
            if (insulPct <= 0) return;

            var tagRow = document.Blocks
                .OfType<TagRowBlock>()
                .FirstOrDefault(b => b.Id == TooltipDocumentBuilder.TagsBlockId);

            var pill = new TooltipTag($"+{insulPct}%", TooltipTone.Neutral, "insulation");
            if (tagRow != null)
            {
                tagRow.Tags.Add(pill);
            }
            else
            {
                document.AddTagRow(new[] { pill }, TooltipVisibility.Always, order: 10, id: TooltipDocumentBuilder.TagsBlockId);
            }
        }
    }
}
