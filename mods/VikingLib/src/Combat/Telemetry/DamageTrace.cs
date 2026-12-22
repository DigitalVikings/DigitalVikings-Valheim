using System;
using System.Collections.Generic;
using System.Text;
using VikingLib.Combat.Defense.Layers;
using VikingLib.Combat.Roll;
using VikingLib.Configuration;

namespace VikingLib.Combat.Telemetry
{
    /// <summary>
    /// Per-channel layer record emitted by DefenseStackResolver.
    /// </summary>
    public sealed class LayerTraceRecord
    {
        public string LayerId { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string PoolUnit { get; set; } = string.Empty;
        public string TraceSummary { get; set; } = string.Empty;
        public bool IsTerminal { get; set; }
        public HitVector Mitigated { get; set; }
        public HitVector Absorbed { get; set; }
        public HitVector Penetrated { get; set; }
        public bool BrokePool { get; set; }
    }

    /// <summary>
    /// Encapsulates the complete diagnostic telemetry and transformation history of a single combat hit.
    /// Formats hits in a hierarchical Tree view governed by DamageLogVerbosity.
    /// </summary>
    public class DamageTrace
    {
        private static long _hitCounter;

        public ulong HitId { get; }
        public DateTime Timestamp { get; }
        public string AttackerName { get; }
        public string TargetName { get; }
        public HitData.DamageTypes InitialDamage { get; }
        public HitData.DamageTypes FinalDamage { get; set; }

        // Weapon Origin Metadata
        public bool IsReaction { get; set; }
        public string? WeaponName { get; set; }
        public string? AttackStepKey { get; set; }
        public string? AttackDisplayName { get; set; }
        public HitData.DamageTypes? WeaponBaseDamage { get; set; }
        public float WeaponBasePush { get; set; }
        public string? AmmoName { get; set; }
        public HitData.DamageTypes? AmmoBaseDamage { get; set; }
        public float AmmoBasePush { get; set; }
        public float InitialPush { get; set; }
        public Skills.SkillType SkillType { get; set; }
        public float SkillLevel { get; set; }
        public float SkillRollFactor { get; set; } = 1.0f;
        public float RollLowerBound { get; set; }
        public float RollUpperBound { get; set; }
        public List<RollStepRecord> RollSteps { get; } = new();
        public int AttackerLevel { get; set; } = 1;
        public float CreatureLevelMultiplier { get; set; } = 1.0f;

        // Structured step records
        public List<TierRecord> AttackerTierRecords { get; } = new();
        public List<MitigationRecord> MitigationRecords { get; } = new();
        public List<LayerTraceRecord> LayerRecords { get; } = new();
        public string? DefenseStackInput { get; set; }
        public HitVector? DefenseStackInputVector { get; set; }
        public List<TraceStep> GenericSteps { get; } = new();
        public PoiseTraceRecord? PoiseRecord { get; set; }

        public DamageTrace(string attackerName, string targetName, HitData.DamageTypes initialDamage)
        {
            HitId = (ulong)System.Threading.Interlocked.Increment(ref _hitCounter);
            Timestamp = DateTime.UtcNow;
            AttackerName = string.IsNullOrEmpty(attackerName) ? "Unknown Attacker" : attackerName;
            TargetName = string.IsNullOrEmpty(targetName) ? "Unknown Target" : targetName;
            InitialDamage = initialDamage.Clone();
            FinalDamage = initialDamage.Clone();
        }

        public void RecordStep(DamagePhase phase, string source, string operation, float delta, string details = "")
        {
            GenericSteps.Add(new TraceStep(phase, source, operation, delta, details));
        }

        public void RecordTierModifiers(TierRecord record)
        {
            AttackerTierRecords.Add(record);
        }

        public void RecordMitigation(MitigationRecord record)
        {
            MitigationRecords.Add(record);
        }

        public void RecordLayer(LayerTraceRecord record)
        {
            LayerRecords.Add(record);
        }

        public void RecordPoise(PoiseTraceRecord record)
        {
            PoiseRecord = record;
        }

        /// <summary>
        /// Formats this trace using the hierarchical Tree format governed by DamageLogVerbosity,
        /// LogShowStagger, and LogShowPush.
        /// </summary>
        public string ToFormattedReport() => FormatTree();

