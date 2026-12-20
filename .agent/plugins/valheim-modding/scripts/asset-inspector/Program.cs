using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace ValheimAssetInspector
{
    class Program
    {
        public record ManifestEntry(string AssetId, string BundleName, string AssetPath);

        static int Main(string[] args)
        {
            if (args.Length == 0 || HasFlag(args, "--help", "-h"))
            {
                PrintHelp();
                return 0;
            }

            string? auditBundlePath = GetArgValue(args, "--audit-bundle", "-ab");
            string valheimPath = GetArgValue(args, "--valheim-path", "-v") ?? FindDefaultValheimPath();
            string dataDir = Path.Combine(valheimPath, "valheim_Data");

            if (!string.IsNullOrEmpty(auditBundlePath))
            {
                string? managedDir = Directory.Exists(Path.Combine(dataDir, "Managed")) ? Path.Combine(dataDir, "Managed") : null;
                return AuditBundle(auditBundlePath, managedDir);
            }

            if (!Directory.Exists(dataDir))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Could not find valheim_Data at: {dataDir}");
                Console.ResetColor();
                return 1;
            }

            string? locQuery = GetArgValue(args, "--localization", "-l");
            string? prefabQuery = GetArgValue(args, "--prefab", "-p");
            string? searchQuery = GetArgValue(args, "--search", "-s");
            string? exportItemsPath = GetArgValue(args, "--export-items", "-ei");
            bool runBalance = HasFlag(args, "--balance", "-b");
            string category = GetArgValue(args, "--category", "-c") ?? "all";
            bool asJson = HasFlag(args, "--json", "-j");

            try
            {
                if (!string.IsNullOrEmpty(locQuery))
                {
                    SearchLocalization(dataDir, locQuery);
                    return 0;
                }

                var manifestEntries = LoadSoftRefManifests(dataDir);

                if (!string.IsNullOrEmpty(exportItemsPath))
                {
                    ExportAllItems(dataDir, manifestEntries, exportItemsPath);
                    return 0;
                }

                if (runBalance)
                {
                    ExtractBalanceData(dataDir, manifestEntries, category, asJson);
                    return 0;
                }

                if (!string.IsNullOrEmpty(prefabQuery))
                {
                    InspectPrefab(dataDir, manifestEntries, prefabQuery);
                    return 0;
                }

                if (!string.IsNullOrEmpty(searchQuery))
                {
                    SearchAssets(dataDir, manifestEntries, searchQuery);
                    return 0;
                }

                PrintHelp();
                return 0;
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Asset inspection failed: {ex.Message}");
                Console.ResetColor();
                return 1;
            }
        }

        static List<ManifestEntry> LoadSoftRefManifests(string dataDir)
        {
            var results = new List<ManifestEntry>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string softRefDir = Path.Combine(dataDir, "StreamingAssets", "SoftRef");

            foreach (string fileName in new[] { "manifest", "manifest_extended" })
            {
                string path = Path.Combine(softRefDir, fileName);
                if (!File.Exists(path)) continue;

                using var reader = new StreamReader(path, Encoding.UTF8);
                string? line;
                string? curId = null, curBundle = null;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("- asset ID:"))
                    {
                        curId = line.Substring(11).Trim();
                    }
                    else if (line.StartsWith("  bundle:"))
                    {
                        curBundle = line.Substring(9).Trim();
                    }
                    else if (line.StartsWith("  path in bundle:") && curId != null && curBundle != null)
                    {
                        string assetPath = line.Substring(17).Trim();
                        if (seenPaths.Add(assetPath))
                        {
                            results.Add(new ManifestEntry(curId, curBundle, assetPath));
                        }
                        curId = null;
                        curBundle = null;
                    }
                }
            }

            return results;
        }

        static void SearchAssets(string dataDir, List<ManifestEntry> entries, string query)
        {
            var matches = entries
                .Where(e => e.AssetPath.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => !e.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                .ThenBy(e => e.AssetPath)
                .ToList();

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== SoftRef Asset Search: '{query}' ({matches.Count} matches) ===");
            Console.ResetColor();

            foreach (var m in matches.Take(60))
            {
                string fileName = Path.GetFileNameWithoutExtension(m.AssetPath);
                Console.ForegroundColor = m.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ? ConsoleColor.Green : ConsoleColor.Gray;
                Console.Write($"  {fileName,-32}");
                Console.ResetColor();
                Console.WriteLine($" [{m.BundleName}] {m.AssetPath}");
            }

            if (matches.Count > 60)
            {
                Console.WriteLine($"  ... and {matches.Count - 60} more. Narrow your query or use -Prefab <ExactName> to inspect a prefab.");
            }

            // If there are <= 5 weapon/item prefabs matched, also dump their ItemDrop summary automatically
            var itemPrefabs = matches
                .Where(m => m.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                         && m.AssetPath.Contains("/Items/", StringComparison.OrdinalIgnoreCase))
                .Take(5)
                .ToList();

            if (itemPrefabs.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"\n--- Detailed ItemDrop Inspection (Top {itemPrefabs.Count} Item Prefab Matches) ---");
                Console.ResetColor();
                foreach (var item in itemPrefabs)
                {
                    DumpPrefabHierarchyAndComponents(dataDir, item);
                }
            }
        }

        static void InspectPrefab(string dataDir, List<ManifestEntry> entries, string prefabQuery)
        {
            string cleanQuery = prefabQuery.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)
                ? prefabQuery.Substring(0, prefabQuery.Length - 7)
                : prefabQuery;

            var exactMatches = entries
                .Where(e => e.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                            Path.GetFileNameWithoutExtension(e.AssetPath).Equals(cleanQuery, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (exactMatches.Count == 0)
            {
                exactMatches = entries
                    .Where(e => e.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                                Path.GetFileNameWithoutExtension(e.AssetPath).Contains(cleanQuery, StringComparison.OrdinalIgnoreCase))
                    .Take(5)
                    .ToList();
            }

            if (exactMatches.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] No prefab matching '{prefabQuery}' found in SoftRef manifests.");
                Console.ResetColor();
                return;
            }

            foreach (var match in exactMatches)
            {
                DumpPrefabHierarchyAndComponents(dataDir, match);
            }
        }

        static void DumpPrefabHierarchyAndComponents(string dataDir, ManifestEntry entry)
        {
            string bundlePath = Path.Combine(dataDir, "StreamingAssets", "SoftRef", "Bundles", entry.BundleName);
            if (!File.Exists(bundlePath))
            {
                Console.WriteLine($"  [Warning] Bundle file not found: {bundlePath}");
                return;
            }

            string managedDir = Path.Combine(dataDir, "Managed");
            var am = new AssetsManager();
            if (Directory.Exists(managedDir))
            {
                am.MonoTempGenerator = new MonoCecilTempGenerator(managedDir);
            }

            var bundleInst = am.LoadBundleFile(bundlePath, unpackIfPacked: true);
            var afileInst = am.LoadAssetsFileFromBundle(bundleInst, 0, loadDeps: false);

            string targetName = Path.GetFileNameWithoutExtension(entry.AssetPath);
            AssetFileInfo? rootGoInfo = null;

            // 1. Try exact path lookup via AssetBundle m_Container first (disambiguates .prefab from .fbx with same name)
            foreach (var abInfo in afileInst.file.GetAssetsOfType(AssetClassID.AssetBundle))
            {
                var abBf = am.GetBaseField(afileInst, abInfo);
                if (abBf == null) continue;
                var container = abBf["m_Container"]["Array"];
                foreach (var item in container.Children)
                {
                    string containerPath = item["first"].AsString;
                    if (containerPath.Equals(entry.AssetPath, StringComparison.OrdinalIgnoreCase))
                    {
                        long assetPathId = item["second"]["asset"]["m_PathID"].AsLong;
                        var candidate = afileInst.file.GetAssetInfo(assetPathId);
                        if (candidate != null && candidate.TypeId == (int)AssetClassID.GameObject)
                        {
                            rootGoInfo = candidate;
                            break;
                        }
                    }
                }
            }

            // 2. Fallback: search root GameObjects by name, preferring the one with the most components (prefab over FBX mesh)
            if (rootGoInfo == null)
            {
                int bestCompCount = -1;
                foreach (var goInfo in afileInst.file.GetAssetsOfType(AssetClassID.GameObject))
                {
                    var bf = am.GetBaseField(afileInst, goInfo);
                    if (bf == null) continue;
                    string goName = bf["m_Name"].AsString;
                    if (goName.Equals(targetName, StringComparison.OrdinalIgnoreCase) && IsRootGameObject(am, afileInst, bf))
                    {
                        int compCount = bf["m_Component"]["Array"].Children.Count;
                        if (compCount > bestCompCount)
                        {
                            bestCompCount = compCount;
                            rootGoInfo = goInfo;
                        }
                    }
                }
            }

            if (rootGoInfo == null)
            {
                Console.WriteLine($"  [Warning] Root GameObject '{targetName}' not found inside bundle {entry.BundleName}.");
                return;
            }

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Prefab: {targetName} (Bundle: {entry.BundleName}, Path: {entry.AssetPath}) ===");
            Console.ResetColor();

            PrintGameObjectRecursive(am, afileInst, rootGoInfo, indent: 0, dataDir);
        }

        static bool IsRootGameObject(AssetsManager am, AssetsFileInstance afile, AssetTypeValueField goBf)
        {
            var comps = goBf["m_Component"]["Array"];
            foreach (var c in comps.Children)
            {
                long cPath = c["component"]["m_PathID"].AsLong;
                if (cPath == 0) continue;
                var cInf = afile.file.GetAssetInfo(cPath);
                if (cInf != null && (cInf.TypeId == (int)AssetClassID.Transform || cInf.TypeId == (int)AssetClassID.RectTransform))
                {
                    var tfBf = am.GetBaseField(afile, cInf);
                    long fatherId = tfBf["m_Father"]["m_PathID"].AsLong;
                    return fatherId == 0;
                }
            }
            return false;
        }

        static void PrintGameObjectRecursive(AssetsManager am, AssetsFileInstance afile, AssetFileInfo goInfo, int indent, string dataDir)
        {
            string pad = new string(' ', indent * 2);
            var goBf = am.GetBaseField(afile, goInfo);
            string name = goBf["m_Name"].AsString;
            int layer = goBf["m_Layer"].AsInt;
            bool isActive = goBf["m_IsActive"].AsBool;

            Console.ForegroundColor = indent == 0 ? ConsoleColor.Green : ConsoleColor.White;
            Console.Write($"{pad}• GameObject: {name}");
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($" (Layer: {layer}, Active: {isActive})");
            Console.ResetColor();

            var childTransforms = new List<long>();
            var comps = goBf["m_Component"]["Array"];

            foreach (var c in comps.Children)
            {
                long cPath = c["component"]["m_PathID"].AsLong;
                if (cPath == 0) continue;
                var cInf = afile.file.GetAssetInfo(cPath);
                if (cInf == null) continue;

                if (cInf.TypeId == (int)AssetClassID.Transform || cInf.TypeId == (int)AssetClassID.RectTransform)
                {
                    var tfBf = am.GetBaseField(afile, cInf);
                    var children = tfBf["m_Children"]["Array"];
                    foreach (var ch in children.Children)
                    {
                        long chPath = ch["m_PathID"].AsLong;
                        if (chPath != 0) childTransforms.Add(chPath);
                    }
                }
                else if (cInf.TypeId == (int)AssetClassID.MonoBehaviour)
                {
                    PrintMonoBehaviour(am, afile, cInf, pad + "    ", dataDir);
                }
                else if (cInf.TypeId == (int)AssetClassID.MeshRenderer)
                {
                    Console.ForegroundColor = ConsoleColor.DarkCyan;
                    Console.Write($"{pad}    [Component: MeshRenderer");
                    try
                    {
                        var mrBf = am.GetBaseField(afile, cInf);
                        var mats = mrBf["m_Materials"]["Array"];
                        var matNames = new List<string>();
                        foreach (var m in mats.Children)
                        {
                            long matPath = m["m_PathID"].AsLong;
                            if (matPath != 0)
                            {
                                var matInf = afile.file.GetAssetInfo(matPath);
                                if (matInf != null)
                                {
                                    var matBf = am.GetBaseField(afile, matInf);
                                    string mName = matBf["m_Name"].AsString;
                                    matNames.Add(mName);
                                }
                                else
                                {
                                    matNames.Add($"PPtr({matPath})");
                                }
                            }
                        }
                        if (matNames.Count > 0)
                        {
                            Console.Write($": {string.Join(", ", matNames)}");
                        }
                    }
                    catch { }
                    Console.WriteLine("]");
                    Console.ResetColor();
                }
                else
                {
                    string className = ((AssetClassID)cInf.TypeId).ToString();
                    Console.ForegroundColor = ConsoleColor.DarkCyan;
                    Console.WriteLine($"{pad}    [Component: {className}]");
                    Console.ResetColor();
                }
            }

            if (indent < 3)
            {
                foreach (long chTfPath in childTransforms)
                {
                    var chTfInf = afile.file.GetAssetInfo(chTfPath);
                    if (chTfInf == null) continue;
                    var chTfBf = am.GetBaseField(afile, chTfInf);
                    long chGoPath = chTfBf["m_GameObject"]["m_PathID"].AsLong;
                    if (chGoPath == 0) continue;
                    var chGoInf = afile.file.GetAssetInfo(chGoPath);
                    if (chGoInf != null)
                    {
                        PrintGameObjectRecursive(am, afile, chGoInf, indent + 1, dataDir);
                    }
                }
            }
            else if (childTransforms.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine($"{pad}    (+ {childTransforms.Count} deeper child transform(s))");
                Console.ResetColor();
            }
        }

        static Dictionary<long, string>? _scriptIdCache;
        static List<(string ClassName, HashSet<string> Fields, int Depth)>? _cecilMonoBehaviours;

        static string ResolveScriptClassName(AssetsManager am, AssetsFileInstance afile, AssetTypeValueField bf, string dataDir)
        {
            int fileId = bf["m_Script"]["m_FileID"].AsInt;
            long scriptPathId = bf["m_Script"]["m_PathID"].AsLong;

            if (scriptPathId != 0 && fileId == 0)
            {
                var scriptInf = afile.file.GetAssetInfo(scriptPathId);
                if (scriptInf != null)
                {
                    var scriptBf = am.GetBaseField(afile, scriptInf);
                    if (scriptBf != null) return scriptBf["m_ClassName"].AsString;
                }
            }

            // Fallback: match the MonoBehaviour's serialized field set against Valheim's Managed assemblies via Mono.Cecil
            var skipBase = new HashSet<string> { "m_GameObject", "m_Enabled", "m_Script", "m_Name" };
            var mbFields = bf.Children.Select(c => c.FieldName).Where(n => !skipBase.Contains(n)).ToList();
            if (mbFields.Count == 0) return "MonoBehaviour";

            EnsureCecilMonoBehavioursLoaded(dataDir);
            if (_cecilMonoBehaviours == null) return "MonoBehaviour";

            string bestMatch = "MonoBehaviour";
            int bestScore = 0;
            int bestDepth = -1;

            foreach (var (className, typeFields, depth) in _cecilMonoBehaviours)
            {
                // All serialized fields on the asset must exist on the C# type hierarchy (or at least 90% of them)
                int matched = mbFields.Count(f => typeFields.Contains(f));
                if (matched == mbFields.Count && (matched > bestScore || (matched == bestScore && (depth < bestDepth || bestDepth == -1))))
                {
                    bestScore = matched;
                    bestDepth = depth;
                    bestMatch = className;
                }
            }

            // Remember by scriptPathId so even 0-field or repeated scripts resolve instantly
            if (scriptPathId != 0 && bestMatch != "MonoBehaviour")
            {
                _scriptIdCache ??= new Dictionary<long, string>();
                _scriptIdCache[scriptPathId] = bestMatch;
            }
            else if (scriptPathId != 0 && _scriptIdCache != null && _scriptIdCache.TryGetValue(scriptPathId, out var cached))
            {
                return cached;
            }

            return bestMatch;
        }

        static void EnsureCecilMonoBehavioursLoaded(string dataDir)
        {
            if (_cecilMonoBehaviours != null) return;
            _cecilMonoBehaviours = new List<(string, HashSet<string>, int)>();

            string managedDir = Path.Combine(dataDir, "Managed");
            if (!Directory.Exists(managedDir)) return;

            var typeMap = new Dictionary<string, Mono.Cecil.TypeDefinition>();
            foreach (string dll in new[] { "assembly_valheim.dll", "assembly_utils.dll", "assembly_guiutils.dll", "gui_framework.dll", "SoftReferenceableAssets.dll" })
            {
                string dllPath = Path.Combine(managedDir, dll);
                if (!File.Exists(dllPath)) continue;
                try
                {
                    var asm = Mono.Cecil.AssemblyDefinition.ReadAssembly(dllPath);
                    foreach (var t in asm.MainModule.Types)
                    {
                        typeMap[t.FullName] = t;
                    }
                }
                catch { }
            }

            foreach (var t in typeMap.Values)
            {
                if (t.IsInterface || t.IsValueType) continue;
                var fields = new HashSet<string>();
                int depth = 0;
                var cur = t;
                while (cur != null)
                {
                    foreach (var f in cur.Fields)
                    {
                        if (!f.IsStatic) fields.Add(f.Name);
                    }
                    depth++;
                    if (cur.BaseType == null || !typeMap.TryGetValue(cur.BaseType.FullName, out cur))
                        break;
                }
                if (fields.Count > 0)
                {
                    _cecilMonoBehaviours.Add((t.Name, fields, depth));
                }
            }
        }

        static void PrintMonoBehaviour(AssetsManager am, AssetsFileInstance afile, AssetFileInfo mbInfo, string pad, string dataDir)
        {
            try
            {
                var bf = am.GetBaseField(afile, mbInfo);
                string scriptName = ResolveScriptClassName(am, afile, bf, dataDir);

                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"{pad}[MonoBehaviour: {scriptName}]");
                Console.ResetColor();

                var skipBase = new HashSet<string> { "m_GameObject", "m_Enabled", "m_Script", "m_Name" };
                foreach (var child in bf.Children.Where(c => !skipBase.Contains(c.FieldName)))
                {
                    PrintFieldRecursive(child, pad + "  ", depth: 0);
                }
            }
            catch
            {
                Console.ForegroundColor = ConsoleColor.DarkYellow;
                Console.WriteLine($"{pad}[MonoBehaviour: (unreadable script fields)]");
                Console.ResetColor();
            }
        }

        static void PrintFieldRecursive(AssetTypeValueField field, string pad, int depth)
        {
            if (depth > 3) return;

            if (!field.TemplateField.HasValue && field.Children.Count > 0)
            {
                if (field.Children.Count == 1 && field.Children[0].FieldName == "Array")
                {
                    var arr = field.Children[0];
                    Console.WriteLine($"{pad}{field.FieldName}: Array[{arr.Children.Count}]");
                    for (int i = 0; i < Math.Min(arr.Children.Count, 8); i++)
                    {
                        PrintFieldRecursive(arr.Children[i], pad + $"  [{i}] ", depth + 1);
                    }
                    return;
                }

                if (field.Children.Count == 2 && field.Children[0].FieldName == "m_FileID" && field.Children[1].FieldName == "m_PathID")
                {
                    long pathId = field.Children[1].AsLong;
                    if (pathId != 0)
                        Console.WriteLine($"{pad}{field.FieldName}: PPtr(PathID={pathId})");
                    return;
                }

                Console.WriteLine($"{pad}{field.FieldName}:");
                foreach (var sub in field.Children)
                {
                    PrintFieldRecursive(sub, pad + "  ", depth + 1);
                }
                return;
            }

            if (field.TemplateField.HasValue && field.Value != null)
            {
                string valStr = field.Value.ValueType switch
                {
                    AssetValueType.String => $"\"{field.AsString}\"",
                    AssetValueType.Float => $"{field.AsFloat:0.###}",
                    AssetValueType.Bool => field.AsBool.ToString().ToLowerInvariant(),
                    _ => field.AsString
                };
                if (valStr == "\"\"" || valStr == "0") return; // Sparse output: skip empty strings and default 0s at deeper levels if desired, or keep top-level
                Console.WriteLine($"{pad}{field.FieldName} = {valStr}");
            }
        }

        static void SearchLocalization(string dataDir, string query)
        {
            string resourcesPath = Path.Combine(dataDir, "resources.assets");
            if (!File.Exists(resourcesPath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Could not find resources.assets at: {resourcesPath}");
                Console.ResetColor();
                return;
            }

            var am = new AssetsManager();
            var afileInst = am.LoadAssetsFile(resourcesPath, loadDeps: false);

            var matches = new List<(string Key, string English)>();
            string cleanQuery = query.TrimStart('$');

            var readerBin = afileInst.file.Reader;
            foreach (var taInfo in afileInst.file.GetAssetsOfType(AssetClassID.TextAsset))
            {
                readerBin.Position = taInfo.GetAbsoluteByteOffset(afileInst.file);
                int nameLen = readerBin.ReadInt32();
                if (nameLen <= 0 || nameLen > 256) continue;
                string name = Encoding.UTF8.GetString(readerBin.ReadBytes(nameLen));
                readerBin.Align();

                if (!name.StartsWith("localization", StringComparison.OrdinalIgnoreCase)) continue;

                int scriptLen = readerBin.ReadInt32();
                if (scriptLen <= 0) continue;
                string csvText = Encoding.UTF8.GetString(readerBin.ReadBytes(scriptLen));
                using var reader = new StringReader(csvText);
                string? headerLine = reader.ReadLine();
                if (headerLine == null) continue;

                string[] headers = headerLine.Split(',');
                int engIdx = 1;
                for (int i = 0; i < headers.Length; i++)
                {
                    if (headers[i].Trim('"').Equals("English", StringComparison.OrdinalIgnoreCase))
                    {
                        engIdx = i;
                        break;
                    }
                }

                foreach (var row in ParseCsvRows(reader))
                {
                    if (row.Count <= engIdx) continue;
                    string key = row[0].Trim();
                    if (string.IsNullOrEmpty(key) || key.StartsWith("//")) continue;
                    string eng = row[engIdx].Trim();
                    if (key.Contains(cleanQuery, StringComparison.OrdinalIgnoreCase) ||
                        eng.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        matches.Add(("$" + key, eng.Replace("\n", "\\n").Replace("\r", "")));
                    }
                }
            }

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Valheim Localization Search: '{query}' ({matches.Count} matches) ===");
            Console.ResetColor();

            foreach (var (key, eng) in matches.OrderBy(m => m.Key.Length).Take(80))
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"  {key,-36}");
                Console.ResetColor();
                Console.WriteLine($" = \"{eng}\"");
            }

            if (matches.Count > 80)
            {
                Console.WriteLine($"  ... and {matches.Count - 80} more matches.");
            }
        }

        static List<List<string>> ParseCsvRows(StringReader reader)
        {
            var rows = new List<List<string>>();
            var curRow = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;

            while (true)
            {
                int ch = reader.Read();
                if (ch == -1)
                {
                    curRow.Add(sb.ToString());
                    rows.Add(curRow);
                    return rows;
                }
                if (ch == '"')
                {
                    if (inQuotes && reader.Peek() == '"')
                    {
                        reader.Read();
                        sb.Append('"');
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                    continue;
                }
                if (ch == ',' && !inQuotes)
                {
                    curRow.Add(sb.ToString());
                    sb.Clear();
                    continue;
                }
                if (ch == '\n' && !inQuotes)
                {
                    curRow.Add(sb.ToString());
                    sb.Clear();
                    rows.Add(curRow);
                    curRow = new List<string>();
                }
                else
                {
                    sb.Append((char)ch);
                }
            }
        }

        static bool HasFlag(string[] args, string longName, string shortName) =>
            args.Any(a => a.Equals(longName, StringComparison.OrdinalIgnoreCase) || a.Equals(shortName, StringComparison.OrdinalIgnoreCase));

        static string? GetArgValue(string[] args, string longName, string shortName)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if ((args[i].Equals(longName, StringComparison.OrdinalIgnoreCase) ||
                     args[i].Equals(shortName, StringComparison.OrdinalIgnoreCase)) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        static string FindDefaultValheimPath()
        {
            if (File.Exists("Environment.props"))
            {
                try
                {
                    string content = File.ReadAllText("Environment.props");
                    var match = System.Text.RegularExpressions.Regex.Match(content, @"<ValheimPath>(.+?)</ValheimPath>");
                    if (match.Success && Directory.Exists(match.Groups[1].Value.Trim()))
                        return match.Groups[1].Value.Trim();
                }
                catch { }
            }

            string default1 = @"C:\Program Files (x86)\Steam\steamapps\common\Valheim";
            if (Directory.Exists(default1)) return default1;

            string default2 = @"C:\Program Files\Steam\steamapps\common\Valheim";
            if (Directory.Exists(default2)) return default2;

            return default1;
        }

        static int AuditBundle(string bundlePath, string? managedDir)
        {
            if (!File.Exists(bundlePath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[AuditBundle] Bundle file not found: {bundlePath}");
                Console.ResetColor();
                return 1;
            }

            var am = new AssetsManager();
            if (!string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
            {
                am.MonoTempGenerator = new MonoCecilTempGenerator(managedDir);
            }

            var bundleInst = am.LoadBundleFile(bundlePath, unpackIfPacked: true);
            var afileInst = am.LoadAssetsFileFromBundle(bundleInst, 0, loadDeps: false);

            int errors = 0;
            int warnings = 0;

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== AssetBundle Audit: {Path.GetFileName(bundlePath)} ({new FileInfo(bundlePath).Length} bytes) ===");
            Console.ResetColor();

            // 1. Container manifest (track .prefab asset PathIDs)
            var containerPrefabIds = new HashSet<long>();
            foreach (var abInfo in afileInst.file.GetAssetsOfType(AssetClassID.AssetBundle))
            {
                var abBf = am.GetBaseField(afileInst, abInfo);
                if (abBf == null) continue;
                var container = abBf["m_Container"]["Array"];
                Console.WriteLine($"Container Entries ({container.Children.Count}):");
                foreach (var item in container.Children.Take(40))
                {
                    Console.WriteLine($"  - {item["first"].AsString}");
                }
                foreach (var item in container.Children)
                {
                    if (item["first"].AsString.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    {
                        containerPrefabIds.Add(item["second"]["asset"]["m_PathID"].AsLong);
                    }
                }
                if (container.Children.Count > 40)
                {
                    Console.WriteLine($"  ... (+{container.Children.Count - 40} more)");
                }
            }

            // 2. Root GameObjects
            var rootGos = new List<(string Name, int Layer)>();
            foreach (var goInfo in afileInst.file.GetAssetsOfType(AssetClassID.GameObject))
            {
                var bf = am.GetBaseField(afileInst, goInfo);
                if (bf == null) continue;
                if (IsRootGameObject(am, afileInst, bf))
                {
                    string name = bf["m_Name"].AsString;
                    int layer = bf["m_Layer"].AsInt;
                    rootGos.Add((name, layer));

                    if (containerPrefabIds.Contains(goInfo.PathId) && (name.Contains(' ') || name.Contains(')')))
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.WriteLine($"[ERROR] Prefab '{name}' contains spaces or ')' (fails ZNetView / GameObjectExtension.IsValid).");
                        Console.ResetColor();
                        errors++;
                    }
                }
            }
            Console.WriteLine($"Root Prefabs ({rootGos.Count}): " + string.Join(", ", rootGos.Take(20).Select(g => $"{g.Name}[L{g.Layer}]")));

            // 3. Materials & Shaders
            var matAssets = afileInst.file.GetAssetsOfType(AssetClassID.Material);
            foreach (var matInfo in matAssets)
            {
                var matBf = am.GetBaseField(afileInst, matInfo);
                if (matBf == null) continue;
                string matName = matBf["m_Name"].AsString;
                int shaderFileId = matBf["m_Shader"]["m_FileID"].AsInt;
                long shaderPathId = matBf["m_Shader"]["m_PathID"].AsLong;

                string shaderName = "(external/unknown)";
                if (shaderPathId == 0)
                {
                    shaderName = "(null)";
                }
                else if (shaderFileId == 0)
                {
                    var shInfo = afileInst.file.GetAssetInfo(shaderPathId);
                    if (shInfo != null)
                    {
                        var shBf = am.GetBaseField(afileInst, shInfo);
                        if (shBf != null)
                        {
                            var parsed = shBf["m_ParsedForm"];
                            shaderName = !parsed.IsDummy ? parsed["m_Name"].AsString : shBf["m_Name"].AsString;
                        }
                    }
                }

                if (shaderName == "(null)" || shaderName.Contains("InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[ERROR] Material '{matName}' has invalid/error shader '{shaderName}'.");
                    Console.ResetColor();
                    errors++;
                }
                else if (!shaderName.StartsWith("JVLmock_", StringComparison.Ordinal) &&
                         !shaderName.StartsWith("Custom/", StringComparison.Ordinal) &&
                         !shaderName.StartsWith("Particles/", StringComparison.Ordinal) &&
                         !shaderName.StartsWith("Unlit/", StringComparison.Ordinal) &&
                         !shaderName.StartsWith("Lux ", StringComparison.Ordinal) &&
                         shaderName != "Standard TwoSided" &&
                         shaderName != "(external/unknown)")
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine($"[WARN] Material '{matName}' uses '{shaderName}' (expected JVLmock_<SoftRefName> or Valheim shader).");
                    Console.ResetColor();
                    warnings++;
                }
            }
            Console.WriteLine($"Materials checked: {matAssets.Count}");

            // 4. AnimationClips
            var clipAssets = afileInst.file.GetAssetsOfType(AssetClassID.AnimationClip);
            foreach (var clipInfo in clipAssets)
            {
                var clipBf = am.GetBaseField(afileInst, clipInfo);
                if (clipBf == null) continue;
                string clipName = clipBf["m_Name"].AsString;
                var muscleClip = clipBf["m_MuscleClip"];
                float stopTime = !muscleClip.IsDummy ? muscleClip["m_StopTime"].AsFloat : 0f;
                int rotCurves = clipBf["m_RotationCurves"]["Array"].Children.Count;
                int posCurves = clipBf["m_PositionCurves"]["Array"].Children.Count;
                int floatCurves = clipBf["m_FloatCurves"]["Array"].Children.Count;
                int eventCount = clipBf["m_Events"]["Array"].Children.Count;

                int streamedFrames = 0;
                if (!muscleClip.IsDummy)
                {
                    var clipData = muscleClip["m_Clip"];
                    if (!clipData.IsDummy)
                    {
                        streamedFrames = clipData["m_StreamedClip"]["curveCount"].AsInt + clipData["m_DenseClip"]["m_FrameCount"].AsInt;
                    }
                }

                Console.WriteLine($"  Clip '{clipName}': length={stopTime:F2}s, streamed/dense={streamedFrames}, rot={rotCurves}, pos={posCurves}, float={floatCurves}, events={eventCount}");
                if (stopTime <= 0.001f || (streamedFrames == 0 && rotCurves == 0 && posCurves == 0 && floatCurves == 0))
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[ERROR] AnimationClip '{clipName}' has zero duration or zero animation curves.");
                    Console.ResetColor();
                    errors++;
                }
            }

            // 5. Inventory summary (Meshes, AvatarMasks, ParticleSystems)
            int meshCount = afileInst.file.GetAssetsOfType(AssetClassID.Mesh).Count;
            int maskCount = afileInst.file.GetAssetsOfType(AssetClassID.AvatarMask).Count;
            int psCount = afileInst.file.GetAssetsOfType(AssetClassID.ParticleSystem).Count;
            Console.WriteLine($"Assets summary: Meshes={meshCount}, Clips={clipAssets.Count}, AvatarMasks={maskCount}, ParticleSystems={psCount}");

            Console.ForegroundColor = errors == 0 ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"[AuditBundle] Result: {errors} error(s), {warnings} warning(s).");
            Console.ResetColor();
            return errors == 0 ? 0 : 1;
        }

        static void ExtractBalanceData(string dataDir, List<ManifestEntry> entries, string category, bool asJson)
        {
            string catNorm = category.Trim().ToLowerInvariant();
            bool wantWeapons = catNorm is "all" or "weapons";
            bool wantShields = catNorm is "all" or "shields";
            bool wantArmor = catNorm is "all" or "armor";
            bool wantFoods = catNorm is "all" or "foods";
            bool wantCreatures = catNorm is "all" or "creatures";

            var targets = entries.Where(e =>
                e.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                (
                    ((wantWeapons || wantShields || wantArmor || wantFoods) &&
                     e.AssetPath.StartsWith("Assets/GameElements/Items/", StringComparison.OrdinalIgnoreCase)) ||
                    (wantCreatures &&
                     e.AssetPath.StartsWith("Assets/Characters/", StringComparison.OrdinalIgnoreCase) &&
                     !e.AssetPath.Contains("/weapons/", StringComparison.OrdinalIgnoreCase) &&
                     !e.AssetPath.Contains("/Armor/", StringComparison.OrdinalIgnoreCase) &&
                     !e.AssetPath.Contains("/fx/", StringComparison.OrdinalIgnoreCase))
                )).ToList();

            var am = new AssetsManager();
            string managedDir = Path.Combine(dataDir, "Managed");
            if (Directory.Exists(managedDir))
            {
                am.MonoTempGenerator = new MonoCecilTempGenerator(managedDir);
            }

            var loadedBundles = new Dictionary<string, (AssetsFileInstance File, Dictionary<string, long> ContainerMap)>(StringComparer.OrdinalIgnoreCase);

            (AssetsFileInstance File, Dictionary<string, long> ContainerMap)? GetBundle(string bundleName)
            {
                if (loadedBundles.TryGetValue(bundleName, out var cached)) return cached;
                string bundlePath = Path.Combine(dataDir, "StreamingAssets", "SoftRef", "Bundles", bundleName);
                if (!File.Exists(bundlePath)) return null;
                var bundleInst = am.LoadBundleFile(bundlePath, unpackIfPacked: true);
                var afileInst = am.LoadAssetsFileFromBundle(bundleInst, 0, loadDeps: false);
                var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (var abInfo in afileInst.file.GetAssetsOfType(AssetClassID.AssetBundle))
                {
                    var abBf = am.GetBaseField(afileInst, abInfo);
                    if (abBf == null) continue;
                    foreach (var item in abBf["m_Container"]["Array"].Children)
                    {
                        string path = item["first"].AsString;
                        long pid = item["second"]["asset"]["m_PathID"].AsLong;
                        if (pid != 0 && !map.ContainsKey(path)) map[path] = pid;
                    }
                }
                var entry = (afileInst, map);
                loadedBundles[bundleName] = entry;
                return entry;
            }

            string SkillName(int s) => s switch
            {
                1 => "Swords", 2 => "Knives", 3 => "Clubs", 4 => "Polearms", 5 => "Spears",
                6 => "Blocking", 7 => "Axes", 8 => "Bows", 9 => "ElementalMagic",
                10 => "BloodMagic", 11 => "Unarmed", 12 => "Pickaxes", 13 => "WoodCutting",
                14 => "Crossbows", _ => $"Skill_{s}"
            };

            string ArmorSlot(int t) => t switch
            {
                6 => "Helmet", 7 => "Chest", 11 => "Legs", 17 => "Shoulder", _ => $"Type_{t}"
            };

            string ModName(int m) => m switch
            {
                1 => "Res", 2 => "Weak", 3 => "Imm", 5 => "VRes", 6 => "VWeak", 7 => "SRes", 8 => "SWeak", _ => ""
            };

            float Num(AssetTypeValueField parent, string name) =>
                parent[name].IsDummy ? 0f : parent[name].AsFloat;

            int IntVal(AssetTypeValueField parent, string name) =>
                parent[name].IsDummy ? 0 : parent[name].AsInt;

            var weapons = new List<Dictionary<string, object>>();
            var shields = new List<Dictionary<string, object>>();
            var armors = new List<Dictionary<string, object>>();
            var foods = new List<Dictionary<string, object>>();
            var creatures = new List<Dictionary<string, object>>();

            foreach (var entry in targets)
            {
                var b = GetBundle(entry.BundleName);
                if (b == null) continue;
                if (!b.Value.ContainerMap.TryGetValue(entry.AssetPath, out long goPathId)) continue;
                var goInfo = b.Value.File.file.GetAssetInfo(goPathId);
                if (goInfo == null || goInfo.TypeId != (int)AssetClassID.GameObject) continue;
                var goBf = am.GetBaseField(b.Value.File, goInfo);
                if (goBf == null) continue;

                string prefabName = Path.GetFileNameWithoutExtension(entry.AssetPath);
                foreach (var c in goBf["m_Component"]["Array"].Children)
                {
                    long cid = c["component"]["m_PathID"].AsLong;
                    if (cid == 0) continue;
                    var cInf = b.Value.File.file.GetAssetInfo(cid);
                    if (cInf == null || cInf.TypeId != (int)AssetClassID.MonoBehaviour) continue;

                    AssetTypeValueField? mbBf;
                    try { mbBf = am.GetBaseField(b.Value.File, cInf); }
                    catch { continue; }
                    if (mbBf == null) continue;

                    // ItemDrop
                    var itemData = mbBf["m_itemData"];
                    if (!itemData.IsDummy && !itemData["m_shared"].IsDummy)
                    {
                        var sh = itemData["m_shared"];
                        int itemType = IntVal(sh, "m_itemType");
                        int skillType = IntVal(sh, "m_skillType");
                        int maxQuality = Math.Max(1, IntVal(sh, "m_maxQuality"));
                        float moveMod = Num(sh, "m_movementModifier");

                        if (wantWeapons && (itemType is 3 or 4 or 14 or 15 or 20 or 22) && skillType is >= 1 and <= 14)
                        {
                            var dmg = sh["m_damages"];
                            var dmgLvl = sh["m_damagesPerLevel"];
                            float slash = Num(dmg, "m_slash"), blunt = Num(dmg, "m_blunt"), pierce = Num(dmg, "m_pierce");
                            float fire = Num(dmg, "m_fire"), frost = Num(dmg, "m_frost"), lightn = Num(dmg, "m_lightning");
                            float poison = Num(dmg, "m_poison"), spirit = Num(dmg, "m_spirit");
                            float totalDmg = slash + blunt + pierce + fire + frost + lightn + poison + spirit;
                            float totalLvl = Num(dmgLvl, "m_slash") + Num(dmgLvl, "m_blunt") + Num(dmgLvl, "m_pierce") +
                                             Num(dmgLvl, "m_fire") + Num(dmgLvl, "m_frost") + Num(dmgLvl, "m_lightning") +
                                             Num(dmgLvl, "m_poison") + Num(dmgLvl, "m_spirit");

                            var atk = sh["m_attack"];
                            float stamina = atk.IsDummy ? 0f : Num(atk, "m_attackStamina");
                            float eitr = atk.IsDummy ? 0f : Num(atk, "m_attackEitr");
                            float range = atk.IsDummy ? 0f : Num(atk, "m_attackRange");
                            float dmgPerStam = stamina > 0.01f ? totalDmg / stamina : 0f;

                            if (totalDmg > 0f)
                            {
                                var tags = new List<string>();
                                if (slash > 0) tags.Add($"Sl:{slash:0.#}");
                                if (blunt > 0) tags.Add($"Bl:{blunt:0.#}");
                                if (pierce > 0) tags.Add($"Pi:{pierce:0.#}");
                                if (fire > 0) tags.Add($"Fi:{fire:0.#}");
                                if (frost > 0) tags.Add($"Fr:{frost:0.#}");
                                if (lightn > 0) tags.Add($"Li:{lightn:0.#}");
                                if (poison > 0) tags.Add($"Po:{poison:0.#}");
                                if (spirit > 0) tags.Add($"Sp:{spirit:0.#}");

                                weapons.Add(new Dictionary<string, object>
                                {
                                    ["prefab"] = prefabName,
                                    ["skill"] = SkillName(skillType),
                                    ["twoHanded"] = itemType is 4 or 14 or 20 or 22,
                                    ["baseDamage"] = Math.Round(totalDmg, 1),
                                    ["perLevel"] = Math.Round(totalLvl, 1),
                                    ["maxDamage"] = Math.Round(totalDmg + totalLvl * Math.Max(0, maxQuality - 1), 1),
                                    ["stamina"] = Math.Round(stamina, 1),
                                    ["eitr"] = Math.Round(eitr, 1),
                                    ["dmgPerStamina"] = Math.Round(dmgPerStam, 2),
                                    ["parryBonus"] = Math.Round(Num(sh, "m_timedBlockBonus"), 2),
                                    ["blockPower"] = Math.Round(Num(sh, "m_blockPower"), 1),
                                    ["range"] = Math.Round(range, 2),
                                    ["breakdown"] = string.Join(" ", tags)
                                });
                            }
                        }
                        else if (wantShields && itemType == 5)
                        {
                            float bp = Num(sh, "m_blockPower");
                            float bpLvl = Num(sh, "m_blockPowerPerLevel");
                            shields.Add(new Dictionary<string, object>
                            {
                                ["prefab"] = prefabName,
                                ["blockPower"] = Math.Round(bp, 1),
                                ["perLevel"] = Math.Round(bpLvl, 1),
                                ["maxBlock"] = Math.Round(bp + bpLvl * Math.Max(0, maxQuality - 1), 1),
                                ["deflect"] = Math.Round(Num(sh, "m_deflectionForce"), 1),
                                ["parryBonus"] = Math.Round(Num(sh, "m_timedBlockBonus"), 2),
                                ["moveMod"] = Math.Round(moveMod, 2)
                            });
                        }
                        else if (wantArmor && (itemType is 6 or 7 or 11 or 17))
                        {
                            float ar = Num(sh, "m_armor");
                            float arLvl = Num(sh, "m_armorPerLevel");
                            if (ar > 0f)
                            {
                                armors.Add(new Dictionary<string, object>
                                {
                                    ["prefab"] = prefabName,
                                    ["slot"] = ArmorSlot(itemType),
                                    ["armor"] = Math.Round(ar, 1),
                                    ["perLevel"] = Math.Round(arLvl, 1),
                                    ["maxArmor"] = Math.Round(ar + arLvl * Math.Max(0, maxQuality - 1), 1),
                                    ["moveMod"] = Math.Round(moveMod, 2)
                                });
                            }
                        }
                        else if (wantFoods && itemType == 2)
                        {
                            float hp = Num(sh, "m_food");
                            float st = Num(sh, "m_foodStamina");
                            float ei = Num(sh, "m_foodEitr");
                            float dur = Num(sh, "m_foodBurnTime");
                            if (hp + st + ei > 0f)
                            {
                                foods.Add(new Dictionary<string, object>
                                {
                                    ["prefab"] = prefabName,
                                    ["health"] = Math.Round(hp, 1),
                                    ["stamina"] = Math.Round(st, 1),
                                    ["eitr"] = Math.Round(ei, 1),
                                    ["totalPool"] = Math.Round(hp + st + ei, 1),
                                    ["durationSec"] = Math.Round(dur, 0),
                                    ["regen"] = Math.Round(Num(sh, "m_foodRegen"), 1)
                                });
                            }
                        }
                        break;
                    }

                    // Character / Humanoid
                    if (wantCreatures && !mbBf["m_health"].IsDummy && !mbBf["m_faction"].IsDummy && !mbBf["m_runSpeed"].IsDummy)
                    {
                        float hp = Num(mbBf, "m_health");
                        if (hp <= 0f) continue;

                        var modsList = new List<string>();
                        var dm = mbBf["m_damageModifiers"];
                        if (!dm.IsDummy)
                        {
                            foreach (var (fld, lbl) in new[]
                            {
                                ("m_blunt", "Bl"), ("m_slash", "Sl"), ("m_pierce", "Pi"),
                                ("m_fire", "Fi"), ("m_frost", "Fr"), ("m_lightning", "Li"), ("m_poison", "Po"), ("m_spirit", "Sp")
                            })
                            {
                                string tag = ModName(IntVal(dm, fld));
                                if (!string.IsNullOrEmpty(tag)) modsList.Add($"{lbl}:{tag}");
                            }
                        }

                        creatures.Add(new Dictionary<string, object>
                        {
                            ["prefab"] = prefabName,
                            ["group"] = mbBf["m_group"].IsDummy ? "" : mbBf["m_group"].AsString,
                            ["faction"] = IntVal(mbBf, "m_faction"),
                            ["health"] = Math.Round(hp, 1),
                            ["walkSpeed"] = Math.Round(Num(mbBf, "m_walkSpeed"), 1),
                            ["runSpeed"] = Math.Round(Num(mbBf, "m_runSpeed"), 1),
                            ["modifiers"] = string.Join(" ", modsList)
                        });
                        break;
                    }
                }
            }

            if (asJson)
            {
                var payload = new Dictionary<string, object>
                {
                    ["weapons"] = weapons.OrderBy(w => Convert.ToDouble(w["baseDamage"], CultureInfo.InvariantCulture)).ToList(),
                    ["shields"] = shields.OrderBy(s => Convert.ToDouble(s["blockPower"], CultureInfo.InvariantCulture)).ToList(),
                    ["armor"] = armors.OrderBy(a => Convert.ToDouble(a["armor"], CultureInfo.InvariantCulture)).ToList(),
                    ["foods"] = foods.OrderBy(f => Convert.ToDouble(f["totalPool"], CultureInfo.InvariantCulture)).ToList(),
                    ["creatures"] = creatures.OrderBy(c => Convert.ToDouble(c["health"], CultureInfo.InvariantCulture)).ToList()
                };
                Console.WriteLine(JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
                return;
            }

            Console.WriteLine($"Extracted Balance Baseline: {weapons.Count} weapons, {shields.Count} shields, {armors.Count} armor, {foods.Count} foods, {creatures.Count} creatures.");
        }

        static Dictionary<string, string> LoadEnglishLocalization(string dataDir)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string resourcesPath = Path.Combine(dataDir, "resources.assets");
            if (!File.Exists(resourcesPath)) return dict;

            var am = new AssetsManager();
            var afileInst = am.LoadAssetsFile(resourcesPath, loadDeps: false);
            var readerBin = afileInst.file.Reader;

            foreach (var taInfo in afileInst.file.GetAssetsOfType(AssetClassID.TextAsset))
            {
                readerBin.Position = taInfo.GetAbsoluteByteOffset(afileInst.file);
                int nameLen = readerBin.ReadInt32();
                if (nameLen <= 0 || nameLen > 256) continue;
                string name = Encoding.UTF8.GetString(readerBin.ReadBytes(nameLen));
                readerBin.Align();

                if (!name.StartsWith("localization", StringComparison.OrdinalIgnoreCase)) continue;

                int scriptLen = readerBin.ReadInt32();
                if (scriptLen <= 0) continue;
                string csvText = Encoding.UTF8.GetString(readerBin.ReadBytes(scriptLen));
                using var reader = new StringReader(csvText);
                string? headerLine = reader.ReadLine();
                if (headerLine == null) continue;

                string[] headers = headerLine.Split(',');
                int engIdx = 1;
                for (int i = 0; i < headers.Length; i++)
                {
                    if (headers[i].Trim('"').Equals("English", StringComparison.OrdinalIgnoreCase))
                    {
                        engIdx = i;
                        break;
                    }
                }

                foreach (var row in ParseCsvRows(reader))
                {
                    if (row.Count <= engIdx) continue;
                    string key = row[0].Trim();
                    if (string.IsNullOrEmpty(key) || key.StartsWith("//")) continue;
                    string eng = row[engIdx].Trim();
                    dict["$" + key] = eng;
                }
            }

            return dict;
        }

        static string LocalizeString(string? raw, Dictionary<string, string> loc)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            if (loc.TryGetValue(raw.Trim(), out var exact)) return exact;
            return raw;
        }

        static void ExportAllItems(string dataDir, List<ManifestEntry> entries, string outPath)
        {
            var loc = LoadEnglishLocalization(dataDir);
            var targets = entries.Where(e =>
                e.AssetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                e.AssetPath.StartsWith("Assets/GameElements/Items/", StringComparison.OrdinalIgnoreCase)).ToList();

            var am = new AssetsManager();
            string managedDir = Path.Combine(dataDir, "Managed");
            if (Directory.Exists(managedDir))
            {
                am.MonoTempGenerator = new MonoCecilTempGenerator(managedDir);
            }

            var loadedBundles = new Dictionary<string, (AssetsFileInstance File, Dictionary<string, long> ContainerMap)>(StringComparer.OrdinalIgnoreCase);

            (AssetsFileInstance File, Dictionary<string, long> ContainerMap)? GetBundle(string bundleName)
            {
                if (loadedBundles.TryGetValue(bundleName, out var cached)) return cached;
                string bundlePath = Path.Combine(dataDir, "StreamingAssets", "SoftRef", "Bundles", bundleName);
                if (!File.Exists(bundlePath)) return null;
                var bundleInst = am.LoadBundleFile(bundlePath, unpackIfPacked: true);
                var afileInst = am.LoadAssetsFileFromBundle(bundleInst, 0, loadDeps: false);
                var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                foreach (var abInfo in afileInst.file.GetAssetsOfType(AssetClassID.AssetBundle))
                {
                    var abBf = am.GetBaseField(afileInst, abInfo);
                    if (abBf == null) continue;
                    foreach (var item in abBf["m_Container"]["Array"].Children)
                    {
                        string path = item["first"].AsString;
                        long pid = item["second"]["asset"]["m_PathID"].AsLong;
                        if (pid != 0 && !map.ContainsKey(path)) map[path] = pid;
                    }
                }
                var entry = (afileInst, map);
                loadedBundles[bundleName] = entry;
                return entry;
            }

            float Num(AssetTypeValueField parent, string name) =>
                parent.IsDummy || parent[name].IsDummy ? 0f : parent[name].AsFloat;
            int IntVal(AssetTypeValueField parent, string name) =>
                parent.IsDummy || parent[name].IsDummy ? 0 : parent[name].AsInt;
            bool BoolVal(AssetTypeValueField parent, string name) =>
                !parent.IsDummy && !parent[name].IsDummy && parent[name].AsBool;
            string StrVal(AssetTypeValueField parent, string name) =>
                parent.IsDummy || parent[name].IsDummy ? string.Empty : (parent[name].AsString ?? string.Empty);
            bool HasRef(AssetTypeValueField parent, string name) =>
                !parent.IsDummy && !parent[name].IsDummy && !parent[name]["m_PathID"].IsDummy && parent[name]["m_PathID"].AsLong != 0;

            Dictionary<string, double> ReadDamages(AssetTypeValueField d) => new()
            {
                ["blunt"] = Math.Round(Num(d, "m_blunt"), 2),
                ["slash"] = Math.Round(Num(d, "m_slash"), 2),
                ["pierce"] = Math.Round(Num(d, "m_pierce"), 2),
                ["chop"] = Math.Round(Num(d, "m_chop"), 2),
                ["pickaxe"] = Math.Round(Num(d, "m_pickaxe"), 2),
                ["fire"] = Math.Round(Num(d, "m_fire"), 2),
                ["frost"] = Math.Round(Num(d, "m_frost"), 2),
                ["lightning"] = Math.Round(Num(d, "m_lightning"), 2),
                ["poison"] = Math.Round(Num(d, "m_poison"), 2),
                ["spirit"] = Math.Round(Num(d, "m_spirit"), 2)
            };

            Dictionary<string, object>? ReadAttack(AssetTypeValueField atk)
            {
                if (atk.IsDummy) return null;
                int attackType = IntVal(atk, "m_attackType");
                return new Dictionary<string, object>
                {
                    ["attackType"] = attackType,
                    ["attackAnimation"] = StrVal(atk, "m_attackAnimation"),
                    ["attackChainLevels"] = IntVal(atk, "m_attackChainLevels"),
                    ["attackAngle"] = Math.Round(Num(atk, "m_attackAngle"), 2),
                    ["attackRange"] = Math.Round(Num(atk, "m_attackRange"), 2),
                    ["attackStamina"] = Math.Round(Num(atk, "m_attackStamina"), 2),
                    ["attackEitr"] = Math.Round(Num(atk, "m_attackEitr"), 2),
                    ["attackHealth"] = Math.Round(Num(atk, "m_attackHealth"), 2),
                    ["attackHealthPercentage"] = Math.Round(Num(atk, "m_attackHealthPercentage"), 2),
                    ["drawStaminaDrain"] = Math.Round(Num(atk, "m_drawStaminaDrain"), 2),
                    ["bowDraw"] = BoolVal(atk, "m_bowDraw"),
                    ["requiresReload"] = BoolVal(atk, "m_requiresReload"),
                    ["reloadStaminaDrain"] = Math.Round(Num(atk, "m_reloadStaminaDrain"), 2),
                    ["staggerMultiplier"] = Math.Round(Num(atk, "m_staggerMultiplier"), 2),
                    ["damageMultiplier"] = Math.Round(Num(atk, "m_damageMultiplier"), 2),
                    ["lastChainDamageMultiplier"] = Math.Round(Num(atk, "m_lastChainDamageMultiplier"), 2),
                    ["lowerDamagePerHit"] = BoolVal(atk, "m_lowerDamagePerHit"),
                    ["multiHit"] = BoolVal(atk, "m_multiHit"),
                    ["hasProjectile"] = HasRef(atk, "m_attackProjectile")
                };
            }

            static string SkillIdToName(int skillId) => skillId switch
            {
                1 => "Swords", 2 => "Knives", 3 => "Clubs", 4 => "Polearms", 5 => "Spears",
                6 => "Blocking", 7 => "Axes", 8 => "Bows", 9 => "Elemental Magic", 10 => "Blood Magic",
                11 => "Unarmed", 12 => "Pickaxes", 13 => "Wood Cutting", 14 => "Crossbows",
                100 => "Jump", 101 => "Sneak", 102 => "Run", 103 => "Swim", 104 => "Fishing",
                105 => "Cooking", 106 => "Farming", 107 => "Crafting", 108 => "Dodge",
                _ => string.Empty
            };

            static string DmgTypeName(int dt) => dt switch
            {
                1 => "Blunt", 2 => "Slash", 4 => "Pierce", 8 => "Chop", 16 => "Pickaxe",
                32 => "Fire", 64 => "Frost", 128 => "Lightning", 256 => "Poison", 512 => "Spirit",
                _ => string.Empty
            };

            static string DmgModLabel(int mod) => mod switch
            {
                1 => "0.5x", 2 => "1.5x", 3 => "0x", 4 => "0x",
                5 => "0.25x", 6 => "2x", 7 => "0.75x", 8 => "1.25x",
                _ => string.Empty
            };

            Dictionary<string, object?>? ReadStatusEffect(AssetsFileInstance afile, AssetTypeValueField ptr)
            {
                if (ptr.IsDummy) return null;
                long pid = ptr["m_PathID"].IsDummy ? 0 : ptr["m_PathID"].AsLong;
                if (pid == 0) return null;

                AssetTypeValueField? seBf = null;
                try
                {
                    var ext = am.GetExtAsset(afile, ptr);
                    seBf = ext.baseField;
                }
                catch
                {
                    return null;
                }
                if (seBf == null || seBf.IsDummy) return null;

                string seRawName = StrVal(seBf, "m_name");
                string seName = LocalizeString(seRawName, loc);
                string seTooltip = LocalizeString(StrVal(seBf, "m_tooltip"), loc);
                var lines = new List<string>();
                if (!string.IsNullOrWhiteSpace(seTooltip)) lines.Add(seTooltip.Trim());

                double ttl = Num(seBf, "m_ttl");
                double hpUpFront = Num(seBf, "m_healthUpFront");
                double stamUpFront = Num(seBf, "m_staminaUpFront");
                double eitrUpFront = Num(seBf, "m_eitrUpFront");
                double hpOt = Num(seBf, "m_healthOverTime");
                double hpOtDur = Num(seBf, "m_healthOverTimeDuration");
                double stamOt = Num(seBf, "m_staminaOverTime");
                double stamOtDur = Num(seBf, "m_staminaOverTimeDuration");
                double eitrOt = Num(seBf, "m_eitrOverTime");
                double eitrOtDur = Num(seBf, "m_eitrOverTimeDuration");

                if (Math.Abs(hpUpFront) >= 0.5) lines.Add($"Health {(hpUpFront > 0 ? "+" : "")}{Math.Round(hpUpFront)}");
                if (Math.Abs(stamUpFront) >= 0.5) lines.Add($"Stamina {(stamUpFront > 0 ? "+" : "")}{Math.Round(stamUpFront)}");
                if (Math.Abs(eitrUpFront) >= 0.5) lines.Add($"Eitr {(eitrUpFront > 0 ? "+" : "")}{Math.Round(eitrUpFront)}");
                if (Math.Abs(hpOt) >= 0.5) lines.Add($"Health {(hpOt > 0 ? "+" : "")}{Math.Round(hpOt)} over {(hpOtDur > 0 ? Math.Round(hpOtDur) : Math.Round(ttl))}s");
                if (Math.Abs(stamOt) >= 0.5) lines.Add($"Stamina {(stamOt > 0 ? "+" : "")}{Math.Round(stamOt)} over {(stamOtDur > 0 ? Math.Round(stamOtDur) : Math.Round(ttl))}s");
                if (Math.Abs(eitrOt) >= 0.5) lines.Add($"Eitr {(eitrOt > 0 ? "+" : "")}{Math.Round(eitrOt)} over {(eitrOtDur > 0 ? Math.Round(eitrOtDur) : Math.Round(ttl))}s");

                int raiseSkill = IntVal(seBf, "m_raiseSkill");
                double raiseMod = Num(seBf, "m_raiseSkillModifier");
                if (raiseSkill != 0 && Math.Abs(raiseMod) > 0.01)
                {
                    string sk = SkillIdToName(raiseSkill);
                    if (!string.IsNullOrEmpty(sk))
                        lines.Add($"{sk} {(raiseMod > 0 ? "+" : "")}{raiseMod:0.#}");
                }

                int sk1 = IntVal(seBf, "m_skillLevel");
                double sk1Mod = Num(seBf, "m_skillLevelModifier");
                if (sk1 != 0 && Math.Abs(sk1Mod) > 0.01)
                {
                    string sk = SkillIdToName(sk1);
                    if (!string.IsNullOrEmpty(sk))
                        lines.Add($"{sk} {(sk1Mod > 0 ? "+" : "")}{sk1Mod:0.#}");
                }

                void AddPct(string field, string label, bool isMultiplier = false)
                {
                    double v = Num(seBf, field);
                    double pct = isMultiplier ? (v > 0.001 ? (v - 1.0) * 100.0 : 0.0) : v * 100.0;
                    if (Math.Abs(pct) >= 0.5)
                        lines.Add($"{label} {(pct > 0 ? "+" : "")}{Math.Round(pct)}%");
                }

                AddPct("m_speedModifier", "Movement speed");
                AddPct("m_swimSpeedModifier", "Swim speed");
                AddPct("m_eitrRegenMultiplier", "Eitr regen", isMultiplier: true);
                AddPct("m_staminaRegenMultiplier", "Stamina regen", isMultiplier: true);
                AddPct("m_healthRegenMultiplier", "Health regen", isMultiplier: true);
                AddPct("m_jumpStaminaUseModifier", "Jump stamina");
                AddPct("m_runStaminaDrainModifier", "Run stamina");
                AddPct("m_swimStaminaUseModifier", "Swim stamina");
                AddPct("m_attackStaminaUseModifier", "Attack stamina");
                AddPct("m_blockStaminaUseModifier", "Block stamina");
                AddPct("m_dodgeStaminaUseModifier", "Dodge stamina");
                AddPct("m_fallDamageModifier", "Fall damage");
                AddPct("m_stealthModifier", "Stealth");
                AddPct("m_noiseModifier", "Noise");

                if (!seBf["m_jumpModifier"].IsDummy)
                {
                    double jy = Num(seBf["m_jumpModifier"], "y");
                    if (Math.Abs(jy) >= 0.01)
                        lines.Add($"Jump height {(jy > 0 ? "+" : "")}{Math.Round(jy * 100)}%");
                }

                double carry = Num(seBf, "m_addMaxCarryWeight");
                if (Math.Abs(carry) >= 0.5)
                    lines.Add($"Max carry weight {(carry > 0 ? "+" : "")}{Math.Round(carry)}");

                if (!seBf["m_mods"].IsDummy && !seBf["m_mods"]["Array"].IsDummy)
                {
                    foreach (var m in seBf["m_mods"]["Array"].Children)
                    {
                        string dt = DmgTypeName(IntVal(m, "m_type"));
                        string ml = DmgModLabel(IntVal(m, "m_modifier"));
                        if (!string.IsNullOrEmpty(dt) && !string.IsNullOrEmpty(ml))
                            lines.Add($"{ml} {dt} damage taken");
                    }
                }

                return new Dictionary<string, object?>
                {
                    ["name"] = seName,
                    ["ttl"] = Math.Round(ttl, 1),
                    ["body"] = string.Join("\n", lines)
                };
            }

            var exported = new List<Dictionary<string, object?>>();
            var seenPrefabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in targets)
            {
                string prefabName = Path.GetFileNameWithoutExtension(entry.AssetPath);
                if (!seenPrefabs.Add(prefabName)) continue;

                var b = GetBundle(entry.BundleName);
                if (b == null) continue;
                if (!b.Value.ContainerMap.TryGetValue(entry.AssetPath, out long goPathId)) continue;
                var goInfo = b.Value.File.file.GetAssetInfo(goPathId);
                if (goInfo == null || goInfo.TypeId != (int)AssetClassID.GameObject) continue;
                var goBf = am.GetBaseField(b.Value.File, goInfo);
                if (goBf == null) continue;

                foreach (var c in goBf["m_Component"]["Array"].Children)
                {
                    long cid = c["component"]["m_PathID"].AsLong;
                    if (cid == 0) continue;
                    var cInf = b.Value.File.file.GetAssetInfo(cid);
                    if (cInf == null || cInf.TypeId != (int)AssetClassID.MonoBehaviour) continue;

                    AssetTypeValueField? mbBf;
                    try { mbBf = am.GetBaseField(b.Value.File, cInf); }
                    catch { continue; }
                    if (mbBf == null) continue;

                    var itemData = mbBf["m_itemData"];
                    if (itemData.IsDummy || itemData["m_shared"].IsDummy) continue;

                    var sh = itemData["m_shared"];
                    int iconCount = (!sh["m_icons"].IsDummy && !sh["m_icons"]["Array"].IsDummy)
                        ? sh["m_icons"]["Array"].Children.Count
                        : 0;

                    var dmgMods = new List<Dictionary<string, int>>();
                    if (!sh["m_damageModifiers"].IsDummy && !sh["m_damageModifiers"]["Array"].IsDummy)
                    {
                        foreach (var dm in sh["m_damageModifiers"]["Array"].Children)
                        {
                            dmgMods.Add(new Dictionary<string, int>
                            {
                                ["type"] = IntVal(dm, "m_type"),
                                ["modifier"] = IntVal(dm, "m_modifier")
                            });
                        }
                    }

                    string rawName = StrVal(sh, "m_name");
                    string rawDesc = StrVal(sh, "m_description");

                    exported.Add(new Dictionary<string, object?>
                    {
                        ["prefab"] = prefabName,
                        ["assetPath"] = entry.AssetPath,
                        ["rawName"] = rawName,
                        ["name"] = LocalizeString(rawName, loc),
                        ["rawDescription"] = rawDesc,
                        ["description"] = LocalizeString(rawDesc, loc),
                        ["iconCount"] = iconCount,
                        ["itemType"] = IntVal(sh, "m_itemType"),
                        ["skillType"] = IntVal(sh, "m_skillType"),
                        ["animationState"] = IntVal(sh, "m_animationState"),
                        ["ammoType"] = StrVal(sh, "m_ammoType"),
                        ["maxQuality"] = Math.Max(1, IntVal(sh, "m_maxQuality")),
                        ["maxStackSize"] = Math.Max(1, IntVal(sh, "m_maxStackSize")),
                        ["weight"] = Math.Round(Num(sh, "m_weight"), 2),
                        ["teleportable"] = BoolVal(sh, "m_teleportable"),
                        ["useDurability"] = BoolVal(sh, "m_useDurability"),
                        ["maxDurability"] = Math.Round(Num(sh, "m_maxDurability"), 2),
                        ["durabilityPerLevel"] = Math.Round(Num(sh, "m_durabilityPerLevel"), 2),
                        ["movementModifier"] = Math.Round(Num(sh, "m_movementModifier"), 3),
                        ["backstabBonus"] = Math.Round(Num(sh, "m_backstabBonus"), 2),
                        ["knockback"] = Math.Round(Num(sh, "m_attackForce"), 2),
                        ["blockPower"] = Math.Round(Num(sh, "m_blockPower"), 2),
                        ["blockPowerPerLevel"] = Math.Round(Num(sh, "m_blockPowerPerLevel"), 2),
                        ["timedBlockBonus"] = Math.Round(Num(sh, "m_timedBlockBonus"), 2),
                        ["armor"] = Math.Round(Num(sh, "m_armor"), 2),
                        ["armorPerLevel"] = Math.Round(Num(sh, "m_armorPerLevel"), 2),
                        ["damageModifiers"] = dmgMods,
                        ["food"] = Math.Round(Num(sh, "m_food"), 2),
                        ["foodStamina"] = Math.Round(Num(sh, "m_foodStamina"), 2),
                        ["foodEitr"] = Math.Round(Num(sh, "m_foodEitr"), 2),
                        ["foodRegen"] = Math.Round(Num(sh, "m_foodRegen"), 2),
                        ["foodBurnTime"] = Math.Round(Num(sh, "m_foodBurnTime"), 2),
                        ["damages"] = ReadDamages(sh["m_damages"]),
                        ["damagesPerLevel"] = ReadDamages(sh["m_damagesPerLevel"]),
                        ["attack"] = ReadAttack(sh["m_attack"]),
                        ["secondaryAttack"] = ReadAttack(sh["m_secondaryAttack"]),
                        ["setName"] = StrVal(sh, "m_setName"),
                        ["setSize"] = IntVal(sh, "m_setSize"),
                        ["hasEquipStatusEffect"] = HasRef(sh, "m_equipStatusEffect"),
                        ["hasSetStatusEffect"] = HasRef(sh, "m_setStatusEffect"),
                        ["hasConsumeStatusEffect"] = HasRef(sh, "m_consumeStatusEffect"),
                        ["setStatusEffect"] = ReadStatusEffect(b.Value.File, sh["m_setStatusEffect"]),
                        ["equipStatusEffect"] = ReadStatusEffect(b.Value.File, sh["m_equipStatusEffect"]),
                        ["consumeStatusEffect"] = ReadStatusEffect(b.Value.File, sh["m_consumeStatusEffect"]),
                        ["maxAdrenaline"] = Math.Round(Num(sh, "m_maxAdrenaline"), 1),
                        ["fullAdrenalineStatusEffect"] = ReadStatusEffect(b.Value.File, sh["m_fullAdrenalineSE"])
                    });
                    break;
                }
            }

            string? dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var sorted = exported.OrderBy(i => i["prefab"]?.ToString(), StringComparer.OrdinalIgnoreCase).ToList();
            File.WriteAllText(outPath, JsonSerializer.Serialize(sorted, new JsonSerializerOptions { WriteIndented = false }));
            Console.WriteLine($"Exported {sorted.Count} ItemDrop prefabs (with {sorted.Count(x => (int)(x["iconCount"] ?? 0) > 0)} having icons) to {outPath}");
        }

        static void PrintHelp()
        {
            Console.WriteLine(@"
Valheim Asset, Prefab & Localization Inspector CLI Tool
Usage:
  inspect-assets.ps1 [options]

Options:
  -s, --search <Query>               Search SoftRef asset manifests for prefabs/assets matching <Query> (and inspect matched ItemDrop prefabs).
  -p, --prefab <PrefabName>          Inspect a specific prefab's GameObject hierarchy, components, and serialized MonoBehaviour fields.
  -l, --localization <Query>         Search Valheim's embedded English localization dictionary by $key or English text.
  -ab, --audit-bundle <BundlePath>   Audit a compiled Unity AssetBundle (.bundle) for naming, shader, layer, and AnimationClip issues.
  -v, --valheim-path <Path>          Path to Valheim folder (auto-detected if omitted).
  -h, --help                         Show help.

Examples:
  Search for prefabs matching 'boar':
    inspect-assets.ps1 -Search boar
  Inspect the full hierarchy and components of the Boar or piece_chest_wood prefab:
    inspect-assets.ps1 -Prefab Boar
    inspect-assets.ps1 -Prefab piece_chest_wood
  Look up vanilla localization keys for 'tame' or 'item_backstab':
    inspect-assets.ps1 -Localization item_backstab
");
        }
    }
}
