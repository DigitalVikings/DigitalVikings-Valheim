using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValheimILInspector
{
    public class DiscoveredPatch
    {
        public string TargetType { get; set; } = "";
        public string TargetMethod { get; set; } = "";
        public string PatchType { get; set; } = ""; // Prefix, Postfix, Transpiler, Finalizer
        public string PatchMethodSignature { get; set; } = "";
        public string PatchClass { get; set; } = "";
        public bool HasRunOriginalCheck { get; set; }
        public bool ReturnsBool { get; set; }
    }

    public static class ModInspector
    {
        public static int Inspect(string inputPath, bool verbose = false)
        {
            string dllPath = inputPath;
            if (!File.Exists(dllPath))
            {
                // Try resolving via Thunderstore slug
                try
                {
                    dllPath = ModSearcher.ResolveAndDownloadMod(inputPath);
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"[Error] Could not resolve mod '{inputPath}': {ex.Message}");
                    Console.ResetColor();
                    return 1;
                }
            }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"================================================================================");
            Console.WriteLine($"                  VALHEIM MOD ARCHITECTURAL INSPECTOR                           ");
            Console.WriteLine($"================================================================================");
            Console.ResetColor();
            Console.WriteLine($"Assembly: {Path.GetFileName(dllPath)}");
            Console.WriteLine($"Path:     {dllPath}");
            Console.WriteLine();

            string? defaultGameAsm = Program.FindDefaultAssembly();
            var resolver = CreateResolver(dllPath, defaultGameAsm);
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false };

            using var stream = new MemoryStream(File.ReadAllBytes(dllPath));
            using var asm = AssemblyDefinition.ReadAssembly(stream, readerParams);

            // 1. BepInPlugin Metadata
            PrintPluginMetadata(asm);

            // 2. Discover Harmony Patches
            var patches = DiscoverPatches(asm);
            PrintPatches(patches);

            // 3. Custom MonoBehaviours & Components
            PrintCustomComponents(asm);

            // 4. Network RPCs
            PrintRpcMethods(asm);

            // 5. Automated Architectural Audit
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"--- 5. Static Architectural Safety Audit ---");
            Console.ResetColor();
            ModAuditor.AuditModDll(dllPath, defaultGameAsm ?? "", quiet: false);

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"To decompile specific methods from this mod: inspect-assembly.ps1 -Assembly \"{dllPath}\" -Type <TypeName> -Method <MethodName> -Decompile");
            Console.ResetColor();
            return 0;
        }

        private static DefaultAssemblyResolver CreateResolver(string dllPath, string? valheimAsmPath)
        {
            var resolver = new DefaultAssemblyResolver();
            string? dir = Path.GetDirectoryName(dllPath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                resolver.AddSearchDirectory(dir);
            }

            if (!string.IsNullOrEmpty(valheimAsmPath) && File.Exists(valheimAsmPath))
            {
                string? managedDir = Path.GetDirectoryName(valheimAsmPath);
                if (!string.IsNullOrEmpty(managedDir) && Directory.Exists(managedDir))
                {
                    resolver.AddSearchDirectory(managedDir);
                    string? valheimRoot = Path.GetDirectoryName(Path.GetDirectoryName(managedDir));
                    if (!string.IsNullOrEmpty(valheimRoot))
                    {
                        string bepCore = Path.Combine(valheimRoot, "BepInEx", "core");
                        if (Directory.Exists(bepCore)) resolver.AddSearchDirectory(bepCore);
                    }
                }
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string r2Profiles = Path.Combine(appData, "r2modmanPlus-local", "Valheim", "profiles");
            if (Directory.Exists(r2Profiles))
            {
                foreach (string profDir in Directory.GetDirectories(r2Profiles))
                {
                    string core = Path.Combine(profDir, "BepInEx", "core");
                    if (Directory.Exists(core)) resolver.AddSearchDirectory(core);
                }
            }

            return resolver;
        }

        private static void PrintPluginMetadata(AssemblyDefinition asm)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"--- 1. BepInEx Plugin Registration ---");
            Console.ResetColor();

            bool foundPlugin = false;
            foreach (var type in asm.MainModule.Types)
            {
                CustomAttribute? bepinAttr = null;
                try
                {
                    bepinAttr = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.Name == "BepInPlugin");
                }
                catch { }

                if (bepinAttr != null)
                {
                    string guid = "";
                    string name = "";
                    string ver = "";
                    try
                    {
                        if (bepinAttr.ConstructorArguments.Count >= 3)
                        {
                            guid = bepinAttr.ConstructorArguments[0].Value?.ToString() ?? "";
                            name = bepinAttr.ConstructorArguments[1].Value?.ToString() ?? "";
                            ver = bepinAttr.ConstructorArguments[2].Value?.ToString() ?? "";
                        }
                    }
                    catch { }

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"  Plugin:      {name} (v{ver})");
                    Console.ForegroundColor = ConsoleColor.Gray;
                    Console.WriteLine($"  GUID:        {guid}");
                    Console.WriteLine($"  Entry Class: {type.FullName}");
                    Console.ResetColor();

                    var deps = new List<string>();
                    try
                    {
                        foreach (var a in type.CustomAttributes.Where(a => a.AttributeType.Name == "BepInDependency"))
                        {
                            if (a.ConstructorArguments.Count > 0)
                            {
                                string? d = a.ConstructorArguments[0].Value?.ToString();
                                if (!string.IsNullOrEmpty(d)) deps.Add(d);
                            }
                        }
                    }
                    catch { }

                    if (deps.Count > 0)
                    {
                        Console.WriteLine($"  Dependencies: {string.Join(", ", deps)}");
                    }
                    foundPlugin = true;
                }
            }

            if (!foundPlugin)
            {
                Console.WriteLine("  No [BepInPlugin] entry point found (library or secondary assembly).");
            }
            Console.WriteLine();
        }

        private static List<DiscoveredPatch> DiscoverPatches(AssemblyDefinition asm)
        {
            var results = new List<DiscoveredPatch>();

            foreach (var type in asm.MainModule.Types.Concat(asm.MainModule.Types.SelectMany(t => t.NestedTypes)))
            {
                List<CustomAttribute> classPatchAttrs = new();
                try
                {
                    classPatchAttrs = type.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch").ToList();
                }
                catch { }

                string classTargetType = "";
                string classTargetMethod = "";

                foreach (var attr in classPatchAttrs)
                {
                    try { ExtractPatchTarget(attr, ref classTargetType, ref classTargetMethod); } catch { }
                }

                foreach (var method in type.Methods)
                {
                    string methodTargetType = classTargetType;
                    string methodTargetMethod = classTargetMethod;

                    try
                    {
                        var methodPatchAttrs = method.CustomAttributes.Where(a => a.AttributeType.Name == "HarmonyPatch").ToList();
                        foreach (var attr in methodPatchAttrs)
                        {
                            try { ExtractPatchTarget(attr, ref methodTargetType, ref methodTargetMethod); } catch { }
                        }
                    }
                    catch { }

                    string patchType = "";
                    try
                    {
                        if (method.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyPrefix") || method.Name.Equals("Prefix", StringComparison.OrdinalIgnoreCase))
                            patchType = "Prefix";
                        else if (method.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyPostfix") || method.Name.Equals("Postfix", StringComparison.OrdinalIgnoreCase))
                            patchType = "Postfix";
                        else if (method.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyTranspiler") || method.Name.Equals("Transpiler", StringComparison.OrdinalIgnoreCase))
                            patchType = "Transpiler";
                        else if (method.CustomAttributes.Any(a => a.AttributeType.Name == "HarmonyFinalizer") || method.Name.Equals("Finalizer", StringComparison.OrdinalIgnoreCase))
                            patchType = "Finalizer";
                    }
                    catch { }

                    if (!string.IsNullOrEmpty(patchType) && (!string.IsNullOrEmpty(methodTargetType) || !string.IsNullOrEmpty(methodTargetMethod)))
                    {
                        bool hasRunOriginal = method.Parameters.Any(p => p.Name == "__runOriginal");
                        bool returnsBool = method.ReturnType.FullName == "System.Boolean";

                        string sig = $"{method.ReturnType.Name} {method.Name}({string.Join(", ", method.Parameters.Select(p => $"{p.ParameterType.Name} {p.Name}"))})";

                        results.Add(new DiscoveredPatch
                        {
                            TargetType = string.IsNullOrEmpty(methodTargetType) ? "(UnknownType)" : methodTargetType,
                            TargetMethod = string.IsNullOrEmpty(methodTargetMethod) ? "(Multiple/All)" : methodTargetMethod,
                            PatchType = patchType,
                            PatchClass = type.FullName,
                            PatchMethodSignature = sig,
                            HasRunOriginalCheck = hasRunOriginal,
                            ReturnsBool = returnsBool
                        });
                    }
                }
            }

            return results;
        }

        private static void ExtractPatchTarget(CustomAttribute attr, ref string targetType, ref string targetMethod)
        {
            foreach (var arg in attr.ConstructorArguments)
            {
                if (arg.Value is TypeReference tr)
                {
                    targetType = tr.Name;
                }
                else if (arg.Value is string s)
                {
                    if (string.IsNullOrEmpty(targetType) && (s.Contains(".") || char.IsUpper(s[0])))
                    {
                        targetMethod = s;
                    }
                    else
                    {
                        targetMethod = s;
                    }
                }
            }

            foreach (var prop in attr.Properties)
            {
                if (prop.Name == "MethodType" && prop.Argument.Value != null)
                {
                    targetMethod += $" [{prop.Argument.Value}]";
                }
            }
        }

        private static void PrintPatches(List<DiscoveredPatch> patches)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"--- 2. Harmony Patches ({patches.Count} Hooks Discovered) ---");
            Console.ResetColor();

            if (patches.Count == 0)
            {
                Console.WriteLine("  No declarative [HarmonyPatch] hooks detected.");
                Console.WriteLine();
                return;
            }

            var grouped = patches.GroupBy(p => p.TargetType).OrderBy(g => g.Key);

            foreach (var group in grouped)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"  Target Class: {group.Key}");
                Console.ResetColor();

                foreach (var patch in group.OrderBy(p => p.TargetMethod))
                {
                    ConsoleColor badgeColor = patch.PatchType switch
                    {
                        "Prefix" => ConsoleColor.Magenta,
                        "Postfix" => ConsoleColor.Green,
                        "Transpiler" => ConsoleColor.Blue,
                        "Finalizer" => ConsoleColor.Cyan,
                        _ => ConsoleColor.Gray
                    };

                    Console.Write($"    -> {patch.TargetMethod,-30} ");
                    Console.ForegroundColor = badgeColor;
                    Console.Write($"[{patch.PatchType,-10}] ");
                    Console.ForegroundColor = ConsoleColor.Gray;
                    Console.Write($"{patch.PatchClass}::{patch.PatchMethodSignature}");

                    if (patch.PatchType == "Prefix" && patch.ReturnsBool && !patch.HasRunOriginalCheck)
                    {
                        Console.ForegroundColor = ConsoleColor.Red;
                        Console.Write(" [!] Missing __runOriginal");
                    }

                    Console.ResetColor();
                    Console.WriteLine();
                }
            }
            Console.WriteLine();
        }

        private static void PrintCustomComponents(AssemblyDefinition asm)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"--- 3. Custom Game Components & Monobehaviours ---");
            Console.ResetColor();

            var customComponents = new List<string>();

            foreach (var type in asm.MainModule.Types)
            {
                if (type.BaseType != null)
                {
                    string baseName = type.BaseType.Name;
                    if (baseName is "MonoBehaviour" or "StatusEffect" or "SE_Stats" or "ItemDrop" or "Piece" or "MonsterAI" or "BaseAI")
                    {
                        customComponents.Add($"  {type.FullName} : {baseName} ({type.Methods.Count} methods, {type.Fields.Count} fields)");
                    }
                }
            }

            if (customComponents.Count == 0)
            {
                Console.WriteLine("  No custom MonoBehaviour or StatusEffect sub-classes.");
            }
            else
            {
                foreach (var c in customComponents.Take(25))
                {
                    Console.WriteLine(c);
                }
                if (customComponents.Count > 25)
                {
                    Console.WriteLine($"  ... and {customComponents.Count - 25} more components.");
                }
            }
            Console.WriteLine();
        }

        private static void PrintRpcMethods(AssemblyDefinition asm)
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"--- 4. Network RPCs & Message Handlers ---");
            Console.ResetColor();

            var rpcs = new List<string>();
            foreach (var type in asm.MainModule.Types)
            {
                foreach (var method in type.Methods)
                {
                    if (method.Name.StartsWith("RPC_", StringComparison.OrdinalIgnoreCase))
                    {
                        rpcs.Add($"  {type.Name}::{method.Name}({string.Join(", ", method.Parameters.Select(p => p.ParameterType.Name))})");
                    }
                }
            }

            if (rpcs.Count == 0)
            {
                Console.WriteLine("  No RPC_* methods declared.");
            }
            else
            {
                foreach (var r in rpcs)
                {
                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine(r);
                    Console.ResetColor();
                }
            }
            Console.WriteLine();
        }
    }
}
