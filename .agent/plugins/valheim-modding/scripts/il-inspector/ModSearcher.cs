using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using Mono.Cecil;

namespace ValheimILInspector
{
    public class PackageInfo
    {
        public string Owner { get; set; } = "";
        public string Name { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Description { get; set; } = "";
        public string LatestVersion { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public int TotalDownloads { get; set; }
        public int RatingScore { get; set; }
        public List<string> Categories { get; set; } = new();
        public bool IsDeprecated { get; set; }
        public DateTime DateUpdated { get; set; }
    }

    public static class ModSearcher
    {
        private static readonly string CacheDir = Path.Combine(Path.GetTempPath(), "valheim-thunderstore-cache");
        private static readonly string PackagesJsonPath = Path.Combine(CacheDir, "packages.json");
        private const string PackagesApiUrl = "https://thunderstore.io/c/valheim/api/v1/package/";

        public static void EnsureCache(bool forceRefresh = false)
        {
            Directory.CreateDirectory(CacheDir);
            bool needsDownload = forceRefresh || !File.Exists(PackagesJsonPath);
            if (!needsDownload)
            {
                var fi = new FileInfo(PackagesJsonPath);
                if (fi.Length == 0 || DateTime.UtcNow - fi.LastWriteTimeUtc > TimeSpan.FromHours(24))
                {
                    needsDownload = true;
                }
            }

            if (needsDownload)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("[Thunderstore] Fetching package index (~35 MB compressed / ~170 MB JSON)...");
                Console.ResetColor();

                using var client = new HttpClient();
                client.Timeout = TimeSpan.FromMinutes(3);
                var response = client.GetAsync(PackagesApiUrl).GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();

                string tempFile = PackagesJsonPath + ".tmp";
                using (var fs = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    response.Content.CopyToAsync(fs).GetAwaiter().GetResult();
                }

                if (File.Exists(PackagesJsonPath)) File.Delete(PackagesJsonPath);
                File.Move(tempFile, PackagesJsonPath);

                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("[Thunderstore] Package index cached successfully.");
                Console.ResetColor();
            }
        }

        public static List<PackageInfo> LoadPackages(bool forceRefresh = false)
        {
            EnsureCache(forceRefresh);

            var list = new List<PackageInfo>();
            using var fs = File.OpenRead(PackagesJsonPath);
            using var doc = JsonDocument.Parse(fs);

            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                var pkg = new PackageInfo();
                if (elem.TryGetProperty("owner", out var ownerProp)) pkg.Owner = ownerProp.GetString() ?? "";
                if (elem.TryGetProperty("name", out var nameProp)) pkg.Name = nameProp.GetString() ?? "";
                if (elem.TryGetProperty("full_name", out var fullProp)) pkg.FullName = fullProp.GetString() ?? "";
                if (elem.TryGetProperty("rating_score", out var ratingProp)) pkg.RatingScore = ratingProp.GetInt32();
                if (elem.TryGetProperty("is_deprecated", out var depProp)) pkg.IsDeprecated = depProp.GetBoolean();
                if (elem.TryGetProperty("date_updated", out var dtProp) && DateTime.TryParse(dtProp.GetString(), out var dt))
                {
                    pkg.DateUpdated = dt;
                }

                if (elem.TryGetProperty("categories", out var catProp) && catProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var c in catProp.EnumerateArray())
                    {
                        var cs = c.GetString();
                        if (!string.IsNullOrEmpty(cs)) pkg.Categories.Add(cs);
                    }
                }

                if (elem.TryGetProperty("versions", out var versionsProp) && versionsProp.ValueKind == JsonValueKind.Array)
                {
                    int totalDl = 0;
                    bool firstVer = true;
                    foreach (var v in versionsProp.EnumerateArray())
                    {
                        if (v.TryGetProperty("downloads", out var dlProp)) totalDl += dlProp.GetInt32();
                        if (firstVer)
                        {
                            if (v.TryGetProperty("description", out var descProp)) pkg.Description = descProp.GetString() ?? "";
                            if (v.TryGetProperty("version_number", out var verProp)) pkg.LatestVersion = verProp.GetString() ?? "";
                            if (v.TryGetProperty("download_url", out var dlUrlProp)) pkg.DownloadUrl = dlUrlProp.GetString() ?? "";
                            firstVer = false;
                        }
                    }
                    pkg.TotalDownloads = totalDl;
                }

                list.Add(pkg);
            }

            return list;
        }

