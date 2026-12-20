using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using StudioCommandCenter.Models;

namespace StudioCommandCenter.Services;

public sealed class ConfigWorkbenchService
{
    private sealed class SourceBinding
    {
        public string Section { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public string ValueType { get; set; } = "String";
        public string? EnumTypeName { get; set; }
        public string? Description { get; set; }
        public int Order { get; set; }
        public bool IsAdminOnly { get; set; }
        public double? Min { get; set; }
        public double? Max { get; set; }
        public List<string>? AcceptableValues { get; set; }
        public bool SourceEditable { get; set; }
        public string FilePath { get; set; } = string.Empty;
        public string RelativeFile { get; set; } = string.Empty;
        public string NormalizedValue { get; set; } = string.Empty;
        public string RawLiteral { get; set; } = string.Empty;
        public TextSpan DefaultSpan { get; set; }
    }

    private sealed class CfgBinding
    {
        public string Section { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string? DefaultValue { get; set; }
        public string? CfgType { get; set; }
        public string? Description { get; set; }
        public double? Min { get; set; }
        public double? Max { get; set; }
        public List<string>? AcceptableValues { get; set; }
    }

    private readonly WorkspaceLocator _locator;

    public ConfigWorkbenchService(WorkspaceLocator locator)
    {
        _locator = locator;
    }

    public ConfigWorkbenchResponse LoadWorkbench(string modName, string profile)
    {
        var suite = _locator.LoadSuite();
        var mod = suite.Mods.FirstOrDefault(m => string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase))
                  ?? throw new KeyNotFoundException($"Unknown mod '{modName}'.");

        var modDir = _locator.GetModDir(mod.Name);
        var cfgPath = Path.Combine(_locator.GetProfileDir(profile), "BepInEx", "config", $"{mod.Guid}.cfg");
        var cfgExists = File.Exists(cfgPath);

        var sourceFiles = FindConfigSourceFiles(modDir);
        var sourceBindings = ParseSourceBindings(sourceFiles, modDir);
        var cfgBindings = cfgExists ? ParseCfgFile(cfgPath) : new List<CfgBinding>();

        var cfgMap = cfgBindings.ToDictionary(
            c => MakeKey(c.Section, c.Key),
            c => c,
            StringComparer.OrdinalIgnoreCase);

        var sectionsMap = new Dictionary<string, List<ConfigEntryDto>>(StringComparer.OrdinalIgnoreCase);
        var matchedCfgKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var src in sourceBindings)
        {
            var dictKey = MakeKey(src.Section, src.Key);
            cfgMap.TryGetValue(dictKey, out var cfg);
            if (cfg != null) matchedCfgKeys.Add(dictKey);

            var entry = new ConfigEntryDto
            {
                Section = src.Section,
                Key = src.Key,
                ValueType = src.ValueType != "Complex" ? src.ValueType : InferTypeFromCfg(cfg?.CfgType),
                EnumTypeName = src.EnumTypeName,
                Description = !string.IsNullOrWhiteSpace(src.Description) ? src.Description : cfg?.Description,
                Order = src.Order,
                IsAdminOnly = src.IsAdminOnly,
                Min = src.Min ?? cfg?.Min,
                Max = src.Max ?? cfg?.Max,
                AcceptableValues = src.AcceptableValues ?? cfg?.AcceptableValues,
                HasSource = true,
                SourceEditable = src.SourceEditable,
                SourceFile = src.RelativeFile,
                SourceValue = src.NormalizedValue,
                SourceRawLiteral = src.RawLiteral,
                HasCfg = cfg != null,
                CfgValue = cfg?.Value,
                CfgDefaultValue = cfg?.DefaultValue,
                IsDiff = cfg != null && !ValuesEqual(src.NormalizedValue, cfg.Value, src.ValueType)
            };

            if (!sectionsMap.TryGetValue(entry.Section, out var list))
            {
                list = new List<ConfigEntryDto>();
                sectionsMap[entry.Section] = list;
            }
            list.Add(entry);
        }

