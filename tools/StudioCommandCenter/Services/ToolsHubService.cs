using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class ToolsHubService
{
    private readonly WorkspaceLocator _locator;
    private readonly JobRunnerService _jobs;

    public ToolsHubService(WorkspaceLocator locator, JobRunnerService jobs)
    {
        _locator = locator;
        _jobs = jobs;
    }

    public string ItemExplorerHtmlPath =>
        Path.Combine(_locator.WorkspaceRoot, "tools", "TooltipPreviewer", "preview.html");

    public string ClimateDashboardHtmlPath =>
        Path.Combine(_locator.WorkspaceRoot, "tests", "VikingClimate.Tests", "Reports", "dashboard.html");

    public string HubPreviewDir =>
        Path.Combine(_locator.WorkspaceRoot, "tools", "VikingHubPreview");

    public List<ToolCardDto> ListTools()
    {
        var itemExists = File.Exists(ItemExplorerHtmlPath);
        var climateExists = File.Exists(ClimateDashboardHtmlPath);
        var hubPngs = FindHubPreviewPngs();

        return new List<ToolCardDto>
        {
            new()
            {
                Id = "item-explorer",
                Name = "Item & Mod-Impact Explorer",
                Description = "Interactive TooltipPreviewer explorer combining VikingLib genealogy data with weapon, climate, nutrition, and skill contributors.",
                OpenUrl = "/tools/item-explorer",
                ActionLabel = "Regenerate",
                HasOutput = itemExists,
                LastGeneratedUtc = itemExists ? File.GetLastWriteTimeUtc(ItemExplorerHtmlPath) : null,
                OutputSummary = itemExists
                    ? $"{new FileInfo(ItemExplorerHtmlPath).Length / (1024.0 * 1024.0):F1} MB preview.html"
                    : "Not generated yet",
                RelatedMods = new List<string> { "VikingLib", "VikingWeapons", "VikingClimate", "VikingNutrition", "VikingSkills" }
            },
            new()
            {
                Id = "climate-dashboard",
                Name = "Thermal Equilibrium Dashboard",
                Description = "Runs VikingClimate.Tests thermal simulation fixtures and generates the interactive HTML equilibrium report.",
                OpenUrl = "/tools/climate-dashboard",
                ActionLabel = "Run Tests & Regenerate",
                HasOutput = climateExists,
                LastGeneratedUtc = climateExists ? File.GetLastWriteTimeUtc(ClimateDashboardHtmlPath) : null,
                OutputSummary = climateExists ? "dashboard.html ready" : "Not generated yet",
                RelatedMods = new List<string> { "VikingClimate" }
            },
            new()
            {
                Id = "hub-preview",
                Name = "VikingHub UI Preview",
                Description = "SkiaSharp offline renderer for VikingHub layouts and widget themes without launching Valheim.",
                OpenUrl = "/tools/hub-preview",
                ActionLabel = "Regenerate Preview",
                HasOutput = hubPngs.Count > 0,
                LastGeneratedUtc = hubPngs.Count > 0 ? hubPngs.Max(File.GetLastWriteTimeUtc) : null,
                OutputSummary = hubPngs.Count > 0 ? $"{hubPngs.Count} PNG render(s)" : "Not generated yet",
                RelatedMods = new List<string> { "VikingLib" }
            },
            new()
            {
                Id = "runtime-verify",
                Name = "Headless Server Verification",
                Description = "Boots Valheim Dedicated Server headlessly against the active Gale profile and checks BepInEx LogOutput.log for plugin or Harmony errors.",
                OpenUrl = null,
                ActionLabel = "Run Smoke Test",
                HasOutput = false,
                LastGeneratedUtc = null,
                OutputSummary = "Output streams directly to Console",
                RelatedMods = new List<string> { "All Mods" }
            }
        };
    }

    public JobInfo RunTool(string toolId, string? profile)
    {
        var (_, activeProfile) = _locator.ReadEnvironmentProps();
        var targetProfile = string.IsNullOrWhiteSpace(profile) ? activeProfile : profile;

        return toolId switch
        {
            "item-explorer" => _jobs.StartJob("Regenerate Item & Mod-Impact Explorer", new[]
            {
                new JobCommand
                {
                    Label = "dotnet run --project tools/TooltipPreviewer/TooltipPreviewer.csproj",
                    FileName = _locator.DotnetExe,
                    Arguments = "run --project \"tools\\TooltipPreviewer\\TooltipPreviewer.csproj\" --no-launch-profile"
                }
            }),
            "climate-dashboard" => _jobs.StartJob("Run VikingClimate Simulation Tests & Dashboard", new[]
            {
                new JobCommand
                {
                    Label = "dotnet test tests/VikingClimate.Tests/VikingClimate.Tests.csproj",
                    FileName = _locator.DotnetExe,
                    Arguments = "test \"tests\\VikingClimate.Tests\\VikingClimate.Tests.csproj\" --nologo"
                }
            }),
            "hub-preview" => _jobs.StartJob("Regenerate VikingHub UI Preview", new[]
            {
                new JobCommand
                {
                    Label = "dotnet run --project tools/VikingHubPreview/VikingHubPreview.csproj",
                    FileName = _locator.DotnetExe,
                    Arguments = "run --project \"tools\\VikingHubPreview\\VikingHubPreview.csproj\" --no-launch-profile"
                }
            }),
            "runtime-verify" => _jobs.StartJob($"Headless Server Verification ({targetProfile})", new[]
            {
                new JobCommand
                {
                    Label = $"verify-runtime.ps1 -Profile {targetProfile}",
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{Path.Combine(_locator.WorkspaceRoot, "tools", "scripts", "verify-runtime.ps1")}\" -Profile \"{targetProfile}\""
                }
            }),
            _ => throw new KeyNotFoundException($"Unknown tool id '{toolId}'.")
        };
    }

    public List<string> FindHubPreviewPngs()
    {
        if (!Directory.Exists(HubPreviewDir)) return new List<string>();
        return Directory.EnumerateFiles(HubPreviewDir, "*.png", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();
    }
}
