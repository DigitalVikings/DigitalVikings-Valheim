using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class ReleaseAndChangelogService
{
    private readonly WorkspaceLocator _locator;
    private readonly SuiteStateService _suiteState;
    private readonly JobRunnerService _jobs;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, ReleaseRunStateDto> _runs = new();

    public ReleaseAndChangelogService(
        WorkspaceLocator locator,
        SuiteStateService suiteState,
        JobRunnerService jobs)
    {
        _locator = locator;
        _suiteState = suiteState;
        _jobs = jobs;
    }

    public List<ChangelogEntryDto> GetChangelogs(string? modFilter)
    {
        var suite = _locator.LoadSuite();
        var entries = new List<ChangelogEntryDto>();

        foreach (var mod in suite.Mods)
        {
            if (!string.IsNullOrWhiteSpace(modFilter) &&
                !string.Equals(mod.Name, modFilter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var clDir = Path.Combine(_locator.GetModDir(mod.Name), "changelogs");
            if (!Directory.Exists(clDir)) continue;

            var unreleasedPath = Path.Combine(clDir, "unreleased.md");
            if (File.Exists(unreleasedPath))
            {
                var raw = File.ReadAllText(unreleasedPath).Trim();
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    entries.Add(new ChangelogEntryDto
                    {
                        ModName = mod.Name,
                        Version = "unreleased",
                        Date = null,
                        IsUnreleased = true,
                        FilePath = Path.GetRelativePath(_locator.WorkspaceRoot, unreleasedPath).Replace('\\', '/'),
                        Markdown = raw
                    });
                }
            }

            foreach (var file in Directory.GetFiles(clDir, "v*.md"))
            {
                var raw = File.ReadAllText(file).Trim();
                var baseName = Path.GetFileNameWithoutExtension(file);
                var version = baseName.TrimStart('v');
                string? date = null;

                var headerMatch = Regex.Match(raw, @"##\s*\[[^\]]+\]\s*-\s*(\d{4}-\d{2}-\d{2})");
                if (headerMatch.Success)
                {
                    date = headerMatch.Groups[1].Value;
                }
                else
                {
                    date = File.GetLastWriteTime(file).ToString("yyyy-MM-dd");
                }

                entries.Add(new ChangelogEntryDto
                {
                    ModName = mod.Name,
                    Version = version,
                    Date = date,
                    IsUnreleased = false,
                    FilePath = Path.GetRelativePath(_locator.WorkspaceRoot, file).Replace('\\', '/'),
                    Markdown = raw
                });
            }
        }

        return entries
            .OrderByDescending(e => e.IsUnreleased)
            .ThenByDescending(e => e.Date ?? "0000-00-00")
            .ThenBy(e => e.ModName, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(e => e.Version, Comparer<string>.Create(SuiteStateService.CompareVersions))
            .ToList();
    }

    public async Task<ReleaseOverviewResponse> GetReleaseCandidatesAsync()
    {
        await _suiteState.RefreshThunderstoreCacheAsync(force: false);
        var suite = _locator.LoadSuite();
        var dependentsMap = _suiteState.ComputeDependents(suite);
        var localVersions = suite.Mods.ToDictionary(
            m => m.Name,
            m => _suiteState.ReadManifest(m.Name)?.VersionNumber ?? "0.0.0",
            StringComparer.OrdinalIgnoreCase);

        var result = new List<ReleaseCandidateDto>();
        for (int i = 0; i < suite.Mods.Count; i++)
        {
            var mod = suite.Mods[i];
            var modDir = _locator.GetModDir(mod.Name);
            var manifest = _suiteState.ReadManifest(mod.Name);
            var localVer = localVersions[mod.Name];
            var tsVer = _suiteState.GetCachedThunderstoreVersion(mod.Name);
            var (lastTag, commitsSinceTag, dirtyFiles, recentCommits, changedFiles) = _suiteState.GetGitModStatus(mod.Name);

            var unreleasedPath = Path.Combine(modDir, "changelogs", "unreleased.md");
            var unreleased = File.Exists(unreleasedPath) ? File.ReadAllText(unreleasedPath) : string.Empty;
            var verAhead = !string.IsNullOrEmpty(tsVer) && SuiteStateService.CompareVersions(localVer, tsVer) > 0;

            var pinWarnings = new List<PinDriftWarning>();
            if (manifest?.Dependencies != null)
            {
                foreach (var dep in manifest.Dependencies)
                {
                    var match = Regex.Match(dep, @"^DigitalVikings-([A-Za-z0-9_]+)-(.+)$");
                    if (!match.Success) continue;
                    var depName = match.Groups[1].Value;
                    var pinned = match.Groups[2].Value;
                    if (localVersions.TryGetValue(depName, out var cur) &&
                        !string.Equals(pinned, cur, StringComparison.OrdinalIgnoreCase))
                    {
                        pinWarnings.Add(new PinDriftWarning
                        {
                            Dependency = depName,
                            PinnedVersion = pinned,
                            CurrentVersion = cur
                        });
                    }
                }
            }

            result.Add(new ReleaseCandidateDto
            {
                Order = i + 1,
                Name = mod.Name,
                Guid = mod.Guid,
                LocalVersion = localVer,
                ThunderstoreVersion = tsVer,
                LastGitTag = lastTag,
                CommitsSinceTag = commitsSinceTag,
                DirtyFiles = dirtyFiles,
                RecentCommits = recentCommits,
                ChangedFiles = changedFiles,
                UnreleasedMarkdown = unreleased,
                HasChangesSinceRelease = dirtyFiles > 0 || commitsSinceTag > 0 || !string.IsNullOrWhiteSpace(unreleased) || verAhead,
                HasIcon = File.Exists(Path.Combine(modDir, "icon.png")),
                HasReadme = File.Exists(Path.Combine(modDir, "README.md")),
                HardDeps = mod.HardDeps,
                Dependents = dependentsMap.TryGetValue(mod.Name, out var d) ? d : new List<string>(),
                PinWarnings = pinWarnings
            });
        }

        var branch = _suiteState.RunGit("branch --show-current").FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(branch)) branch = "main";

        return new ReleaseOverviewResponse
        {
            CurrentBranch = branch,
            HasTcliToken = _locator.HasThunderstoreToken(),
            Candidates = result
        };
    }

    public void SaveUnreleased(string modName, string markdown)
    {
        var modDir = _locator.GetModDir(modName);
        var clDir = Path.Combine(modDir, "changelogs");
        var path = Path.Combine(clDir, "unreleased.md");
        if (string.IsNullOrWhiteSpace(markdown))
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        Directory.CreateDirectory(clDir);
        File.WriteAllText(path, markdown, new UTF8Encoding(false));
    }

    public DryRunResponse DryRun(ReleaseStepRequest request)
    {
        var suite = _locator.LoadSuite();
        var orderMap = suite.Mods
            .Select((m, i) => (m.Name, i))
            .ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);

        var orderedItems = request.Items
            .Where(x => orderMap.ContainsKey(x.Name))
            .OrderBy(x => orderMap[x.Name])
            .ToList();

        var response = new DryRunResponse
        {
            HasTcliToken = _locator.HasThunderstoreToken()
        };

        if (orderedItems.Count == 0)
        {
            response.Checks.Add(new DryRunCheckItem { Level = "error", Mod = "Suite", Message = "No mods selected for release." });
            response.CanProceed = false;
            return response;
        }

        var targetVersions = suite.Mods.ToDictionary(
            m => m.Name,
            m => _suiteState.ReadManifest(m.Name)?.VersionNumber ?? "0.0.0",
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in orderedItems)
        {
            var cur = targetVersions[item.Name];
            var next = SuiteStateService.BumpVersion(cur, item.Bump);
            targetVersions[item.Name] = next;
            response.Targets.Add(new ResolvedReleaseTarget
            {
                Name = item.Name,
                CurrentVersion = cur,
                TargetVersion = next,
                Bump = item.Bump
            });

            var modDir = _locator.GetModDir(item.Name);
            if (!File.Exists(Path.Combine(modDir, "icon.png")))
                response.Checks.Add(new DryRunCheckItem { Level = "error", Mod = item.Name, Message = "Missing icon.png." });
            if (!File.Exists(Path.Combine(modDir, "README.md")))
                response.Checks.Add(new DryRunCheckItem { Level = "error", Mod = item.Name, Message = "Missing README.md." });

            var unreleasedPath = Path.Combine(modDir, "changelogs", "unreleased.md");
            var versionFragmentPath = Path.Combine(modDir, "changelogs", $"v{next}.md");
            var hasUnreleased = File.Exists(unreleasedPath) && !string.IsNullOrWhiteSpace(File.ReadAllText(unreleasedPath));
            var hasFragment = File.Exists(versionFragmentPath);

            if (hasUnreleased)
            {
                response.Checks.Add(new DryRunCheckItem
                {
                    Level = "ok",
                    Mod = item.Name,
                    Message = $"Ready to promote unreleased.md -> changelogs/v{next}.md"
                });
            }
            else if (hasFragment)
            {
                response.Checks.Add(new DryRunCheckItem
                {
                    Level = "ok",
                    Mod = item.Name,
                    Message = $"Using existing changelogs/v{next}.md"
                });
            }
            else
            {
                response.Checks.Add(new DryRunCheckItem
                {
                    Level = "error",
                    Mod = item.Name,
                    Message = $"Missing changelogs/v{next}.md and unreleased.md is empty."
                });
            }
        }

        // Pin drift check against target versions
        foreach (var item in orderedItems)
        {
            var manifest = _suiteState.ReadManifest(item.Name);
            if (manifest?.Dependencies == null) continue;
            foreach (var dep in manifest.Dependencies)
            {
                var m = Regex.Match(dep, @"^DigitalVikings-([A-Za-z0-9_]+)-(.+)$");
                if (!m.Success) continue;
                var depName = m.Groups[1].Value;
                var pinned = m.Groups[2].Value;
                if (targetVersions.TryGetValue(depName, out var tv) && !string.Equals(pinned, tv, StringComparison.OrdinalIgnoreCase))
                {
                    response.Checks.Add(new DryRunCheckItem
                    {
                        Level = request.UpdateDownstreamPins ? "warn" : "warn",
                        Mod = item.Name,
                        Message = request.UpdateDownstreamPins
                            ? $"Pin '{dep}' will be updated to DigitalVikings-{depName}-{tv} during Promote."
                            : $"Pin drift: '{dep}' lags target v{tv}."
                    });
                }
            }
        }

        if (!response.HasTcliToken)
        {
            response.Checks.Add(new DryRunCheckItem
            {
                Level = "warn",
                Mod = "Thunderstore",
                Message = "TCLI_AUTH_TOKEN is not set in environment. Steps 1–4 still work; Step 5 requires a token."
            });
        }

        response.CanProceed = response.Checks.All(c => c.Level != "error");
        return response;
    }

    public object PromoteAndBump(ReleaseStepRequest request)
    {
        var suite = _locator.LoadSuite();
        var orderMap = suite.Mods
            .Select((m, i) => (m.Name, i))
            .ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);

        var orderedItems = request.Items
            .Where(x => orderMap.ContainsKey(x.Name))
            .OrderBy(x => orderMap[x.Name])
            .ToList();

        var updatedMods = new List<object>();
        var targetVersions = suite.Mods.ToDictionary(
            m => m.Name,
            m => _suiteState.ReadManifest(m.Name)?.VersionNumber ?? "0.0.0",
            StringComparer.OrdinalIgnoreCase);

        var today = DateTime.Now.ToString("yyyy-MM-dd");
        var utf8 = new UTF8Encoding(false);

        foreach (var item in orderedItems)
        {
            var cur = targetVersions[item.Name];
            var next = SuiteStateService.BumpVersion(cur, item.Bump);
            targetVersions[item.Name] = next;

            var modDir = _locator.GetModDir(item.Name);
            var manifestPath = Path.Combine(modDir, "manifest.json");
            if (File.Exists(manifestPath))
            {
                var node = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject;
                if (node != null)
                {
                    node["version_number"] = next;
                    File.WriteAllText(manifestPath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", utf8);
                }
            }

            // Promote unreleased.md -> v<next>.md
            var clDir = Path.Combine(modDir, "changelogs");
            Directory.CreateDirectory(clDir);
            var unreleasedPath = Path.Combine(clDir, "unreleased.md");
            var versionPath = Path.Combine(clDir, $"v{next}.md");
            if (File.Exists(unreleasedPath))
            {
                var raw = File.ReadAllText(unreleasedPath).Trim();
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var content = raw.StartsWith("## [", StringComparison.Ordinal)
                        ? raw + "\n"
                        : $"## [{next}] - {today}\n\n{raw}\n";
                    File.WriteAllText(versionPath, content, utf8);
                    File.Delete(unreleasedPath);
                }
            }

            // Compose root CHANGELOG.md from v*.md
            ComposeChangelog(modDir, item.Name);

            updatedMods.Add(new { name = item.Name, previousVersion = cur, newVersion = next });
        }

        // Optionally update downstream DigitalVikings-<Dep>-<ver> pins across selected mods
        var pinsUpdated = 0;
        if (request.UpdateDownstreamPins)
        {
            foreach (var item in orderedItems)
            {
                var manifestPath = Path.Combine(_locator.GetModDir(item.Name), "manifest.json");
                if (!File.Exists(manifestPath)) continue;
                var node = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject;
                if (node?["dependencies"] is not JsonArray deps) continue;
                var changed = false;
                for (int i = 0; i < deps.Count; i++)
                {
                    var val = deps[i]?.GetValue<string>();
                    if (val == null) continue;
                    var m = Regex.Match(val, @"^DigitalVikings-([A-Za-z0-9_]+)-(.+)$");
                    if (!m.Success) continue;
                    var depName = m.Groups[1].Value;
                    var pinned = m.Groups[2].Value;
                    if (targetVersions.TryGetValue(depName, out var tv) && pinned != tv)
                    {
                        deps[i] = $"DigitalVikings-{depName}-{tv}";
                        changed = true;
                        pinsUpdated++;
                    }
                }
                if (changed)
                {
                    File.WriteAllText(manifestPath, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n", utf8);
                }
            }
        }

        return new { updatedMods, pinsUpdated };
    }

    public ReleaseRunStateDto? GetReleaseRun(string runId) =>
        _runs.TryGetValue(runId, out var r) ? r : null;

    public ReleaseRunStateDto StartReleasePipeline(ReleaseStepRequest request)
    {
        var ordered = OrderSelection(request.Items);
        var runId = Guid.NewGuid().ToString("N")[..10];
        var run = new ReleaseRunStateDto
        {
            RunId = runId,
            Status = "running",
            Steps = new List<ReleaseRunStepDto>
            {
                new() { Number = 1, Name = "Check Ready", State = "pending" },
                new() { Number = 2, Name = "Bump & Write Notes", State = "pending" },
                new() { Number = 3, Name = "Build & Zip", State = "pending" },
                new() { Number = 4, Name = "Commit, Tag & Push", State = "pending" },
                new() { Number = 5, Name = "Upload Thunderstore", State = "pending" }
            }
        };
        _runs[runId] = run;

        void SetStep(int num, string state, string? detail = null)
        {
            var s = run.Steps.First(x => x.Number == num);
            s.State = state;
            if (detail != null) s.Detail = detail;
        }

        void FailRun(int stepNum, string? mod, IEnumerable<string> errors)
        {
            SetStep(stepNum, "failed", mod != null ? $"Failed in {mod}" : "Failed");
            run.Status = "failed";
            run.FailedStep = stepNum;
            run.FailedMod = mod;
            run.ErrorSummary = errors.Where(e => !string.IsNullOrWhiteSpace(e)).Take(20).ToList();
        }

        static async Task<(int ExitCode, List<string> Lines)> RunProcessCaptureAsync(
            WorkspaceLocator locator, Action<string> log, string fileName, string args, string workDir)
        {
            var lines = new List<string>();
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = args,
                WorkingDirectory = workDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            locator.ApplyDotnetEnv(psi);
            using var proc = new System.Diagnostics.Process { StartInfo = psi };
            proc.OutputDataReceived += (_, e) => { if (e.Data != null) { lock (lines) lines.Add(e.Data); log(e.Data); } };
            proc.ErrorDataReceived += (_, e) => { if (e.Data != null) { lock (lines) lines.Add(e.Data); log($"[ERR] {e.Data}"); } };
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            await proc.WaitForExitAsync();
            return (proc.ExitCode, lines);
        }

        static List<string> ExtractFocusedErrors(List<string> lines)
        {
            var hits = lines.Where(l =>
                l.Contains("error CS", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("Build FAILED", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("CRITICAL", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("Audit", StringComparison.OrdinalIgnoreCase) && l.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("Missing", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("error:", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("fatal:", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("Exception", StringComparison.OrdinalIgnoreCase) ||
                l.Contains("throw", StringComparison.OrdinalIgnoreCase)).ToList();
            return hits.Count > 0 ? hits.Take(16).ToList() : lines.TakeLast(12).ToList();
        }

        var job = _jobs.StartCustomJob($"Release Pipeline ({ordered.Count} mod(s))", async log =>
        {
            // Step 1: Check Ready
            SetStep(1, "running", "Validating…");
            log("> Step 1/5: Check Ready (Dry Run)");
            var dry = DryRun(request);
            if (!dry.CanProceed)
            {
                var errs = dry.Checks.Where(c => c.Level == "error").Select(c => $"[{c.Mod}] {c.Message}").ToList();
                foreach (var e in errs) log($"[BLOCKER] {e}");
                FailRun(1, null, errs);
                return 1;
            }
            SetStep(1, "passed", $"{dry.Targets.Count} mod(s) ready");

            // Step 2: Bump & Write Notes
            SetStep(2, "running", "Promoting notes…");
            log("> Step 2/5: Bump & Write Notes");
            try
            {
                PromoteAndBump(request);
            }
            catch (Exception ex)
            {
                log($"[ERROR] {ex.Message}");
                FailRun(2, null, new[] { ex.Message });
                return 1;
            }
            SetStep(2, "passed", "Versions & changelogs updated");

            // Step 3: Build & Zip
            SetStep(3, "running", $"Building {ordered.Count} mod(s)…");
            log("> Step 3/5: Build, Audit & Package [Release]");
            foreach (var name in ordered)
            {
                SetStep(3, "running", $"Building {name}…");
                var modDir = _locator.GetModDir(name);
                var buildScript = Path.Combine(modDir, "build.ps1");
                var (code, lines) = await RunProcessCaptureAsync(
                    _locator, log, "powershell.exe",
                    $"-NoProfile -ExecutionPolicy Bypass -File \"{buildScript}\" -Configuration Release -Rebuild -Package",
                    modDir);
                if (code != 0)
                {
                    FailRun(3, name, ExtractFocusedErrors(lines));
                    return code;
                }
            }
            SetStep(3, "passed", $"{ordered.Count} zip(s) packaged");

            // Step 4: Commit, Tag & Push
            SetStep(4, "running", "Committing & pushing…");
            log("> Step 4/5: Git Commit, Tag & Push");
            var summary = string.Join(", ", ordered.Select(n => $"{n} v{_suiteState.ReadManifest(n)?.VersionNumber ?? "0.0.0"}"));
            var commitMsg = string.IsNullOrWhiteSpace(request.CommitMessage) ? $"Release: {summary}" : request.CommitMessage.Trim();
            var gitSteps = new List<(string Label, string Args)>
            {
                ("git add -A", "add -A"),
                ($"git commit", $"commit -m \"{commitMsg.Replace("\"", "\\\"")}\"")
            };
            foreach (var name in ordered)
            {
                var ver = _suiteState.ReadManifest(name)?.VersionNumber ?? "0.0.0";
                var tag = $"{name}/v{ver}";
                gitSteps.Add(($"git tag {tag}", $"tag -a \"{tag}\" -m \"Release {name} v{ver}\" -f"));
            }
            gitSteps.Add(("git push origin main --tags", "push origin main --tags"));

            foreach (var (label, args) in gitSteps)
            {
                log($"  $ {label}");
                var (code, lines) = await RunProcessCaptureAsync(_locator, log, "git", args, _locator.WorkspaceRoot);
                if (code != 0)
                {
                    FailRun(4, null, ExtractFocusedErrors(lines));
                    return code;
                }
            }
            SetStep(4, "passed", "Pushed & tagged on GitHub");

            // Step 5: Upload Thunderstore
            SetStep(5, "running", "Uploading via tcli…");
            log("> Step 5/5: Upload to Thunderstore");
            var pubScript = Path.Combine(_locator.WorkspaceRoot, "tools", "scripts", "publish_to_thunderstore.ps1");
            var modsArg = string.Join(",", ordered.Select(m => $"\"{m}\""));
            var (pubCode, pubLines) = await RunProcessCaptureAsync(
                _locator, log, "powershell.exe",
                $"-NoProfile -ExecutionPolicy Bypass -Command \"& '{pubScript}' -Mods @({modsArg})\"",
                _locator.WorkspaceRoot);
            if (pubCode != 0)
            {
                FailRun(5, null, ExtractFocusedErrors(pubLines));
                return pubCode;
            }
            SetStep(5, "passed", $"Published {ordered.Count} mod(s)");
            run.Status = "succeeded";
            return 0;
        });

        run.JobId = job.Id;
        return run;
    }

    public JobInfo StartBuildAndPackageJob(ReleaseStepRequest request)
    {
        var ordered = OrderSelection(request.Items);
        var cmds = ordered.Select(name =>
        {
            var buildScript = Path.Combine(_locator.GetModDir(name), "build.ps1");
            return new JobCommand
            {
                Label = $"Build, Audit & Package {name} [Release]",
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{buildScript}\" -Configuration Release -Rebuild -Package",
                WorkingDirectory = _locator.GetModDir(name)
            };
        }).ToList();

        return _jobs.StartJob($"Release Build & Package ({string.Join(", ", ordered)})", cmds);
    }

    public JobInfo StartGitPushJob(ReleaseStepRequest request)
    {
        var ordered = OrderSelection(request.Items);
        var summary = string.Join(", ", ordered.Select(n => $"{n} v{_suiteState.ReadManifest(n)?.VersionNumber ?? "0.0.0"}"));
        var commitMsg = string.IsNullOrWhiteSpace(request.CommitMessage) ? $"Release: {summary}" : request.CommitMessage.Trim();
        var escapedMsg = commitMsg.Replace("\"", "\\\"");

        var cmds = new List<JobCommand>
        {
            new() { Label = "git add -A", FileName = "git", Arguments = "add -A" },
            new() { Label = $"git commit -m \"{commitMsg}\"", FileName = "git", Arguments = $"commit -m \"{escapedMsg}\"" }
        };

        foreach (var name in ordered)
        {
            var ver = _suiteState.ReadManifest(name)?.VersionNumber ?? "0.0.0";
            var tag = $"{name}/v{ver}";
            cmds.Add(new JobCommand
            {
                Label = $"git tag -a {tag}",
                FileName = "git",
                Arguments = $"tag -a \"{tag}\" -m \"Release {name} v{ver}\" -f"
            });
        }

        cmds.Add(new JobCommand
        {
            Label = "git push origin main --tags",
            FileName = "git",
            Arguments = "push origin main --tags"
        });

        return _jobs.StartJob($"Git Commit, Tag & Push ({ordered.Count} mod(s))", cmds);
    }

    public JobInfo StartPublishJob(ReleaseStepRequest request)
    {
        var ordered = OrderSelection(request.Items);
        var pubScript = Path.Combine(_locator.WorkspaceRoot, "tools", "scripts", "publish_to_thunderstore.ps1");
        var modsArg = string.Join(",", ordered.Select(m => $"\"{m}\""));
        var cmds = new List<JobCommand>
        {
            new()
            {
                Label = $"Publish to Thunderstore: {string.Join(", ", ordered)}",
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -Command \"& '{pubScript}' -Mods @({modsArg})\""
            }
        };
        return _jobs.StartJob($"Thunderstore Publish ({ordered.Count} mod(s))", cmds);
    }

    private List<string> OrderSelection(List<ReleaseSelectionItem> items)
    {
        var suite = _locator.LoadSuite();
        var orderMap = suite.Mods
            .Select((m, i) => (m.Name, i))
            .ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);

        return items
            .Where(x => orderMap.ContainsKey(x.Name))
            .OrderBy(x => orderMap[x.Name])
            .Select(x => x.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ComposeChangelog(string modDir, string modName)
    {
        var clDir = Path.Combine(modDir, "changelogs");
        if (!Directory.Exists(clDir)) return;

        var files = Directory.GetFiles(clDir, "v*.md")
            .Select(f => (File: f, Ver: Path.GetFileNameWithoutExtension(f).TrimStart('v'), Raw: File.ReadAllText(f).Trim()))
            .OrderByDescending(x => x.Ver, Comparer<string>.Create(SuiteStateService.CompareVersions))
            .ToList();

        if (files.Count == 0) return;

        var sb = new StringBuilder();
        sb.AppendLine("# Changelog");
        sb.AppendLine();
        sb.AppendLine($"All notable changes to **{modName}** will be documented in this file.");
        sb.AppendLine();
        sb.AppendLine(string.Join("\n\n", files.Select(x => x.Raw)));
        File.WriteAllText(Path.Combine(modDir, "CHANGELOG.md"), sb.ToString(), new UTF8Encoding(false));
    }
}
