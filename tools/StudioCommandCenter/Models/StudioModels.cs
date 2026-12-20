using System.Text.Json.Serialization;

namespace StudioCommandCenter.Models;

public sealed class SuiteDefinition
{
    public string Team { get; set; } = "DigitalVikings";
    public string Repo { get; set; } = string.Empty;
    public string DefaultBranch { get; set; } = "main";
    public List<SuiteMod> Mods { get; set; } = new();
}

public sealed class SuiteMod
{
    public string Name { get; set; } = string.Empty;
    public string Guid { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Tier { get; set; } = string.Empty;
    public List<string> HardDeps { get; set; } = new();
    public List<string> SoftDeps { get; set; } = new();
    public List<string> ThunderstoreCategories { get; set; } = new();
}

public sealed class ModManifest
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("version_number")]
    public string? VersionNumber { get; set; }

    [JsonPropertyName("website_url")]
    public string? WebsiteUrl { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("dependencies")]
    public List<string>? Dependencies { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DeploymentState
{
    NotDeployed,
    LocalDevCurrent,
    LocalDevStale,
    ThunderstoreOnly,
    ClashBoth
}

public sealed class GaleProfileInfo
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int DeployedLocalCount { get; set; }
    public int ConfigFileCount { get; set; }
}

public sealed class OverviewResponse
{
    public string WorkspaceRoot { get; set; } = string.Empty;
    public string RepoUrl { get; set; } = string.Empty;
    public string ActiveProfile { get; set; } = string.Empty;
    public string? ThunderstoreLastUpdated { get; set; }
    public bool ThunderstoreOffline { get; set; }
    public List<GaleProfileInfo> Profiles { get; set; } = new();
    public List<ModOverviewItem> Mods { get; set; } = new();
}

public sealed class ModOverviewItem
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Guid { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string LocalVersion { get; set; } = string.Empty;
    public string? ThunderstoreVersion { get; set; }
    public bool VersionAheadOfThunderstore { get; set; }
    public string? LastGitTag { get; set; }
    public int CommitsSinceTag { get; set; }
    public int DirtyFiles { get; set; }
    public bool HasUnreleasedNotes { get; set; }
    public bool HasChangesSinceRelease { get; set; }
    public List<string> HardDeps { get; set; } = new();
    public List<string> SoftDeps { get; set; } = new();
    public List<string> Dependents { get; set; } = new();
    public DeploymentState DeploymentState { get; set; }
    public string DeploymentStatus { get; set; } = "NotDeployed"; // NotDeployed, DeployedStale, Deployed
    public bool HasThunderstoreCopy { get; set; }
    public bool DesiredDeployed { get; set; }
    public bool HasIcon { get; set; }
    public bool HasLocalDevFolder { get; set; }
    public bool HasThunderstoreFolder { get; set; }
    public DateTime? LocalDllWriteTimeUtc { get; set; }
    public bool HasCfgFile { get; set; }
    public bool HasRoadmap { get; set; }
}

public sealed class ProfileIntentRequest
{
    public string Profile { get; set; } = string.Empty;
    public List<string> DesiredMods { get; set; } = new();
}

public sealed class ApplyProfileRequest
{
    public string Profile { get; set; } = string.Empty;
    public List<string> DesiredMods { get; set; } = new();
    public bool Rebuild { get; set; }
}

public sealed class ApplyProfileResponse
{
    public string Profile { get; set; } = string.Empty;
    public List<string> RemovedMods { get; set; } = new();
    public List<string> BuildOrder { get; set; } = new();
    public JobInfo? BuildJob { get; set; }
}

public sealed class ConfigWorkbenchResponse
{
    public string ModName { get; set; } = string.Empty;
    public string Guid { get; set; } = string.Empty;
    public string Profile { get; set; } = string.Empty;
    public string CfgPath { get; set; } = string.Empty;
    public bool CfgExists { get; set; }
    public int TotalEntries { get; set; }
    public int DiffCount { get; set; }
    public List<string> SourceFiles { get; set; } = new();
    public List<ConfigSectionDto> Sections { get; set; } = new();
}

public sealed class ConfigSectionDto
{
    public string Name { get; set; } = string.Empty;
    public int DiffCount { get; set; }
    public List<ConfigEntryDto> Entries { get; set; } = new();
}

