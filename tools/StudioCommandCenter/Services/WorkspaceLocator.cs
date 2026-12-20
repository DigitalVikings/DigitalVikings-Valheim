using System.Text.Json;
using System.Xml.Linq;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class WorkspaceLocator
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public string WorkspaceRoot { get; }
    public string SuiteJsonPath => Path.Combine(WorkspaceRoot, "suite.json");
    public string ModsRoot => Path.Combine(WorkspaceRoot, "mods");
    public string EnvPropsPath => Path.Combine(WorkspaceRoot, "Environment.props");
    public string ProfileIntentPath => Path.Combine(WorkspaceRoot, ".studio-profiles.json");
    public string DotnetExe { get; }
    public string GhExe { get; }
    public string TcliExe { get; }
    public string GaleProfilesRoot { get; }
    public string R2ModmanProfilesRoot { get; }

    public WorkspaceLocator()
    {
        WorkspaceRoot = FindWorkspaceRoot();

        var localDotnet = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "dotnet", "dotnet.exe");
        DotnetExe = File.Exists(localDotnet) ? localDotnet : "dotnet";

        var ghProgramFiles = @"C:\Program Files\GitHub CLI\gh.exe";
        GhExe = File.Exists(ghProgramFiles) ? ghProgramFiles : "gh";

        var tcli = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".dotnet", "tools", "tcli.exe");
        TcliExe = File.Exists(tcli) ? tcli : "tcli";

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        GaleProfilesRoot = Path.Combine(appData, "com.kesomannen.gale", "valheim", "profiles");
        R2ModmanProfilesRoot = Path.Combine(appData, "r2modmanPlus-local", "Valheim", "profiles");
    }

    private static string FindWorkspaceRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "suite.json")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
        }
        throw new InvalidOperationException("Could not locate monorepo root containing suite.json.");
    }

    public SuiteDefinition LoadSuite()
    {
        var raw = File.ReadAllText(SuiteJsonPath);
        return JsonSerializer.Deserialize<SuiteDefinition>(raw, JsonOpts)
               ?? throw new InvalidOperationException("Failed to deserialize suite.json.");
    }

    public string GetModDir(string modName) => Path.Combine(ModsRoot, modName);

    public (string ModManager, string ActiveProfile) ReadEnvironmentProps()
    {
        if (!File.Exists(EnvPropsPath))
        {
            return ("Gale", "VanillaPlus-DEV");
        }

        try
        {
            var doc = XDocument.Load(EnvPropsPath);
            var mm = doc.Descendants("ModManager").FirstOrDefault()?.Value?.Trim();
            var prof = doc.Descendants("Profile").FirstOrDefault()?.Value?.Trim()
                       ?? doc.Descendants("R2ModmanProfile").FirstOrDefault()?.Value?.Trim();
            return (
                string.IsNullOrWhiteSpace(mm) ? "Gale" : mm,
                string.IsNullOrWhiteSpace(prof) ? "VanillaPlus-DEV" : prof
            );
        }
        catch
        {
            return ("Gale", "VanillaPlus-DEV");
        }
    }

    public void SetActiveProfile(string profileName)
    {
        var clean = profileName.Trim();
        if (string.IsNullOrWhiteSpace(clean)) return;

        if (!File.Exists(EnvPropsPath))
        {
            var template = Path.Combine(WorkspaceRoot, "Environment.props.template");
            if (File.Exists(template))
            {
                File.Copy(template, EnvPropsPath);
            }
            else
            {
                throw new FileNotFoundException("Environment.props not found.");
            }
        }

        var raw = File.ReadAllText(EnvPropsPath);
        var updated = System.Text.RegularExpressions.Regex.Replace(
            raw,
            @"<Profile([^>]*)>[^<]*</Profile>",
            $"<Profile$1>{System.Security.SecurityElement.Escape(clean)}</Profile>");
        File.WriteAllText(EnvPropsPath, updated, new System.Text.UTF8Encoding(false));
    }

    public string GetProfileDir(string profileName)
    {
        var (mm, _) = ReadEnvironmentProps();
        var root = string.Equals(mm, "Gale", StringComparison.OrdinalIgnoreCase)
            ? GaleProfilesRoot
            : R2ModmanProfilesRoot;
        return Path.Combine(root, profileName);
    }

    public List<GaleProfileInfo> ListProfiles()
    {
        var (mm, active) = ReadEnvironmentProps();
        var root = string.Equals(mm, "Gale", StringComparison.OrdinalIgnoreCase)
            ? GaleProfilesRoot
            : R2ModmanProfilesRoot;

        var list = new List<GaleProfileInfo>();
        if (!Directory.Exists(root)) return list;

        var suite = LoadSuite();
        var modNames = suite.Mods.Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in Directory.GetDirectories(root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(dir);
            var pluginsDir = Path.Combine(dir, "BepInEx", "plugins");
            var cfgDir = Path.Combine(dir, "BepInEx", "config");
            var deployedCount = 0;
            if (Directory.Exists(pluginsDir))
            {
                deployedCount = Directory.GetDirectories(pluginsDir)
                    .Count(d => modNames.Contains(Path.GetFileName(d)));
            }
            var cfgCount = Directory.Exists(cfgDir)
                ? Directory.GetFiles(cfgDir, "com.digitalvikings.*.cfg").Length
                : 0;

            list.Add(new GaleProfileInfo
            {
                Name = name,
                Path = dir,
                IsActive = string.Equals(name, active, StringComparison.OrdinalIgnoreCase),
                DeployedLocalCount = deployedCount,
                ConfigFileCount = cfgCount
            });
        }

        return list;
    }

    public bool HasThunderstoreToken()
    {
        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TCLI_AUTH_TOKEN")))
            return true;
        if (OperatingSystem.IsWindows())
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TCLI_AUTH_TOKEN", EnvironmentVariableTarget.User)))
                return true;
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("TCLI_AUTH_TOKEN", EnvironmentVariableTarget.Machine)))
                return true;
        }
        return false;
    }

    public List<string>? LoadProfileDesiredMods(string profile)
    {
        if (!File.Exists(ProfileIntentPath)) return null;
        try
        {
            var raw = File.ReadAllText(ProfileIntentPath);
            var map = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(raw, JsonOpts);
            if (map == null) return null;
            foreach (var kv in map)
            {
                if (string.Equals(kv.Key, profile, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value;
                }
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    public void SaveProfileDesiredMods(string profile, IEnumerable<string> mods)
    {
        Dictionary<string, List<string>> map = new(StringComparer.OrdinalIgnoreCase);
        if (File.Exists(ProfileIntentPath))
        {
            try
            {
                var raw = File.ReadAllText(ProfileIntentPath);
                var existing = JsonSerializer.Deserialize<Dictionary<string, List<string>>>(raw, JsonOpts);
                if (existing != null)
                {
                    foreach (var kv in existing) map[kv.Key] = kv.Value;
                }
            }
            catch { }
        }

        map[profile] = mods.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
        var json = JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(ProfileIntentPath, json + "\n", new System.Text.UTF8Encoding(false));
    }

    public void ApplyDotnetEnv(System.Diagnostics.ProcessStartInfo psi)
    {
        var dotnetDir = Path.GetDirectoryName(DotnetExe);
        if (!string.IsNullOrWhiteSpace(dotnetDir) && Directory.Exists(dotnetDir))
        {
            psi.Environment["DOTNET_ROOT"] = dotnetDir;
            var path = psi.Environment.TryGetValue("Path", out var p) ? p : Environment.GetEnvironmentVariable("Path") ?? "";
            psi.Environment["Path"] = $"{dotnetDir};{path}";
        }
    }
}