        private static HitChannelMask BuildLogChannelMask()
        {
            HitChannelMask mask = HitChannelMask.AllDamage;
            if (ModConfig.LogShowStagger == null || ModConfig.LogShowStagger.Value)
            {
                mask |= HitChannelMask.Stagger;
            }
            if (ModConfig.LogShowPush != null && ModConfig.LogShowPush.Value)
            {
                mask |= HitChannelMask.Push;
            }
            return mask;
        }

        private string FormatStackInput(HitChannelMask mask)
        {
            if (DefenseStackInputVector.HasValue)
            {
                return DefenseStackInputVector.Value.ToVectorString(mask);
            }
            return DefenseStackInput ?? FormatDamageTypes(InitialDamage, InitialPush, mask);
        }

        #region Tree Formatting (User-Tweaked Style)

        private string FormatTree()
        {
            var sb = new StringBuilder();
            HitChannelMask mask = BuildLogChannelMask();
            DamageLogVerbosity verbosity = ModConfig.LogVerbosity?.Value ?? DamageLogVerbosity.Standard;
            bool showStagger = mask.Contains(HitChannel.Stagger);
            bool hasPoise = verbosity == DamageLogVerbosity.Detailed && showStagger && PoiseRecord != null;

            string attackerStarSuffix = "";
            if (AttackerLevel > 1)
            {
                int stars = AttackerLevel - 1;
                string starIcons = new string('★', stars);
                attackerStarSuffix = $" [{starIcons} Level {AttackerLevel}]";
            }

            string inlineWeapon = "";
            if (verbosity == DamageLogVerbosity.Minimal && !string.IsNullOrEmpty(WeaponName))
            {
                string attackSuffix = !string.IsNullOrEmpty(AttackDisplayName) ? $" [{AttackDisplayName}]" : "";
                inlineWeapon = $" ({WeaponName}{attackSuffix})";
            }
            sb.AppendLine($"[VikingLib Hit #{HitId}] {AttackerName}{attackerStarSuffix}{inlineWeapon} -> {TargetName}");

            // Weapon / Reaction Origin block (Standard & Detailed)
            if (verbosity != DamageLogVerbosity.Minimal)
            {
                if (IsReaction)
                {
                    string label = !string.IsNullOrEmpty(AttackDisplayName) ? AttackDisplayName! : "Reaction";
                    string weaponSuffix = !string.IsNullOrEmpty(WeaponName) ? $" ({WeaponName})" : "";
                    sb.AppendLine($"├── Reaction: {label}{weaponSuffix}");
                }
                else
                {
                    var rollStepsToShow = verbosity == DamageLogVerbosity.Detailed ? RollSteps : GetFilteredRollSteps();
                    bool onlyCreatureVariance = verbosity != DamageLogVerbosity.Detailed &&
                                                rollStepsToShow.Count == 1 &&
                                                rollStepsToShow[0].Source.Equals("Creature Variance", StringComparison.OrdinalIgnoreCase);
                    string levelInfo = CreatureLevelMultiplier > 1.001f
                        ? $" | Level: x{CreatureLevelMultiplier:F2}"
                        : "";

                    if (!string.IsNullOrEmpty(WeaponName) && WeaponBaseDamage != null)
                    {
                        string attackSuffix = !string.IsNullOrEmpty(AttackDisplayName) ? $" [{AttackDisplayName}]" : "";
                        sb.AppendLine($"├── Weapon: {WeaponName}{attackSuffix}{levelInfo}");
                        sb.AppendLine($"│   ├── Base: {FormatDamageTypes(WeaponBaseDamage.Value, WeaponBasePush, mask)}");
                        if (!string.IsNullOrEmpty(AmmoName) && AmmoBaseDamage != null)
                        {
                            sb.AppendLine($"│   ├── Ammo ({AmmoName}): {FormatDamageTypes(AmmoBaseDamage.Value, AmmoBasePush, mask)}");
                        }
                        if (RollLowerBound > 0f && RollUpperBound > 0f)
                        {
                            if (rollStepsToShow.Count == 0 || onlyCreatureVariance)
                            {
                                sb.AppendLine($"│   ├── Roll: {SkillRollFactor:F2}x in U({RollLowerBound:F2}, {RollUpperBound:F2})");
                            }
                            else if (rollStepsToShow.Count == 1)
                            {
                                sb.AppendLine($"│   ├── Roll: {SkillRollFactor:F2}x ({FormatCompactRollStep(rollStepsToShow[0])})");
                            }
                            else
                            {
                                sb.AppendLine($"│   ├── Roll: {SkillRollFactor:F2}x in U({RollLowerBound:F2}, {RollUpperBound:F2})");
                                for (int s = 0; s < rollStepsToShow.Count; s++)
                                {
                                    string sBranch = (s == rollStepsToShow.Count - 1) ? "└──" : "├──";
                                    sb.AppendLine($"│   │   {sBranch} {FormatCompactRollStep(rollStepsToShow[s])}");
                                }
                            }
                        }
                        sb.AppendLine($"│   └── Out: {FormatDamageTypes(InitialDamage, InitialPush, mask)}");
                    }
                    else
                    {
                        sb.AppendLine($"├── Base: {FormatDamageTypes(InitialDamage, InitialPush, mask)}{levelInfo}");
                        if (RollLowerBound > 0f && RollUpperBound > 0f)
                        {
                            if (rollStepsToShow.Count == 0 || onlyCreatureVariance)
                            {
                                sb.AppendLine($"│   └── Roll: {SkillRollFactor:F2}x in U({RollLowerBound:F2}, {RollUpperBound:F2})");
                            }
                            else if (rollStepsToShow.Count == 1)
                            {
                                sb.AppendLine($"│   └── Roll: {SkillRollFactor:F2}x ({FormatCompactRollStep(rollStepsToShow[0])})");
                            }
                            else
                            {
                                sb.AppendLine($"│   └── Roll: {SkillRollFactor:F2}x in U({RollLowerBound:F2}, {RollUpperBound:F2})");
                                for (int s = 0; s < rollStepsToShow.Count; s++)
                                {
                                    string sBranch = (s == rollStepsToShow.Count - 1) ? "└──" : "├──";
                                    sb.AppendLine($"│       {sBranch} {FormatCompactRollStep(rollStepsToShow[s])}");
                                }
                            }
                        }
                    }
                }
            }

            bool hasAttackerMods = AttackerTierRecords.Count > 0;
            bool hasMitigation = MitigationRecords.Count > 0;
            bool hasLayers = LayerRecords.Count > 0;
            var attackerModSteps = GenericSteps.FindAll(s => s.Phase == DamagePhase.AttackerModifiers);
            var targetDefSteps = GenericSteps.FindAll(s => s.Phase == DamagePhase.TargetDefenses);
            var postHitSteps = GenericSteps.FindAll(s => s.Phase == DamagePhase.PostHitProcs);

            if (!hasAttackerMods && attackerModSteps.Count == 0 && !hasMitigation && !hasLayers && targetDefSteps.Count == 0 && postHitSteps.Count == 0)
            {
                sb.AppendLine("├── No modifications applied (Pure Hit).");
            }
            else
            {
                // Phase: AttackerModifiers
                if (verbosity != DamageLogVerbosity.Minimal && (hasAttackerMods || attackerModSteps.Count > 0))
                {
                    sb.AppendLine("├── Phase: AttackerModifiers");
                    for (int i = 0; i < attackerModSteps.Count; i++)
                    {
                        var step = attackerModSteps[i];
                        bool isLastStep = (i == attackerModSteps.Count - 1) && !hasAttackerMods;
                        string branch = isLastStep ? "└──" : "├──";
                        sb.AppendLine($"│   {branch} {step.Source}: {step.Operation}");
                    }

                    for (int i = 0; i < AttackerTierRecords.Count; i++)
                    {
                        var rec = AttackerTierRecords[i];
                        float delta = rec.ResultingValue - rec.BaseValue;
                        string sign = delta >= 0 ? "+" : "";
                        sb.AppendLine($"│   └── {rec.Type}: {rec.BaseValue:F1} -> {rec.ResultingValue:F1} ({sign}{delta:F1})");

                        var activeTiers = new List<Action<bool>>();

                        if (rec.FlatSources.Count > 0)
                        {
                            activeTiers.Add(isLast =>
                            {
                                string tBranch = isLast ? "└──" : "├──";
                                string sign = rec.FlatSum >= 0 ? "+" : "";
                                sb.AppendLine($"│       {tBranch} Tier 1 (Flat: {sign}{rec.FlatSum:F1}):");
                                for (int s = 0; s < rec.FlatSources.Count; s++)
                                {
                                    string sBranch = (s == rec.FlatSources.Count - 1) ? "└──" : "├──";
                                    string ind = isLast ? "    " : "│   ";
                                    sb.AppendLine($"│       {ind}{sBranch} {rec.FlatSources[s]}");
                                }
                            });
                        }

                        if (rec.IncreasedSources.Count > 0)
                        {
                            activeTiers.Add(isLast =>
                            {
                                string tBranch = isLast ? "└──" : "├──";
                                string sign = rec.IncreasedSum >= 0 ? "+" : "";
                                sb.AppendLine($"│       {tBranch} Tier 2 (Increased: {sign}{rec.IncreasedSum * 100:F0}%):");
                                for (int s = 0; s < rec.IncreasedSources.Count; s++)
                                {
                                    string sBranch = (s == rec.IncreasedSources.Count - 1) ? "└──" : "├──";
                                    string ind = isLast ? "    " : "│   ";
                                    sb.AppendLine($"│       {ind}{sBranch} {rec.IncreasedSources[s]}");
                                }
                            });
                        }

                        if (rec.MultiplierSources.Count > 0)
                        {
                            activeTiers.Add(isLast =>
                            {
                                string tBranch = isLast ? "└──" : "├──";
                                sb.AppendLine($"│       {tBranch} Tier 3 (Multipliers: x{rec.MultiplierProduct:F2}):");
                                for (int s = 0; s < rec.MultiplierSources.Count; s++)
                                {
                                    string sBranch = (s == rec.MultiplierSources.Count - 1) ? "└──" : "├──";
                                    string ind = isLast ? "    " : "│   ";
                                    sb.AppendLine($"│       {ind}{sBranch} {rec.MultiplierSources[s]}");
                                }
                            });
                        }

                        for (int t = 0; t < activeTiers.Count; t++)
                        {
                            activeTiers[t](t == activeTiers.Count - 1);
                        }
                    }
                }

                // Phase: TargetDefenses
                if (verbosity != DamageLogVerbosity.Minimal && targetDefSteps.Count > 0)
                {
                    sb.AppendLine("├── Phase: TargetDefenses");
                    for (int i = 0; i < targetDefSteps.Count; i++)
                    {
                        var step = targetDefSteps[i];
                        bool isLast = (i == targetDefSteps.Count - 1);
                        string branch = isLast ? "└──" : "├──";
                        sb.AppendLine($"│   {branch} {step.Source}: {step.Operation}");
                    }
                }

                // Phase: Defense Stack Layers
                if (hasLayers)
                {
                    bool hasTrailing = hasMitigation || postHitSteps.Count > 0 || hasPoise;
                    string stackBranch = hasTrailing ? "├──" : "└──";
                    string stackIndent = hasTrailing ? "│   " : "    ";

                    if (verbosity == DamageLogVerbosity.Minimal)
                    {
                        var terminal = LayerRecords[LayerRecords.Count - 1];
                        string brokeNote = terminal.BrokePool ? (terminal.PoolUnit == "HP" ? " [DIED]" : " [BROKE]") : "";
                        sb.AppendLine($"{stackBranch} Absorbed ({terminal.DisplayName}): {terminal.Absorbed.ToVectorString(mask)}{brokeNote}");
                    }
                    else
                    {
                        sb.AppendLine($"{stackBranch} Defense Stack <- {FormatStackInput(mask)}");
                        for (int i = 0; i < LayerRecords.Count; i++)
                        {
                            var lr = LayerRecords[i];
                            bool isLastLayer = i == LayerRecords.Count - 1;
                            string layerBranch = isLastLayer ? "└──" : "├──";
                            string childIndent = stackIndent + (isLastLayer ? "    " : "│   ");
                            string summaryPart = !string.IsNullOrEmpty(lr.TraceSummary) ? $" [{lr.TraceSummary}]" : "";
                            string brokeNote = lr.BrokePool ? (lr.PoolUnit == "HP" ? " [DIED]" : " [BROKE]") : "";
                            string absorbedLabel = string.IsNullOrEmpty(lr.PoolUnit) ? "Absorbed" : $"Absorbed ({lr.PoolUnit})";
                            string mitigated = lr.Mitigated.ToVectorString(mask);

                            sb.AppendLine($"{stackIndent}{layerBranch} {lr.DisplayName}{summaryPart}:");

                            var lines = new List<string>(3);
                            if (mitigated != "[0]") lines.Add($"Mitigated: {mitigated}");
                            lines.Add($"{absorbedLabel}: {lr.Absorbed.ToVectorString(mask)}{brokeNote}");
                            if (!lr.IsTerminal) lines.Add($"Penetrated: {lr.Penetrated.ToVectorString(mask)}");

                            for (int d = 0; d < lines.Count; d++)
                            {
                                string dBranch = (d == lines.Count - 1) ? "└──" : "├──";
                                sb.AppendLine($"{childIndent}{dBranch} {lines[d]}");
                            }
                        }
                    }
                }

                // Phase: Mitigation
                if (verbosity != DamageLogVerbosity.Minimal && hasMitigation)
                {
                    sb.AppendLine("├── Phase: Mitigation");
                    for (int i = 0; i < MitigationRecords.Count; i++)
                    {
                        var mit = MitigationRecords[i];
                        bool isLastType = (i == MitigationRecords.Count - 1);
                        string tBranch = isLastType ? "└──" : "├──";
                        string ind = isLastType ? "    " : "│   ";

                        float delta = mit.MitigatedDamage - mit.IncomingDamage;
                        string sign = delta >= 0 ? "+" : "";
                        sb.AppendLine($"│   {tBranch} {mit.Type}: {mit.IncomingDamage:F1} -> {mit.MitigatedDamage:F1} ({sign}{delta:F1})");

                        bool showArmor = mit.HasArmorMitigation || mit.ArmorReduction > 0.01f || mit.ArmorValue > 0.01f;
                        if (showArmor)
                        {
                            sb.AppendLine($"│   {ind}├── {FormatArmorTree(mit)}");
                        }
                        sb.AppendLine($"│   {ind}└── Resistance: x{mit.ResistanceMultiplier:F2} ({mit.ResistanceLabel})");
                    }
                }

                // Phase: PostHitProcs (bleed, status effects, flinch, restores)
                if (postHitSteps.Count > 0)
                {
                    string procBranch = hasPoise ? "├──" : "└──";
                    string procIndent = hasPoise ? "│   " : "    ";
                    sb.AppendLine($"{procBranch} Effects:");
                    for (int i = 0; i < postHitSteps.Count; i++)
                    {
                        var step = postHitSteps[i];
                        bool isLast = (i == postHitSteps.Count - 1);
                        string branch = isLast ? "└──" : "├──";
                        sb.AppendLine($"{procIndent}{branch} {step.Source}: {step.Operation}");
                    }
                }
            }

            // Stagger / Poise 3-Tier Breakdown
            if (hasPoise && PoiseRecord != null)
            {
                FormatPoiseTree(sb, PoiseRecord, isLastBlock: hasLayers);
            }

            // Fallback final line only when no Defense Stack layers were recorded
            if (!hasLayers)
            {
                sb.AppendLine($"└── Final: {FormatDamageTypes(FinalDamage)}");
            }
            return sb.ToString();
        }

