using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using StudioCommandCenter.Models;
using StudioCommandCenter.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(opts =>
{
    opts.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    opts.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    opts.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddSingleton<WorkspaceLocator>();
builder.Services.AddSingleton<JobRunnerService>();
builder.Services.AddSingleton<SuiteStateService>();
builder.Services.AddSingleton<ConfigWorkbenchService>();
builder.Services.AddSingleton<ReleaseAndChangelogService>();
builder.Services.AddSingleton<RoadmapService>();
builder.Services.AddSingleton<ToolsHubService>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

// --- Mod Cover Icons ---
app.MapGet("/api/mods/{modName}/icon", (string modName, WorkspaceLocator locator) =>
{
    var iconPath = Path.Combine(locator.GetModDir(modName), "icon.png");
    if (!File.Exists(iconPath)) return Results.NotFound();
    return Results.File(iconPath, "image/png");
});

// --- Overview & Profile Management ---
app.MapGet("/api/overview", async (string? profile, bool? refresh, SuiteStateService suite) =>
    Results.Ok(await suite.GetOverviewAsync(profile, refresh ?? false)));

app.MapPut("/api/profile/desired", (ProfileIntentRequest req, WorkspaceLocator locator) =>
{
    if (string.IsNullOrWhiteSpace(req.Profile))
        return Results.BadRequest(new { error = "Missing 'profile'." });
    locator.SaveProfileDesiredMods(req.Profile, req.DesiredMods);
    return Results.Ok(new { saved = true, profile = req.Profile, count = req.DesiredMods.Count });
});

app.MapPost("/api/profile/apply", (ApplyProfileRequest req, WorkspaceLocator locator, SuiteStateService suite, JobRunnerService jobs) =>
{
    var (_, active) = locator.ReadEnvironmentProps();
    var targetProfile = string.IsNullOrWhiteSpace(req.Profile) ? active : req.Profile;
    return Results.Ok(suite.ApplyProfilePlan(targetProfile, req.DesiredMods, req.Rebuild, jobs));
});

app.MapPost("/api/profile/active", (Dictionary<string, string> body, WorkspaceLocator locator) =>
{
    if (!body.TryGetValue("profile", out var profile) || string.IsNullOrWhiteSpace(profile))
        return Results.BadRequest(new { error = "Missing 'profile'." });
    locator.SetActiveProfile(profile);
    return Results.Ok(new { activeProfile = profile });
});

app.MapPost("/api/mods/{modName}/build", (string modName, bool? rebuild, bool? withDependents, string? profile, WorkspaceLocator locator, SuiteStateService suite, JobRunnerService jobs) =>
{
    var doRebuild = rebuild ?? false;
    var doWithDeps = withDependents ?? false;
    var suiteDef = locator.LoadSuite();
    var target = suiteDef.Mods.FirstOrDefault(m => string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase));
    if (target == null) return Results.NotFound(new { error = $"Unknown mod '{modName}'." });

    if (!string.IsNullOrWhiteSpace(profile))
    {
        locator.SetActiveProfile(profile);
    }

    var toBuild = new List<string> { target.Name };
    if (doWithDeps)
    {
        var depsMap = suite.ComputeDependents(suiteDef);
        var queue = new Queue<string>(depsMap[target.Name]);
        var seen = new HashSet<string>(toBuild, StringComparer.OrdinalIgnoreCase);
        while (queue.Count > 0)
        {
            var dep = queue.Dequeue();
            if (seen.Add(dep))
            {
                toBuild.Add(dep);
                if (depsMap.TryGetValue(dep, out var nextDeps))
                {
                    foreach (var n in nextDeps) queue.Enqueue(n);
                }
            }
        }
        var orderMap = suiteDef.Mods.Select((m, i) => (m.Name, i)).ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);
        toBuild = toBuild.OrderBy(n => orderMap[n]).ToList();
    }

    var rebuildFlag = doRebuild ? " -Rebuild" : "";
    var cmds = toBuild.Select(name =>
    {
        var modDir = locator.GetModDir(name);
        return new JobCommand
        {
            Label = $"{(doRebuild ? "Rebuild" : "Build")} & Audit {name} [Debug]",
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{Path.Combine(modDir, "build.ps1")}\" -Configuration Debug{rebuildFlag}",
            WorkingDirectory = modDir
        };
    }).ToList();

    var title = doWithDeps
        ? $"Build + Dependents ({target.Name}: {toBuild.Count} mod(s))"
        : $"{(doRebuild ? "Rebuild" : "Build")} {target.Name}";
    return Results.Ok(jobs.StartJob(title, cmds));
});

