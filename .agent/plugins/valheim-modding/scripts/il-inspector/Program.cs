using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.Metadata;
using ICSharpCode.Decompiler.TypeSystem;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValheimILInspector
{
    class Program
    {
        static int Main(string[] args)
        {
            if (args.Length == 0 || args.Contains("-h") || args.Contains("--help"))
            {
                PrintHelp();
                return 0;
            }

            string? explicitAsm = GetArgValue(args, "--assembly", "-a");
            string defaultAsm = explicitAsm ?? FindDefaultAssembly();
            string? whoPatches = GetArgValue(args, "--who-patches", "-w");
            string? auditMod = GetArgValue(args, "--audit-mod", "-u");
            string? inspectMod = GetArgValue(args, "--inspect-mod", "-i");
            string? searchMods = GetArgValue(args, "--search-mods", "--find-mods");
            bool hasSearchFlag = HasFlag(args, "--search-mods", "--find-mods");
            bool listSystems = HasFlag(args, "--systems", "-s");
            bool decompile = HasFlag(args, "--decompile", "-d");
            bool quiet = HasFlag(args, "--quiet", "-q");

            if (listSystems)
            {
                ModAuditor.ListSystems();
                return 0;
            }

            if (!string.IsNullOrEmpty(whoPatches))
            {
                ModAuditor.QueryWhoPatches(whoPatches);
                return 0;
            }

            if (!string.IsNullOrEmpty(auditMod))
            {
                return ModAuditor.AuditModDll(auditMod, defaultAsm, quiet);
            }

            if (!string.IsNullOrEmpty(inspectMod))
            {
                return ModInspector.Inspect(inspectMod, decompile);
            }

            if (hasSearchFlag || !string.IsNullOrEmpty(searchMods))
            {
                string? query = searchMods ?? GetArgValue(args, "--query", "-Q");
                string? cat = GetArgValue(args, "--category", "-C");
                string? author = GetArgValue(args, "--author", "-A");
                string? minDlStr = GetArgValue(args, "--min-downloads", "--min-dl");
                int minDl = int.TryParse(minDlStr, out int m) ? m : 0;
                string sort = GetArgValue(args, "--sort", "-S") ?? "downloads";
                string? limitStr = GetArgValue(args, "--limit", "-n");
                int limit = int.TryParse(limitStr, out int l) ? l : 25;
                bool showDeprecated = HasFlag(args, "--deprecated", "--dep");
                bool refresh = HasFlag(args, "--refresh", "-r");
                return ModSearcher.Search(query, cat, minDl, author, sort, limit, showDeprecated, refresh);
            }

            if (string.IsNullOrEmpty(defaultAsm) || !File.Exists(defaultAsm))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Could not locate assembly_valheim.dll at: {defaultAsm}");
                Console.ResetColor();
                return 1;
            }

            try
            {
                List<string> candidateAssemblies = GetCandidateAssemblies(defaultAsm, explicitAsm != null);

                string? typeName = GetArgValue(args, "--type", "-t");
                string? methodName = GetArgValue(args, "--method", "-m");
                string? callsTo = GetArgValue(args, "--calls-to", "-c");
                string? fieldAccess = GetArgValue(args, "--field-access", "-f");

                if (!string.IsNullOrEmpty(callsTo))
                {
                    SearchCallsAcross(candidateAssemblies, callsTo);
                    return 0;
                }

                if (!string.IsNullOrEmpty(fieldAccess))
                {
                    SearchFieldAccessAcross(candidateAssemblies, fieldAccess);
                    return 0;
                }

                if (string.IsNullOrEmpty(typeName))
                {
                    if (explicitAsm != null && File.Exists(explicitAsm))
                    {
                        ListAssemblyTypes(explicitAsm);
                        return 0;
                    }
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("[Warning] No --type, --calls-to, --field-access, --who-patches, or --audit-mod specified.");
                    Console.ResetColor();
                    PrintHelp();
                    return 1;
                }

                var (matchedAsmPath, matchedAsm, type) = FindTypeAcross(candidateAssemblies, typeName);
                if (type == null || matchedAsmPath == null || matchedAsm == null)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Error] Type '{typeName}' not found across inspected assemblies ({string.Join(", ", candidateAssemblies.Select(Path.GetFileName))}).");
                    Console.ResetColor();
                    return 1;
                }

                if (decompile)
                {
                    DecompileCSharp(matchedAsmPath, type, methodName);
                }
                else if (!string.IsNullOrEmpty(methodName))
                {
                    DisassembleMethod(type, methodName);
                }
                else
                {
                    InspectType(type, Path.GetFileName(matchedAsmPath));
                }

                return 0;
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Inspection failed: {ex.Message}");
                Console.ResetColor();
                return 1;
            }
        }

        static void ListAssemblyTypes(string asmPath)
        {
            using var asm = AssemblyDefinition.ReadAssembly(asmPath);
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Assembly Types: {Path.GetFileName(asmPath)} ===");
            Console.ResetColor();

            foreach (var t in asm.MainModule.Types.Where(t => !t.Name.StartsWith("<")).OrderBy(t => t.FullName))
            {
                Console.WriteLine($"  {t.FullName} ({t.Methods.Count} methods, {t.Fields.Count} fields)");
            }
        }

        static List<string> GetCandidateAssemblies(string primaryAsmPath, bool explicitOnly)
        {
            var list = new List<string> { primaryAsmPath };
            if (explicitOnly) return list;

            string? managedDir = Path.GetDirectoryName(primaryAsmPath);
            if (!string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
            {
                string[] extraNames = { "assembly_utils.dll", "assembly_guiutils.dll", "gui_framework.dll", "SoftReferenceableAssets.dll" };
                foreach (string name in extraNames)
                {
                    string p = Path.Combine(managedDir, name);
                    if (File.Exists(p) && !list.Contains(p, StringComparer.OrdinalIgnoreCase))
                        list.Add(p);
                }
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string jotunnDev = Path.Combine(appData, "r2modmanPlus-local", "Valheim", "profiles", "DEV", "BepInEx", "plugins", "ValheimModding-Jotunn", "Jotunn.dll");
            if (File.Exists(jotunnDev) && !list.Contains(jotunnDev, StringComparer.OrdinalIgnoreCase))
                list.Add(jotunnDev);

            return list;
        }

        static (string? Path, AssemblyDefinition? Asm, TypeDefinition? Type) FindTypeAcross(List<string> asmPaths, string name)
        {
            var readerParams = new ReaderParameters { ReadSymbols = false };
            string normalized = name.Replace('+', '.');

            foreach (string path in asmPaths)
            {
                try
                {
                    var asm = AssemblyDefinition.ReadAssembly(path, readerParams);
                    var exact = asm.MainModule.GetType(name);
                    if (exact != null) return (path, asm, exact);

                    var match = asm.MainModule.Types.SelectMany(GetAllTypesAndNested)
                        .FirstOrDefault(t =>
                            t.Name.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                            t.FullName.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                            t.FullName.Replace('/', '.').Equals(normalized, StringComparison.OrdinalIgnoreCase));
                    if (match != null) return (path, asm, match);
                }
                catch { }
            }
            return (null, null, null);
        }

        static void DecompileCSharp(string asmPath, TypeDefinition cecilType, string? methodName)
        {
            string? managedDir = Path.GetDirectoryName(asmPath);
            var resolver = new UniversalAssemblyResolver(asmPath, false, ".NETStandard,Version=v2.1");
            if (!string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
            {
                resolver.AddSearchDirectory(managedDir);
            }
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string devProfile = Path.Combine(appData, "r2modmanPlus-local", "Valheim", "profiles", "DEV", "BepInEx");
            if (Directory.Exists(devProfile))
            {
                string core = Path.Combine(devProfile, "core");
                if (Directory.Exists(core)) resolver.AddSearchDirectory(core);
                string jotunnDir = Path.Combine(devProfile, "plugins", "ValheimModding-Jotunn");
                if (Directory.Exists(jotunnDir)) resolver.AddSearchDirectory(jotunnDir);
            }

            var settings = new DecompilerSettings(LanguageVersion.Latest)
            {
                ThrowOnAssemblyResolveErrors = false,
                ShowXmlDocumentation = false
            };

            var decompiler = new CSharpDecompiler(asmPath, resolver, settings);
            string fullTypeName = cecilType.FullName.Replace('/', '+');
            var nameObj = new FullTypeName(fullTypeName);

            if (string.IsNullOrEmpty(methodName))
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine($"\n=== Decompiled C# Type: {cecilType.FullName} [{Path.GetFileName(asmPath)}] ===");
                Console.ResetColor();
                Console.WriteLine(decompiler.DecompileTypeAsString(nameObj));
                return;
            }

            ITypeDefinition? typeDef = decompiler.TypeSystem.MainModule.GetTypeDefinition(nameObj);
            if (typeDef == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Could not resolve type '{fullTypeName}' in decompiler type system.");
                Console.ResetColor();
                return;
            }

            var matchedMethods = typeDef.Methods
                .Where(m => m.Name.Equals(methodName, StringComparison.OrdinalIgnoreCase)
                         || (methodName == ".ctor" && m.IsConstructor))
                .ToList();

            if (matchedMethods.Count == 0)
            {
                matchedMethods = typeDef.Methods
                    .Where(m => m.Name.Contains(methodName, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (matchedMethods.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Method '{methodName}' not found on type '{cecilType.FullName}'.");
                Console.ResetColor();
                return;
            }

            var handles = matchedMethods.Select(m => m.MetadataToken).ToList();
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"\n=== Decompiled C# Method(s): {cecilType.Name}.{methodName} [{Path.GetFileName(asmPath)}] ===");
            Console.ResetColor();
            Console.WriteLine(decompiler.DecompileAsString(handles));
        }

        static IEnumerable<TypeDefinition> GetAllTypesAndNested(TypeDefinition type)
        {
            yield return type;
            foreach (var nested in type.NestedTypes)
            {
                foreach (var child in GetAllTypesAndNested(nested))
                    yield return child;
            }
        }

        static void InspectType(TypeDefinition type, string asmFileName)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Type: {type.FullName} ({type.Attributes}) [{asmFileName}] ===");
            if (type.BaseType != null)
                Console.WriteLine($"Base Type: {type.BaseType.FullName}");
            Console.ResetColor();

            Console.WriteLine("\n--- Fields ---");
            foreach (var f in type.Fields)
            {
                string access = GetAccessString(f);
                string isStatic = f.IsStatic ? " static" : "";
                string constant = f.HasConstant ? $" = {f.Constant}" : "";
                Console.WriteLine($"  [{access}{isStatic}] {f.FieldType.Name} {f.Name}{constant}");
            }

            Console.WriteLine("\n--- Properties ---");
            foreach (var p in type.Properties)
            {
                Console.WriteLine($"  {p.PropertyType.Name} {p.Name} {{ {(p.GetMethod != null ? "get; " : "")}{(p.SetMethod != null ? "set; " : "")}}}");
            }

            Console.WriteLine("\n--- Methods ---");
            foreach (var m in type.Methods)
            {
                string access = GetAccessString(m);
                string isStatic = m.IsStatic ? " static" : "";
                string pars = string.Join(", ", m.Parameters.Select(p => $"{p.ParameterType.Name} {p.Name}"));
                Console.WriteLine($"  [{access}{isStatic}] {m.ReturnType.Name} {m.Name}({pars})");
            }
        }

        static void DisassembleMethod(TypeDefinition type, string methodName)
        {
            var methods = type.Methods.Where(m => m.Name.Equals(methodName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (methods.Count == 0)
            {
                methods = type.Methods.Where(m => m.Name.Contains(methodName, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (methods.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Method '{methodName}' not found on type '{type.Name}'.");
                Console.ResetColor();
                return;
            }

            foreach (var m in methods)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                string pars = string.Join(", ", m.Parameters.Select(p => $"{p.ParameterType.Name} {p.Name}"));
                Console.WriteLine($"\n=== Method: {type.Name}.{m.Name}({pars}) -> {m.ReturnType.Name} ===");
                Console.ResetColor();

                if (!m.HasBody)
                {
                    Console.WriteLine("  (No method body / abstract or extern)");
                    continue;
                }

                Console.WriteLine($"  MaxStack: {m.Body.MaxStackSize}, Locals: {m.Body.Variables.Count}");
                foreach (var loc in m.Body.Variables)
                {
                    Console.WriteLine($"    V_{loc.Index}: {loc.VariableType.Name}");
                }
                Console.WriteLine("  --- IL Instructions ---");
                foreach (var inst in m.Body.Instructions)
                {
                    string operand = inst.Operand != null ? inst.Operand.ToString() ?? "" : "";
                    Console.WriteLine($"    IL_{inst.Offset:X4}: {inst.OpCode,-12} {operand}");
                }
            }
        }

        static void SearchCallsAcross(List<string> asmPaths, string searchTarget)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Searching all calls matching '{searchTarget}' ===");
            Console.ResetColor();

            int matchCount = 0;
            var readerParams = new ReaderParameters { ReadSymbols = false };
            foreach (string path in asmPaths)
            {
                try
                {
                    var asm = AssemblyDefinition.ReadAssembly(path, readerParams);
                    string asmTag = Path.GetFileName(path);
                    foreach (var t in asm.MainModule.Types.SelectMany(GetAllTypesAndNested))
                    {
                        foreach (var m in t.Methods)
                        {
                            if (!m.HasBody) continue;
                            foreach (var inst in m.Body.Instructions)
                            {
                                if ((inst.OpCode == OpCodes.Call || inst.OpCode == OpCodes.Callvirt) &&
                                    inst.Operand != null &&
                                    inst.Operand.ToString()!.Contains(searchTarget, StringComparison.OrdinalIgnoreCase))
                                {
                                    Console.WriteLine($"  [{asmTag}] {t.Name}.{m.Name} at IL_{inst.Offset:X4} -> {inst.Operand}");
                                    matchCount++;
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            Console.WriteLine($"Found {matchCount} call sites.");
        }

        static void SearchFieldAccessAcross(List<string> asmPaths, string fieldName)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Searching all access to field '{fieldName}' ===");
            Console.ResetColor();

            int matchCount = 0;
            var readerParams = new ReaderParameters { ReadSymbols = false };
            foreach (string path in asmPaths)
            {
                try
                {
                    var asm = AssemblyDefinition.ReadAssembly(path, readerParams);
                    string asmTag = Path.GetFileName(path);
                    foreach (var t in asm.MainModule.Types.SelectMany(GetAllTypesAndNested))
                    {
                        foreach (var m in t.Methods)
                        {
                            if (!m.HasBody) continue;
                            foreach (var inst in m.Body.Instructions)
                            {
                                if (inst.Operand is FieldReference f &&
                                    f.Name.Equals(fieldName, StringComparison.OrdinalIgnoreCase))
                                {
                                    Console.WriteLine($"  [{asmTag}] {t.Name}.{m.Name} [{inst.OpCode}] {f.DeclaringType.Name}.{f.Name} at IL_{inst.Offset:X4}");
                                    matchCount++;
                                }
                            }
                        }
                    }
                }
                catch { }
            }
            Console.WriteLine($"Found {matchCount} references.");
        }

        static string GetAccessString(FieldDefinition f)
        {
            if (f.IsPublic) return "public";
            if (f.IsPrivate) return "private";
            if (f.IsFamily) return "protected";
            if (f.IsAssembly) return "internal";
            return "other";
        }

        static string GetAccessString(MethodDefinition m)
        {
            if (m.IsPublic) return "public";
            if (m.IsPrivate) return "private";
            if (m.IsFamily) return "protected";
            if (m.IsAssembly) return "internal";
            return "other";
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

        public static string FindDefaultAssembly()
        {
            if (File.Exists("Environment.props"))
            {
                try
                {
                    string content = File.ReadAllText("Environment.props");
                    var match = System.Text.RegularExpressions.Regex.Match(content, @"<ValheimPath>(.+?)</ValheimPath>");
                    if (match.Success)
                    {
                        string candidate = Path.Combine(match.Groups[1].Value.Trim(), "valheim_Data", "Managed", "assembly_valheim.dll");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                catch { }
            }

            string defaultPath1 = @"C:\Program Files (x86)\Steam\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll";
            if (File.Exists(defaultPath1)) return defaultPath1;

            string defaultPath2 = @"C:\Program Files\Steam\steamapps\common\Valheim\valheim_Data\Managed\assembly_valheim.dll";
            if (File.Exists(defaultPath2)) return defaultPath2;

            return defaultPath1;
        }

        static void PrintHelp()
        {
            Console.WriteLine(@"
Valheim IL & C# Inspector CLI Tool
Usage:
  inspect-assembly.ps1 [options]

Options:
  -t, --type <TypeName>              Inspect fields, properties, and methods of a type (searches assembly_valheim, assembly_utils, assembly_guiutils, Jotunn).
  -m, --method <MethodName>          Target a specific method on --type (outputs IL instructions by default, or C# if --decompile is set).
  -d, --decompile                    Decompile the target --type or --method into clean C# source code instead of raw CIL.
  -c, --calls-to <Substring>         Search all methods across game assemblies that call a specific method or type.
  -f, --field-access <FieldName>     Search all instructions loading or storing a specific field.
  -w, --who-patches <Query>          Query Top-100 Thunderstore mods patching a method or system (e.g. 'Player.ConsumeResources' or 'system:crafting payment').
  -s, --systems                      List all 24 Valheim functional conflict systems and their constituent methods.
  -u, --audit-mod <PathToModDll>     Run static CIL bytecode engine audit on a compiled mod DLL.
  -i, --inspect-mod <Author/Mod>     Inspect a Thunderstore mod or local DLL: Harmony patches, RPCs, components, and safety audit.
      --search-mods [Query]          Search all 14,000+ Thunderstore packages (--category, --author, --min-downloads, --sort, --limit).
  -q, --quiet                        Compact 1-line output for --audit-mod when 0 problems and 0 warnings are found.
  -a, --assembly <Path>              Path to a specific DLL to inspect (auto-detected if omitted).
  -h, --help                         Show help.

Examples:
  Search Thunderstore packages:
    search-mods.ps1 -Query ""enchant"" -Category ""Gameplay"" -MinDownloads 1000
  Inspect a mod's Harmony hooks, RPCs, and architecture:
    inspect-assembly.ps1 -InspectMod Smoothbrain/EpicLoot
  Decompile a method to clean C#:
    inspect-assembly.ps1 -Type InventoryGui -Method DoCrafting -Decompile
  Audit a compiled mod DLL for engine bugs:
    inspect-assembly.ps1 -AuditMod .\bin\Release\netstandard2.1\MyMod.dll
");
        }
    }
}
