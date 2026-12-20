using SkiaSharp;
using VikingLib.UI.Hub.Core;

namespace VikingHubPreview;

public sealed class SkiaWidgetRenderer
{
    private readonly NineSliceAtlas? _atlas;
    private readonly IconCache? _icons;

    public SkiaWidgetRenderer(NineSliceAtlas? atlas = null, IconCache? icons = null)
    {
        _atlas = atlas;
        _icons = icons;
    }

    private static SKColor ToSkColor(HubColor c) => new(c.R, c.G, c.B, c.A);

    private bool UseSprites(IHubTheme theme) => theme.UseNineSliceSprites && _atlas != null;

    public float MeasureTextWidth(string text, float fontSize)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;
        using var paint = CreateTextPaint(SKColors.White, fontSize, bold: false);
        return paint.MeasureText(text);
    }

    public void RenderToPng(HubView view, LayoutResult layout, IHubTheme theme, string outputPath, int targetWidth = 0, int targetHeight = 0)
    {
        int width = targetWidth > 0 ? targetWidth : Math.Max(1, (int)Math.Round(layout.ViewportRect.Width));
        int height = targetHeight > 0 ? targetHeight : Math.Max(1, (int)Math.Round(layout.ViewportRect.Height));

        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bitmap);

        DrawBackdrop(canvas, width, height, theme);

        // Uniform CanvasScaler-style scaling from canonical reference resolution (e.g., 1280x720)
        float scaleX = width / Math.Max(1f, layout.ViewportRect.Width);
        float scaleY = height / Math.Max(1f, layout.ViewportRect.Height);
        float scale = Math.Min(scaleX, scaleY);
        float offsetX = (width - layout.ViewportRect.Width * scale) * 0.5f;
        float offsetY = (height - layout.ViewportRect.Height * scale) * 0.5f;

        canvas.Save();
        canvas.Translate(offsetX, offsetY);
        canvas.Scale(scale, scale);

        // Floating Top Bar Chrome
        if (!layout.TopBarRect.IsEmpty)
            DrawTopBar(canvas, view, layout.TopBarRect, theme);

        // Floating Content Tree
        if (view.Root != null && view.Root.Visible)
        {
            canvas.Save();
            canvas.ClipRect(ToSkRect(layout.ContentRect));
            RenderNode(canvas, view.Root, layout, theme);
            canvas.Restore();
        }

        canvas.Restore();

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Open(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        data.SaveTo(stream);
    }

    private static void DrawBackdrop(SKCanvas canvas, int width, int height, IHubTheme theme)
    {
        canvas.Clear(ToSkColor(theme.OuterBg));

        string? backdropPath = FindBackdropPath();
        if (backdropPath != null)
        {
            using SKBitmap? bg = SKBitmap.Decode(backdropPath);
            if (bg != null)
            {
                float scale = Math.Max((float)width / bg.Width, (float)height / bg.Height);
                float drawW = bg.Width * scale;
                float drawH = bg.Height * scale;
                var dest = new SKRect((width - drawW) * 0.5f, (height - drawH) * 0.5f, (width + drawW) * 0.5f, (height + drawH) * 0.5f);

                using var blurPaint = new SKPaint
                {
                    IsAntialias = true,
                    FilterQuality = SKFilterQuality.High,
                    ImageFilter = SKImageFilter.CreateBlur(10f, 10f)
                };
                canvas.DrawBitmap(bg, dest, blurPaint);
            }
        }

        // Soft dark scrim so floating bronze/oak cards pop cleanly
        using var scrimPaint = new SKPaint { Color = new SKColor(10, 8, 6, 178), Style = SKPaintStyle.Fill };
        canvas.DrawRect(0f, 0f, width, height, scrimPaint);
    }

    private static string? FindBackdropPath()
    {
        string[] roots = { Environment.CurrentDirectory, AppContext.BaseDirectory };
        foreach (string start in roots)
        {
            DirectoryInfo? dir = new DirectoryInfo(start);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Tools", "VikingHubPreview", "assets", "backdrop.jpg");
                if (File.Exists(candidate))
                    return candidate;
                dir = dir.Parent;
            }
        }
        return null;
    }

    private void DrawTopBar(SKCanvas canvas, HubView view, LayoutRect bar, IHubTheme theme)
    {
        DrawDropShadow(canvas, bar, theme.CornerRadius, 8f);
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "card_bg.png", bar))
        {
            DrawRoundedRect(canvas, bar, theme.CornerRadius, ToSkColor(theme.SurfaceBg).WithAlpha(235), ToSkColor(theme.Border), theme.BorderWidth);
        }

        float x = bar.X + theme.PanelPadding;
        float centerY = bar.Y + bar.Height * 0.5f;
        float topTitleFont = Math.Max(theme.FontHeading, 20f);
        float tabFont = Math.Max(theme.FontHeading, 18f);

        // "VikingHub" on far left IS the clickable Home button
        bool isHomeActive = !view.ShowBackToHub;
        float homeW = MeasureTextWidth(view.ViewTitle, topTitleFont) + 30f;
        var homeRect = new LayoutRect(x, centerY - 21f, homeW, 42f);
        if (isHomeActive)
        {
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "tab_active.png", homeRect))
                DrawRoundedRect(canvas, homeRect, 5f, ToSkColor(theme.SelectedCardBg), ToSkColor(theme.BorderAccent), 1.2f);
        }
        else
        {
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "tab_inactive.png", homeRect))
                DrawRoundedRect(canvas, homeRect, 5f, ToSkColor(theme.CardBg), ToSkColor(theme.Border), 1f);
        }
        DrawTextCentered(canvas, view.ViewTitle, homeRect, topTitleFont,
            isHomeActive ? ToSkColor(theme.Accent) : ToSkColor(theme.TextPrimary), bold: true);
        x = homeRect.Right + theme.Gap + 8f;

        // Close button on right (vector X)
        var closeRect = new LayoutRect(bar.Right - theme.PanelPadding - 40f, centerY - 20f, 40f, 40f);
        DrawButtonSurface(canvas, closeRect, theme, isPrimary: false);
        DrawVectorClose(canvas, closeRect, ToSkColor(theme.TextMuted));

        // TabStrip (centered in remaining space; arrows only shown when tabs > 6)
        float stripLeft = x;
        float stripRight = closeRect.X - theme.Gap;
        bool showPaging = view.Tabs.Count > 6;
        float arrowW = 34f;
        float arrowH = 36f;
        float arrowReserve = showPaging ? (arrowW * 2f + theme.SmallGap * 2f) : 0f;

        float totalTabsW = 0f;
        var tabWidths = new List<float>(view.Tabs.Count);
        foreach (HubTabItem tab in view.Tabs)
        {
            float labelW = MeasureTextWidth(tab.Label.ToUpperInvariant(), tabFont);
            float tabW = Math.Max(118f, labelW + 34f);
            tabWidths.Add(tabW);
            totalTabsW += tabW + theme.SmallGap;
        }
        if (view.Tabs.Count > 0)
            totalTabsW -= theme.SmallGap;

        float availStripW = Math.Max(0f, stripRight - stripLeft - arrowReserve);
        float usedTabsW = Math.Min(totalTabsW, availStripW);
        float groupW = arrowReserve + usedTabsW;
        float groupStartX = stripLeft + Math.Max(0f, (stripRight - stripLeft - groupW) * 0.5f);

        float tabX = groupStartX;
        if (showPaging)
        {
            var leftArrow = new LayoutRect(groupStartX, centerY - arrowH * 0.5f, arrowW, arrowH);
            DrawButtonSurface(canvas, leftArrow, theme, isPrimary: false);
            DrawVectorChevron(canvas, leftArrow, pointRight: false, ToSkColor(theme.TextPrimary));
            tabX = leftArrow.Right + theme.SmallGap;
        }

        float tabMaxX = tabX + availStripW;

        for (int i = 0; i < view.Tabs.Count; i++)
        {
            HubTabItem tab = view.Tabs[i];
            float tabW = tabWidths[i];
            if (tabX + tabW > tabMaxX + 0.5f)
                break;

            var tabRect = new LayoutRect(tabX, centerY - 22f, tabW, 44f);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, tab.IsActive ? "tab_active.png" : "tab_inactive.png", tabRect))
            {
                SKColor bg = tab.IsActive ? ToSkColor(theme.SelectedCardBg) : ToSkColor(theme.CardBg);
                SKColor border = tab.IsActive ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
                DrawRoundedRect(canvas, tabRect, 4f, bg, border, 1f);
            }

            DrawTextCentered(canvas, tab.Label.ToUpperInvariant(), tabRect, tabFont,
                tab.IsActive ? ToSkColor(theme.Accent) : ToSkColor(theme.TextMuted), bold: tab.IsActive);

            tabX += tabW + theme.SmallGap;
        }

        if (showPaging)
        {
            var rightArrow = new LayoutRect(tabX, centerY - arrowH * 0.5f, arrowW, arrowH);
            DrawButtonSurface(canvas, rightArrow, theme, isPrimary: false);
            DrawVectorChevron(canvas, rightArrow, pointRight: true, ToSkColor(theme.TextPrimary));
        }
    }

    private void RenderNode(SKCanvas canvas, HubNode node, LayoutResult layout, IHubTheme theme)
    {
        if (!node.Visible)
            return;

        LayoutRect? maybeRect = layout.GetRect(node);
        if (!maybeRect.HasValue || maybeRect.Value.IsEmpty)
            return;

        LayoutRect rect = maybeRect.Value;

        switch (node)
        {
            case HeroHeaderNode hero:
                DrawHeroHeader(canvas, hero, rect, layout, theme);
                break;
            case FilterBarNode filter:
                DrawFilterBar(canvas, filter, rect, theme);
                break;
            case SubTabBarNode subTab:
                DrawSubTabBar(canvas, subTab, rect, theme);
                break;
            case CardNode card:
                DrawCard(canvas, card, rect, layout, theme);
                break;
            case SelectableCardNode sc:
                DrawSelectableCard(canvas, sc, rect, layout, theme);
                break;
            case PortalTileNode tile:
                DrawPortalTile(canvas, tile, rect, theme);
                break;
            case IconGridNode ig:
                DrawIconGrid(canvas, ig, rect, theme);
                break;
            case StatRowNode row:
                DrawStatRow(canvas, row, rect, theme);
                break;
            case ProgressBarNode prog:
                DrawProgressBar(canvas, prog, rect, theme);
                break;
            case BadgeNode badge:
                DrawBadge(canvas, badge, rect, theme);
                break;
            case ButtonNode btn:
                DrawButton(canvas, btn, rect, theme);
                break;
            case TextNode txt:
                DrawTextNode(canvas, txt, rect, theme);
                break;
            default:
                float visibleBottom = Math.Min(rect.Bottom, layout.ContentRect.Bottom);
                var viewportRect = new LayoutRect(rect.X, rect.Y, rect.Width, Math.Max(0f, visibleBottom - rect.Y));
                bool applyScrollFade = (node is MasterDetailNode || node is BentoGridNode) &&
                                       layout.GetContentHeight(node) > viewportRect.Height + 1f;
                if (applyScrollFade && !viewportRect.IsEmpty)
                {
                    canvas.SaveLayer(ToSkRect(viewportRect), null);
                    canvas.ClipRect(ToSkRect(viewportRect));
                    foreach (HubNode child in node.GetChildren())
                        RenderNode(canvas, child, layout, theme);
                    DrawScrollEdgeFade(canvas, viewportRect, fadeHeight: 96f);
                    canvas.Restore();
                }
                else
                {
                    foreach (HubNode child in node.GetChildren())
                        RenderNode(canvas, child, layout, theme);
                }
                break;
        }
    }

    private void DrawHeroHeader(SKCanvas canvas, HeroHeaderNode hero, LayoutRect rect, LayoutResult layout, IHubTheme theme)
    {
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "card_selected.png", rect))
            DrawRoundedRect(canvas, rect, theme.CornerRadius, ToSkColor(theme.SurfaceBg), ToSkColor(theme.BorderAccent), theme.BorderWidth);

        var inner = rect.Inset(theme.CardPadding);

        float textX = inner.X;
        if (!string.IsNullOrEmpty(hero.IconKey))
        {
            var iconRect = new LayoutRect(inner.X, inner.Y, 56f, 56f);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "badge_bg.png", iconRect, ToSkColor(theme.Accent)))
                DrawRoundedRect(canvas, iconRect, 6f, ToSkColor(theme.AccentMuted), ToSkColor(theme.BorderAccent), 1f);
            DrawTextCentered(canvas, hero.IconKey[..Math.Min(2, hero.IconKey.Length)].ToUpperInvariant(), iconRect, theme.FontHeading, ToSkColor(theme.TextPrimary), bold: true);
            textX = iconRect.Right + theme.Gap;
        }

        DrawTextLeft(canvas, hero.Title, textX, inner.Y + theme.FontTitle * 0.65f, theme.FontTitle, ToSkColor(theme.TextPrimary), bold: true);
        if (!string.IsNullOrEmpty(hero.Subtitle))
            DrawTextLeft(canvas, hero.Subtitle!, textX, inner.Y + theme.FontTitle * 1.3f + theme.FontBody * 0.55f, theme.FontBody, ToSkColor(theme.TextMuted));

        if (hero.Progress != null && hero.Progress.Visible)
            RenderNode(canvas, hero.Progress, layout, theme);

        foreach (BadgeNode badge in hero.PassiveBadges)
            RenderNode(canvas, badge, layout, theme);
    }

    private void DrawFilterBar(SKCanvas canvas, FilterBarNode filter, LayoutRect rect, IHubTheme theme)
    {
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "card_bg.png", rect))
            DrawRoundedRect(canvas, rect, theme.CornerRadius, ToSkColor(theme.SurfaceBg), ToSkColor(theme.Border), theme.BorderWidth);

        float cx = rect.X + 7f;
        if (filter.ShowSearch && !string.IsNullOrEmpty(filter.Placeholder))
        {
            float searchW = Math.Min(280f, rect.Width * 0.36f);
            var searchRect = new LayoutRect(rect.X + 7f, rect.Y + 5f, searchW, rect.Height - 10f);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "search_bg.png", searchRect))
                DrawRoundedRect(canvas, searchRect, 4f, ToSkColor(theme.InputBg), ToSkColor(theme.Border), 1f);

            string displaySearch = string.IsNullOrEmpty(filter.SearchText) ? filter.Placeholder : filter.SearchText;
            SKColor searchColor = string.IsNullOrEmpty(filter.SearchText) ? ToSkColor(theme.TextMuted) : ToSkColor(theme.TextPrimary);
            DrawTextLeft(canvas, displaySearch, searchRect.X + 10f, searchRect.Y + searchRect.Height * 0.5f, theme.FontCaption, searchColor);
            cx = searchRect.Right + theme.Gap;
        }
        float cy = rect.Y + rect.Height * 0.5f;
        foreach (FilterChip chip in filter.Chips)
        {
            float cw = MeasureTextWidth(chip.Label, theme.FontCaption) + 20f;
            if (cx + cw > rect.Right - 7f)
                break;

            var chipRect = new LayoutRect(cx, cy - 12f, cw, 24f);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "badge_bg.png", chipRect,
                chip.IsActive ? ToSkColor(theme.Accent) : ToSkColor(theme.BadgeBg)))
            {
                SKColor bg = chip.IsActive ? ToSkColor(theme.AccentMuted) : ToSkColor(theme.CardBg);
                SKColor border = chip.IsActive ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
                DrawRoundedRect(canvas, chipRect, 12f, bg, border, 1f);
            }
            DrawTextCentered(canvas, chip.Label, chipRect, theme.FontCaption,
                chip.IsActive ? (UseSprites(theme) ? ToSkColor(theme.AlertText) : ToSkColor(theme.TextPrimary)) : ToSkColor(theme.TextMuted),
                bold: chip.IsActive);
            cx += cw + theme.SmallGap;
        }
    }

    private void DrawSubTabBar(SKCanvas canvas, SubTabBarNode subTab, LayoutRect rect, IHubTheme theme)
    {
        float cx = rect.X + 7f;
        float cy = rect.Y + rect.Height * 0.5f;
        foreach (FilterChip tab in subTab.Tabs)
        {
            float cw = MeasureTextWidth(tab.Label, theme.FontCaption) + 24f;
            if (cx + cw > rect.Right - 7f)
                break;

            var tabRect = new LayoutRect(cx, cy - 13f, cw, 26f);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, tab.IsActive ? "tab_active.png" : "tab_inactive.png", tabRect))
            {
                SKColor bg = tab.IsActive ? ToSkColor(theme.SelectedCardBg) : ToSkColor(theme.ButtonBg);
                SKColor border = tab.IsActive ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
                DrawRoundedRect(canvas, tabRect, 6f, bg, border, 1f);
            }
            DrawTextCentered(canvas, tab.Label, tabRect, theme.FontCaption,
                tab.IsActive ? ToSkColor(theme.Accent) : ToSkColor(theme.TextMuted),
                bold: tab.IsActive);
            cx += cw + theme.SmallGap;
        }

        if (!string.IsNullOrWhiteSpace(subTab.SummaryText))
        {
            DrawTextRight(canvas, subTab.SummaryText!, rect.Right - 8f, cy, theme.FontCaption, ToSkColor(theme.TextMuted));
        }
    }

    private void DrawCard(SKCanvas canvas, CardNode card, LayoutRect rect, LayoutResult layout, IHubTheme theme)
    {
        DrawDropShadow(canvas, rect, theme.CornerRadius, 10f);
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "card_bg.png", rect))
            DrawRoundedRect(canvas, rect, theme.CornerRadius, ToSkColor(theme.CardBg), ToSkColor(theme.Border), theme.BorderWidth);

        var inner = rect.Inset(theme.CardPadding);
        bool hasHeader = !string.IsNullOrEmpty(card.Title) || !string.IsNullOrEmpty(card.HeaderBadge);

        if (hasHeader)
        {
            var bandRect = new LayoutRect(rect.X + 4f, rect.Y + 4f, Math.Max(0f, rect.Width - 8f), 32f);
            DrawRoundedRect(canvas, bandRect, 3f, new SKColor(14, 10, 7, 130), null, 0f);

            float bandCenterY = bandRect.Y + bandRect.Height * 0.5f;
            float iconSize = !string.IsNullOrEmpty(card.IconKey) ? 20f : 0f;
            float titleW = string.IsNullOrEmpty(card.Title) ? 0f : MeasureTextWidth(card.Title!, theme.FontHeading);
            float groupW = (iconSize > 0f ? iconSize + 8f : 0f) + titleW;
            float groupStartX = bandRect.X + Math.Max(10f, (bandRect.Width - groupW) * 0.5f);

            if (iconSize > 0f)
            {
                var iconRect = new LayoutRect(groupStartX, bandCenterY - iconSize * 0.5f, iconSize, iconSize);
                DrawIconOrFallback(canvas, card.IconKey!, iconRect, theme, compact: true);
                groupStartX = iconRect.Right + 8f;
            }

            if (!string.IsNullOrEmpty(card.Title))
            {
                DrawTextLeft(canvas, card.Title!, groupStartX, bandCenterY, theme.FontHeading, ToSkColor(theme.TextPrimary), bold: true);
            }

            if (!string.IsNullOrEmpty(card.HeaderBadge))
            {
                float bw = MeasureTextWidth(card.HeaderBadge!, theme.FontCaption) + 16f;
                var badgeRect = new LayoutRect(inner.Right - bw, bandCenterY - theme.BadgeHeight * 0.5f, bw, theme.BadgeHeight);
                DrawPillBadge(canvas, badgeRect, ToSkColor(theme.BadgeBg), ToSkColor(theme.Border), theme);
                DrawTextCentered(canvas, card.HeaderBadge!, badgeRect, theme.FontCaption, ToSkColor(theme.BadgeText));
            }

            if (UseSprites(theme))
            {
                _atlas!.TryDraw(canvas, "divider.png", new LayoutRect(rect.X + 6f, bandRect.Bottom - 1f, Math.Max(0f, rect.Width - 12f), 4f));
            }
        }

        if (!string.IsNullOrEmpty(card.Subtitle))
        {
            float subY = rect.Y + 34f + theme.FontCaption * 0.6f + 3f;
            DrawTextCentered(canvas, card.Subtitle!, new LayoutRect(inner.X, subY - 8f, inner.Width, 16f), theme.FontCaption, ToSkColor(theme.TextMuted));
        }

        if (card.IsExpanded)
        {
            StatRowNode? prevStatRow = null;
            foreach (HubNode child in card.Children)
            {
                if (UseSprites(theme) && prevStatRow != null && child is StatRowNode)
                {
                    LayoutRect? prevRect = layout.GetRect(prevStatRow);
                    LayoutRect? curRect = layout.GetRect(child);
                    if (prevRect.HasValue && curRect.HasValue)
                    {
                        float midY = (prevRect.Value.Bottom + curRect.Value.Y) * 0.5f - 1.5f;
                        _atlas!.TryDraw(canvas, "divider.png", new LayoutRect(inner.X + 4f, midY, Math.Max(0f, inner.Width - 8f), 3f));
                    }
                }

                RenderNode(canvas, child, layout, theme);
                prevStatRow = child as StatRowNode;
            }
        }
    }

    private void DrawPortalTile(SKCanvas canvas, PortalTileNode tile, LayoutRect rect, IHubTheme theme)
    {
        DrawDropShadow(canvas, rect, theme.CornerRadius, 12f);
        string sprite = tile.IsSelected ? "card_selected.png" : "card_bg.png";
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, sprite, rect))
        {
            SKColor bg = tile.IsSelected ? ToSkColor(theme.SelectedCardBg) : ToSkColor(theme.CardBg);
            SKColor border = tile.IsSelected ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
            DrawRoundedRect(canvas, rect, theme.CornerRadius, bg, border, tile.IsSelected ? 1.5f : theme.BorderWidth);
        }

        var inner = rect.Inset(theme.CardPadding);
        float iconSize = 68f;
        var iconRect = new LayoutRect(inner.X + (inner.Width - iconSize) * 0.5f, inner.Y, iconSize, iconSize);
        DrawIconOrFallback(canvas, tile.IconKey, iconRect, theme, compact: true);

        float titleH = theme.FontHeading * 1.3f;
        var titleRect = new LayoutRect(inner.X, iconRect.Bottom + 4f, inner.Width, titleH);
        DrawTextCentered(canvas, tile.Title.ToUpperInvariant(), titleRect, theme.FontHeading, ToSkColor(theme.Accent), bold: true);

        if (!string.IsNullOrWhiteSpace(tile.Description))
        {
            float descTop = titleRect.Bottom + 3f;
            float descH = Math.Max(0f, inner.Bottom - descTop);
            var descRect = new LayoutRect(inner.X + 4f, descTop, Math.Max(0f, inner.Width - 8f), descH);
            DrawTextCenteredWrapped(canvas, tile.Description, descRect, theme.FontBody, ToSkColor(theme.TextMuted));
        }

        if (!string.IsNullOrEmpty(tile.AlertBadge))
        {
            float bw = MeasureTextWidth(tile.AlertBadge!, theme.FontCaption) + 20f;
            var badgeRect = new LayoutRect(inner.Right - bw, inner.Y, bw, theme.BadgeHeight);
            DrawPillBadge(canvas, badgeRect, ToSkColor(theme.AlertBg), null, theme);
            DrawTextCentered(canvas, tile.AlertBadge!, badgeRect, theme.FontCaption, ToSkColor(theme.AlertText), bold: true);
        }
    }

    private void DrawIconGrid(SKCanvas canvas, IconGridNode grid, LayoutRect rect, IHubTheme theme)
    {
        if (grid.Items.Count == 0)
            return;

        int cols = Math.Max(1, grid.Columns);
        float cellW = Math.Max(0f, (rect.Width - theme.SmallGap * (cols - 1)) / cols);
        int rows = (grid.Items.Count + cols - 1) / cols;

        for (int i = 0; i < grid.Items.Count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            float x = rect.X + c * (cellW + theme.SmallGap);
            float y = rect.Y + r * (grid.TileHeight + theme.SmallGap);
            var cellRect = new LayoutRect(x, y, cellW, grid.TileHeight);

            IconTileItem item = grid.Items[i];
            if (item.IsDimmed)
            {
                using var dimPaint = new SKPaint { Color = new SKColor(255, 255, 255, 76) };
                canvas.SaveLayer(ToSkRect(cellRect), dimPaint);
            }

            SKColor bg = item.IsSearchMatch ? ToSkColor(theme.Accent).WithAlpha(36) : ToSkColor(theme.SurfaceBg);
            SKColor border = item.IsSearchMatch ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
            DrawRoundedRect(canvas, cellRect, 4f, bg, border, item.IsSearchMatch ? 1.5f : 1f);

            var iconRect = new LayoutRect(cellRect.X + (cellRect.Width - 32f) * 0.5f, cellRect.Y + 8f, 32f, 32f);
            DrawIconOrFallback(canvas, item.IconKey, iconRect, theme, compact: true);

            DrawTextCentered(canvas, item.Label, new LayoutRect(cellRect.X + 4f, iconRect.Bottom + 3f, cellRect.Width - 8f, 16f),
                theme.FontCaption, ToSkColor(theme.TextMuted));

            SKColor valColor = item.ToneKey switch
            {
                "positive" => ToSkColor(theme.PositiveText),
                "negative" => ToSkColor(theme.NegativeText),
                "accent" => ToSkColor(theme.Accent),
                _ => ToSkColor(theme.TextPrimary)
            };
            DrawTextCentered(canvas, item.Value, new LayoutRect(cellRect.X + 4f, iconRect.Bottom + 19f, cellRect.Width - 8f, 18f),
                theme.FontBody, valColor, bold: true);

            if (item.IsDimmed)
                canvas.Restore();
        }
    }

    private void DrawSelectableCard(SKCanvas canvas, SelectableCardNode card, LayoutRect rect, LayoutResult layout, IHubTheme theme)
    {
        string sprite = card.IsSelected ? "card_selected.png" : "card_bg.png";
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, sprite, rect))
        {
            SKColor bg = card.IsSelected ? ToSkColor(theme.SelectedCardBg) : ToSkColor(theme.CardBg);
            SKColor border = card.IsSelected ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
            DrawRoundedRect(canvas, rect, theme.CornerRadius, bg, border, card.IsSelected ? 1.5f : theme.BorderWidth);
        }

        var inner = rect.Inset(theme.CardPadding);
        float y = inner.Y;

        DrawTextLeft(canvas, card.Title, inner.X, y + theme.FontHeading * 0.65f, theme.FontHeading, ToSkColor(theme.TextPrimary), bold: true);

        if (!string.IsNullOrEmpty(card.AlertBadge))
        {
            float bw = MeasureTextWidth(card.AlertBadge!, theme.FontCaption) + 18f;
            var badgeRect = new LayoutRect(inner.Right - bw, y, bw, theme.BadgeHeight);
            DrawPillBadge(canvas, badgeRect, ToSkColor(theme.AlertBg), null, theme);
            DrawTextCentered(canvas, card.AlertBadge!, badgeRect, theme.FontCaption, ToSkColor(theme.AlertText), bold: true);
        }

        y += Math.Max(theme.FontHeading * 1.35f, theme.BadgeHeight);

        if (!string.IsNullOrEmpty(card.Subtitle))
        {
            y += theme.SmallGap;
            DrawTextLeft(canvas, card.Subtitle!, inner.X, y + theme.FontBody * 0.55f, theme.FontBody, ToSkColor(theme.TextMuted));
            y += theme.FontBody * 1.3f;
        }

        if (!string.IsNullOrEmpty(card.StatusLine))
        {
            y += theme.SmallGap;
            DrawTextLeft(canvas, card.StatusLine!, inner.X, y + theme.FontBody * 0.55f, theme.FontBody, ToSkColor(theme.Accent));
            y += theme.FontBody * 1.3f;
        }

        if (card.Pips.Count > 0)
        {
            y += theme.Gap;
            float px = inner.X;
            foreach (HubPortalPip pip in card.Pips)
            {
                float pw = MeasureTextWidth(pip.Label, theme.FontCaption) + 22f;
                if (px + pw > inner.Right)
                    break;
                var pipRect = new LayoutRect(px, y, pw, theme.BadgeHeight);
                SKColor pipTint = pip.ToneKey switch
                {
                    "positive" => ToSkColor(theme.PositiveText),
                    "accent" => ToSkColor(theme.Accent),
                    _ => pip.IsFilled ? ToSkColor(theme.BadgeBg) : ToSkColor(theme.SurfaceBg)
                };
                if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "badge_bg.png", pipRect, pipTint))
                {
                    SKColor pipBg = pip.IsFilled ? ToSkColor(theme.BadgeBg) : ToSkColor(theme.SurfaceBg);
                    SKColor pipBorder = pip.ToneKey == "accent" ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
                    DrawRoundedRect(canvas, pipRect, 11f, pipBg, pipBorder, 1f);
                }
                DrawTextCentered(canvas, pip.Label, pipRect, theme.FontCaption,
                    pip.IsFilled ? ToSkColor(theme.TextPrimary) : ToSkColor(theme.TextMuted));
                px += pw + theme.SmallGap;
            }
        }

        foreach (HubNode child in card.Children)
            RenderNode(canvas, child, layout, theme);
    }

    private void DrawStatRow(SKCanvas canvas, StatRowNode row, LayoutRect rect, IHubTheme theme)
    {
        if (row.IsDimmed)
        {
            using var dimPaint = new SKPaint { Color = new SKColor(255, 255, 255, 76) };
            canvas.SaveLayer(ToSkRect(rect), dimPaint);
        }

        var headerRect = new LayoutRect(rect.X, rect.Y, rect.Width, Math.Min(theme.RowHeight, rect.Height));
        float cy = headerRect.Y + headerRect.Height * 0.5f;
        if (row.IsSearchMatch)
            DrawRoundedRect(canvas, headerRect, 3f, ToSkColor(theme.Accent).WithAlpha(36), ToSkColor(theme.BorderAccent).WithAlpha(160), 1f);
        else if (row.Highlight)
            DrawRoundedRect(canvas, headerRect, 3f, ToSkColor(theme.SurfaceBg), null, 0f);

        float x = headerRect.X + 4f;
        if (!string.IsNullOrEmpty(row.IconKey))
        {
            var iconRect = new LayoutRect(x, cy - 9f, 18f, 18f);
            DrawIconOrFallback(canvas, row.IconKey!, iconRect, theme, compact: true);
            x = iconRect.Right + 6f;
        }

        if (row.Breakdown != null)
        {
            string arrow = row.IsExpanded ? "v" : ">";
            DrawDisclosureTriangle(canvas, x + 4f, cy, expanded: row.IsExpanded, ToSkColor(theme.Accent));
            x += 14f;
        }

        DrawTextLeft(canvas, row.Label, x, cy, theme.FontBody, row.IsExpanded ? ToSkColor(theme.TextPrimary) : ToSkColor(theme.TextMuted), bold: row.IsExpanded);

        if (!string.IsNullOrEmpty(row.SingleSource))
        {
            float labelW = MeasureTextWidth(row.Label, theme.FontBody);
            DrawTextLeft(canvas, $"({row.SingleSource})", x + labelW + 6f, cy, theme.FontCaption, ToSkColor(theme.TextMuted).WithAlpha(185));
        }

        string valText = string.IsNullOrEmpty(row.Unit) ? row.Value : $"{row.Value} {row.Unit}";
        SKColor valColor = row.ToneKey switch
        {
            "positive" => ToSkColor(theme.PositiveText),
            "negative" => ToSkColor(theme.NegativeText),
            "accent" => ToSkColor(theme.Accent),
            "info" => ToSkColor(theme.InfoText),
            _ => ToSkColor(theme.TextPrimary)
        };
        DrawTextRight(canvas, valText, headerRect.Right - 4f, cy, theme.FontBody, valColor, bold: true);

        if (row.Breakdown != null && row.IsExpanded && rect.Height > theme.RowHeight + 4f)
        {
            var boxRect = new LayoutRect(rect.X + 8f, headerRect.Bottom + 2f, Math.Max(0f, rect.Width - 12f), rect.Height - theme.RowHeight - 4f);
            DrawRoundedRect(canvas, boxRect, 4f, ToSkColor(theme.InputBg), ToSkColor(theme.Border), 1f);

            var entries = row.Breakdown.Entries;
            float lineH = theme.FontCaption * 1.45f;
            float ly = boxRect.Y + 4f + lineH * 0.5f;

            for (int i = 0; i < entries.Count; i++)
            {
                StatBreakdownEntry entry = entries[i];
                bool isLast = i == entries.Count - 1;
                SKColor entryColor = entry.ToneKey switch
                {
                    "increased" => ToSkColor(theme.PositiveText),
                    "multiplier" => ToSkColor(theme.Accent),
                    _ => ToSkColor(theme.TextPrimary)
                };

                DrawTreeBranch(canvas, boxRect.X + 10f, ly, lineH, isFirst: i == 0, isLast: isLast, ToSkColor(theme.Border));
                DrawTextLeft(canvas, entry.Source, boxRect.X + 22f, ly, theme.FontCaption, ToSkColor(theme.TextMuted));
                DrawTextRight(canvas, entry.Value, boxRect.Right - 8f, ly, theme.FontCaption, entryColor, bold: true);
                ly += lineH;
            }
        }

        if (row.IsDimmed)
            canvas.Restore();
    }

    private void DrawProgressBar(SKCanvas canvas, ProgressBarNode prog, LayoutRect rect, IHubTheme theme)
    {
        float barY = rect.Y;
        if (!string.IsNullOrEmpty(prog.Label) || !string.IsNullOrEmpty(prog.ValueText))
        {
            float textY = rect.Y + theme.FontCaption * 0.5f;
            if (!string.IsNullOrEmpty(prog.Label))
                DrawTextLeft(canvas, prog.Label!, rect.X, textY, theme.FontCaption, ToSkColor(theme.TextMuted));
            if (!string.IsNullOrEmpty(prog.ValueText))
                DrawTextRight(canvas, prog.ValueText!, rect.Right, textY, theme.FontCaption, ToSkColor(theme.TextPrimary), bold: true);
            barY += theme.FontCaption + theme.SmallGap;
        }

        var trackRect = new LayoutRect(rect.X, barY, rect.Width, theme.ProgressBarHeight);
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "bar_track.png", trackRect))
            DrawRoundedRect(canvas, trackRect, theme.ProgressBarHeight * 0.5f, ToSkColor(theme.ProgressTrack), ToSkColor(theme.Border), 1f);

        float ratio = prog.Max > 0f ? Math.Clamp(prog.Value / prog.Max, 0f, 1f) : 0f;
        if (ratio > 0f)
        {
            SKColor fill = prog.ToneKey switch
            {
                "health" => ToSkColor(theme.HealthBarFill),
                "stamina" => ToSkColor(theme.StaminaBarFill),
                "eitr" => ToSkColor(theme.EitrBarFill),
                "weight" => ToSkColor(theme.WeightBarFill),
                "positive" => ToSkColor(theme.PositiveText),
                "negative" => ToSkColor(theme.NegativeText),
                "info" => ToSkColor(theme.InfoText),
                _ => ToSkColor(theme.ProgressFill)
            };
            var fillRect = new LayoutRect(trackRect.X, trackRect.Y, Math.Max(theme.ProgressBarHeight, trackRect.Width * ratio), trackRect.Height);
            if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "bar_fill.png", fillRect, fill))
                DrawRoundedRect(canvas, fillRect, theme.ProgressBarHeight * 0.5f, fill, null, 0f);
        }
    }

    private void DrawIconOrFallback(SKCanvas canvas, string iconKey, LayoutRect rect, IHubTheme theme, bool compact)
    {
        SKBitmap? bmp = _icons?.GetIcon(iconKey);
        if (bmp != null)
        {
            if (!compact)
                DrawRoundedRect(canvas, rect, 6f, ToSkColor(theme.SurfaceBg), ToSkColor(theme.Border), 1f);

            var dest = compact ? ToSkRect(rect) : ToSkRect(rect.Inset(4f));
            using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };
            canvas.DrawBitmap(bmp, dest, paint);
            return;
        }

        // Clean fallback monogram badge when an icon PNG hasn't been generated yet
        string shortKey = iconKey.Replace("hub_", "").Replace("cat_", "").Replace("elem_", "");
        string label = shortKey.Length >= 2 ? shortKey[..2].ToUpperInvariant() : shortKey.ToUpperInvariant();
        DrawRoundedRect(canvas, rect, compact ? 4f : 8f, ToSkColor(theme.SurfaceBg), ToSkColor(theme.Border), 1f);
        DrawTextCentered(canvas, label, rect, compact ? theme.FontCaption * 0.85f : theme.FontHeading, ToSkColor(theme.Accent), bold: true);
    }

    private static void DrawDisclosureTriangle(SKCanvas canvas, float cx, float cy, bool expanded, SKColor color)
    {
        using var path = new SKPath();
        if (expanded)
        {
            path.MoveTo(cx - 4f, cy - 2.5f);
            path.LineTo(cx + 4f, cy - 2.5f);
            path.LineTo(cx, cy + 3f);
        }
        else
        {
            path.MoveTo(cx - 2.5f, cy - 4f);
            path.LineTo(cx + 3f, cy);
            path.LineTo(cx - 2.5f, cy + 4f);
        }
        path.Close();
        using var paint = new SKPaint { Color = color, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawPath(path, paint);
    }

    private void DrawBadge(SKCanvas canvas, BadgeNode badge, LayoutRect rect, IHubTheme theme)
    {
        SKColor tint = badge.ToneKey switch
        {
            "positive" => ToSkColor(theme.PositiveText),
            "accent" => ToSkColor(theme.Accent),
            "info" => ToSkColor(theme.InfoText),
            _ => ToSkColor(theme.BadgeBg)
        };

        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "badge_bg.png", rect, tint))
        {
            SKColor bg = badge.ToneKey switch
            {
                "positive" => ToSkColor(theme.PositiveText).WithAlpha(40),
                "accent" => ToSkColor(theme.AccentMuted),
                _ => ToSkColor(theme.BadgeBg)
            };
            SKColor border = badge.ToneKey == "positive" ? ToSkColor(theme.PositiveText) : ToSkColor(theme.BorderAccent);
            DrawRoundedRect(canvas, rect, rect.Height * 0.5f, bg, border, 1f);
        }

        DrawTextCentered(canvas, badge.Text, rect, theme.FontCaption, ToSkColor(theme.TextPrimary));
    }

    private void DrawButton(SKCanvas canvas, ButtonNode btn, LayoutRect rect, IHubTheme theme)
    {
        DrawButtonSurface(canvas, rect, theme, btn.IsPrimary);
        DrawTextCentered(canvas, btn.Label, rect, theme.FontBody, ToSkColor(theme.TextPrimary), bold: btn.IsPrimary);
    }

    private void DrawButtonSurface(SKCanvas canvas, LayoutRect rect, IHubTheme theme, bool isPrimary)
    {
        SKColor? tint = isPrimary ? ToSkColor(theme.Accent) : null;
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "button_bg.png", rect, tint))
        {
            SKColor bg = isPrimary ? ToSkColor(theme.AccentMuted) : ToSkColor(theme.ButtonBg);
            SKColor border = isPrimary ? ToSkColor(theme.BorderAccent) : ToSkColor(theme.Border);
            DrawRoundedRect(canvas, rect, 4f, bg, border, 1f);
        }
    }

    private void DrawPillBadge(SKCanvas canvas, LayoutRect rect, SKColor fill, SKColor? border, IHubTheme theme)
    {
        if (!UseSprites(theme) || !_atlas!.TryDraw(canvas, "badge_bg.png", rect, fill))
            DrawRoundedRect(canvas, rect, rect.Height * 0.5f, fill, border, border.HasValue ? 1f : 0f);
    }

    private void DrawTextNode(SKCanvas canvas, TextNode txt, LayoutRect rect, IHubTheme theme)
    {
        float size = txt.Style switch
        {
            TextStyle.Title => theme.FontTitle,
            TextStyle.Heading => theme.FontHeading,
            TextStyle.Subheading => theme.FontSubheading,
            TextStyle.Caption or TextStyle.Muted => theme.FontCaption,
            _ => theme.FontBody
        };
        SKColor color = txt.Style == TextStyle.Muted ? ToSkColor(theme.TextMuted) : ToSkColor(theme.TextPrimary);
        float cy = rect.Y + rect.Height * 0.5f;
        switch (txt.Align)
        {
            case TextAlign.Center:
                DrawTextCentered(canvas, txt.Text, rect, size, color);
                break;
            case TextAlign.Right:
                DrawTextRight(canvas, txt.Text, rect.Right, cy, size, color);
                break;
            default:
                DrawTextLeft(canvas, txt.Text, rect.X, cy, size, color);
                break;
        }
    }

    private static void DrawVectorChevron(SKCanvas canvas, LayoutRect rect, bool pointRight, SKColor color)
    {
        // Visual centroid of a triangle is slightly behind the bounding-box midpoint;
        // offset by ~0.5px toward the base so the filled arrowhead looks optically centered.
        float cx = rect.X + rect.Width * 0.5f + (pointRight ? 0.5f : -0.5f);
        float cy = rect.Y + rect.Height * 0.5f;
        float halfW = 4.5f;
        float halfH = 6.0f;

        using var path = new SKPath();
        if (pointRight)
        {
            path.MoveTo(cx + halfW, cy);
            path.LineTo(cx - halfW, cy - halfH);
            path.LineTo(cx - halfW, cy + halfH);
        }
        else
        {
            path.MoveTo(cx - halfW, cy);
            path.LineTo(cx + halfW, cy - halfH);
            path.LineTo(cx + halfW, cy + halfH);
        }
        path.Close();

        using var cornerEffect = SKPathEffect.CreateCorner(1.3f);
        using var paint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Fill,
            PathEffect = cornerEffect,
            IsAntialias = true
        };
        canvas.DrawPath(path, paint);
    }

    private static void DrawVectorClose(SKCanvas canvas, LayoutRect rect, SKColor color)
    {
        float cx = rect.X + rect.Width * 0.5f;
        float cy = rect.Y + rect.Height * 0.5f;
        float r = 5.5f;
        using var paint = new SKPaint
        {
            Color = color,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 2.2f,
            StrokeCap = SKStrokeCap.Round,
            IsAntialias = true
        };
        canvas.DrawLine(cx - r, cy - r, cx + r, cy + r, paint);
        canvas.DrawLine(cx + r, cy - r, cx - r, cy + r, paint);
    }

    private static void DrawTreeBranch(SKCanvas canvas, float x, float centerY, float lineH, bool isFirst, bool isLast, SKColor color)
    {
        using var paint = new SKPaint { Color = color, StrokeWidth = 1.25f, IsAntialias = true };
        float topY = isFirst ? centerY - lineH * 0.35f : centerY - lineH * 0.5f;
        float bottomY = isLast ? centerY : centerY + lineH * 0.5f;
        canvas.DrawLine(x, topY, x, bottomY, paint);
        canvas.DrawLine(x, centerY, x + 8f, centerY, paint);
    }

    private static void DrawDropShadow(SKCanvas canvas, LayoutRect rect, float radius, float blurSigma)
    {
        var shadowRect = new SKRect(rect.X, rect.Y + 4f, rect.Right, rect.Bottom + 6f);
        using var paint = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 145),
            Style = SKPaintStyle.Fill,
            IsAntialias = true,
            MaskFilter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blurSigma)
        };
        canvas.DrawRoundRect(shadowRect, radius, radius, paint);
    }

    private static void DrawScrollEdgeFade(SKCanvas canvas, LayoutRect viewport, float fadeHeight = 90f)
    {
        float fadeH = Math.Min(fadeHeight, viewport.Height * 0.35f);
        var fadeRect = new SKRect(viewport.X, viewport.Bottom - fadeH, viewport.Right, viewport.Bottom);
        using var shader = SKShader.CreateLinearGradient(
            new SKPoint(0f, fadeRect.Top),
            new SKPoint(0f, fadeRect.Bottom),
            new[] { new SKColor(255, 255, 255, 255), new SKColor(255, 255, 255, 0) },
            null,
            SKShaderTileMode.Clamp);
        using var paint = new SKPaint
        {
            Shader = shader,
            BlendMode = SKBlendMode.DstIn,
            Style = SKPaintStyle.Fill
        };
        canvas.DrawRect(fadeRect, paint);
    }

    private static SKRect ToSkRect(LayoutRect r) => new(r.X, r.Y, r.Right, r.Bottom);

    private static void DrawRect(SKCanvas canvas, LayoutRect rect, SKColor fill)
    {
        using var paint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRect(ToSkRect(rect), paint);
    }

    private static void DrawRoundedRect(SKCanvas canvas, LayoutRect rect, float radius, SKColor fill, SKColor? stroke, float strokeWidth)
    {
        var skRect = ToSkRect(rect);
        using var fillPaint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = true };
        canvas.DrawRoundRect(skRect, radius, radius, fillPaint);

        if (stroke.HasValue && strokeWidth > 0f)
        {
            using var strokePaint = new SKPaint
            {
                Color = stroke.Value,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = strokeWidth,
                IsAntialias = true
            };
            canvas.DrawRoundRect(skRect, radius, radius, strokePaint);
        }
    }

    private static SKPaint CreateTextPaint(SKColor color, float size, bool bold)
    {
        var typeface = SKTypeface.FromFamilyName(
            null,
            bold ? SKFontStyleWeight.SemiBold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal,
            SKFontStyleSlant.Upright);
        return new SKPaint
        {
            Color = color,
            TextSize = size,
            Typeface = typeface,
            IsAntialias = true
        };
    }

    private static void DrawTextLeft(SKCanvas canvas, string text, float x, float centerY, float size, SKColor color, bool bold = false)
    {
        using var paint = CreateTextPaint(color, size, bold);
        SKFontMetrics metrics = paint.FontMetrics;
        float baseline = centerY - (metrics.Ascent + metrics.Descent) * 0.5f;
        canvas.DrawText(text, x, baseline, paint);
    }

    private static void DrawTextRight(SKCanvas canvas, string text, float rightX, float centerY, float size, SKColor color, bool bold = false)
    {
        using var paint = CreateTextPaint(color, size, bold);
        float w = paint.MeasureText(text);
        SKFontMetrics metrics = paint.FontMetrics;
        float baseline = centerY - (metrics.Ascent + metrics.Descent) * 0.5f;
        canvas.DrawText(text, rightX - w, baseline, paint);
    }

    private static void DrawTextCentered(SKCanvas canvas, string text, LayoutRect rect, float size, SKColor color, bool bold = false)
    {
        using var paint = CreateTextPaint(color, size, bold);
        float w = paint.MeasureText(text);
        SKFontMetrics metrics = paint.FontMetrics;
        float baseline = rect.Y + rect.Height * 0.5f - (metrics.Ascent + metrics.Descent) * 0.5f;
        canvas.DrawText(text, rect.X + (rect.Width - w) * 0.5f, baseline, paint);
    }

    private static void DrawTextCenteredWrapped(SKCanvas canvas, string text, LayoutRect rect, float size, SKColor color, bool bold = false)
    {
        if (string.IsNullOrWhiteSpace(text) || rect.Width <= 4f || rect.Height <= 4f)
            return;

        using var paint = CreateTextPaint(color, size, bold);
        float lineHeight = size * 1.3f;
        int maxLines = Math.Max(1, (int)Math.Floor(rect.Height / lineHeight));

        var paragraphs = text.Replace("\r\n", "\n").Split('\n');
        var lines = new List<string>();
        foreach (string paragraph in paragraphs)
        {
            if (lines.Count >= maxLines)
                break;

            var words = paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
                continue;

            string current = string.Empty;
            foreach (string word in words)
            {
                string candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
                if (paint.MeasureText(candidate) <= rect.Width || string.IsNullOrEmpty(current))
                {
                    current = candidate;
                }
                else
                {
                    lines.Add(current);
                    current = word;
                    if (lines.Count >= maxLines)
                        break;
                }
            }

            if (!string.IsNullOrEmpty(current) && lines.Count < maxLines)
            {
                lines.Add(current);
            }
        }

        if (lines.Count > maxLines)
        {
            lines.RemoveRange(maxLines, lines.Count - maxLines);
        }

        SKFontMetrics metrics = paint.FontMetrics;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (paint.MeasureText(line) > rect.Width)
            {
                while (line.Length > 3 && paint.MeasureText(line + "...") > rect.Width)
                    line = line[..^1];
                line += "...";
            }

            float w = paint.MeasureText(line);
            float lineCenterY = rect.Y + lineHeight * (i + 0.5f);
            float baseline = lineCenterY - (metrics.Ascent + metrics.Descent) * 0.5f;
            canvas.DrawText(line, rect.X + (rect.Width - w) * 0.5f, baseline, paint);
        }
    }
}
