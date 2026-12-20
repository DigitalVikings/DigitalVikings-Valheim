using Jotunn.Entities;
using VikingFoes.Registries;
using VikingLib.Combat;

namespace VikingFoes.Commands
{
    public class FoeInfoConsoleCommand : ConsoleCommand
    {
        public override string Name => "vf_info";
        public override string Help => "Inspects a creature's VikingFoes profile. Usage: vf_info <prefabName>";

        public override void Run(string[] args)
        {
            if (args.Length == 0)
            {
                global::Console.instance?.Print("[VikingFoes] Usage: vf_info <prefabName> (e.g. vf_info Boar, vf_info Greydwarf_Elite, vf_info Serpent)");
                return;
            }

            string name = args[0].Trim();
            if (!FoeRegistry.TryGet(name, out var def))
            {
                global::Console.instance?.Print($"[VikingFoes] No creature definition found for '{name}'.");
                return;
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[VikingFoes] Profile: {def.PrefabName}");
            sb.AppendLine($"  - Base Health Override: {(def.OverrideBaseHealth.HasValue ? def.OverrideBaseHealth.Value.ToString("F0") : "Vanilla Default")}");
            sb.AppendLine($"  - Physical Damage Type: {(def.PhysicalDamageOverride.HasValue ? def.PhysicalDamageOverride.Value.ToString() : "Vanilla Default")}");
            sb.AppendLine($"  - Outgoing Damage Multiplier: {(def.DamageMultiplier.HasValue ? $"{def.DamageMultiplier.Value:F2}x" : "Vanilla Default (1.00x)")}");
            float cleave = def.Cleave ?? (VikingLib.Combat.Cleave.CreatureCleaveTable.TryGetCleave(def.PrefabName, out float c) ? c : 0.375f);
            sb.AppendLine($"  - Multi-Target Cleave: {cleave * 100f:F0}% (Continuous scaling)");

            if (def.Resistances.Count > 0)
            {
                sb.AppendLine("  - Continuous Resistances:");
                foreach (var kvp in def.Resistances)
                {
                    string modifier = kvp.Value > 1.0f ? $"Weak ({kvp.Value:F2}x)" : kvp.Value < 1.0f ? $"Resistant ({kvp.Value:F2}x)" : "Normal (1.0x)";
                    sb.AppendLine($"      {kvp.Key}: {modifier}");
                }
            }
            else
            {
                sb.AppendLine("  - Continuous Resistances: None (Vanilla default)");
            }

            if (def.OnHitAfflictions.Count > 0)
            {
                sb.AppendLine("  - Status Afflictions:");
                foreach (var aff in def.OnHitAfflictions)
                {
                    bool isBleed = string.Equals(aff.EffectNameOrId, VikingLib.StatusEffects.CanonicalStatusEffects.BleedId, System.StringComparison.OrdinalIgnoreCase);
                    bool isEnabled = !isBleed || (VikingFoes.Configuration.ModConfig.EnableMonsterBleed != null && VikingFoes.Configuration.ModConfig.EnableMonsterBleed.Value);
                    string status = isEnabled ? "Active" : "Disabled";
                    sb.AppendLine($"      {aff.EffectNameOrId}: {aff.Value:F0} dmg over {aff.Duration:F0}s ({aff.Chance * 100:F0}% chance) [{status}]");
                }
            }

            global::Console.instance?.Print(sb.ToString().TrimEnd());
        }
    }
}