app.MapPost("/api/solution/build", (WorkspaceLocator locator, JobRunnerService jobs) =>
{
    var sln = Path.Combine(locator.WorkspaceRoot, "DigitalVikings.sln");
    return Results.Ok(jobs.StartJob("Build Full Solution (DigitalVikings.sln)", new[]
    {
        new JobCommand
        {
            Label = "dotnet build DigitalVikings.sln -c Debug",
            FileName = locator.DotnetExe,
            Arguments = $"build \"{sln}\" -c Debug --nologo"
        }
    }));
});

app.MapDelete("/api/mods/{modName}/deployment", (string modName, string? profile, WorkspaceLocator locator, SuiteStateService suite) =>
{
    var (_, active) = locator.ReadEnvironmentProps();
    var targetProfile = string.IsNullOrWhiteSpace(profile) ? active : profile;
    var removed = suite.RemoveLocalDeployment(modName, targetProfile);
    return Results.Ok(new { modName, profile = targetProfile, removed });
});

app.MapDelete("/api/deployments/local", (string? profile, WorkspaceLocator locator, SuiteStateService suite) =>
{
    var (_, active) = locator.ReadEnvironmentProps();
    var targetProfile = string.IsNullOrWhiteSpace(profile) ? active : profile;
    var removedCount = suite.RemoveAllLocalDeployments(targetProfile);
    return Results.Ok(new { profile = targetProfile, removedCount });
});

// --- Config Workbench (Roslyn) ---
app.MapGet("/api/configs/{modName}", (string modName, string? profile, WorkspaceLocator locator, ConfigWorkbenchService cfg) =>
{
    try
    {
        var (_, active) = locator.ReadEnvironmentProps();
        var targetProfile = string.IsNullOrWhiteSpace(profile) ? active : profile;
        return Results.Ok(cfg.LoadWorkbench(modName, targetProfile));
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
});

app.MapPost("/api/configs/{modName}/save", (string modName, SaveConfigRequest req, WorkspaceLocator locator, ConfigWorkbenchService cfg) =>
{
    try
    {
        if (string.IsNullOrWhiteSpace(req.Profile))
        {
            var (_, active) = locator.ReadEnvironmentProps();
            req.Profile = active;
        }
        return Results.Ok(cfg.SaveConfig(modName, req));
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
});

// --- Release Suite ---
app.MapGet("/api/release/candidates", async (ReleaseAndChangelogService rel) =>
    Results.Ok(await rel.GetReleaseCandidatesAsync()));

app.MapPut("/api/release/{modName}/unreleased", (string modName, UnreleasedEditRequest req, ReleaseAndChangelogService rel) =>
{
    rel.SaveUnreleased(modName, req.Markdown);
    return Results.Ok(new { saved = true, modName });
});

app.MapPost("/api/release/dry-run", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.DryRun(req)));

app.MapPost("/api/release/promote", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.PromoteAndBump(req)));

app.MapPost("/api/release/build-package", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.StartBuildAndPackageJob(req)));

app.MapPost("/api/release/git-push", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.StartGitPushJob(req)));

app.MapPost("/api/release/execute", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.StartReleasePipeline(req)));

app.MapGet("/api/release/run/{runId}", (string runId, ReleaseAndChangelogService rel) =>
{
    var r = rel.GetReleaseRun(runId);
    return r != null ? Results.Ok(r) : Results.NotFound();
});

app.MapPost("/api/release/publish", (ReleaseStepRequest req, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.StartPublishJob(req)));

// --- Changelogs Synthesis ---
app.MapGet("/api/changelogs", (string? mod, ReleaseAndChangelogService rel) =>
    Results.Ok(rel.GetChangelogs(mod)));

// --- Planning: Paired Roadmap + Backlog ---
app.MapGet("/api/planning", (RoadmapService rm) =>
    Results.Ok(rm.ListTargets()));

