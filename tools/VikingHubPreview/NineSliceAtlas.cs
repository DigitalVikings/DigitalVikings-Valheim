using System.Text.Json;
using SkiaSharp;
using VikingLib.UI.Hub.Core;

namespace VikingHubPreview;

public sealed class NineSliceEntry : IDisposable
{
    public NineSliceEntry(SKImage image, int left, int top, int right, int bottom)
    {
        Image = image;
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
        Center = new SKRectI(
            Math.Clamp(left, 0, Math.Max(0, image.Width - 1)),
            Math.Clamp(top, 0, Math.Max(0, image.Height - 1)),
            Math.Clamp(image.Width - right, Math.Min(left + 1, image.Width), image.Width),
            Math.Clamp(image.Height - bottom, Math.Min(top + 1, image.Height), image.Height));
    }

    public SKImage Image { get; }
    public int Left { get; }
    public int Top { get; }
    public int Right { get; }
    public int Bottom { get; }
    public SKRectI Center { get; }

    public void Dispose() => Image.Dispose();
}

public sealed class NineSliceAtlas : IDisposable
{
    private readonly Dictionary<string, NineSliceEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    private NineSliceAtlas() { }

    public static NineSliceAtlas LoadDefault()
    {
        string uiDir = FindUiAssetsDirectory();
        string manifestPath = Path.Combine(uiDir, "nine_slice_manifest.json");
        if (!File.Exists(manifestPath))
            throw new FileNotFoundException($"Could not locate nine_slice_manifest.json at {manifestPath}");

        var atlas = new NineSliceAtlas();
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));

        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            string fileName = prop.Name;
            string pngPath = Path.Combine(uiDir, fileName);
            if (!File.Exists(pngPath))
                throw new FileNotFoundException($"Missing 9-slice sprite '{fileName}' at {pngPath}");

            int[] border = prop.Value.GetProperty("border").EnumerateArray().Select(e => e.GetInt32()).ToArray();
            if (border.Length != 4)
                throw new InvalidDataException($"Invalid border array for '{fileName}' in nine_slice_manifest.json");

            using SKData? encoded = SKData.Create(pngPath);
            SKImage image = encoded != null
                ? SKImage.FromEncodedData(encoded)
                : throw new InvalidDataException($"Failed to read PNG '{pngPath}'");
            if (image == null)
                throw new InvalidDataException($"Failed to decode PNG '{pngPath}'");

            atlas._entries[fileName] = new NineSliceEntry(image, border[0], border[1], border[2], border[3]);
        }

        return atlas;
    }

    public bool TryDraw(SKCanvas canvas, string spriteName, LayoutRect dest, SKColor? tint = null)
    {
        if (!_entries.TryGetValue(spriteName, out NineSliceEntry? entry) || dest.IsEmpty)
            return false;

        var dstRect = new SKRect(dest.X, dest.Y, dest.Right, dest.Bottom);

        using var paint = new SKPaint
        {
            IsAntialias = true,
            FilterQuality = SKFilterQuality.Low
        };
        if (tint.HasValue)
            paint.ColorFilter = SKColorFilter.CreateBlendMode(tint.Value, SKBlendMode.Modulate);

        canvas.DrawImageNinePatch(entry.Image, entry.Center, dstRect, paint);
        return true;
    }

    private static string FindUiAssetsDirectory()
    {
        string[] roots = { Environment.CurrentDirectory, AppContext.BaseDirectory };
        foreach (string start in roots)
        {
            DirectoryInfo? dir = new DirectoryInfo(start);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "VikingLib", "assets", "ui");
                if (File.Exists(Path.Combine(candidate, "nine_slice_manifest.json")))
                    return candidate;
                dir = dir.Parent;
            }
        }
        throw new DirectoryNotFoundException("Could not locate VikingLib/assets/ui/nine_slice_manifest.json from working or app directory.");
    }

    public void Dispose()
    {
        foreach (NineSliceEntry entry in _entries.Values)
            entry.Dispose();
        _entries.Clear();
    }
}
