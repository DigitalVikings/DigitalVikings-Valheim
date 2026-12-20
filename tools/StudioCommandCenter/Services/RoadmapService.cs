using System.Text;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class RoadmapService
{
    private readonly WorkspaceLocator _locator;

    public RoadmapService(WorkspaceLocator locator)
    {
        _locator = locator;
    }

    public List<RoadmapItemDto> ListItems()
    {
        var list = new List<RoadmapItemDto>
        {
            MakeItem("studio:backlog", "Studio Backlog", "Studio", "BACKLOG.md"),
            MakeItem("studio:roadmap", "Suite Roadmap", "Studio", "ROADMAP.md")
        };

        var suite = _locator.LoadSuite();
        foreach (var mod in suite.Mods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(MakeItem($"mod:{mod.Name}", mod.Name, "Mod", $"mods/{mod.Name}/ROADMAP.md"));
        }

        return list;
    }

    public RoadmapDocResponse GetDocument(string id)
    {
        var item = ResolveItem(id);
        var fullPath = Path.Combine(_locator.WorkspaceRoot, item.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var exists = File.Exists(fullPath);
        var markdown = exists
            ? File.ReadAllText(fullPath)
            : $"# {item.Label} Roadmap\n\nPlanned direction and upcoming work for **{item.Label}**.\n\n## Now\n- \n\n## Next\n- \n\n## Later\n- \n";

        return new RoadmapDocResponse
        {
            Id = item.Id,
            Label = item.Label,
            RelativePath = item.RelativePath,
            Exists = exists,
            Markdown = markdown
        };
    }

    public RoadmapDocResponse SaveDocument(string id, string markdown)
    {
        var item = ResolveItem(id);
        var fullPath = Path.Combine(_locator.WorkspaceRoot, item.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(fullPath, markdown, new UTF8Encoding(false));

        return new RoadmapDocResponse
        {
            Id = item.Id,
            Label = item.Label,
            RelativePath = item.RelativePath,
            Exists = true,
            Markdown = markdown
        };
    }

    private RoadmapItemDto MakeItem(string id, string label, string group, string relPath)
    {
        var fullPath = Path.Combine(_locator.WorkspaceRoot, relPath.Replace('/', Path.DirectorySeparatorChar));
        var exists = File.Exists(fullPath);
        return new RoadmapItemDto
        {
            Id = id,
            Label = label,
            Group = group,
            RelativePath = relPath,
            Exists = exists,
            LastModifiedUtc = exists ? File.GetLastWriteTimeUtc(fullPath) : null
        };
    }

    private RoadmapItemDto ResolveItem(string id)
    {
        var item = ListItems().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        return item ?? throw new KeyNotFoundException($"Unknown roadmap document id '{id}'.");
    }
}
