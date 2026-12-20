using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class SuiteStateService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly WorkspaceLocator _locator;
    private readonly ConcurrentDictionary<string, string?> _tsCache = new(StringComparer.OrdinalIgnoreCase);
    private DateTime? _tsLastUpdatedUtc;
    private bool _tsOffline;
    private readonly SemaphoreSlim _tsLock = new(1, 1);

    public SuiteStateService(WorkspaceLocator locator)
    {
        _locator = locator;
    }

    public ModManifest? ReadManifest(string modName)
    {
        var path = Path.Combine(_locator.GetModDir(modName), "manifest.json");
        if (!File.Exists(path)) return null;
        try
        {
            var raw = File.ReadAllText(path);
            return JsonSerializer.Deserialize<ModManifest>(raw, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    public Dictionary<string, List<string>> ComputeDependents(SuiteDefinition suite)
    {
        var map = suite.Mods.ToDictionary(m => m.Name, _ => new List<string>(), StringComparer.OrdinalIgnoreCase);
        foreach (var mod in suite.Mods)
        {
            foreach (var dep in mod.HardDeps.Concat(mod.SoftDeps).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (map.TryGetValue(dep, out var list))
                {
                    list.Add(mod.Name);
                }
            }
        }
        return map;
    }

    public async Task RefreshThunderstoreCacheAsync(bool force)
    {
        await _tsLock.WaitAsync();
        try
        {
            if (!force && _tsLastUpdatedUtc.HasValue && (DateTime.UtcNow - _tsLastUpdatedUtc.Value).TotalMinutes < 10)
            {
                return;
            }

            var suite = _locator.LoadSuite();
            var anySuccess = false;
            var tasks = suite.Mods.Select(async mod =>
            {
                try
                {
                    var url = $"https://thunderstore.io/api/experimental/package/{suite.Team}/{mod.Name}/";
                    using var resp = await Http.GetAsync(url);
                    if (resp.StatusCode == System.Net.HttpStatusCode.NotFound)
                    {
                        _tsCache[mod.Name] = null;
                        anySuccess = true;
                        return;
                    }
                    if (!resp.IsSuccessStatusCode) return;

                    var json = await resp.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("latest", out var latest) &&
                        latest.TryGetProperty("version_number", out var verProp))
                    {
                        _tsCache[mod.Name] = verProp.GetString();
                        anySuccess = true;
                    }
                }
                catch
                {
                    // Offline or timeout — preserve previous cached value if any
                }
            });

            await Task.WhenAll(tasks);
            _tsOffline = !anySuccess;
            if (anySuccess)
            {
                _tsLastUpdatedUtc = DateTime.UtcNow;
            }
        }
        finally
        {
            _tsLock.Release();
        }
    }

    public string? GetCachedThunderstoreVersion(string modName) =>
        _tsCache.TryGetValue(modName, out var v) ? v : null;

    public async Task<OverviewResponse> GetOverviewAsync(string? profileOverride, bool refreshThunderstore)
    {
        await RefreshThunderstoreCacheAsync(refreshThunderstore);

        var suite = _locator.LoadSuite();
        var (_, activeProfile) = _locator.ReadEnvironmentProps();
        var profile = string.IsNullOrWhiteSpace(profileOverride) ? activeProfile : profileOverride;
        var profileDir = _locator.GetProfileDir(profile);
        var pluginsDir = Path.Combine(profileDir, "BepInEx", "plugins");
        var cfgDir = Path.Combine(profileDir, "BepInEx", "config");

        var dependentsMap = ComputeDependents(suite);
        var savedDesired = _locator.LoadProfileDesiredMods(profile);
        var desiredSet = savedDesired != null
            ? new HashSet<string>(savedDesired, StringComparer.OrdinalIgnoreCase)
            : null;
        var items = new List<ModOverviewItem>();

        for (int i = 0; i < suite.Mods.Count; i++)
        {
            var mod = suite.Mods[i];
            var modDir = _locator.GetModDir(mod.Name);
            var manifest = ReadManifest(mod.Name);
            var localVer = manifest?.VersionNumber ?? "0.0.0";
            var tsVer = GetCachedThunderstoreVersion(mod.Name);

            var (lastTag, commitsSinceTag, dirtyFiles, _, _) = GetGitModStatus(mod.Name);
            var hasUnreleased = HasNonEmptyUnreleased(mod.Name);
            var verAhead = !string.IsNullOrEmpty(tsVer) && CompareVersions(localVer, tsVer) > 0;
            var hasChanges = dirtyFiles > 0 || commitsSinceTag > 0 || hasUnreleased || verAhead;

            var localPluginDir = Path.Combine(pluginsDir, mod.Name);
            var localDllPath = Path.Combine(localPluginDir, $"{mod.Name}.dll");
            var tsPluginDir = Path.Combine(pluginsDir, $"{suite.Team}-{mod.Name}");
            var hasLocal = Directory.Exists(localPluginDir) && File.Exists(localDllPath);
            var hasTs = Directory.Exists(tsPluginDir);

            DateTime? dllWriteUtc = hasLocal ? File.GetLastWriteTimeUtc(localDllPath) : null;
            var deployStatus = "NotDeployed";
            if (hasLocal)
            {
                var newestSourceUtc = GetNewestSourceWriteUtc(modDir);
                deployStatus = (dllWriteUtc.HasValue && newestSourceUtc > dllWriteUtc.Value.AddSeconds(2))
                    ? "DeployedStale"
                    : "Deployed";
            }

            var deployState = DeploymentState.NotDeployed;
            if (hasLocal && hasTs)
            {
                deployState = DeploymentState.ClashBoth;
            }
            else if (hasLocal)
            {
                deployState = deployStatus == "DeployedStale"
                    ? DeploymentState.LocalDevStale
                    : DeploymentState.LocalDevCurrent;
            }
            else if (hasTs)
            {
                deployState = DeploymentState.ThunderstoreOnly;
            }

            var cfgPath = Path.Combine(cfgDir, $"{mod.Guid}.cfg");
            items.Add(new ModOverviewItem
            {
                Order = i + 1,
                Name = mod.Name,
                Guid = mod.Guid,
                Description = manifest?.Description ?? string.Empty,
                LocalVersion = localVer,
                ThunderstoreVersion = tsVer,
                VersionAheadOfThunderstore = verAhead,
                LastGitTag = lastTag,
                CommitsSinceTag = commitsSinceTag,
                DirtyFiles = dirtyFiles,
                HasUnreleasedNotes = hasUnreleased,
                HasChangesSinceRelease = hasChanges,
                HardDeps = mod.HardDeps,
                SoftDeps = mod.SoftDeps,
                Dependents = dependentsMap.TryGetValue(mod.Name, out var deps) ? deps : new List<string>(),
                DeploymentState = deployState,
                DeploymentStatus = deployStatus,
                HasThunderstoreCopy = hasTs,
                DesiredDeployed = desiredSet != null ? desiredSet.Contains(mod.Name) : hasLocal,
                HasIcon = File.Exists(Path.Combine(modDir, "icon.png")),
                HasLocalDevFolder = hasLocal,
                HasThunderstoreFolder = hasTs,
                LocalDllWriteTimeUtc = dllWriteUtc,
                HasCfgFile = File.Exists(cfgPath),
                HasRoadmap = File.Exists(Path.Combine(modDir, "ROADMAP.md"))
            });
        }

        return new OverviewResponse
        {
            WorkspaceRoot = _locator.WorkspaceRoot,
            RepoUrl = suite.Repo,
            ActiveProfile = profile,
            ThunderstoreLastUpdated = _tsLastUpdatedUtc?.ToString("o"),
            ThunderstoreOffline = _tsOffline,
            Profiles = _locator.ListProfiles(),
            Mods = items
        };
    }

    public ApplyProfileResponse ApplyProfilePlan(string profile, List<string> desiredMods, bool rebuild, JobRunnerService jobs)
    {
        var suite = _locator.LoadSuite();
        var modMap = suite.Mods.ToDictionary(m => m.Name, m => m, StringComparer.OrdinalIgnoreCase);

        // Expand transitive hard dependencies so enabled mods always stay valid
        var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>(desiredMods.Where(m => modMap.ContainsKey(m)));
        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!expanded.Add(cur)) continue;
            foreach (var dep in modMap[cur].HardDeps)
            {
                if (modMap.ContainsKey(dep)) queue.Enqueue(dep);
            }
        }

        var orderedBuild = suite.Mods
            .Where(m => expanded.Contains(m.Name))
            .Select(m => m.Name)
            .ToList();

        _locator.SetActiveProfile(profile);
        _locator.SaveProfileDesiredMods(profile, orderedBuild);

        var removed = new List<string>();
        foreach (var mod in suite.Mods)
        {
            if (!expanded.Contains(mod.Name) && RemoveLocalDeployment(mod.Name, profile))
            {
                removed.Add(mod.Name);
            }
        }

        JobInfo? buildJob = null;
        if (orderedBuild.Count > 0)
        {
            var title = rebuild
                ? $"Rebuild Profile {profile} ({orderedBuild.Count} mod(s), parallel)"
                : $"Apply & Build Profile {profile} ({orderedBuild.Count} mod(s), parallel)";
            var target = rebuild ? "Rebuild" : "Build";
            var auditScript = Path.Combine(_locator.WorkspaceRoot, ".agent", "plugins", "valheim-modding", "scripts", "inspect-assembly.ps1");

            buildJob = jobs.StartCustomJob(title, async log =>
            {
                var sw = Stopwatch.StartNew();
                var tempProj = Path.Combine(Path.GetTempPath(), $"dv_profile_{Guid.NewGuid():N}.proj");
                try
                {
                    var itemsXml = string.Join("\n", orderedBuild.Select(name =>
                    {
                        var csproj = Path.Combine(_locator.GetModDir(name), $"{name}.csproj");
                        return $"    <ModProj Include=\"{System.Security.SecurityElement.Escape(csproj)}\" />";
                    }));

                    var projXml = $"""
                        <Project>
                          <ItemGroup>
                        {itemsXml}
                          </ItemGroup>
                          <Target Name="BuildAll">
                            <MSBuild Projects="@(ModProj)" BuildInParallel="true" Targets="{target}" Properties="Configuration=Debug;Profile={System.Security.SecurityElement.Escape(profile)}" />
                          </Target>
                        </Project>
                        """;
                    await File.WriteAllTextAsync(tempProj, projXml, new System.Text.UTF8Encoding(false));

                    log($"> Parallel MSBuild {target} ({orderedBuild.Count} mods) -> {profile}");
                    var psi = new ProcessStartInfo
                    {
                        FileName = _locator.DotnetExe,
                        Arguments = $"msbuild \"{tempProj}\" -t:BuildAll -m -nologo -v:minimal",
                        WorkingDirectory = _locator.WorkspaceRoot,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };
                    _locator.ApplyDotnetEnv(psi);

                    using (var proc = new Process { StartInfo = psi })
                    {
                        proc.OutputDataReceived += (_, e) => { if (e.Data != null) log(e.Data); };
                        proc.ErrorDataReceived += (_, e) => { if (e.Data != null) log($"[ERR] {e.Data}"); };
                        proc.Start();
                        proc.BeginOutputReadLine();
                        proc.BeginErrorReadLine();
                        await proc.WaitForExitAsync();
                        if (proc.ExitCode != 0)
                        {
                            log($"[FAILED] Parallel MSBuild exited with code {proc.ExitCode}.");
                            return proc.ExitCode;
                        }
                    }

                    log($"[Build OK] Completed in {sw.Elapsed.TotalSeconds:F1}s.");

                    if (File.Exists(auditScript))
                    {
                        log($"> Running parallel -AuditMod checks ({orderedBuild.Count} mods)...");
                        var auditFailed = 0;
                        using var gate = new SemaphoreSlim(4);
                        var auditTasks = orderedBuild.Select(async name =>
                        {
                            await gate.WaitAsync();
                            try
                            {
                                var dll = Path.Combine(_locator.GetModDir(name), "bin", "Debug", "netstandard2.1", $"{name}.dll");
                                if (!File.Exists(dll)) return;

                                var apsi = new ProcessStartInfo
                                {
                                    FileName = "powershell.exe",
                                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{auditScript}\" -AuditMod \"{dll}\" -Quiet",
                                    WorkingDirectory = _locator.WorkspaceRoot,
                                    RedirectStandardOutput = true,
                                    RedirectStandardError = true,
                                    UseShellExecute = false,
                                    CreateNoWindow = true
                                };
                                _locator.ApplyDotnetEnv(apsi);
                                using var aproc = Process.Start(apsi);
                                if (aproc == null) return;
                                var aout = await aproc.StandardOutput.ReadToEndAsync();
                                var aerr = await aproc.StandardError.ReadToEndAsync();
                                await aproc.WaitForExitAsync();
                                var summary = (aout + "\n" + aerr)
                                    .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                                    .LastOrDefault() ?? (aproc.ExitCode == 0 ? $"✓ {name}.dll passed" : $"✖ {name}.dll failed");
                                log(summary);
                                if (aproc.ExitCode != 0) Interlocked.Increment(ref auditFailed);
                            }
                            finally
                            {
                                gate.Release();
                            }
                        });
                        await Task.WhenAll(auditTasks);
                        if (auditFailed > 0)
                        {
                            log($"[Audit FAILED] {auditFailed} mod(s) reported static audit errors.");
                            return 1;
                        }
                    }

                    log($"[Total] Build + Deploy + Audit finished in {sw.Elapsed.TotalSeconds:F1}s.");
                    return 0;
                }
                finally
                {
                    try { if (File.Exists(tempProj)) File.Delete(tempProj); } catch { }
                }
            });
        }

        return new ApplyProfileResponse
        {
            Profile = profile,
            RemovedMods = removed,
            BuildOrder = orderedBuild,
            BuildJob = buildJob
        };
    }

    public bool RemoveLocalDeployment(string modName, string profile)
    {
        var pluginsDir = Path.Combine(_locator.GetProfileDir(profile), "BepInEx", "plugins");
        var localPluginDir = Path.Combine(pluginsDir, modName);
        if (!Directory.Exists(localPluginDir)) return false;

        Directory.Delete(localPluginDir, recursive: true);
        return true;
    }

    public int RemoveAllLocalDeployments(string profile)
    {
        var suite = _locator.LoadSuite();
        var count = 0;
        foreach (var mod in suite.Mods)
        {
            if (RemoveLocalDeployment(mod.Name, profile))
            {
                count++;
            }
        }
        return count;
    }

    public bool HasNonEmptyUnreleased(string modName)
    {
        var path = Path.Combine(_locator.GetModDir(modName), "changelogs", "unreleased.md");
        if (!File.Exists(path)) return false;
        var text = File.ReadAllText(path).Trim();
        return !string.IsNullOrWhiteSpace(text);
    }

    public (string? LastTag, int CommitsSinceTag, int DirtyFiles, List<string> RecentCommits, List<string> ChangedFiles)
        GetGitModStatus(string modName)
    {
        var relModPath = $"mods/{modName}";
        var lastTagOut = RunGit($"tag -l \"{modName}/v*\" --sort=-v:refname");
        var lastTag = lastTagOut.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l))?.Trim();

        var dirtyLines = RunGit($"status --porcelain -- \"{relModPath}\"")
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Where(l => !l.EndsWith("changelogs/unreleased.md", StringComparison.OrdinalIgnoreCase))
            .ToList();

        List<string> commits;
        List<string> changedFiles;
        if (!string.IsNullOrWhiteSpace(lastTag))
        {
            commits = RunGit($"log {lastTag}..HEAD --oneline -n 20 -- \"{relModPath}\"")
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();
            changedFiles = RunGit($"diff --name-only {lastTag}..HEAD -- \"{relModPath}\"")
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();
        }
        else
        {
            commits = RunGit($"log --oneline -n 8 -- \"{relModPath}\"")
                .Where(l => !string.IsNullOrWhiteSpace(l))
                .ToList();
            changedFiles = new List<string>();
        }

        foreach (var d in dirtyLines)
        {
            var file = d.Length > 3 ? d[3..].Trim() : d.Trim();
            if (!changedFiles.Contains(file, StringComparer.OrdinalIgnoreCase))
            {
                changedFiles.Add($"{file} (uncommitted)");
            }
        }

        var commitsCount = !string.IsNullOrWhiteSpace(lastTag) ? commits.Count : 0;
        return (lastTag, commitsCount, dirtyLines.Count, commits, changedFiles);
    }

    public List<string> RunGit(string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                WorkingDirectory = _locator.WorkspaceRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc == null) return new List<string>();
            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(5000);
            return output
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
                .Where(l => l.Length > 0)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static DateTime GetNewestSourceWriteUtc(string modDir)
    {
        var newest = DateTime.MinValue;
        try
        {
            var srcDir = Path.Combine(modDir, "src");
            if (Directory.Exists(srcDir))
            {
                foreach (var f in Directory.EnumerateFiles(srcDir, "*.cs", SearchOption.AllDirectories))
                {
                    var t = File.GetLastWriteTimeUtc(f);
                    if (t > newest) newest = t;
                }
            }
            foreach (var csproj in Directory.EnumerateFiles(modDir, "*.csproj", SearchOption.TopDirectoryOnly))
            {
                var t = File.GetLastWriteTimeUtc(csproj);
                if (t > newest) newest = t;
            }
        }
        catch
        {
            // ignore IO race
        }
        return newest;
    }

    public static int CompareVersions(string a, string b)
    {
        if (Version.TryParse(a.Split('-')[0], out var va) &&
            Version.TryParse(b.Split('-')[0], out var vb))
        {
            return va.CompareTo(vb);
        }
        return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
    }

    public static string BumpVersion(string current, string bump)
    {
        if (!Version.TryParse(current.Split('-')[0], out var v))
        {
            return current;
        }
        var major = Math.Max(0, v.Major);
        var minor = Math.Max(0, v.Minor);
        var build = Math.Max(0, v.Build);
        return bump switch
        {
            "Major" => $"{major + 1}.0.0",
            "Minor" => $"{major}.{minor + 1}.0",
            "Patch" => $"{major}.{minor}.{build + 1}",
            _ => current
        };
    }
}