        private List<RollStepRecord> GetFilteredRollSteps()
        {
            var result = new List<RollStepRecord>(RollSteps.Count);
            for (int i = 0; i < RollSteps.Count; i++)
            {
                var step = RollSteps[i];
                if (step.Operation.StartsWith("Base", StringComparison.OrdinalIgnoreCase) ||
                    step.Source.Equals("Initial Attack Power", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                result.Add(step);
            }
            return result;
        }

        private static string FormatCompactRollStep(RollStepRecord step)
        {
            if (step.Operation.StartsWith("Scale Lower", StringComparison.OrdinalIgnoreCase))
            {
                return $"{step.Source} -> U({step.ResultingLower:F2}, {step.ResultingUpper:F2})";
            }
            return $"{step.Source}: {step.Operation} -> U({step.ResultingLower:F2}, {step.ResultingUpper:F2})";
        }

        #endregion

        #region Armor & Damage Formatting Helpers

        private static string FormatPenetration(float baseArmor, float effArmor, float penPct, float penFlat)
        {
            if (effArmor <= 0.001f && baseArmor > 0.001f)
            {
                return " -> 0.0 eff (100% bypassed by pen)";
            }
            if (penPct > 0.001f && penFlat > 0.001f)
            {
                return $" -> {effArmor:F1} eff (-{penPct * 100:F0}% pen, -{penFlat:F1} flat)";
            }
            if (penPct > 0.001f)
            {
                return $" -> {effArmor:F1} eff (-{penPct * 100:F0}% pen)";
            }
            if (penFlat > 0.001f)
            {
                return $" -> {effArmor:F1} eff (-{penFlat:F1} flat pen)";
            }
            return string.Empty;
        }

        private static string FormatArmorTree(MitigationRecord mit)
        {
            string penText = FormatPenetration(mit.ArmorValue, mit.EffectiveArmor, mit.ArmorPenetrationPercent, mit.ArmorPenetrationFlat);

            if (mit.ArmorModel == ArmorMitigationModel.LinearEHP)
            {
                string bonusText = "";
                if (mit.ArmorEfficiency > 0.001f)
                    bonusText = $", incl. +{mit.ArmorEfficiency * 100:F0}% bonus";
                else if (mit.ArmorEfficiency < -0.001f)
                    bonusText = $", incl. {mit.ArmorEfficiency * 100:F0}% penalty";

                float drPercent = mit.LinearEhpTotalEfficiency > 0.001f
                    ? (mit.LinearEhpTotalEfficiency / (1f + mit.LinearEhpTotalEfficiency)) * 100f
                    : 0f;

                string effText = mit.EffectiveArmor <= 0.001f
                    ? "Eff: 0% -> 0% DR"
                    : $"Eff: +{mit.LinearEhpTotalEfficiency * 100:F0}% -> {drPercent:F0}% DR{bonusText}";

                return $"Armor [Linear EHP (K={mit.ArmorScaleConstant:F0})]: AC {mit.ArmorValue:F1}{penText} ({effText}) -> -{mit.ArmorReduction:F1} mitigation";
            }
            else
            {
                string branch = mit.IsPiecewiseQuadratic ? "Quadratic: D < 2*AC" : "Subtraction: D >= 2*AC";
                string scaledText = "";
                if (mit.ArmorEfficiency > 0.001f)
                    scaledText = $" -> Scaled AC: {mit.ScaledPiecewiseArmor:F1} (+{mit.ArmorEfficiency * 100:F0}% eff)";
                else if (mit.ArmorEfficiency < -0.001f)
                    scaledText = $" -> Scaled AC: {mit.ScaledPiecewiseArmor:F1} ({mit.ArmorEfficiency * 100:F0}% eff)";

                return $"Armor [Piecewise ({branch})]: AC {mit.ArmorValue:F1}{penText}{scaledText} -> -{mit.ArmorReduction:F1} mitigation";
            }
        }

        #endregion

        #region Poise Formatting Helpers

        private static void FormatPoiseTree(StringBuilder sb, PoiseTraceRecord rec, bool isLastBlock = false)
        {
            float delta = rec.FinalPoiseDamage - rec.BasePoiseDamage;
            string sign = delta >= 0 ? "+" : "";
            string rootBranch = isLastBlock ? "└──" : "├──";
            string rootIndent = isLastBlock ? "    " : "│   ";
            sb.AppendLine($"{rootBranch} Poise & Stagger Breakdown: {rec.BasePoiseDamage:F1} -> {rec.FinalPoiseDamage:F1} ({sign}{delta:F1})");

            var activeTiers = new List<Action<bool>>();

            if (rec.FlatSources.Count > 0)
            {
                activeTiers.Add(isLast =>
                {
                    string tBranch = isLast ? "└──" : "├──";
                    string sign = rec.FlatSum >= 0 ? "+" : "";
                    sb.AppendLine($"{rootIndent}{tBranch} Tier 1 (Flat Poise: {sign}{rec.FlatSum:F1}):");
                    for (int s = 0; s < rec.FlatSources.Count; s++)
                    {
                        string sBranch = (s == rec.FlatSources.Count - 1) ? "└──" : "├──";
                        string ind = isLast ? "    " : "│   ";
                        sb.AppendLine($"{rootIndent}{ind}{sBranch} {rec.FlatSources[s]}");
                    }
                });
            }

            if (rec.IncreasedSources.Count > 0)
            {
                activeTiers.Add(isLast =>
                {
                    string tBranch = isLast ? "└──" : "├──";
                    string sign = rec.IncreasedSum >= 0 ? "+" : "";
                    sb.AppendLine($"{rootIndent}{tBranch} Tier 2 (Increased Stagger Power: {sign}{rec.IncreasedSum * 100:F0}%):");
                    for (int s = 0; s < rec.IncreasedSources.Count; s++)
                    {
                        string sBranch = (s == rec.IncreasedSources.Count - 1) ? "└──" : "├──";
                        string ind = isLast ? "    " : "│   ";
                        sb.AppendLine($"{rootIndent}{ind}{sBranch} {rec.IncreasedSources[s]}");
                    }
                });
            }

            if (rec.MultiplierSources.Count > 0)
            {
                activeTiers.Add(isLast =>
                {
                    string tBranch = isLast ? "└──" : "├──";
                    sb.AppendLine($"{rootIndent}{tBranch} Tier 3 (Stagger Multipliers: x{rec.MultiplierProduct:F2}):");
                    for (int s = 0; s < rec.MultiplierSources.Count; s++)
                    {
                        string sBranch = (s == rec.MultiplierSources.Count - 1) ? "└──" : "├──";
                        string ind = isLast ? "    " : "│   ";
                        sb.AppendLine($"{rootIndent}{ind}{sBranch} {rec.MultiplierSources[s]}");
                    }
                });
            }

            // Target meter state line
            activeTiers.Add(isLast =>
            {
                string tBranch = isLast ? "└──" : "├──";
                if (rec.BrokePoise)
                {
                    sb.AppendLine($"{rootIndent}{tBranch} Target Poise Meter: {rec.PreviousPoise:F1} -> {rec.EffectiveThreshold:F1}/{rec.EffectiveThreshold:F1} (100%) -> STAGGERED ({rec.TargetName})");
                }
                else
                {
                    float pct = rec.EffectiveThreshold > 0.001f ? (rec.CurrentPoise / rec.EffectiveThreshold) * 100f : 0f;
                    sb.AppendLine($"{rootIndent}{tBranch} Target Poise Meter: {rec.PreviousPoise:F1} -> {rec.CurrentPoise:F1}/{rec.EffectiveThreshold:F1} ({pct:F0}%) on {rec.TargetName}");
                }
            });

            for (int t = 0; t < activeTiers.Count; t++)
            {
                activeTiers[t](t == activeTiers.Count - 1);
            }
        }

        #endregion

        private static string FormatDamageTypes(HitData.DamageTypes dt) =>
            FormatDamageTypes(dt, 0f, HitChannelMask.AllDamage);

        private static string FormatDamageTypes(HitData.DamageTypes dt, float push, HitChannelMask mask)
        {
            var parts = new List<string>();
            if (dt.m_blunt > 0.01f) parts.Add($"Blunt: {dt.m_blunt:F1}");
            if (dt.m_slash > 0.01f) parts.Add($"Slash: {dt.m_slash:F1}");
            if (dt.m_pierce > 0.01f) parts.Add($"Pierce: {dt.m_pierce:F1}");
            if (dt.m_fire > 0.01f) parts.Add($"Fire: {dt.m_fire:F1}");
            if (dt.m_frost > 0.01f) parts.Add($"Frost: {dt.m_frost:F1}");
            if (dt.m_lightning > 0.01f) parts.Add($"Lightning: {dt.m_lightning:F1}");
            if (dt.m_poison > 0.01f) parts.Add($"Poison: {dt.m_poison:F1}");
            if (dt.m_spirit > 0.01f) parts.Add($"Spirit: {dt.m_spirit:F1}");
            if (dt.m_chop > 0.01f) parts.Add($"Chop: {dt.m_chop:F1}");
            if (dt.m_pickaxe > 0.01f) parts.Add($"Pickaxe: {dt.m_pickaxe:F1}");
            if (mask.Contains(HitChannel.Push) && push > 0.01f) parts.Add($"Push: {push:F1}");

            if (parts.Count == 0) return "[0.0]";
            return "[" + string.Join(", ", parts) + "]";
        }
    }
}
