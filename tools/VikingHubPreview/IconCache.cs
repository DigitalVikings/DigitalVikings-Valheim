using SkiaSharp;
using VikingLib.UI.Hub.Core;

namespace VikingHubPreview;

public sealed class IconCache : IDisposable
{
    private readonly Dictionary<string, SKBitmap?> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _searchDirs = new();

    public IconCache()
    {
        string[] roots = { Environment.CurrentDirectory, AppContext.BaseDirectory };
        foreach (string start in roots)
        {
            DirectoryInfo? dir = new DirectoryInfo(start);
            while (dir != null)
            {
                string vikingLibIcons = Path.Combine(dir.FullName, "VikingLib", "assets", "icons");
                if (Directory.Exists(vikingLibIcons) && !_searchDirs.Contains(vikingLibIcons))
                    _searchDirs.Add(vikingLibIcons);

                string nutritionIcons = Path.Combine(dir.FullName, "VikingNutrition", "assets", "icons");
                if (Directory.Exists(nutritionIcons) && !_searchDirs.Contains(nutritionIcons))
                    _searchDirs.Add(nutritionIcons);

                string nutritionAssets = Path.Combine(dir.FullName, "VikingNutrition", "assets");
                if (Directory.Exists(nutritionAssets) && !_searchDirs.Contains(nutritionAssets))
                    _searchDirs.Add(nutritionAssets);

                string skillsIcons = Path.Combine(dir.FullName, "VikingSkills", "assets", "icons");
                if (Directory.Exists(skillsIcons) && !_searchDirs.Contains(skillsIcons))
                    _searchDirs.Add(skillsIcons);

                string skillsAssets = Path.Combine(dir.FullName, "VikingSkills", "assets");
                if (Directory.Exists(skillsAssets) && !_searchDirs.Contains(skillsAssets))
                    _searchDirs.Add(skillsAssets);

                string ritesIcons = Path.Combine(dir.FullName, "RestedRites", "assets", "icons");
                if (Directory.Exists(ritesIcons) && !_searchDirs.Contains(ritesIcons))
                    _searchDirs.Add(ritesIcons);

                string climateIcons = Path.Combine(dir.FullName, "VikingClimate", "assets", "icons");
                if (Directory.Exists(climateIcons) && !_searchDirs.Contains(climateIcons))
                    _searchDirs.Add(climateIcons);

                dir = dir.Parent;
            }
        }
    }

    public SKBitmap? GetIcon(string? iconKey)
    {
        if (string.IsNullOrWhiteSpace(iconKey))
            return null;

        if (_cache.TryGetValue(iconKey, out SKBitmap? cached))
            return cached;

        string fileName = iconKey.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? iconKey
            : $"{iconKey}.png";

        SKBitmap? loaded = null;
        foreach (string dir in _searchDirs)
        {
            string path = Path.Combine(dir, fileName);
            if (File.Exists(path))
            {
                loaded = SKBitmap.Decode(path);
                break;
            }
        }

        _cache[iconKey] = loaded;
        return loaded;
    }

    public void Dispose()
    {
        foreach (SKBitmap? bmp in _cache.Values)
            bmp?.Dispose();
        _cache.Clear();
    }
}
