using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ValheimILInspector
{
    public static class ModAuditor
    {
        public class PatchEntry
        {
            public string Mod { get; set; } = "";
            public string Guid { get; set; } = "";
            public int Rank { get; set; }
            public string Target { get; set; } = "";
            public string Kind { get; set; } = "";
            public string? Skips { get; set; }
            public string Method { get; set; } = "";
            public string? Args { get; set; }
            public string[] ChangesArgs { get; set; } = Array.Empty<string>();
            public bool ChangesResult { get; set; }
            public bool Computed { get; set; }
            public bool RunOriginal { get; set; }
            public int Priority { get; set; } = 400;

            public bool Rewrites => Kind == "transpiler" || Kind == "il-hook" || Kind == "ilmanipulator";
            public bool CanSkip => Skips == "sometimes" || Skips == "always" || Kind == "hook";
            public bool Risky => Rewrites || CanSkip || ChangesResult || ChangesArgs.Length > 0;

            public string Describe()
            {
                var parts = new List<string> { Kind };
                if (Skips == "always") parts.Add("always skips vanilla");
                else if (Skips == "sometimes") parts.Add("can skip vanilla");
                if (Kind == "hook") parts.Add("MonoMod hook");
                if (ChangesResult) parts.Add("mutates __result");
                if (ChangesArgs.Length > 0) parts.Add("mutates ref " + string.Join(", ", ChangesArgs));
                if (Priority != 400) parts.Add("priority " + Priority);
                if (Computed) parts.Add("computed target");
                return string.Join(", ", parts);
            }
        }

        public class AuditFinding
        {
            public string Level { get; set; } = "warning"; // problem, warning, note
            public string Rule { get; set; } = "";
            public string Where { get; set; } = "";
            public string What { get; set; } = "";
            public string Why { get; set; } = "";
            public string Fix { get; set; } = "";
        }

        public static readonly string[][] Systems =
        {
            new[] { "crafting payment", "Inventory.CountItems", "Inventory.HaveItem", "Inventory.RemoveItem", "Player.HaveRequirementItems", "Player.HaveRequirements",
                    "Player.ConsumeResources", "Player.GetFirstRequiredItem", "InventoryGui.DoCrafting" },
            new[] { "recipe list", "InventoryGui.UpdateRecipeList", "InventoryGui.UpdateCraftingPanel", "InventoryGui.AddRecipeToList", "Player.GetAvailableRecipes",
                    "Player.UpdateKnownRecipesList", "Player.UpdateAvailablePiecesList" },
            new[] { "inventory size", "Player.SetInventorySize", "InventoryGui.SetInventorySize", "Player.OnSpawned", "Inventory..ctor" },
            new[] { "inventory slots", "Inventory.FindEmptySlot", "Inventory.HaveEmptySlot", "Inventory.GetEmptySlots", "Inventory.CanAddItem", "Inventory.AddItem",
                    "Inventory.MoveItemToThis", "Inventory.MoveAll", "InventoryGrid.DropItem" },
            new[] { "saving items and characters", "Inventory.Save", "Inventory.Load", "ItemDrop.SaveToZDO", "ItemDrop.LoadFromZDO", "Player.Save", "Player.Load",
                    "PlayerProfile.SavePlayerData", "PlayerProfile.LoadPlayerData", "PlayerProfile.SavePlayerToDisk", "PlayerProfile.LoadPlayerFromDisk" },
            new[] { "death and tombstones", "Player.OnDeath", "Player.CreateTombStone", "TombStone.*", "Inventory.MoveInventoryToGrave", "Humanoid.UnequipAllItems" },
            new[] { "equipment", "Humanoid.EquipItem", "Humanoid.UnequipItem", "Humanoid.SetupEquipment", "Humanoid.IsItemEquiped", "Player.QueueEquipAction",
                    "Player.QueueUnequipAction", "VisEquipment.*" },
            new[] { "portals and teleporting", "TeleportWorld.*", "Game.ConnectPortals", "ZDOMan.GetPortalList", "Player.TeleportTo", "Teleport.*", "Player.IsTeleportable",
                    "Inventory.IsTeleportable" },
            new[] { "containers", "Container.*", "InventoryGui.Show", "InventoryGui.Hide" },
            new[] { "picking up", "Player.AutoPickup", "Humanoid.Pickup", "ItemDrop.Pickup", "ItemDrop.Interact", "Pickable.*" },
            new[] { "smelting, cooking and fermenting", "Smelter.*", "CookingStation.*", "Fermenter.*", "Beehive.*" },
            new[] { "building", "Player.PlacePiece", "Player.TryPlacePiece", "Player.UpdatePlacement", "Player.UpdatePlacementGhost", "Player.SetupPlacementGhost",
                    "Player.RemovePiece", "Player.CheckCanRemovePiece", "Piece.*", "WearNTear.*" },
            new[] { "carry weight", "Player.GetMaxCarryWeight", "Inventory.GetTotalWeight", "Inventory.UpdateTotalWeight" },
            new[] { "food, health and stamina", "Player.UseStamina", "Player.HaveStamina", "Player.UpdateFood", "Player.EatFood", "Player.CanEat", "Player.GetTotalFoodValue",
                    "Player.SetMaxHealth", "Player.SetMaxStamina", "SEMan.*" },
            new[] { "skills", "Skills.*" },
            new[] { "combat and damage", "Character.Damage", "Character.RPC_Damage", "Character.ApplyDamage", "Humanoid.BlockAttack", "Attack.*", "HitData.*" },
            new[] { "keys and input", "ZInput.*", "PlayerController.TakeInput" },
            new[] { "inventory screen", "InventoryGui.*", "InventoryGrid.*" },
            new[] { "map", "Minimap.*" },
            new[] { "creatures' AI", "BaseAI.*", "MonsterAI.*", "AnimalAI.*", "Tameable.*" },
            new[] { "spawning", "SpawnSystem.*", "CreatureSpawner.*", "SpawnArea.*" },
            new[] { "world generation", "ZoneSystem.*", "WorldGenerator.*", "Heightmap.*", "TerrainComp.*" },
            new[] { "network", "ZNet.*", "ZDOMan.*", "ZRoutedRpc.*", "ZNetView.*" },
            new[] { "registering items and pieces", "ObjectDB.Awake", "ObjectDB.CopyOtherDB", "ZNetScene.Awake", "FejdStartup.Awake", "FejdStartup.SetupObjectDB" },
        };

        public static readonly HashSet<string> HighStakesSystems = new(StringComparer.OrdinalIgnoreCase)
        {
            "crafting payment", "inventory size", "inventory slots", "saving items and characters", "death and tombstones", "containers", "smelting, cooking and fermenting"
        };

        public static readonly HashSet<string> DoesTheJobMethods = new(StringComparer.Ordinal)
        {
            "Inventory.RemoveItem", "Inventory.RemoveOneItem", "Player.ConsumeResources", "Smelter.Spawn", "Fermenter.DelayedTap",
            "Fermenter.Tap", "CookingStation.SpawnItem", "Beehive.Extract", "Container.RPC_TakeAllRespons", "Inventory.MoveAll"
        };

        private static readonly Dictionary<int, string> GameKeys = new()
        {
            [118] = "V (auto-pickup)", [120] = "X (sit)", [99] = "C (walk)", [113] = "Q (auto-run)", [103] = "G (radial menu)", [102] = "F (forsaken power)",
            [114] = "R (hide weapons)", [116] = "T (emotes)", [101] = "E (use)", [9] = "Tab (inventory)", [109] = "M (map)",
            [49] = "1 (hotbar)", [50] = "2 (hotbar)", [51] = "3 (hotbar)", [52] = "4 (hotbar)", [53] = "5 (hotbar)", [54] = "6 (hotbar)", [55] = "7 (hotbar)", [56] = "8 (hotbar)",
        };

        private static readonly Dictionary<string, string> CheatCalls = new()
        {
            ["Inventory.AddItem"] = "give items", ["Player.TeleportTo"] = "teleport the player", ["Character.Damage"] = "hurt creatures",
            ["Character.SetHealth"] = "set health", ["ZNetScene.Destroy"] = "remove things from the world", ["ZDOMan.DestroyZDO"] = "remove things from the world",
            ["Player.AddKnownItem"] = "unlock recipes", ["Player.RaiseSkill"] = "raise skills", ["Skills.CheatRaiseSkill"] = "raise skills",
        };

        private static readonly HashSet<string> SharedDataMutatedFields = new(StringComparer.Ordinal)
        {
            "m_weight", "m_damages", "m_damagesPerLevel", "m_armor", "m_armorPerLevel", "m_backstabBonus",
            "m_blockPower", "m_blockPowerPerLevel", "m_timedBlockBonus", "m_deflectionForce", "m_attackForce",
            "m_movementModifier", "m_maxDurability", "m_durabilityDrain", "m_useDurabilityDrain",
            "m_food", "m_foodStamina", "m_foodEitr", "m_foodBurnTime", "m_foodRegen"
        };

        private static readonly HashSet<string> SceneSearches = new(StringComparer.Ordinal)
        {
            "FindObjectsOfTypeAll", "FindObjectsOfType", "FindObjectsByType", "FindObjectOfType", "FindFirstObjectByType", "FindAnyObjectByType"
        };

        private static readonly string[] PerFrameTargets = { ".Update", ".LateUpdate", ".FixedUpdate", ".CustomUpdate", ".CustomFixedUpdate", ".CustomLateUpdate", ".UpdateAI", ".OnGUI" };

        public static string? SystemOf(string target)
        {
            if (string.IsNullOrEmpty(target)) return null;
            string t = target.EndsWith(" (enumerator)") ? target.Substring(0, target.Length - 13) : target;
            foreach (string[] s in Systems)
            {
                for (int i = 1; i < s.Length; i++)
                {
                    if (s[i].EndsWith(".*")
                        ? t.StartsWith(s[i].Substring(0, s[i].Length - 1), StringComparison.Ordinal)
                        : t.Equals(s[i], StringComparison.Ordinal))
                    {
                        return s[0];
                    }
                }
            }
            return null;
        }

        public static List<PatchEntry> LoadTop100PatchMap(out Dictionary<string, List<string>> assembliesMap)
        {
            assembliesMap = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var list = new List<PatchEntry>();

            Stream? gzStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("patchmap.json.gz");
            if (gzStream == null)
            {
                string localPath = Path.Combine(AppContext.BaseDirectory, "patchmap.json.gz");
                if (File.Exists(localPath)) gzStream = File.OpenRead(localPath);
            }
            if (gzStream == null) return list;

            using (gzStream)
            using (var gz = new GZipStream(gzStream, CompressionMode.Decompress))
            using (var doc = JsonDocument.Parse(gz))
            {
                if (!doc.RootElement.TryGetProperty("mods", out JsonElement mods)) return list;
                foreach (JsonElement mod in mods.EnumerateArray())
                {
                    string package = mod.TryGetProperty("package", out var pkgProp) ? pkgProp.GetString() ?? "" : "";
                    int rank = mod.TryGetProperty("rank", out var rankProp) && rankProp.TryGetInt32(out int r) ? r : 0;
                    if (!mod.TryGetProperty("dlls", out JsonElement dlls)) continue;

                    foreach (JsonElement dll in dlls.EnumerateArray())
                    {
                        string asmName = dll.TryGetProperty("assembly", out var aProp) ? aProp.GetString() ?? "" : "";
                        if (!string.IsNullOrEmpty(asmName))
                        {
                            if (!assembliesMap.TryGetValue(asmName, out var pkgList))
                                assembliesMap[asmName] = pkgList = new List<string>();
                            if (!pkgList.Contains(package)) pkgList.Add(package);
                        }

                        string guid = package;
                        if (dll.TryGetProperty("plugins", out JsonElement plugins) && plugins.GetArrayLength() > 0)
                        {
                            var first = plugins[0];
                            if (first.TryGetProperty("guid", out var gProp) && gProp.GetString() is string gStr)
                                guid = gStr;
                        }

                        if (!dll.TryGetProperty("patches", out JsonElement patches)) continue;
                        foreach (JsonElement p in patches.EnumerateArray())
                        {
                            var entry = new PatchEntry
                            {
                                Mod = package,
                                Guid = guid,
                                Rank = rank,
                                Target = p.TryGetProperty("target", out var tProp) ? tProp.GetString() ?? "" : "",
                                Kind = p.TryGetProperty("kind", out var kProp) ? kProp.GetString() ?? "" : "",
                                Skips = p.TryGetProperty("skips", out var sProp) ? sProp.GetString() : null,
                                Method = p.TryGetProperty("method", out var mProp) ? mProp.GetString() ?? "" : "",
                                Args = p.TryGetProperty("args", out var arProp) ? arProp.GetString() : null,
                                ChangesResult = p.TryGetProperty("changesResult", out var crProp) && crProp.ValueKind == JsonValueKind.True,
                                Computed = p.TryGetProperty("computed", out var cProp) && cProp.ValueKind == JsonValueKind.True,
                                RunOriginal = p.TryGetProperty("runOriginal", out var roProp) && roProp.ValueKind == JsonValueKind.True,
                                Priority = p.TryGetProperty("priority", out var prProp) && prProp.TryGetInt32(out int pr) ? pr : 400,
                            };
                            if (p.TryGetProperty("changesArgs", out JsonElement caProp) && caProp.ValueKind == JsonValueKind.Array)
                            {
                                entry.ChangesArgs = caProp.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToArray();
                            }
                            list.Add(entry);
                        }
                    }
                }
            }

            return list;
        }

        public static void ListSystems()
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("\n=== Valheim Functional Game Systems (Conflict Domains) ===");
            Console.ResetColor();
            foreach (var sys in Systems)
            {
                bool highStakes = HighStakesSystems.Contains(sys[0]);
                Console.ForegroundColor = highStakes ? ConsoleColor.Yellow : ConsoleColor.Green;
                Console.Write($"  [{sys[0]}]");
                if (highStakes) Console.Write(" (HIGH-STAKES)");
                Console.ResetColor();
                Console.WriteLine($": {string.Join(", ", sys.Skip(1))}");
            }
        }

        public static void QueryWhoPatches(string query)
        {
            var library = LoadTop100PatchMap(out _);
            string asked = query.StartsWith("system:", StringComparison.OrdinalIgnoreCase)
                ? query.Substring(7).Trim()
                : query.StartsWith("system ", StringComparison.OrdinalIgnoreCase)
                    ? query.Substring(7).Trim()
                    : query.Trim();

            string? matchedSystem = Systems.Select(s => s[0]).FirstOrDefault(s => s.Equals(asked, StringComparison.OrdinalIgnoreCase))
                ?? (asked != query.Trim() ? Systems.Select(s => s[0]).FirstOrDefault(s => s.Contains(asked, StringComparison.OrdinalIgnoreCase)) : null);

            bool Matches(PatchEntry u) => matchedSystem != null
                ? SystemOf(u.Target) == matchedSystem
                : u.Target.Contains(query, StringComparison.OrdinalIgnoreCase) || u.Mod.Contains(query, StringComparison.OrdinalIgnoreCase);

            var groups = library.Where(Matches).GroupBy(u => u.Target).OrderBy(g => g.Key).ToList();

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Top-100 Thunderstore Patch Map Query: '{(matchedSystem != null ? "system: " + matchedSystem : query)}' ===");
            Console.ResetColor();

            if (groups.Count == 0)
            {
                Console.WriteLine("  No patches found in the Top-100 Thunderstore index matching this query.");
                return;
            }

            foreach (var g in groups)
            {
                string? sys = SystemOf(g.Key);
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write($"\n  {g.Key}");
                if (sys != null)
                {
                    Console.ForegroundColor = HighStakesSystems.Contains(sys) ? ConsoleColor.Yellow : ConsoleColor.DarkCyan;
                    Console.Write($" [{sys}]");
                }
                Console.ResetColor();
                Console.WriteLine($" ({g.Select(x => x.Mod).Distinct().Count()} mods):");

                foreach (var entry in g.OrderBy(x => x.Rank))
                {
                    Console.ForegroundColor = entry.Skips == "always" || entry.Rewrites ? ConsoleColor.Yellow : ConsoleColor.Gray;
                    Console.WriteLine($"    - #{entry.Rank} {entry.Mod}: {entry.Describe()} -> {entry.Method}");
                    Console.ResetColor();
                }
            }
        }

        public static int AuditModDll(string dllPath, string? valheimAsmPath, bool quiet = false)
        {
            if (!File.Exists(dllPath))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"[Error] Mod DLL not found: {dllPath}");
                Console.ResetColor();
                return 1;
            }

            var library = LoadTop100PatchMap(out var assembliesMap);
            AssemblyDefinition? valheimAsm = null;
            if (!string.IsNullOrEmpty(valheimAsmPath) && File.Exists(valheimAsmPath))
            {
                try { valheimAsm = AssemblyDefinition.ReadAssembly(valheimAsmPath, new ReaderParameters { ReadSymbols = false }); }
                catch { }
            }

            var findings = new List<AuditFinding>();
            void Add(string level, string rule, string where, string what, string why, string fix)
            {
                findings.Add(new AuditFinding { Level = level, Rule = rule, Where = where, What = what, Why = why, Fix = fix });
            }

            var plugins = new List<(string Guid, string Name, string Version, string ClassName, List<string> Deps)>();
            var patches = new List<PatchEntry>();

            var resolver = new DefaultAssemblyResolver();
            string? dllDir = Path.GetDirectoryName(Path.GetFullPath(dllPath));
            if (!string.IsNullOrEmpty(dllDir) && Directory.Exists(dllDir)) resolver.AddSearchDirectory(dllDir);
            if (!string.IsNullOrEmpty(valheimAsmPath))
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

            using var stream = new MemoryStream(File.ReadAllBytes(dllPath));
            using var asm = AssemblyDefinition.ReadAssembly(stream, new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false });

            // 1. Scan plugins & patches
            foreach (TypeDefinition type in asm.MainModule.Types.SelectMany(AllTypes))
            {
                try { ScanPlugin(type, plugins); } catch { }
                try { ScanAttributePatches(type, patches); } catch { }
                foreach (MethodDefinition m in type.Methods.Where(m => m.HasBody))
                {
                    try { ScanCodePatches(m, patches); } catch { }
                }
            }

            string modGuid = plugins.FirstOrDefault().Guid ?? asm.Name.Name;
            string modName = plugins.FirstOrDefault().Name ?? asm.Name.Name;

            var otherMods = library.Where(u => !u.Guid.Equals(modGuid, StringComparison.OrdinalIgnoreCase)).ToList();
            var byTarget = otherMods.GroupBy(u => u.Target).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

            // 2. Check assembly name collisions
            if (assembliesMap.TryGetValue(asm.Name.Name, out var sameAsmMods))
            {
                var otherAsm = sameAsmMods.Where(m => !m.EndsWith("-" + modName, StringComparison.OrdinalIgnoreCase)).ToList();
                if (otherAsm.Count > 0)
                {
                    Add("warning", "assembly-name", Path.GetFileName(dllPath),
                        $"Assembly name '{asm.Name.Name}' collides with popular mod(s): {string.Join(", ", otherAsm.Take(4))}.",
                        ".NET resolves loaded assemblies by simple name; two mods sharing an AssemblyName can cross-bind or overwrite each other.",
                        "Set a unique <AssemblyName> in your .csproj.");
                }
            }

            // 3. Validate Harmony patches against assembly_valheim.dll engine invariants
            var patchMethodsSet = new HashSet<string>(patches.Select(p => p.Method), StringComparer.Ordinal);

            foreach (var p in patches)
            {
                if (p.Kind == "prefix" && p.CanSkip && !p.RunOriginal && DoesTheJobMethods.Contains(p.Target))
                {
                    Add("warning", "pays-twice", p.Method,
                        $"Prefix on '{p.Target}' can skip the original method and perform the action itself, but does not check 'bool __runOriginal'.",
                        "In HarmonyX, every prefix executes even after an earlier prefix returns false. Alongside another mod that intercepts this method, the resource deduction or spawn will execute twice.",
                        "Add 'bool __runOriginal' to the prefix signature and return immediately if '!__runOriginal'.");
                }

                // Check Harmony declaring type & virtual override traps against assembly_valheim.dll
                if (valheimAsm != null && !p.Computed && p.Target.Contains('.'))
                {
                    int lastDot = p.Target.LastIndexOf('.');
                    string targetTypeName = p.Target.Substring(0, lastDot);
                    string targetMethodName = p.Target.Substring(lastDot + 1);
                    if (targetMethodName.EndsWith(" (enumerator)"))
                        targetMethodName = targetMethodName.Substring(0, targetMethodName.Length - 13);

                    TypeDefinition? valheimType = FindValheimType(valheimAsm, targetTypeName);
                    if (valheimType != null && targetMethodName != "?" && !targetMethodName.StartsWith("("))
                    {
                        bool declaredHere = valheimType.Methods.Any(m => m.Name == targetMethodName);
                        if (!declaredHere)
                        {
                            TypeDefinition? declaringBase = FindDeclaringBaseType(valheimAsm, valheimType, targetMethodName);
                            if (declaringBase != null)
                            {
                                Add("problem", "harmony-derived-target", p.Method,
                                    $"Patches '{targetTypeName}.{targetMethodName}', but '{targetMethodName}' is declared on base class '{declaringBase.FullName}', not '{targetTypeName}'.",
                                    "HarmonyX uses AccessTools.DeclaredMethod by default. Targeting a derived class when the method is declared on a base class throws 'Undefined target method' at startup.",
                                    $"Change [HarmonyPatch(typeof({targetTypeName}), ...)] to [HarmonyPatch(typeof({declaringBase.Name}), nameof({declaringBase.Name}.{targetMethodName}))] and filter '__instance' inside the patch.");
                            }
                        }
                        else
                        {
                            // Check intermediate virtual override trap (e.g. StatusEffect.GetTooltipString overridden by SE_Stats)
                            if (targetTypeName == "StatusEffect" && targetMethodName == "GetTooltipString"
                                && !patches.Any(o => o.Target == "SE_Stats.GetTooltipString"))
                            {
                                Add("warning", "harmony-virtual-base-trap", p.Method,
                                    "Patches 'StatusEffect.GetTooltipString' on the base class without also patching 'SE_Stats.GetTooltipString'.",
                                    "Due to virtual dispatch, patching StatusEffect.GetTooltipString will never execute for SE_Stats or SE_Rested instances.",
                                    "Target [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.GetTooltipString))] if intercepting standard or rested status effects.");
                            }
                        }
                    }
                }
            }

            // 5. Deep CIL instruction audit
            var perFrame = FindPerFrameReachableMethods(asm.MainModule, patches);
            var searchSeen = new HashSet<string>();
            var customKeys = new Dictionary<string, string>();
            bool readsUpgrader = false, usesPiece = false;
            string? resourcesWhere = null, heightWhere = null, watcherWhere = null;
            bool disposesWatcher = false;

            foreach (TypeDefinition type in asm.MainModule.Types.SelectMany(AllTypes))
            {
                // Check cheat-ungated console commands
                if (!type.Name.StartsWith("<"))
                {
                    var typeMethods = AllTypes(type).SelectMany(t => t.Methods).Where(x => x.HasBody).ToList();
                    bool registersCmd = typeMethods.Any(x => x.Body.Instructions.Any(i =>
                        (i.OpCode == OpCodes.Newobj && i.Operand is MethodReference c && c.DeclaringType.Name == "ConsoleCommand") ||
                        (i.Operand is MethodReference cr && cr.DeclaringType.Name == "CommandManager" && cr.Name == "AddConsoleCommand")));
                    if (registersCmd)
                    {
                        bool gated = typeMethods.Any(x => x.Body.Instructions.Any(i => i.Operand is MethodReference c &&
                            (c.Name == "IsCheatsEnabled" || c.Name == "CheatsAllowed" || (c.Name == "IsServer" && c.DeclaringType.Name == "ZNet")
                             || (c.Name == "CheckAccess" && c.DeclaringType.Name == "PrivateArea"))));
                        if (!gated)
                        {
                            string? cheatCall = typeMethods.SelectMany(x => x.Body.Instructions)
                                .Select(i => i.Operand as MethodReference)
                                .Where(c => c != null)
                                .Select(c => c!.DeclaringType.Name + "." + c.Name)
                                .FirstOrDefault(CheatCalls.ContainsKey);
                            if (cheatCall != null)
                            {
                                Add("warning", "command-not-cheat-gated", CleanTypeName(type),
                                    $"Console command in '{CleanTypeName(type)}' can {CheatCalls[cheatCall]} ({cheatCall}) without checking cheat permissions.",
                                    "In multiplayer, any client can invoke console commands unless gated by server/cheat checks.",
                                    "Guard command execution with 'ZNet.instance.IsServer() || Console.instance.IsCheatsEnabled()' or mark IsCheat = true in Jötunn ConsoleCommand.");
                            }
                        }
                    }
                }

                foreach (MethodDefinition m in type.Methods.Where(x => x.HasBody))
                {
                    string where = CleanTypeName(type) + "." + m.Name;
                    var code = m.Body.Instructions;
                    bool isRegistrationPatch = patches.Any(p => p.Method == where && SystemOf(p.Target) == "registering items and pieces")
                        || where.Contains("Prefab", StringComparison.OrdinalIgnoreCase)
                        || where.Contains("ObjectDB", StringComparison.OrdinalIgnoreCase)
                        || where.Contains("Register", StringComparison.OrdinalIgnoreCase);
                    bool isRuntimePatchMethod = (patchMethodsSet.Contains(where) || CleanTypeName(type).Contains("Patch", StringComparison.OrdinalIgnoreCase))
                        && !isRegistrationPatch;

                    bool readsResources = code.Any(x => x.Operand is FieldReference rf && rf.DeclaringType.Name == "Recipe" && rf.Name == "m_resources")
                        && code.Any(x => (x.Operand is MethodReference mr && mr.Name == "GetAmount" && mr.DeclaringType.Name == "Requirement")
                            || (x.OpCode == OpCodes.Ldfld && x.Operand is FieldReference af && af.DeclaringType.Name == "Requirement" && (af.Name == "m_amount" || af.Name == "m_amountPerLevel")));
                    if (readsResources) resourcesWhere ??= where;

                    for (int i = 0; i < code.Count; i++)
                    {
                        Instruction ins = code[i];
                        if (ins.Operand is FieldReference f)
                        {
                            string owner = f.DeclaringType.Name;
                            if (f.Name == "m_upgraderResource") readsUpgrader = true;

                            // Check SharedData mutation invariant!
                            if (ins.OpCode == OpCodes.Stfld && owner == "SharedData" && SharedDataMutatedFields.Contains(f.Name) && isRuntimePatchMethod)
                            {
                                Add("problem", "mutates-shared-data", where,
                                    $"Mutates 'ItemDrop.ItemData.SharedData.{f.Name}' directly inside a patch method.",
                                    "Every ItemData instance shares its m_shared reference with the global prefab in ObjectDB. Mutating m_shared corrupts the base prefab across all items, players, and sessions until game restart.",
                                    "Never mutate item.m_shared at runtime. Intercept property getters (e.g., ItemData.GetWeight) or consumer calculation pipelines instead.");
                            }

                            if (f.Name == "m_customData" && ins.OpCode == OpCodes.Stfld && !IsNullGuardedCustomData(code, i))
                            {
                                Add("warning", "replaces-custom-data", where,
                                    $"Replaces '{owner}.m_customData' dictionary reference without a null guard.",
                                    "m_customData is shared across all mods. Overwriting an existing dictionary wipes data stored by other mods (e.g., backpacks, enchantments, perks).",
                                    "Mutate only your own namespaced keys ('m_customData[\"MyMod.Key\"] = val') and instantiate the dictionary only when null.");
                            }

                            if (f.Name == "m_customData" && ins.OpCode == OpCodes.Ldfld && i + 1 < code.Count && code[i + 1].OpCode == OpCodes.Ldstr)
                            {
                                string key = (string)code[i + 1].Operand;
                                if (!customKeys.ContainsKey(key)) customKeys[key] = where;
                            }

                            if (owner == "Inventory" && f.Name == "m_height" && ins.OpCode == OpCodes.Stfld)
                                heightWhere ??= where;
                        }
                        else if (ins.Operand is MethodReference called)
                        {
                            string owner = called.DeclaringType.FullName;
                            string name = called.Name;

                            if ((name == "GetComponent" || name == "GetComponentInParent" || name == "TryGetComponent")
                                && called is GenericInstanceMethod gc && gc.GenericArguments[0].Name == "Piece")
                            {
                                usesPiece = true;
                            }

                            if (owner == "HarmonyLib.Harmony" && name == "UnpatchAll" && (called.Parameters.Count == 0 || (i > 0 && code[i - 1].OpCode == OpCodes.Ldnull)))
                            {
                                Add("problem", "unpatch-all", where,
                                    "Calls Harmony.UnpatchAll() without a specific Harmony ID.",
                                    "Calling UnpatchAll() with no ID strips Harmony patches from every loaded mod in the game.",
                                    "Use '_harmony.UnpatchSelf()' or pass your mod's specific Harmony GUID.");
                            }

                            if (ins.OpCode == OpCodes.Newobj && owner == "System.IO.FileSystemWatcher")
                                watcherWhere ??= where;
                            if (name == "Dispose" && (owner == "System.IO.FileSystemWatcher" || owner == "System.ComponentModel.Component"))
                                disposesWatcher = true;

                            if (name == "SetHeight" && called.DeclaringType.Name == "Inventory")
                                heightWhere ??= where;

                            if (called.DeclaringType.Name == "ZDO" && name == "Set" && called.Parameters.Any(x => x.ParameterType.Name == "ZDOID"))
                            {
                                Add("warning", "saves-zdoid", where,
                                    "Persists a ZDOID into a ZDO via ZDO.Set(..., ZDOID).",
                                    "ZDO.Load renumbers all ZDOIDs starting from 0 on every world load. A saved ZDOID points to an arbitrary unrelated object after a restart.",
                                    "Persist a custom random ID string/long on the ZDO or use ZDO.SetConnection (which Valheim relinks by hash on load).");
                            }

                            if (called.DeclaringType.Name == "ZDO" && (name == "RemoveInt" || name == "RemoveFloat" || name == "RemoveString" || name == "RemoveLong" || name == "RemoveVec3" || name == "RemoveQuaternion"))
                            {
                                Add("warning", "zdo-remove-key", where,
                                    $"Calls 'ZDO.{name}' to clear state.",
                                    "ZDO.Remove* only removes the key locally. Remote peers receive updates via ZDO.Deserialize, which only adds or overwrites keys and never deletes removed keys.",
                                    "Write an explicit sentinel/empty value (0, \"\", false) instead of calling ZDO.Remove*.");
                            }

                            if (perFrame.TryGetValue(m, out string? via) && owner.StartsWith("UnityEngine.") && SceneSearches.Contains(name)
                                && !IsOnceGuarded(code, i) && searchSeen.Add("find|" + where))
                            {
                                Add(StepsCount(via) <= 2 ? "warning" : "note", "find-every-frame", where,
                                    $"Calls '{called.DeclaringType.Name}.{name}' inside per-frame reachable code ({(via ?? m.Name)}).",
                                    "Unity scene searches walk every loaded object (~10ms per call in large bases), causing severe frame-time hitches when run in Update or on a timer.",
                                    "Cache instances in Awake/OnDestroy or use native lists (Player.GetAllPlayers(), Character.GetAllCharacters()).");
                            }

                            if (perFrame.TryGetValue(m, out via) && called.DeclaringType.Name == "ZDOMan" && name.StartsWith("GetAllZDOsWithPrefab")
                                && !IsOnceGuarded(code, i) && searchSeen.Add("zdo|" + where))
                            {
                                Add("warning", "world-zdo-scan", where,
                                    $"Calls 'ZDOMan.{name}' inside per-frame reachable code ({(via ?? m.Name)}).",
                                    "Scanning all world ZDOs from Update causes ~40ms+ frame spikes in populated worlds.",
                                    "Track relevant objects via Awake/OnDestroy hooks instead of scanning ZDOMan.");
                            }

                            if (name == "Bind" && owner == "BepInEx.Configuration.ConfigFile" && called is GenericInstanceMethod g && g.GenericArguments[0].Name == "KeyCode")
                                CheckKeyDefault(code, i, where, "ConfigFile.Bind<KeyCode>", findings);
                            if (ins.OpCode == OpCodes.Newobj && owner == "BepInEx.Configuration.KeyboardShortcut")
                                CheckKeyDefault(code, i, where, "KeyboardShortcut", findings);
                        }
                    }
                }
            }

            if (resourcesWhere != null && !readsUpgrader)
            {
                Add("warning", "recipe-cost", resourcesWhere,
                    "Iterates 'Recipe.m_resources' amounts without checking 'Requirement.m_upgraderResource'.",
                    "Vanilla recipes include battle idol requirements flagged with m_upgraderResource that are only charged at upgrader stations. Ignoring this flag blocks normal workbench/forge crafting or over-refunds items.",
                    "Filter requirements by comparing 'req.m_upgraderResource' against the station's 'm_upgrader' flag, matching Player.HaveRequirementItems.");
            }

            if (patches.Any(p => p.Target == "Container.Awake") && !usesPiece)
            {
                Add("warning", "container-not-chest", patches.First(p => p.Target == "Container.Awake").Method,
                    "Tracks 'Container.Awake' without verifying 'GetComponentInParent<Piece>()'.",
                    "Tombstones, carts, ships, companions, and the Obliterator (Incinerator) also have Container components.",
                    "Filter containers by requiring 'GetComponentInParent<Piece>() != null', no 'Character' component, and no 'Incinerator' component.");
            }

            if (watcherWhere != null && !disposesWatcher)
            {
                Add("warning", "watcher-not-disposed", watcherWhere,
                    "Creates a FileSystemWatcher without calling Dispose().",
                    "Undisposed watchers continue firing callbacks if the plugin is unloaded or reloaded.",
                    "Store the FileSystemWatcher in a field and call Dispose() in OnDestroy().");
            }

            if (heightWhere != null && !patches.Any(p => p.Target == "Player.SetInventorySize"))
            {
                Add("warning", "inventory-height", heightWhere,
                    "Modifies 'Inventory.m_height' without patching 'Player.SetInventorySize'.",
                    "Player.OnSpawned calls Player.SetInventorySize(rows) -> Humanoid.DropInvalidItems(), which resets inventory height and drops items in custom rows onto the ground on every spawn.",
                    "Coordinate inventory height with Player.SetInventorySize and Humanoid.DropInvalidItems.");
            }

            foreach (var kv in customKeys.Where(k => k.Key.Length < 10 && k.Key.IndexOfAny(new[] { '.', '_', '#', ':', '-', '/' }) < 0))
            {
                Add("warning", "custom-data-key", kv.Value,
                    $"Uses short un-namespaced m_customData key '{kv.Key}'.",
                    "m_customData is a global string dictionary shared by all mods on the player/item.",
                    "Prefix all m_customData keys with your mod name or GUID (e.g. 'MyMod_Key').");
            }

            int problems = findings.Count(f => f.Level == "problem");
            int warnings = findings.Count(f => f.Level == "warning");
            int notes = findings.Count(f => f.Level == "note");

            if (quiet && problems == 0 && warnings == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[Static-Audit] ✓ {Path.GetFileName(dllPath)} passed ({patches.Count} patches, 0 problems, 0 warnings)");
                Console.ResetColor();
                return 0;
            }

            // Print Audit Report
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"\n=== Static Bytecode Audit: {Path.GetFileName(dllPath)} ===");
            Console.ResetColor();

            foreach (var pl in plugins)
            {
                Console.WriteLine($"  Plugin : {pl.Name} v{pl.Version} ({pl.Guid}) [{pl.ClassName}]");
                if (pl.Deps.Count > 0)
                    Console.WriteLine($"  Deps   : {string.Join(", ", pl.Deps)}");
            }

            if (!quiet)
            {
                Console.WriteLine($"  Patches: {patches.Count} discovered");
                foreach (var p in patches)
                {
                    string? sys = SystemOf(p.Target);
                    byTarget.TryGetValue(p.Target, out var overlap);
                    int overlapCount = overlap?.Select(x => x.Mod).Distinct().Count() ?? 0;
                    Console.Write($"    • [{p.Kind}] {p.Target}");
                    if (sys != null) Console.Write($" ({sys})");
                    Console.Write($" <- {p.Method}");
                    if (overlapCount > 0)
                    {
                        Console.ForegroundColor = ConsoleColor.DarkGray;
                        Console.Write($" [info: {overlapCount} Top-100 mods also touch this]");
                        Console.ResetColor();
                    }
                    Console.WriteLine();
                }
            }

            Console.WriteLine($"\n--- Findings Summary: {problems} problem(s), {warnings} warning(s), {notes} note(s) ---");
            if (findings.Count == 0)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("  ✓ Zero static engine bugs detected.");
                Console.ResetColor();
                return 0;
            }

            string[] order = { "problem", "warning", "note" };
            foreach (var f in findings.OrderBy(x => Array.IndexOf(order, x.Level)))
            {
                Console.ForegroundColor = f.Level == "problem" ? ConsoleColor.Red : f.Level == "warning" ? ConsoleColor.Yellow : ConsoleColor.Cyan;
                Console.WriteLine($"\n  [{f.Level.ToUpperInvariant()}] ({f.Rule}) at {f.Where}");
                Console.ResetColor();
                Console.WriteLine($"    What : {f.What}");
                Console.WriteLine($"    Why  : {f.Why}");
                Console.WriteLine($"    Fix  : {f.Fix}");
            }

            return problems > 0 ? 2 : 0;
        }

        private static TypeDefinition? FindValheimType(AssemblyDefinition asm, string name)
        {
            var exact = asm.MainModule.GetType(name);
            if (exact != null) return exact;
            return asm.MainModule.Types.SelectMany(AllTypes)
                .FirstOrDefault(t => CleanTypeName(t).Equals(name, StringComparison.OrdinalIgnoreCase)
                                  || t.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        private static TypeDefinition? FindDeclaringBaseType(AssemblyDefinition asm, TypeDefinition derived, string methodName)
        {
            TypeReference? cur = derived.BaseType;
            while (cur != null)
            {
                TypeDefinition? def = FindValheimType(asm, CleanTypeName(cur));
                if (def == null) break;
                if (def.Methods.Any(m => m.Name == methodName)) return def;
                cur = def.BaseType;
            }
            return null;
        }

        private static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t) =>
            new[] { t }.Concat(t.NestedTypes.SelectMany(AllTypes));

        private static string CleanTypeName(TypeReference t)
        {
            string n = t.FullName.Replace('/', '.');
            int tick = n.IndexOf('`');
            return tick >= 0 ? n.Substring(0, tick) : n;
        }

        private static CustomAttribute? GetAttr(Mono.Cecil.ICustomAttributeProvider p, string fullName) =>
            p.HasCustomAttributes ? p.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == fullName) : null;

        private static string? GetAttrArg(CustomAttribute a, int i) =>
            a.ConstructorArguments.Count > i ? a.ConstructorArguments[i].Value?.ToString() : null;

        private static void ScanPlugin(TypeDefinition type, List<(string Guid, string Name, string Version, string ClassName, List<string> Deps)> plugins)
        {
            CustomAttribute? info = GetAttr(type, "BepInEx.BepInPlugin");
            if (info == null) return;
            string guid = GetAttrArg(info, 0) ?? "";
            string name = GetAttrArg(info, 1) ?? "";
            string ver = GetAttrArg(info, 2) ?? "";
            var deps = new List<string>();
            foreach (var a in type.CustomAttributes.Where(x => x.AttributeType.FullName == "BepInEx.BepInDependency"))
            {
                try
                {
                    string? depGuid = GetAttrArg(a, 0);
                    if (!string.IsNullOrEmpty(depGuid)) deps.Add(depGuid);
                }
                catch { }
            }
            plugins.Add((guid, name, ver, CleanTypeName(type), deps));
        }

        private static readonly string[] PatchKinds = { "Prefix", "Postfix", "Transpiler", "Finalizer", "ILManipulator" };
        private static readonly string[] HarmonyMethodTypes = { "Normal", "Getter", "Setter", "Constructor", "StaticConstructor", "Enumerator", "Async" };

        private class PatchTarget
        {
            public string? Type;
            public string? Method;
            public string? MethodType;
            public string? Args;
            public bool Computed;

            public PatchTarget Merge(PatchTarget more) => new()
            {
                Type = more.Type ?? Type,
                Method = more.Method ?? Method,
                MethodType = more.MethodType ?? MethodType,
                Args = more.Args ?? Args,
                Computed = Computed || more.Computed
            };

            public string Full()
            {
                string method = Method ?? "";
                switch (MethodType)
                {
                    case "Getter": method = "get_" + method; break;
                    case "Setter": method = "set_" + method; break;
                    case "Constructor": method = ".ctor"; break;
                    case "StaticConstructor": method = ".cctor"; break;
                    case "Enumerator": method += " (enumerator)"; break;
                }
                return (Type ?? "?") + "." + method;
            }
        }

        private static void ScanAttributePatches(TypeDefinition type, List<PatchEntry> patches)
        {
            PatchTarget classTarget = ExtractTarget(type.CustomAttributes);
            int? classPriority = ExtractPriority(type.CustomAttributes);
            foreach (MethodDefinition m in type.Methods)
            {
                string? kind = DetermineKind(m);
                if (kind == null) continue;
                PatchTarget t = classTarget.Merge(ExtractTarget(m.CustomAttributes));
                if (t.Type == null && t.Method == null)
                {
                    MethodDefinition? finder = type.Methods.FirstOrDefault(x =>
                        x.Name == "TargetMethod" || x.Name == "TargetMethods" ||
                        GetAttr(x, "HarmonyLib.HarmonyTargetMethod") != null ||
                        GetAttr(x, "HarmonyLib.HarmonyTargetMethods") != null);
                    if (finder == null) continue;
                    t = ExtractTargetFromFinder(finder) ?? new PatchTarget { Method = "(chosen in code)" };
                    t.Computed = true;
                }

                var entry = new PatchEntry
                {
                    Target = t.Full(),
                    Kind = kind,
                    Args = t.Args,
                    Computed = t.Computed,
                    Priority = ExtractPriority(m.CustomAttributes) ?? classPriority ?? 400,
                    Method = CleanTypeName(m.DeclaringType) + "." + m.Name,
                    ChangesArgs = m.Parameters.Where(x => x.ParameterType.IsByReference && !x.Name.StartsWith("__")).Select(x => x.Name).ToArray(),
                    ChangesResult = m.Parameters.Any(x => x.Name == "__result" && x.ParameterType.IsByReference),
                    RunOriginal = m.Parameters.Any(x => x.Name == "__runOriginal")
                };
                if (kind == "prefix") entry.Skips = DeterminePrefixSkip(m);
                patches.Add(entry);
            }
        }

        private static string? DetermineKind(MethodDefinition m)
        {
            foreach (string k in PatchKinds)
                if (GetAttr(m, "HarmonyLib.Harmony" + k) != null) return k.ToLowerInvariant();
            bool patchClass = GetAttr(m.DeclaringType, "HarmonyLib.HarmonyPatch") != null || GetAttr(m, "HarmonyLib.HarmonyPatch") != null;
            return patchClass && m.IsStatic && PatchKinds.Contains(m.Name) ? m.Name.ToLowerInvariant() : null;
        }

        private static PatchTarget ExtractTarget(IEnumerable<CustomAttribute> attrs)
        {
            var t = new PatchTarget();
            foreach (CustomAttribute a in attrs.Where(x => x.AttributeType.FullName == "HarmonyLib.HarmonyPatch"))
            {
                var strings = new List<string>();
                foreach (CustomAttributeArgument arg in a.ConstructorArguments)
                {
                    if (arg.Value is TypeReference tr) t.Type = CleanTypeName(tr);
                    else if (arg.Value is string s) strings.Add(s);
                    else if (arg.Value is CustomAttributeArgument[] arr && arr.Length > 0 && arr[0].Value is TypeReference)
                        t.Args = "(" + string.Join(", ", arr.Select(x => x.Value is TypeReference r ? r.Name : "?")) + ")";
                    else if (arg.Type.FullName == "HarmonyLib.MethodType")
                    {
                        int idx = Convert.ToInt32(arg.Value);
                        t.MethodType = idx >= 0 && idx < HarmonyMethodTypes.Length ? HarmonyMethodTypes[idx] : idx.ToString();
                    }
                }
                if (strings.Count == 1) t.Method = strings[0];
                else if (strings.Count >= 2) { t.Type ??= strings[0].Split(',')[0]; t.Method = strings[1]; }
            }
            return t;
        }

        private static int? ExtractPriority(IEnumerable<CustomAttribute> attrs)
        {
            CustomAttribute? a = attrs.FirstOrDefault(x => x.AttributeType.FullName == "HarmonyLib.HarmonyPriority");
            return a != null && a.ConstructorArguments.Count > 0 ? Convert.ToInt32(a.ConstructorArguments[0].Value) : null;
        }

        private static PatchTarget? ExtractTargetFromFinder(MethodDefinition finder)
        {
            if (!finder.HasBody) return null;
            string? type = null, method = null;
            foreach (Instruction i in finder.Body.Instructions)
            {
                if (i.OpCode == OpCodes.Ldtoken && i.Operand is TypeReference tr && type == null) type = CleanTypeName(tr);
                else if (i.OpCode == OpCodes.Ldstr && method == null) method = (string)i.Operand;
            }
            return type == null && method == null ? null : new PatchTarget { Type = type, Method = method };
        }

        private static string DeterminePrefixSkip(MethodDefinition m)
        {
            if (m.ReturnType.FullName != "System.Boolean")
                return m.Parameters.Any(x => x.Name == "__runOriginal" && x.ParameterType.IsByReference) ? "sometimes" : "never";
            if (!m.HasBody) return "sometimes";
            var values = new HashSet<int>();
            foreach (Instruction ret in m.Body.Instructions.Where(i => i.OpCode == OpCodes.Ret))
            {
                int? v = ReadBoolConstant(ret.Previous);
                if (v.HasValue) { values.Add(v.Value); continue; }
                int local = GetLocalIndex(ret.Previous);
                if (local < 0) return "sometimes";
                foreach (Instruction st in m.Body.Instructions.Where(i => GetStoreIndex(i) == local))
                {
                    int? sv = ReadBoolConstant(st.Previous);
                    if (!sv.HasValue) return "sometimes";
                    values.Add(sv.Value);
                }
            }
            if (values.Count == 0) return "sometimes";
            if (values.All(v => v == 0)) return "always";
            return values.Contains(0) ? "sometimes" : "never";
        }

        private static int? ReadBoolConstant(Instruction? i)
        {
            if (i == null) return null;
            if (i.OpCode == OpCodes.Ldc_I4_0) return 0;
            if (i.OpCode == OpCodes.Ldc_I4_1) return 1;
            if (i.OpCode == OpCodes.Ldc_I4_S || i.OpCode == OpCodes.Ldc_I4) return Convert.ToInt32(i.Operand) == 0 ? 0 : 1;
            return null;
        }

        private static int? ReadIntConstant(Instruction? i)
        {
            if (i == null) return null;
            if (i.OpCode == OpCodes.Ldc_I4_S || i.OpCode == OpCodes.Ldc_I4) return Convert.ToInt32(i.Operand);
            if (i.OpCode.Code >= Code.Ldc_I4_0 && i.OpCode.Code <= Code.Ldc_I4_8) return i.OpCode.Code - Code.Ldc_I4_0;
            return null;
        }

        private static int GetLocalIndex(Instruction? i)
        {
            if (i == null) return -1;
            if (i.OpCode == OpCodes.Ldloc_0) return 0;
            if (i.OpCode == OpCodes.Ldloc_1) return 1;
            if (i.OpCode == OpCodes.Ldloc_2) return 2;
            if (i.OpCode == OpCodes.Ldloc_3) return 3;
            if ((i.OpCode == OpCodes.Ldloc_S || i.OpCode == OpCodes.Ldloc) && i.Operand is VariableDefinition v) return v.Index;
            return -1;
        }

        private static int GetStoreIndex(Instruction i)
        {
            if (i.OpCode == OpCodes.Stloc_0) return 0;
            if (i.OpCode == OpCodes.Stloc_1) return 1;
            if (i.OpCode == OpCodes.Stloc_2) return 2;
            if (i.OpCode == OpCodes.Stloc_3) return 3;
            if ((i.OpCode == OpCodes.Stloc_S || i.OpCode == OpCodes.Stloc) && i.Operand is VariableDefinition v) return v.Index;
            return -1;
        }

        private static void ScanCodePatches(MethodDefinition m, List<PatchEntry> patches)
        {
            var code = m.Body.Instructions;
            int from = 0;
            for (int n = 0; n < code.Count; n++)
            {
                Instruction i = code[n];
                if ((i.OpCode != OpCodes.Call && i.OpCode != OpCodes.Callvirt && i.OpCode != OpCodes.Newobj) || i.Operand is not MethodReference called)
                    continue;
                string owner = called.DeclaringType.FullName;
                if (owner == "HarmonyLib.Harmony" && called.Name == "Patch")
                {
                    string? type = null, name = null;
                    var names = new List<string>();
                    for (int k = from; k < n; k++)
                    {
                        if (code[k].OpCode == OpCodes.Ldtoken && code[k].Operand is TypeReference tr && type == null) type = CleanTypeName(tr);
                        else if (code[k].OpCode == OpCodes.Ldstr) names.Add((string)code[k].Operand);
                    }
                    if (names.Count > 0) name = names[0];
                    patches.Add(new PatchEntry
                    {
                        Target = (type ?? "?") + "." + (name ?? "?"),
                        Kind = "patch (in code)",
                        Computed = true,
                        Method = CleanTypeName(m.DeclaringType) + "." + m.Name
                    });
                    from = n + 1;
                }
                else if (called.Name.StartsWith("add_") && (owner.StartsWith("On.") || owner.StartsWith("IL.")))
                {
                    string game = owner.Substring(3).Replace('/', '.');
                    patches.Add(new PatchEntry
                    {
                        Target = game + "." + called.Name.Substring(4),
                        Kind = owner.StartsWith("On.") ? "hook" : "il-hook",
                        Method = CleanTypeName(m.DeclaringType) + "." + m.Name
                    });
                }
            }
        }

        private static bool IsNullGuardedCustomData(IList<Instruction> code, int at)
        {
            for (int k = at - 1; k >= Math.Max(0, at - 10); k--)
            {
                if (code[k].Operand is FieldReference f && f.Name == "m_customData" && code[k].OpCode == OpCodes.Ldfld && code[k].Next != null
                    && (code[k].Next.OpCode == OpCodes.Brtrue || code[k].Next.OpCode == OpCodes.Brtrue_S || code[k].Next.OpCode == OpCodes.Dup))
                {
                    return true;
                }
            }
            return false;
        }

        private static void CheckKeyDefault(IList<Instruction> code, int at, string where, string what, List<AuditFinding> into)
        {
            for (int k = at - 1; k >= Math.Max(0, at - 4); k--)
            {
                int? v = ReadIntConstant(code[k]);
                if (v == null || code[k].Next?.OpCode == OpCodes.Newarr) continue;
                if (GameKeys.TryGetValue(v.Value, out string? key))
                {
                    into.Add(new AuditFinding
                    {
                        Level = "warning",
                        Rule = "game-key",
                        Where = where,
                        What = $"Sets default key in {what} to active vanilla key '{key}'.",
                        Why = "Valheim processes its own keybindings regardless of mod input checks, causing both the mod action and vanilla action to fire simultaneously.",
                        Fix = "Choose an unbound default key or require a modifier key (e.g. LeftAlt / LeftShift)."
                    });
                }
                return;
            }
        }

        private static int StepsCount(string? via) => via == null ? 0 : (via.Length - via.Replace(" -> ", "").Length) / 4;

        private static bool IsOnceGuarded(IList<Instruction> code, int at)
        {
            var stored = new HashSet<string>(code
                .Where(x => (x.OpCode == OpCodes.Stfld || x.OpCode == OpCodes.Stsfld) && x.Operand is FieldReference)
                .Select(x => ((FieldReference)x.Operand).FullName));
            for (int i = 0; i < at; i++)
            {
                if (!((code[i].OpCode == OpCodes.Ldfld || code[i].OpCode == OpCodes.Ldsfld) && code[i].Operand is FieldReference f && stored.Contains(f.FullName)))
                    continue;
                string t = f.FieldType.FullName;
                if (t == "System.Single" || t == "System.Double" || t == "System.Int32" || t == "System.Int64" || t == "System.UInt32")
                    continue;
                for (int j = i + 1; j < Math.Min(at, i + 4); j++)
                    if (code[j].OpCode.FlowControl == FlowControl.Cond_Branch) return true;
            }
            return false;
        }

        private static Dictionary<MethodDefinition, string?> FindPerFrameReachableMethods(ModuleDefinition module, List<PatchEntry> patches)
        {
            var found = new Dictionary<MethodDefinition, string?>();
            var queue = new Queue<KeyValuePair<MethodDefinition, int>>();
            var hotPatches = new HashSet<string>(patches
                .Where(p => PerFrameTargets.Any(t => p.Target.EndsWith(t, StringComparison.Ordinal)))
                .Select(p => p.Method));

            foreach (TypeDefinition type in module.Types.SelectMany(AllTypes))
            {
                foreach (MethodDefinition m in type.Methods.Where(x => x.HasBody))
                {
                    if (((m.Name == "Update" || m.Name == "LateUpdate" || m.Name == "FixedUpdate" || m.Name == "OnGUI") && m.Parameters.Count == 0)
                        || hotPatches.Contains(CleanTypeName(type) + "." + m.Name))
                    {
                        if (!found.ContainsKey(m))
                        {
                            found[m] = null;
                            queue.Enqueue(new KeyValuePair<MethodDefinition, int>(m, 0));
                        }
                    }
                }
            }

            string Short(MethodDefinition m) => CleanTypeName(m.DeclaringType) + "." + m.Name;
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                if (at.Value >= 6) continue;
                string path = found[at.Key] ?? Short(at.Key);
                foreach (Instruction ins in at.Key.Body.Instructions)
                {
                    if (ins.Operand is not MethodReference r) continue;
                    MethodDefinition? d;
                    try { d = r.Resolve(); } catch { continue; }
                    if (d == null || d.Module != module) continue;
                    var next = new List<MethodDefinition>();
                    if (d.HasBody) next.Add(d);
                    if (ins.OpCode == OpCodes.Newobj)
                        next.AddRange(d.DeclaringType.Methods.Where(x => x.HasBody && x.Name == "MoveNext"));
                    foreach (MethodDefinition n in next)
                    {
                        if (found.ContainsKey(n)) continue;
                        string step = n.Name == "MoveNext" || n.Name.StartsWith("<") ? CleanTypeName(n.DeclaringType) : Short(n);
                        found[n] = path + " -> " + step;
                        queue.Enqueue(new KeyValuePair<MethodDefinition, int>(n, at.Value + 1));
                    }
                }
            }
            return found;
        }
    }
}