public sealed class ConfigEntryDto
{
    public string Section { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string ValueType { get; set; } = "String"; // Boolean, Int32, Single, Double, String, Enum, KeyboardShortcut, Complex
    public string? EnumTypeName { get; set; }
    public string? Description { get; set; }
    public int Order { get; set; }
    public bool IsAdminOnly { get; set; }
    public double? Min { get; set; }
    public double? Max { get; set; }
    public List<string>? AcceptableValues { get; set; }
    public bool HasSource { get; set; }
    public bool SourceEditable { get; set; }
    public string? SourceFile { get; set; }
    public string? SourceValue { get; set; }
    public string? SourceRawLiteral { get; set; }
    public bool HasCfg { get; set; }
    public string? CfgValue { get; set; }
    public string? CfgDefaultValue { get; set; }
    public bool IsDiff { get; set; }
}

public sealed class ConfigEntryEdit
{
    public string Section { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class SaveConfigRequest
{
    public string Profile { get; set; } = string.Empty;
    public List<ConfigEntryEdit> SourceEdits { get; set; } = new();
    public List<ConfigEntryEdit> CfgEdits { get; set; } = new();
}

public sealed class SaveConfigResult
{
    public int SourceUpdated { get; set; }
    public int CfgUpdated { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> ModifiedFiles { get; set; } = new();
}

public sealed class ReleaseOverviewResponse
{
    public string CurrentBranch { get; set; } = "main";
    public bool HasTcliToken { get; set; }
    public List<ReleaseCandidateDto> Candidates { get; set; } = new();
}

public sealed class ReleaseCandidateDto
{
    public int Order { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Guid { get; set; } = string.Empty;
    public string LocalVersion { get; set; } = string.Empty;
    public string? ThunderstoreVersion { get; set; }
    public string? LastGitTag { get; set; }
    public int CommitsSinceTag { get; set; }
    public int DirtyFiles { get; set; }
    public List<string> RecentCommits { get; set; } = new();
    public List<string> ChangedFiles { get; set; } = new();
    public string UnreleasedMarkdown { get; set; } = string.Empty;
    public bool HasChangesSinceRelease { get; set; }
    public bool HasIcon { get; set; }
    public bool HasReadme { get; set; }
    public List<string> HardDeps { get; set; } = new();
    public List<string> Dependents { get; set; } = new();
    public List<PinDriftWarning> PinWarnings { get; set; } = new();
}

public sealed class PinDriftWarning
{
    public string Dependency { get; set; } = string.Empty;
    public string PinnedVersion { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
}

public sealed class UnreleasedEditRequest
{
    public string Markdown { get; set; } = string.Empty;
}

public sealed class ReleaseSelectionItem
{
    public string Name { get; set; } = string.Empty;
    public string Bump { get; set; } = "Keep"; // Keep, Patch, Minor, Major
}

public sealed class ReleaseStepRequest
{
    public List<ReleaseSelectionItem> Items { get; set; } = new();
    public bool UpdateDownstreamPins { get; set; } = true;
    public string? CommitMessage { get; set; }
}

public sealed class DryRunCheckItem
{
    public string Level { get; set; } = "ok"; // ok, warn, error
    public string Mod { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}

public sealed class DryRunResponse
{
    public bool CanProceed { get; set; }
    public bool HasTcliToken { get; set; }
    public List<ResolvedReleaseTarget> Targets { get; set; } = new();
    public List<DryRunCheckItem> Checks { get; set; } = new();
}

public sealed class ResolvedReleaseTarget
{
    public string Name { get; set; } = string.Empty;
    public string CurrentVersion { get; set; } = string.Empty;
    public string TargetVersion { get; set; } = string.Empty;
    public string Bump { get; set; } = "Keep";
}

public sealed class ChangelogEntryDto
{
    public string ModName { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string? Date { get; set; }
    public bool IsUnreleased { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string Markdown { get; set; } = string.Empty;
}

public sealed class RoadmapItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Group { get; set; } = "Mod"; // Studio, Mod
    public string RelativePath { get; set; } = string.Empty;
    public bool Exists { get; set; }
    public DateTime? LastModifiedUtc { get; set; }
}

public sealed class RoadmapDocResponse
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string RelativePath { get; set; } = string.Empty;
    public bool Exists { get; set; }
    public string Markdown { get; set; } = string.Empty;
}

public sealed class SaveRoadmapRequest
{
    public string Markdown { get; set; } = string.Empty;
}

public sealed class PlanningTargetItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Group { get; set; } = "Mod"; // Studio, Mod
    public bool HasIcon { get; set; }
    public bool HasRoadmap { get; set; }
    public bool HasBacklog { get; set; }
}

public sealed class PlanningPairResponse
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool HasIcon { get; set; }
    public string RoadmapPath { get; set; } = string.Empty;
    public bool RoadmapExists { get; set; }
    public string RoadmapMarkdown { get; set; } = string.Empty;
    public string BacklogPath { get; set; } = string.Empty;
    public bool BacklogExists { get; set; }
    public string BacklogMarkdown { get; set; } = string.Empty;
}

public sealed class SavePlanningRequest
{
    public string? RoadmapMarkdown { get; set; }
    public string? BacklogMarkdown { get; set; }
}

public sealed class ToolCardDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? OpenUrl { get; set; }
    public string ActionLabel { get; set; } = "Run";
    public bool HasOutput { get; set; }
    public DateTime? LastGeneratedUtc { get; set; }
    public string? OutputSummary { get; set; }
    public List<string> RelatedMods { get; set; } = new();
}

public sealed class ReleaseRunStepDto
{
    public int Number { get; set; }
    public string Name { get; set; } = string.Empty;
    public string State { get; set; } = "pending"; // pending, running, passed, failed
    public string? Detail { get; set; }
}

public sealed class ReleaseRunStateDto
{
    public string RunId { get; set; } = string.Empty;
    public string JobId { get; set; } = string.Empty;
    public string Status { get; set; } = "running"; // running, succeeded, failed
    public int? FailedStep { get; set; }
    public string? FailedMod { get; set; }
    public List<string> ErrorSummary { get; set; } = new();
    public List<ReleaseRunStepDto> Steps { get; set; } = new();
}

public sealed class JobInfo
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "running"; // running, succeeded, failed
    public int? ExitCode { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public List<string> Lines { get; set; } = new();
}