        public static int Search(string? query, string? category, int minDownloads, string? author, string sort, int limit, bool showDeprecated, bool forceRefresh)
        {
            var packages = LoadPackages(forceRefresh);

            IEnumerable<PackageInfo> filtered = packages;

            if (!showDeprecated)
            {
                filtered = filtered.Where(p => !p.IsDeprecated);
            }

            if (!string.IsNullOrEmpty(author))
            {
                filtered = filtered.Where(p => p.Owner.Equals(author, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrEmpty(category))
            {
                filtered = filtered.Where(p => p.Categories.Any(c => c.Contains(category, StringComparison.OrdinalIgnoreCase)));
            }

            if (minDownloads > 0)
            {
                filtered = filtered.Where(p => p.TotalDownloads >= minDownloads);
            }

            if (!string.IsNullOrEmpty(query))
            {
                string q = query.ToLowerInvariant();
                filtered = filtered.Where(p =>
                    p.Name.ToLowerInvariant().Contains(q) ||
                    p.Owner.ToLowerInvariant().Contains(q) ||
                    p.FullName.ToLowerInvariant().Contains(q) ||
                    p.Description.ToLowerInvariant().Contains(q) ||
                    p.Categories.Any(c => c.ToLowerInvariant().Contains(q))
                );
            }

            switch (sort.ToLowerInvariant())
            {
                case "rating":
                    filtered = filtered.OrderByDescending(p => p.RatingScore);
                    break;
                case "updated":
                    filtered = filtered.OrderByDescending(p => p.DateUpdated);
                    break;
                case "name":
                    filtered = filtered.OrderBy(p => p.Name);
                    break;
                case "downloads":
                default:
                    filtered = filtered.OrderByDescending(p => p.TotalDownloads);
                    break;
            }

            var results = filtered.Take(limit).ToList();

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"=== Thunderstore Package Search (Found {results.Count} matching packages) ===");
            Console.ResetColor();

            if (results.Count == 0)
            {
                Console.WriteLine("  No packages found matching the specified criteria.");
                return 0;
            }

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"{"Slug",-38} {"Ver",-8} {"Downloads",-11} {"Rating",-8} {"Categories",-22} {"Description"}");
            Console.WriteLine(new string('-', 120));
            Console.ResetColor();

            foreach (var p in results)
            {
                string slug = $"{p.Owner}/{p.Name}";
                if (slug.Length > 36) slug = slug.Substring(0, 33) + "...";

                string ver = p.LatestVersion;
                if (ver.Length > 7) ver = ver.Substring(0, 7);

                string dls = FormatNumber(p.TotalDownloads);
                string rating = $"★ {p.RatingScore}";
                string cats = string.Join(",", p.Categories);
                if (cats.Length > 20) cats = cats.Substring(0, 18) + "..";

                string desc = p.Description.Replace("\r", " ").Replace("\n", " ");
                if (desc.Length > 60) desc = desc.Substring(0, 57) + "...";

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write($"{slug,-38} ");
                Console.ForegroundColor = ConsoleColor.Gray;
                Console.Write($"{ver,-8} ");
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"{dls,-11} ");
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write($"{rating,-8} ");
                Console.ForegroundColor = ConsoleColor.DarkYellow;
                Console.Write($"{cats,-22} ");
                Console.ResetColor();
                Console.WriteLine(desc);
            }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("To inspect Harmony patches and architecture: inspect-assembly.ps1 -InspectMod <Author/ModName>");
            Console.ResetColor();
            return 0;
        }

        public static string ResolveAndDownloadMod(string slug)
        {
            string cleanSlug = slug.Trim('/').Replace("https://thunderstore.io/c/valheim/p/", "").Replace("https://valheim.hexium.gg/mods/", "");
            var parts = cleanSlug.Split(new[] { '/', '-' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                throw new ArgumentException($"Invalid mod slug '{slug}'. Expected 'Author/ModName' or 'Author-ModName'.");
            }

            string author = parts[0];
            string modName = parts[1];
            string modDir = Path.Combine(CacheDir, $"{author}-{modName}");

            if (!Directory.Exists(modDir))
            {
                var packages = LoadPackages();
                var match = packages.FirstOrDefault(p =>
                    p.Owner.Equals(author, StringComparison.OrdinalIgnoreCase) &&
                    p.Name.Equals(modName, StringComparison.OrdinalIgnoreCase)
                );

                if (match == null)
                {
                    match = packages.FirstOrDefault(p =>
                        p.FullName.Equals($"{author}-{modName}", StringComparison.OrdinalIgnoreCase) ||
                        (p.Name.Equals(modName, StringComparison.OrdinalIgnoreCase) && p.Owner.Contains(author, StringComparison.OrdinalIgnoreCase))
                    );
                }

                if (match == null || string.IsNullOrEmpty(match.DownloadUrl))
                {
                    throw new FileNotFoundException($"Package '{author}/{modName}' not found in Thunderstore index.");
                }

                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"[Thunderstore] Downloading {match.Owner}/{match.Name} (v{match.LatestVersion})...");
                Console.ResetColor();

                Directory.CreateDirectory(modDir);
                string zipPath = Path.Combine(modDir, "package.zip");

                using var client = new HttpClient();
                using var s = client.GetStreamAsync(match.DownloadUrl).GetAwaiter().GetResult();
                using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);
                s.CopyTo(fs);
                fs.Dispose();

                ZipFile.ExtractToDirectory(zipPath, modDir, true);
                File.Delete(zipPath);
            }

            // Find mod DLL
            var dlls = Directory.GetFiles(modDir, "*.dll", SearchOption.AllDirectories)
                .Where(f => !Path.GetFileName(f).StartsWith("0Harmony", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("BepInEx", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("Mono.", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("System.", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("Unity", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("Newtonsoft", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("YamlDotNet", StringComparison.OrdinalIgnoreCase) &&
                            !Path.GetFileName(f).StartsWith("ServerSync", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (dlls.Count == 0)
            {
                dlls = Directory.GetFiles(modDir, "*.dll", SearchOption.AllDirectories).ToList();
            }

            if (dlls.Count == 0)
            {
                throw new FileNotFoundException($"No valid .dll found inside extracted package '{author}/{modName}'.");
            }

            return dlls[0];
        }

        private static string FormatNumber(int num)
        {
            if (num >= 1_000_000) return $"{num / 1_000_000.0:F1}M";
            if (num >= 1_000) return $"{num / 1_000.0:F1}k";
            return num.ToString();
        }
    }
}