app.MapGet("/api/planning/{targetId}", (string targetId, RoadmapService rm) =>
{
    try { return Results.Ok(rm.GetPair(targetId)); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
});

app.MapPut("/api/planning/{targetId}", (string targetId, SavePlanningRequest req, RoadmapService rm) =>
{
    try { return Results.Ok(rm.SavePair(targetId, req)); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
});

// --- Tools Hub ---
app.MapGet("/api/tools", (ToolsHubService tools) =>
    Results.Ok(tools.ListTools()));

app.MapPost("/api/tools/{toolId}/run", (string toolId, string? profile, ToolsHubService tools) =>
{
    try { return Results.Ok(tools.RunTool(toolId, profile)); }
    catch (KeyNotFoundException ex) { return Results.NotFound(new { error = ex.Message }); }
});

app.MapGet("/tools/item-explorer", (ToolsHubService tools) =>
    File.Exists(tools.ItemExplorerHtmlPath)
        ? Results.File(tools.ItemExplorerHtmlPath, "text/html")
        : Results.Content("<h2>Item &amp; Mod-Impact Explorer not generated yet.</h2><p>Click <b>Regenerate</b> in Studio Command Center &rarr; Tools.</p>", "text/html"));

app.MapGet("/tools/climate-dashboard", (ToolsHubService tools) =>
    File.Exists(tools.ClimateDashboardHtmlPath)
        ? Results.File(tools.ClimateDashboardHtmlPath, "text/html")
        : Results.Content("<h2>Thermal Equilibrium Dashboard not generated yet.</h2><p>Click <b>Run Tests &amp; Regenerate</b> in Studio Command Center &rarr; Tools.</p>", "text/html"));

app.MapGet("/tools/hub-preview", (ToolsHubService tools) =>
{
    var pngs = tools.FindHubPreviewPngs();
    var sb = new StringBuilder();
    sb.Append("<!doctype html><html><head><meta charset='utf-8'><title>VikingHub UI Preview</title>");
    sb.Append("<style>body{background:#0e1218;color:#e5e7eb;font-family:system-ui,sans-serif;padding:24px;margin:0}h1{color:#d8a74a;font-size:20px;margin:0 0 16px}.card{background:#151b24;border:1px solid #263042;border-radius:10px;padding:16px;margin-bottom:16px}.card img{max-width:100%;border-radius:6px;display:block;margin-top:8px}.meta{font-size:12px;color:#94a3b8}</style></head><body>");
    sb.Append("<h1>VikingHub UI Preview</h1>");
    if (pngs.Count == 0)
    {
        sb.Append("<p class='meta'>No PNG renders found yet. Click <b>Regenerate Preview</b> in Studio Command Center &rarr; Tools.</p>");
    }
    else
    {
        for (int i = 0; i < pngs.Count; i++)
        {
            var name = Path.GetFileName(pngs[i]);
            var ts = File.GetLastWriteTime(pngs[i]).ToString("yyyy-MM-dd HH:mm:ss");
            sb.Append($"<div class='card'><div><b>{System.Net.WebUtility.HtmlEncode(name)}</b> <span class='meta'>&middot; {ts}</span></div><img src='/tools/hub-preview/img/{i}' alt='{System.Net.WebUtility.HtmlEncode(name)}'></div>");
        }
    }
    sb.Append("</body></html>");
    return Results.Content(sb.ToString(), "text/html");
});

app.MapGet("/tools/hub-preview/img/{index:int}", (int index, ToolsHubService tools) =>
{
    var pngs = tools.FindHubPreviewPngs();
    if (index < 0 || index >= pngs.Count) return Results.NotFound();
    return Results.File(pngs[index], "image/png");
});

// --- Jobs & Live SSE Log Stream ---
app.MapGet("/api/jobs", (JobRunnerService jobs) => Results.Ok(jobs.ListJobs()));

app.MapGet("/api/jobs/{id}", (string id, JobRunnerService jobs) =>
{
    var j = jobs.GetJob(id);
    return j != null ? Results.Ok(j) : Results.NotFound();
});

app.MapGet("/api/jobs/{id}/stream", async (string id, HttpContext ctx, JobRunnerService jobs) =>
{
    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.Headers.Connection = "keep-alive";

    var (initial, reader, isDone) = jobs.Subscribe(id);
    foreach (var line in initial)
    {
        await ctx.Response.WriteAsync($"data: {JsonSerializer.Serialize(new { line })}\n\n", ctx.RequestAborted);
    }
    await ctx.Response.Body.FlushAsync(ctx.RequestAborted);

    if (!isDone && reader != null)
    {
        try
        {
            await foreach (var line in reader.ReadAllAsync(ctx.RequestAborted))
            {
                if (line != null)
                {
                    await ctx.Response.WriteAsync($"data: {JsonSerializer.Serialize(new { line })}\n\n", ctx.RequestAborted);
                    await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    var finalJob = jobs.GetJob(id);
    await ctx.Response.WriteAsync($"event: done\ndata: {JsonSerializer.Serialize(new { status = finalJob?.Status ?? "unknown", exitCode = finalJob?.ExitCode })}\n\n", ctx.RequestAborted);
    await ctx.Response.Body.FlushAsync(ctx.RequestAborted);
});

app.Run();