        // Also include orphaned / cfg-only entries so nothing in the live .cfg is invisible
        foreach (var cfg in cfgBindings)
        {
            var dictKey = MakeKey(cfg.Section, cfg.Key);
            if (matchedCfgKeys.Contains(dictKey)) continue;

            var entry = new ConfigEntryDto
            {
                Section = cfg.Section,
                Key = cfg.Key,
                ValueType = InferTypeFromCfg(cfg.CfgType),
                Description = cfg.Description,
                Order = 0,
                Min = cfg.Min,
                Max = cfg.Max,
                AcceptableValues = cfg.AcceptableValues,
                HasSource = false,
                SourceEditable = false,
                HasCfg = true,
                CfgValue = cfg.Value,
                CfgDefaultValue = cfg.DefaultValue,
                IsDiff = false
            };

            if (!sectionsMap.TryGetValue(entry.Section, out var list))
            {
                list = new List<ConfigEntryDto>();
                sectionsMap[entry.Section] = list;
            }
            list.Add(entry);
        }

        var sections = sectionsMap
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv =>
            {
                var ordered = kv.Value
                    .OrderByDescending(e => e.Order)
                    .ThenBy(e => e.Key, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new ConfigSectionDto
                {
                    Name = kv.Key,
                    DiffCount = ordered.Count(e => e.IsDiff),
                    Entries = ordered
                };
            })
            .ToList();

        return new ConfigWorkbenchResponse
        {
            ModName = mod.Name,
            Guid = mod.Guid,
            Profile = profile,
            CfgPath = cfgPath,
            CfgExists = cfgExists,
            TotalEntries = sections.Sum(s => s.Entries.Count),
            DiffCount = sections.Sum(s => s.DiffCount),
            SourceFiles = sourceFiles.Select(f => Path.GetRelativePath(modDir, f).Replace('\\', '/')).ToList(),
            Sections = sections
        };
    }

    public SaveConfigResult SaveConfig(string modName, SaveConfigRequest request)
    {
        var result = new SaveConfigResult();
        var suite = _locator.LoadSuite();
        var mod = suite.Mods.FirstOrDefault(m => string.Equals(m.Name, modName, StringComparison.OrdinalIgnoreCase))
                  ?? throw new KeyNotFoundException($"Unknown mod '{modName}'.");

        var modDir = _locator.GetModDir(mod.Name);
        var sourceFiles = FindConfigSourceFiles(modDir);

        // 1. Apply C# source default edits via Roslyn TextSpan replacement
        if (request.SourceEdits.Count > 0)
        {
            var bindings = ParseSourceBindings(sourceFiles, modDir);
            var bindMap = bindings.ToDictionary(b => MakeKey(b.Section, b.Key), b => b, StringComparer.OrdinalIgnoreCase);

            var editsByFile = new Dictionary<string, List<(TextSpan Span, string Replacement, string Key)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var edit in request.SourceEdits)
            {
                var dk = MakeKey(edit.Section, edit.Key);
                if (!bindMap.TryGetValue(dk, out var binding))
                {
                    result.Errors.Add($"Source binding not found for [{edit.Section}] {edit.Key}");
                    continue;
                }
                if (!binding.SourceEditable)
                {
                    result.Errors.Add($"Source binding [{edit.Section}] {edit.Key} is a complex expression (read-only).");
                    continue;
                }

                var formatted = FormatCSharpLiteral(edit.Value, binding.ValueType, binding.EnumTypeName, binding.RawLiteral);
                if (formatted == null)
                {
                    result.Errors.Add($"Could not format '{edit.Value}' as {binding.ValueType} for [{edit.Section}] {edit.Key}");
                    continue;
                }

                if (!editsByFile.TryGetValue(binding.FilePath, out var list))
                {
                    list = new List<(TextSpan, string, string)>();
                    editsByFile[binding.FilePath] = list;
                }
                list.Add((binding.DefaultSpan, formatted, dk));
            }

            foreach (var (filePath, fileEdits) in editsByFile)
            {
                var text = File.ReadAllText(filePath);
                var sb = new StringBuilder(text);
                foreach (var e in fileEdits.OrderByDescending(x => x.Span.Start))
                {
                    sb.Remove(e.Span.Start, e.Span.Length);
                    sb.Insert(e.Span.Start, e.Replacement);
                    result.SourceUpdated++;
                }
                File.WriteAllText(filePath, sb.ToString(), new UTF8Encoding(false));
                result.ModifiedFiles.Add(Path.GetRelativePath(_locator.WorkspaceRoot, filePath).Replace('\\', '/'));
            }
        }

