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

    public List<PlanningTargetItemDto> ListTargets()
    {
        var list = new List<PlanningTargetItemDto>
        {
            new()
            {
                Id = "studio",
                Label = "Studio",
                Group = "Studio",
                HasIcon = false,
                HasRoadmap = File.Exists(Path.Combine(_locator.WorkspaceRoot, "ROADMAP.md")),
                HasBacklog = File.Exists(Path.Combine(_locator.WorkspaceRoot, "BACKLOG.md"))
            }
        };

        var suite = _locator.LoadSuite();
        foreach (var mod in suite.Mods)
        {
            var modDir = _locator.GetModDir(mod.Name);
            list.Add(new PlanningTargetItemDto
            {
                Id = $"mod:{mod.Name}",
                Label = mod.Name,
                Group = "Mod",
                HasIcon = File.Exists(Path.Combine(modDir, "icon.png")),
                HasRoadmap = File.Exists(Path.Combine(modDir, "ROADMAP.md")),
                HasBacklog = File.Exists(Path.Combine(modDir, "BACKLOG.md"))
            });
        }

        return list;
    }

    public PlanningPairResponse GetPair(string targetId)
    {
        var (label, hasIcon, roadmapRel, backlogRel) = ResolvePairPaths(targetId);
        var rmFull = Path.Combine(_locator.WorkspaceRoot, roadmapRel.Replace('/', Path.DirectorySeparatorChar));
        var blFull = Path.Combine(_locator.WorkspaceRoot, backlogRel.Replace('/', Path.DirectorySeparatorChar));

        var rmExists = File.Exists(rmFull);
        var blExists = File.Exists(blFull);

        return new PlanningPairResponse
        {
            Id = targetId,
            Label = label,
            HasIcon = hasIcon,
            RoadmapPath = roadmapRel,
            RoadmapExists = rmExists,
            RoadmapMarkdown = rmExists ? File.ReadAllText(rmFull) : string.Empty,
            BacklogPath = backlogRel,
            BacklogExists = blExists,
            BacklogMarkdown = blExists ? File.ReadAllText(blFull) : string.Empty
        };
    }

    public PlanningPairResponse SavePair(string targetId, SavePlanningRequest req)
    {
        var (_, _, roadmapRel, backlogRel) = ResolvePairPaths(targetId);
        var utf8 = new UTF8Encoding(false);

        if (req.RoadmapMarkdown != null)
        {
            var rmFull = Path.Combine(_locator.WorkspaceRoot, roadmapRel.Replace('/', Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(req.RoadmapMarkdown))
            {
                if (File.Exists(rmFull)) File.Delete(rmFull);
            }
            else
            {
                var dir = Path.GetDirectoryName(rmFull);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(rmFull, req.RoadmapMarkdown, utf8);
            }
        }

        if (req.BacklogMarkdown != null)
        {
            var blFull = Path.Combine(_locator.WorkspaceRoot, backlogRel.Replace('/', Path.DirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(req.BacklogMarkdown))
            {
                if (File.Exists(blFull)) File.Delete(blFull);
            }
            else
            {
                var dir = Path.GetDirectoryName(blFull);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(blFull, req.BacklogMarkdown, utf8);
            }
        }

        return GetPair(targetId);
    }

    private (string Label, bool HasIcon, string RoadmapRel, string BacklogRel) ResolvePairPaths(string targetId)
    {
        if (string.Equals(targetId, "studio", StringComparison.OrdinalIgnoreCase))
        {
            return ("Studio", false, "ROADMAP.md", "BACKLOG.md");
        }

        if (targetId.StartsWith("mod:", StringComparison.OrdinalIgnoreCase))
        {
            var modName = targetId[4..];
            var suite = _locator.LoadSuite();
            var mod = suite.Mods.FirstOrDefault(m => string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase));
            if (mod != null)
            {
                var hasIcon = File.Exists(Path.Combine(_locator.GetModDir(mod.Name), "icon.png"));
                return (mod.Name, hasIcon, $"mods/{mod.Name}/ROADMAP.md", $"mods/{mod.Name}/BACKLOG.md");
            }
        }

        throw new KeyNotFoundException($"Unknown planning target '{targetId}'.");
    }
}
