using VikingLib.UI.Hub.Core;

namespace VikingHubPreview;

public static class Program
{
    public static int Main(string[] args)
    {
        string viewArg = "all";
        string sizeArg = "1920x1080";
        string themeArg = "oak";
        string? searchQuery = null;
        string outDir = Path.Combine(Environment.CurrentDirectory, "preview_out");
        bool assertClean = false;

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--view" when i + 1 < args.Length:
                    viewArg = args[++i].ToLowerInvariant();
                    break;
                case "--size" when i + 1 < args.Length:
                    sizeArg = args[++i].ToLowerInvariant();
                    break;
                case "--theme" when i + 1 < args.Length:
                    themeArg = args[++i].ToLowerInvariant();
                    break;
                case "--search" when i + 1 < args.Length:
                    searchQuery = args[++i];
                    break;
                case "--out" when i + 1 < args.Length:
                    outDir = args[++i];
                    break;
                case "--assert-clean":
                    assertClean = true;
                    break;
            }
        }

        if (!TryParseSize(sizeArg, out int width, out int height))
        {
            Console.Error.WriteLine($"Invalid --size '{sizeArg}'. Expected WxH (e.g. 1920x1080 or 1280x720).");
            return 2;
        }

        IHubTheme theme = themeArg switch
        {
            "basic" => new BasicPrototypeTheme(),
            "oak" => new OakBronzeTheme(),
            _ => throw new ArgumentException($"Invalid --theme '{themeArg}'. Expected basic|oak.")
        };

        var views = new List<(string name, HubView view)>();
        if (viewArg is "landing" or "all")
            views.Add(("landing", MockTabData.CreateLandingView()));
        if (viewArg is "stats" or "all")
            views.Add(("stats", MockTabData.CreateStatsView(searchQuery)));

        if (views.Count == 0)
        {
            Console.Error.WriteLine($"Invalid --view '{viewArg}'. Expected landing|stats|all.");
            return 2;
        }

        using NineSliceAtlas? atlas = theme.UseNineSliceSprites ? NineSliceAtlas.LoadDefault() : null;
        using var icons = new IconCache();
        var solver = new LayoutSolver();
        var renderer = new SkiaWidgetRenderer(atlas, icons);

        int totalDiagnostics = 0;

        const float ReferenceWidth = 1280f;
        const float ReferenceHeight = 720f;

        foreach (var (name, view) in views)
        {
            LayoutResult result = solver.Solve(
                view,
                ReferenceWidth,
                ReferenceHeight,
                theme,
                includeTopBarChrome: true,
                textWidthMeasurer: renderer.MeasureTextWidth);

            string outPath = Path.Combine(outDir, $"{name}_{width}x{height}.png");
            renderer.RenderToPng(view, result, theme, outPath, width, height);

            Console.WriteLine($"[VikingHubPreview] Rendered '{name}' (theme={theme.Name}, ref={ReferenceWidth}x{ReferenceHeight} -> {width}x{height}) -> {outPath} | Nodes: {result.Rects.Count} | Diagnostics: {result.Diagnostics.Count}");
            foreach (LayoutDiagnostic diag in result.Diagnostics)
            {
                Console.WriteLine($"  - {diag}");
            }

            totalDiagnostics += result.Diagnostics.Count;
        }

        if (assertClean)
        {
            if (totalDiagnostics > 0)
            {
                Console.Error.WriteLine($"[VikingHubPreview] ASSERT CLEAN FAILED: {totalDiagnostics} layout diagnostic(s) detected.");
                return 1;
            }
            Console.WriteLine($"[VikingHubPreview] ASSERT CLEAN PASSED: 0 layout diagnostics across {views.Count} view(s) (theme={theme.Name}) at {width}x{height}.");
        }

        return 0;
    }

    private static bool TryParseSize(string raw, out int width, out int height)
    {
        width = 0;
        height = 0;
        string[] parts = raw.Split('x', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && int.TryParse(parts[0], out width) && int.TryParse(parts[1], out height) && width > 0 && height > 0;
    }
}
