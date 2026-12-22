using RestedRites.Configuration;
using RestedRites.Rites;
using RestedRites.Services;
using VikingLib.UI.Tooltip.Model;

namespace RestedRites.UI
{
    /// <summary>
    /// Enriches trophy <see cref="TooltipDocument"/> instances inside VikingLib's visual tooltip
    /// pipeline with RestedRites base powers and trophy set bonuses.
    /// </summary>
    public sealed class TrophyRiteTooltipContributor : ITooltipContributor
    {
        public int Priority => 50;

        public bool CanContribute(ITooltipContext context)
        {
            if (context == null) return false;
            if (!ModConfig.ModEnabled.Value || !ModConfig.DisplayModifiedTooltips.Value) return false;

            return context.TryGetSubject<ItemDrop.ItemData>(out var item)
                && item?.m_shared != null
                && item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Trophy;
        }

        public void Contribute(TooltipDocument document, ITooltipContext context)
        {
            if (document == null || context == null) return;
            if (!ModConfig.ModEnabled.Value || !ModConfig.DisplayModifiedTooltips.Value) return;
            if (!context.TryGetSubject<ItemDrop.ItemData>(out var item) || item?.m_shared == null) return;
            if (item.m_shared.m_itemType != ItemDrop.ItemData.ItemType.Trophy) return;

            string prefabName = item.m_dropPrefab != null ? item.m_dropPrefab.name : item.m_shared.m_name;
            if (!RiteDatabase.TryGetRite(prefabName, out TrophyRite rite)) return;

            document.AddCallout(
                title: $"Rested Rite: {rite.DisplayName}",
                body: rite.GetBaseDescription(),
                tag: "Rite",
                tone: TooltipTone.Accent,
                order: 40,
                id: "rested_rite",
                iconId: "keystone");

            if (SetDatabase.TryGetSetForTrophy(rite.Id, out TrophySet set))
            {
                Player? player = context.TryGetMetadata<Player>("player", out var p) ? p : Player.m_localPlayer;
                int pieces = 0;
                if (player != null)
                {
                    var activeCounts = AttunementManager.GetActiveSetCounts(player);
                    activeCounts.TryGetValue(set.Id, out pieces);
                }

                document.AddGroupCard(
                    title: $"Set: {set.Name}",
                    badge: null,
                    tone: pieces >= 2 ? TooltipTone.Positive : TooltipTone.Neutral,
                    order: 45,
                    id: "rested_rite_set",
                    configure: card =>
                    {
                        if (set.TwoPieceBonus != null)
                        {
                            card.Children.Add(new TextBlock($"(2) {set.TwoPieceBonus}", pieces >= 2 ? TooltipTone.Positive : TooltipTone.Muted));
                        }
                        if (set.ThreePieceBonus != null)
                        {
                            card.Children.Add(new TextBlock($"(3) {set.ThreePieceBonus}", pieces >= 3 ? TooltipTone.Positive : TooltipTone.Muted));
                        }
                        if (set.FourPieceBonus != null)
                        {
                            card.Children.Add(new TextBlock($"(4) {set.FourPieceBonus}", pieces >= 4 ? TooltipTone.Positive : TooltipTone.Muted));
                        }
                    });
            }
            else
            {
                document.AddText(
                    "Standalone Wildcard Rite",
                    TooltipTone.Muted,
                    italic: true,
                    order: 45,
                    id: "rested_rite_wildcard");
            }
        }
    }
}