        // 2. Apply live .cfg edits in-place (preserving comments & untouched lines)
        if (request.CfgEdits.Count > 0)
        {
            var cfgPath = Path.Combine(_locator.GetProfileDir(request.Profile), "BepInEx", "config", $"{mod.Guid}.cfg");
            if (!File.Exists(cfgPath))
            {
                result.Errors.Add($"Config file does not exist yet in profile '{request.Profile}': {cfgPath}");
            }
            else
            {
                var lines = File.ReadAllLines(cfgPath).ToList();
                var pending = request.CfgEdits.ToDictionary(
                    e => MakeKey(e.Section, e.Key),
                    e => e,
                    StringComparer.OrdinalIgnoreCase);

                var currentSection = string.Empty;
                var sectionLastLine = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < lines.Count; i++)
                {
                    var tr = lines[i].Trim();
                    if (tr.StartsWith('[') && tr.EndsWith(']'))
                    {
                        currentSection = tr[1..^1].Trim();
                        sectionLastLine[currentSection] = i;
                        continue;
                    }

                    if (!string.IsNullOrEmpty(currentSection))
                    {
                        sectionLastLine[currentSection] = i;
                    }

                    if (tr.Length == 0 || tr.StartsWith('#') || tr.StartsWith(';')) continue;
                    var eqIdx = tr.IndexOf('=');
                    if (eqIdx <= 0) continue;

                    var key = tr[..eqIdx].Trim();
                    var dk = MakeKey(currentSection, key);
                    if (pending.TryGetValue(dk, out var edit))
                    {
                        var origLine = lines[i];
                        var origEq = origLine.IndexOf('=');
                        var prefix = origLine[..origEq];
                        lines[i] = $"{prefix}= {edit.Value}";
                        pending.Remove(dk);
                        result.CfgUpdated++;
                    }
                }

                // Append any remaining edits under their section (or create the section at the end)
                if (pending.Count > 0)
                {
                    foreach (var grp in pending.Values.GroupBy(e => e.Section, StringComparer.OrdinalIgnoreCase))
                    {
                        if (!sectionLastLine.ContainsKey(grp.Key))
                        {
                            if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[^1])) lines.Add(string.Empty);
                            lines.Add($"[{grp.Key}]");
                            foreach (var e in grp)
                            {
                                lines.Add($"{e.Key} = {e.Value}");
                                result.CfgUpdated++;
                            }
                        }
                        else
                        {
                            var insertAt = sectionLastLine[grp.Key] + 1;
                            foreach (var e in grp)
                            {
                                lines.Insert(insertAt++, $"{e.Key} = {e.Value}");
                                result.CfgUpdated++;
                            }
                            // Shift tracked indices
                            foreach (var k in sectionLastLine.Keys.ToList())
                            {
                                if (sectionLastLine[k] >= sectionLastLine[grp.Key])
                                {
                                    sectionLastLine[k] += grp.Count();
                                }
                            }
                        }
                    }
                }

                File.WriteAllLines(cfgPath, lines, new UTF8Encoding(false));
                result.ModifiedFiles.Add(cfgPath);
            }
        }

        return result;
    }

    private static List<string> FindConfigSourceFiles(string modDir)
    {
        var configDir = Path.Combine(modDir, "src", "Configuration");
        if (Directory.Exists(configDir))
        {
            var modConfigs = Directory.GetFiles(configDir, "ModConfig*.cs", SearchOption.TopDirectoryOnly)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (modConfigs.Count > 0) return modConfigs;
        }

        var srcDir = Path.Combine(modDir, "src");
        if (!Directory.Exists(srcDir)) return new List<string>();

        return Directory.GetFiles(srcDir, "*Config*.cs", SearchOption.AllDirectories)
            .Where(f =>
            {
                var name = Path.GetFileName(f);
                return !name.Equals("ConfigHelper.cs", StringComparison.OrdinalIgnoreCase)
                       && !name.Equals("ConfigExtensions.cs", StringComparison.OrdinalIgnoreCase)
                       && !name.Contains("Panel", StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<SourceBinding> ParseSourceBindings(List<string> filePaths, string modDir)
    {
        var parsedTrees = new List<(string FilePath, CompilationUnitSyntax Root)>();
        var constants = new Dictionary<string, string>(StringComparer.Ordinal);

        // Pass 1: parse all files and collect string constants across partial classes
        foreach (var fp in filePaths)
        {
            var text = File.ReadAllText(fp);
            var tree = CSharpSyntaxTree.ParseText(text, path: fp);
            var root = tree.GetCompilationUnitRoot();
            parsedTrees.Add((fp, root));

            foreach (var field in root.DescendantNodes().OfType<FieldDeclarationSyntax>())
            {
                var isConstOrReadonly = field.Modifiers.Any(m =>
                    m.IsKind(SyntaxKind.ConstKeyword) || m.IsKind(SyntaxKind.ReadOnlyKeyword));
                if (!isConstOrReadonly) continue;

                foreach (var variable in field.Declaration.Variables)
                {
                    if (variable.Initializer?.Value is LiteralExpressionSyntax lit &&
                        lit.IsKind(SyntaxKind.StringLiteralExpression))
                    {
                        constants[variable.Identifier.ValueText] = lit.Token.ValueText;
                    }
                }
            }
        }

        // Pass 2: extract Bind(...) calls
        var bindings = new List<SourceBinding>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (fp, root) in parsedTrees)
        {
            var relFile = Path.GetRelativePath(modDir, fp).Replace('\\', '/');

            foreach (var inv in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var methodName = inv.Expression switch
                {
                    IdentifierNameSyntax id => id.Identifier.ValueText,
                    MemberAccessExpressionSyntax ma => ma.Name.Identifier.ValueText,
                    GenericNameSyntax gn => gn.Identifier.ValueText,
                    _ => null
                };
                if (!string.Equals(methodName, "Bind", StringComparison.Ordinal)) continue;

                var args = inv.ArgumentList.Arguments;
                if (args.Count < 3) continue;

                // Determine if arg[0] is 'config' or 'section'
                var hasNamed = args.Any(a => a.NameColon != null);
                ExpressionSyntax? sectionExpr = null;
                ExpressionSyntax? keyExpr = null;
                ArgumentSyntax? defaultArg = null;
                ExpressionSyntax? descExpr = null;
                ExpressionSyntax? orderExpr = null;
                ExpressionSyntax? acceptableExpr = null;
                ExpressionSyntax? adminExpr = null;

                if (hasNamed)
                {
                    var posArgs = args.TakeWhile(a => a.NameColon == null).ToList();
                    var named = args.Where(a => a.NameColon != null)
                        .ToDictionary(a => a.NameColon!.Name.Identifier.ValueText, a => a, StringComparer.OrdinalIgnoreCase);

                    sectionExpr = named.TryGetValue("section", out var sa) ? sa.Expression : null;
                    keyExpr = named.TryGetValue("key", out var ka) ? ka.Expression : null;
                    defaultArg = named.TryGetValue("defaultValue", out var da) ? da : null;
                    descExpr = named.TryGetValue("description", out var desa) ? desa.Expression : null;
                    orderExpr = named.TryGetValue("order", out var oa) ? oa.Expression : null;
                    acceptableExpr = named.TryGetValue("acceptableValues", out var acca) ? acca.Expression : null;
                    adminExpr = named.TryGetValue("isAdminOnly", out var ada) ? ada.Expression : null;

                    int startIdx = (posArgs.Count > 0 && TryResolveString(posArgs[0].Expression, constants) == null) ? 1 : 0;
                    if (sectionExpr == null && posArgs.Count > startIdx) sectionExpr = posArgs[startIdx].Expression;
                    if (keyExpr == null && posArgs.Count > startIdx + 1) keyExpr = posArgs[startIdx + 1].Expression;
                    if (defaultArg == null && posArgs.Count > startIdx + 2) defaultArg = posArgs[startIdx + 2];
                    if (descExpr == null && posArgs.Count > startIdx + 3) descExpr = posArgs[startIdx + 3].Expression;
                    if (orderExpr == null && posArgs.Count > startIdx + 4 && posArgs[startIdx + 4].Expression is LiteralExpressionSyntax ol && ol.IsKind(SyntaxKind.NumericLiteralExpression))
                        orderExpr = posArgs[startIdx + 4].Expression;
                    if (acceptableExpr == null && posArgs.Count > startIdx + 5) acceptableExpr = posArgs[startIdx + 5].Expression;
                }
                else
                {
                    int startIdx = TryResolveString(args[0].Expression, constants) == null ? 1 : 0;
                    if (args.Count <= startIdx + 2) continue;

                    sectionExpr = args[startIdx].Expression;
                    keyExpr = args[startIdx + 1].Expression;
                    defaultArg = args[startIdx + 2];
                    if (args.Count > startIdx + 3) descExpr = args[startIdx + 3].Expression;
                    if (args.Count > startIdx + 4)
                    {
                        var fifth = args[startIdx + 4].Expression;
                        if (fifth is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.NumericLiteralExpression))
                        {
                            orderExpr = fifth;
                            if (args.Count > startIdx + 5) acceptableExpr = args[startIdx + 5].Expression;
                            if (args.Count > startIdx + 6) adminExpr = args[startIdx + 6].Expression;
                        }
                        else
                        {
                            acceptableExpr = fifth;
                        }
                    }
                }

                if (sectionExpr == null || keyExpr == null || defaultArg == null) continue;
                var section = TryResolveString(sectionExpr, constants);
                var key = TryResolveString(keyExpr, constants);
                if (string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(key)) continue;

                var dk = MakeKey(section, key);
                if (!seen.Add(dk)) continue;

                var (valueType, enumTypeName, normalized, editable) = InspectDefaultExpression(defaultArg.Expression);
                var description = descExpr != null ? TryResolveString(descExpr, constants) : null;
                int order = 0;
                if (orderExpr != null && TryResolveInt(orderExpr, out var ord)) order = ord;

                bool isAdminOnly = false;
                if (adminExpr is LiteralExpressionSyntax ab)
                {
                    if (ab.IsKind(SyntaxKind.TrueLiteralExpression)) isAdminOnly = true;
                }

                double? min = null;
                double? max = null;
                List<string>? acceptableValues = null;
                if (acceptableExpr is ObjectCreationExpressionSyntax objCreate)
                {
                    var typeName = objCreate.Type.ToString();
                    var cArgs = objCreate.ArgumentList?.Arguments;
                    if (typeName.Contains("AcceptableValueRange", StringComparison.Ordinal) && cArgs is { Count: >= 2 })
                    {
                        if (TryResolveDouble(cArgs.Value[0].Expression, out var mn)) min = mn;
                        if (TryResolveDouble(cArgs.Value[1].Expression, out var mx)) max = mx;
                    }
                    else if (typeName.Contains("AcceptableValueList", StringComparison.Ordinal) && cArgs is { Count: >= 1 })
                    {
                        acceptableValues = cArgs.Value
                            .Select(a => TryResolveString(a.Expression, constants) ?? a.Expression.ToString().Trim('"'))
                            .ToList();
                    }
                }

                bindings.Add(new SourceBinding
                {
                    Section = section,
                    Key = key,
                    ValueType = valueType,
                    EnumTypeName = enumTypeName,
                    Description = description,
                    Order = order,
                    IsAdminOnly = isAdminOnly,
                    Min = min,
                    Max = max,
                    AcceptableValues = acceptableValues,
                    SourceEditable = editable,
                    FilePath = fp,
                    RelativeFile = relFile,
                    NormalizedValue = normalized,
                    RawLiteral = defaultArg.Expression.ToString(),
                    DefaultSpan = defaultArg.Expression.Span
                });
            }
        }

        return bindings;
    }

    private static string? TryResolveString(ExpressionSyntax expr, Dictionary<string, string> constants)
    {
        if (expr is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.StringLiteralExpression))
            return lit.Token.ValueText;
        if (expr is IdentifierNameSyntax id && constants.TryGetValue(id.Identifier.ValueText, out var val))
            return val;
        if (expr is MemberAccessExpressionSyntax ma && constants.TryGetValue(ma.Name.Identifier.ValueText, out var mval))
            return mval;
        if (expr is BinaryExpressionSyntax bin && bin.IsKind(SyntaxKind.AddExpression))
        {
            var left = TryResolveString(bin.Left, constants);
            var right = TryResolveString(bin.Right, constants);
            if (left != null && right != null) return left + right;
        }
        return null;
    }

    private static bool TryResolveInt(ExpressionSyntax expr, out int value)
    {
        value = 0;
        if (expr is PrefixUnaryExpressionSyntax un && un.IsKind(SyntaxKind.UnaryMinusExpression) &&
            TryResolveInt(un.Operand, out var pos))
        {
            value = -pos;
            return true;
        }
        if (expr is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.NumericLiteralExpression))
        {
            if (lit.Token.Value is int i) { value = i; return true; }
            return int.TryParse(lit.Token.ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
        return false;
    }

    private static bool TryResolveDouble(ExpressionSyntax expr, out double value)
    {
        value = 0;
        if (expr is PrefixUnaryExpressionSyntax un && un.IsKind(SyntaxKind.UnaryMinusExpression) &&
            TryResolveDouble(un.Operand, out var pos))
        {
            value = -pos;
            return true;
        }
        if (expr is LiteralExpressionSyntax lit && lit.IsKind(SyntaxKind.NumericLiteralExpression))
        {
            var raw = lit.Token.ValueText.TrimEnd('f', 'F', 'd', 'D', 'm', 'M');
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
        return false;
    }

    private static (string ValueType, string? EnumTypeName, string Normalized, bool Editable) InspectDefaultExpression(ExpressionSyntax expr)
    {
        if (expr is LiteralExpressionSyntax lit)
        {
            if (lit.IsKind(SyntaxKind.TrueLiteralExpression)) return ("Boolean", null, "true", true);
            if (lit.IsKind(SyntaxKind.FalseLiteralExpression)) return ("Boolean", null, "false", true);
            if (lit.IsKind(SyntaxKind.StringLiteralExpression)) return ("String", null, lit.Token.ValueText, true);
            if (lit.IsKind(SyntaxKind.NumericLiteralExpression))
            {
                var raw = lit.Token.Text;
                if (raw.EndsWith("f", StringComparison.OrdinalIgnoreCase))
                    return ("Single", null, FormatNumber(raw[..^1]), true);
                if (raw.EndsWith("d", StringComparison.OrdinalIgnoreCase))
                    return ("Double", null, FormatNumber(raw[..^1]), true);
                if (raw.Contains('.'))
                    return ("Single", null, FormatNumber(raw), true);
                return ("Int32", null, raw, true);
            }
        }

        if (expr is PrefixUnaryExpressionSyntax un && un.IsKind(SyntaxKind.UnaryMinusExpression) &&
            un.Operand is LiteralExpressionSyntax numLit && numLit.IsKind(SyntaxKind.NumericLiteralExpression))
        {
            var raw = numLit.Token.Text;
            if (raw.EndsWith("f", StringComparison.OrdinalIgnoreCase))
                return ("Single", null, "-" + FormatNumber(raw[..^1]), true);
            if (raw.EndsWith("d", StringComparison.OrdinalIgnoreCase))
                return ("Double", null, "-" + FormatNumber(raw[..^1]), true);
            if (raw.Contains('.'))
                return ("Single", null, "-" + FormatNumber(raw), true);
            return ("Int32", null, "-" + raw, true);
        }

        if (expr is MemberAccessExpressionSyntax ma)
        {
            var left = ma.Expression.ToString();
            var right = ma.Name.Identifier.ValueText;
            if (left.EndsWith("KeyboardShortcut", StringComparison.Ordinal) && right == "Empty")
            {
                return ("KeyboardShortcut", null, "None", true);
            }
            if (left.EndsWith("KeyCode", StringComparison.Ordinal))
            {
                return ("KeyboardShortcut", "KeyCode", right, true);
            }
            return ("Enum", left, right, true);
        }

        if (expr is ObjectCreationExpressionSyntax oc)
        {
            var typeName = oc.Type.ToString();
            if (typeName.EndsWith("KeyboardShortcut", StringComparison.Ordinal))
            {
                var args = oc.ArgumentList?.Arguments;
                if (args == null || args.Value.Count == 0)
                    return ("KeyboardShortcut", null, "None", true);

                var parts = new List<string>();
                foreach (var a in args.Value)
                {
                    if (a.Expression is MemberAccessExpressionSyntax kma)
                        parts.Add(kma.Name.Identifier.ValueText);
                    else
                        return ("KeyboardShortcut", null, expr.ToString(), false);
                }
                return ("KeyboardShortcut", null, string.Join(" + ", parts), true);
            }
        }

        return ("Complex", null, expr.ToString(), false);
    }

    private static string? FormatCSharpLiteral(string value, string valueType, string? enumTypeName, string rawLiteral)
    {
        var v = value.Trim();
        switch (valueType)
        {
            case "Boolean":
                if (bool.TryParse(v, out var b)) return b ? "true" : "false";
                return null;
            case "Int32":
                if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                    return i.ToString(CultureInfo.InvariantCulture);
                return null;
            case "Single":
                if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f))
                {
                    var s = f.ToString("0.######", CultureInfo.InvariantCulture);
                    return s + "f";
                }
                return null;
            case "Double":
                if (double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                {
                    var s = d.ToString("0.######", CultureInfo.InvariantCulture);
                    return s.Contains('.') ? s : s + ".0";
                }
                return null;
            case "String":
                return SymbolDisplay.FormatLiteral(value, quote: true);
            case "Enum":
                if (string.IsNullOrWhiteSpace(enumTypeName) || !Regex.IsMatch(v, @"^[A-Za-z_][A-Za-z0-9_]*$"))
                    return null;
                return $"{enumTypeName}.{v}";
            case "KeyboardShortcut":
                if (string.IsNullOrWhiteSpace(v) || string.Equals(v, "None", StringComparison.OrdinalIgnoreCase))
                    return "KeyboardShortcut.Empty";
                var keys = v.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (keys.Length == 0 || keys.Any(k => !Regex.IsMatch(k, @"^[A-Za-z_][A-Za-z0-9_]*$")))
                    return null;
                if (enumTypeName == "KeyCode" && keys.Length == 1)
                    return $"KeyCode.{keys[0]}";
                var joined = string.Join(", ", keys.Select(k => $"KeyCode.{k}"));
                return $"new KeyboardShortcut({joined})";
            default:
                return null;
        }
    }

    private static List<CfgBinding> ParseCfgFile(string path)
    {
        var list = new List<CfgBinding>();
        var currentSection = string.Empty;
        string? pendingType = null;
        string? pendingDefault = null;
        string? pendingDesc = null;
        double? pendingMin = null;
        double? pendingMax = null;
        List<string>? pendingAccept = null;

        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                currentSection = line[1..^1].Trim();
                continue;
            }

            if (line.StartsWith("##", StringComparison.Ordinal))
            {
                pendingDesc = line[2..].Trim();
                continue;
            }

            if (line.StartsWith('#'))
            {
                var comment = line[1..].Trim();
                if (comment.StartsWith("Setting type:", StringComparison.OrdinalIgnoreCase))
                    pendingType = comment["Setting type:".Length..].Trim();
                else if (comment.StartsWith("Default value:", StringComparison.OrdinalIgnoreCase))
                    pendingDefault = comment["Default value:".Length..].Trim();
                else if (comment.StartsWith("Acceptable value range:", StringComparison.OrdinalIgnoreCase))
                {
                    var m = Regex.Match(comment, @"From\s+(-?\d+(?:\.\d+)?)\s+to\s+(-?\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        if (double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var mn)) pendingMin = mn;
                        if (double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var mx)) pendingMax = mx;
                    }
                }
                else if (comment.StartsWith("Acceptable values:", StringComparison.OrdinalIgnoreCase))
                {
                    var vals = comment["Acceptable values:".Length..].Trim();
                    pendingAccept = vals.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                }
                continue;
            }

            if (line.Length == 0) continue;
            var eq = line.IndexOf('=');
            if (eq > 0 && !string.IsNullOrEmpty(currentSection))
            {
                var key = line[..eq].Trim();
                var val = line[(eq + 1)..].Trim();
                list.Add(new CfgBinding
                {
                    Section = currentSection,
                    Key = key,
                    Value = val,
                    DefaultValue = pendingDefault,
                    CfgType = pendingType,
                    Description = pendingDesc,
                    Min = pendingMin,
                    Max = pendingMax,
                    AcceptableValues = pendingAccept
                });
                pendingType = null;
                pendingDefault = null;
                pendingDesc = null;
                pendingMin = null;
                pendingMax = null;
                pendingAccept = null;
            }
        }

        return list;
    }

    private static string InferTypeFromCfg(string? cfgType)
    {
        if (string.IsNullOrWhiteSpace(cfgType)) return "String";
        return cfgType.Trim() switch
        {
            "Boolean" => "Boolean",
            "Int32" => "Int32",
            "Single" => "Single",
            "Double" => "Double",
            "KeyboardShortcut" => "KeyboardShortcut",
            "String" => "String",
            _ => "Enum"
        };
    }

    private static bool ValuesEqual(string a, string b, string valueType)
    {
        if (valueType is "Single" or "Double")
        {
            if (double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out var da) &&
                double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out var db))
            {
                return Math.Abs(da - db) < 1e-4;
            }
        }
        if (valueType is "Int32")
        {
            if (int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ia) &&
                int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ib))
            {
                return ia == ib;
            }
        }
        if (valueType == "KeyboardShortcut")
        {
            var na = NormalizeShortcut(a);
            var nb = NormalizeShortcut(b);
            return string.Equals(na, nb, StringComparison.OrdinalIgnoreCase);
        }
        if (valueType is "Boolean" or "Enum")
        {
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }
        return string.Equals(a, b, StringComparison.Ordinal);
    }

    private static string NormalizeShortcut(string s)
    {
        var t = s.Trim();
        if (string.IsNullOrEmpty(t) || string.Equals(t, "Not set", StringComparison.OrdinalIgnoreCase))
            return "None";
        return string.Join("+", t.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static string FormatNumber(string raw)
    {
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
        {
            return d.ToString("0.######", CultureInfo.InvariantCulture);
        }
        return raw;
    }

    private static string MakeKey(string section, string key) => $"{section}\u001F{key}";
}
