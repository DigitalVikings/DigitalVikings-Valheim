using Jotunn.Entities;
using VikingLib.Configuration;

namespace VikingLib.Combat.Telemetry
{
    /// <summary>
    /// In-game console command to inspect the most recent combat hit breakdown.
    /// </summary>
    public class TraceConsoleCommand : ConsoleCommand
    {
        public override string Name => "vl_trace";
        public override string Help => "Prints the hierarchical damage breakdown of the most recent combat hit.";

        public override void Run(string[] args)
        {
            if (DamagePipeline.LastTrace == null)
            {
                global::Console.instance?.Print("[VikingLib] No combat hits have been recorded yet.");
                return;
            }

            global::Console.instance?.Print(DamagePipeline.LastTrace.ToFormattedReport());
        }
    }

    /// <summary>
    /// In-game console command to toggle or configure combat telemetry logging.
    /// Usage: vl_log [off | player | all]
    /// </summary>
    public class LogConsoleCommand : ConsoleCommand
    {
        public override string Name => "vl_log";
        public override string Help => "Configures VikingLib combat logging mode. Usage: vl_log [off | player | all]";

        public override void Run(string[] args)
        {
            if (args.Length > 0)
            {
                string arg = args[0].Trim().ToLowerInvariant();
                switch (arg)
                {
                    case "off":
                        ModConfig.LoggingMode.Value = DamageLoggingMode.Off;
                        break;
                    case "player":
                    case "playeronly":
                        ModConfig.LoggingMode.Value = DamageLoggingMode.PlayerOnly;
                        break;
                    case "all":
                    case "allcombat":
                        ModConfig.LoggingMode.Value = DamageLoggingMode.AllCombat;
                        break;
                    default:
                        global::Console.instance?.Print($"[VikingLib] Unknown mode '{arg}'. Valid options: off, player, all");
                        return;
                }
            }

            global::Console.instance?.Print($"[VikingLib] Current logging mode: {ModConfig.LoggingMode.Value}");
        }
    }

    /// <summary>
    /// In-game console command to view or configure the active armor mitigation model via a session-only
    /// CombatRulesRegistry override (does not mutate downstream mod configs).
    /// Usage: vl_armor [linear | piecewise | k &lt;value&gt; | reset]
    /// </summary>
    public class ArmorConsoleCommand : ConsoleCommand
    {
        internal const string ConsoleOverrideOwnerId = "com.digitalvikings.vikinglib.console";
        internal static readonly Defense.Layers.CombatRulesOverride ConsoleOverride = new();

        public override string Name => "vl_armor";
        public override string Help => "Views or overrides the active armor mitigation model in memory. Usage: vl_armor [linear | piecewise | k <value> | reset]";

        public override void Run(string[] args)
        {
            if (args.Length > 0)
            {
                string arg = args[0].Trim().ToLowerInvariant();
                switch (arg)
                {
                    case "linear":
                    case "linearehp":
                    case "ehp":
                        ConsoleOverride.ArmorModel = ArmorMitigationModel.LinearEHP;
                        Defense.Layers.CombatRulesRegistry.RegisterOverride(ConsoleOverrideOwnerId, ConsoleOverride);
                        global::Console.instance?.Print($"[VikingLib] Armor mitigation override set to: LinearEHP (K = {Defense.Layers.CombatRulesRegistry.ArmorScaleConstant:F1})");
                        return;

                    case "piecewise":
                    case "vanilla":
                    case "vanillapiecewise":
                        ConsoleOverride.ArmorModel = ArmorMitigationModel.VanillaPiecewise;
                        Defense.Layers.CombatRulesRegistry.RegisterOverride(ConsoleOverrideOwnerId, ConsoleOverride);
                        global::Console.instance?.Print("[VikingLib] Armor mitigation override set to: VanillaPiecewise");
                        return;

                    case "k":
                        if (args.Length > 1 && float.TryParse(args[1], out float newK) && newK > 0f)
                        {
                            ConsoleOverride.ArmorScaleConstant = newK;
                            Defense.Layers.CombatRulesRegistry.RegisterOverride(ConsoleOverrideOwnerId, ConsoleOverride);
                            global::Console.instance?.Print($"[VikingLib] LinearEHP ArmorScaleConstant (K) override set to: {newK:F1}");
                        }
                        else
                        {
                            global::Console.instance?.Print($"[VikingLib] Current K constant: {Defense.Layers.CombatRulesRegistry.ArmorScaleConstant:F1}. Usage: vl_armor k <number>");
                        }
                        return;

                    case "reset":
                        ConsoleOverride.ArmorModel = null;
                        ConsoleOverride.ArmorScaleConstant = null;
                        global::Console.instance?.Print("[VikingLib] Cleared armor console override.");
                        return;

                    default:
                        global::Console.instance?.Print($"[VikingLib] Unknown argument '{arg}'. Valid options: linear, piecewise, k <value>, reset");
                        return;
                }
            }

            global::Console.instance?.Print($"[VikingLib] Current Armor Model: {Defense.Layers.CombatRulesRegistry.ArmorModel} (K = {Defense.Layers.CombatRulesRegistry.ArmorScaleConstant:F1})");
        }
    }

    /// <summary>
    /// In-game developer command to switch CombatRulesRegistry between vanilla defaults and the full overhaul
    /// preset in memory without requiring VikingWeapons installed.
    /// Usage: vl_preset [vanilla | overhaul | status]
    /// </summary>
    public class PresetConsoleCommand : ConsoleCommand
    {
        public override string Name => "vl_preset";
        public override string Help => "Switches VikingLib combat rules in memory for testing. Usage: vl_preset [vanilla | overhaul | status]";

        public override void Run(string[] args)
        {
            if (args.Length > 0)
            {
                string arg = args[0].Trim().ToLowerInvariant();
                switch (arg)
                {
                    case "vanilla":
                    case "reset":
                        Defense.Layers.CombatRulesRegistry.UnregisterOverride(ArmorConsoleCommand.ConsoleOverrideOwnerId);
                        global::Console.instance?.Print("[VikingLib] Cleared console combat preset override (falling back to active mod/vanilla defaults).");
                        return;

                    case "overhaul":
                        var preset = new Defense.Layers.CombatRulesOverride
                        {
                            BlockModel = BlockMitigationModel.Linear,
                            ArmorModel = ArmorMitigationModel.LinearEHP,
                            ArmorScaleConstant = 60.0f,
                            ElementalArmorAbsorptionRatio = 0.0f,
                            CleaveMode = CleaveScalingMode.Geometric,
                            TerrainReducesCleaveDamage = true,
                            StaggerOverhaulEnabled = true,
                            EnemyPhysicalInflictsStagger = true,
                            EnableSlashBleed = true,
                            EnablePierceExposed = true,
                            FlinchEnabled = true,
                            ParryStanceEnabled = true,
                            LayeredDurabilityEnabled = true,
                            ArmorWearRatio = 1.0f,
                            WorldObjectToolWearEnabled = true,
                            PoisonMode = PoisonModel.MultiSliceStacking
                        };
                        Defense.Layers.CombatRulesRegistry.RegisterOverride(ArmorConsoleCommand.ConsoleOverrideOwnerId, preset);
                        global::Console.instance?.Print("[VikingLib] Applied in-memory Combat Overhaul preset override.");
                        return;

                    case "status":
                        break;

                    default:
                        global::Console.instance?.Print($"[VikingLib] Unknown preset '{arg}'. Valid options: vanilla, overhaul, status");
                        return;
                }
            }

            var owners = Defense.Layers.CombatRulesRegistry.GetActiveOverrideOwners();
            string ownersText = owners.Count > 0 ? string.Join(", ", owners) : "(none - hardcoded vanilla defaults)";
            global::Console.instance?.Print(
                $"[VikingLib] Active overrides: {ownersText}\n" +
                $"  Block={Defense.Layers.CombatRulesRegistry.BlockModel}, Armor={Defense.Layers.CombatRulesRegistry.ArmorModel}, " +
                $"StaggerOverhaul={Defense.Layers.CombatRulesRegistry.StaggerOverhaulEnabled}, " +
                $"LayeredDurability={Defense.Layers.CombatRulesRegistry.LayeredDurabilityEnabled}, " +
                $"ToolWear={Defense.Layers.CombatRulesRegistry.WorldObjectToolWearEnabled}, " +
                $"Poison={Defense.Layers.CombatRulesRegistry.PoisonMode}");
        }
    }

    /// <summary>
    /// In-game console command to export all weapon attack configurations to VanillaWeaponAttacks.json.
    /// </summary>
    public class DumpAttacksConsoleCommand : ConsoleCommand
    {
        public override string Name => "vl_dump_attacks";
        public override string Help => "Dumps all weapon attack profiles from ObjectDB to VanillaWeaponAttacks.json.";

        public override void Run(string[] args)
        {
            string result = VikingLib.Combat.Attacks.WeaponAttackExtractor.ExportAllWeapons();
            global::Console.instance?.Print($"[VikingLib] {result}");
        }
    }

    /// <summary>
    /// In-game console command to apply or clear synthetic test buffs across combat taxonomy tags.
    /// Usage: vl_buff [on | off | clear]
    /// </summary>
    public class BuffTestConsoleCommand : ConsoleCommand
    {
        public const string BuffOwner = "VikingLibTestBuff";

        public override string Name => "vl_buff";
        public override string Help => "Applies or clears test buffs across offensive, defensive, and efficiency tags. Usage: vl_buff [on | off | clear]";

        public override void Run(string[] args)
        {
            var player = Player.m_localPlayer;
            if (player == null)
            {
                global::Console.instance?.Print("[VikingLib] No local player active in world.");
                return;
            }

            string sub = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;

            if (sub == "laststand")
            {
                ToggleLastStand();
                return;
            }

            if (sub == "off" || sub == "clear")
            {
                int removed = VikingLib.Stats.CharacterStatManager.RemoveModifiersByOwner(player, BuffOwner);
                global::Console.instance?.Print($"[VikingLib] Cleared {removed} test buffs from local player.");
                return;
            }

            // If no args and already has test buffs, toggle them off
            int existing = VikingLib.Stats.CharacterStatManager.RemoveModifiersByOwner(player, BuffOwner);
            if (existing > 0 && sub != "on")
            {
                global::Console.instance?.Print($"[VikingLib] Toggled test buffs OFF (cleared {existing} modifiers).");
                return;
            }

            // Apply test modifiers
            // 1. Delivery & Stance
            VikingLib.Stats.CharacterStats.DamageMelee.AddIncreased(player, 0.25f, "Test Delivery (Melee +25%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageOneHanded.AddIncreased(player, 0.15f, "Test Stance (1H +15%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageMagic.AddIncreased(player, 0.20f, "Test Stance (Magic +20%)", owner: BuffOwner);

            // 2. Attack Styles & Techniques
            VikingLib.Stats.CharacterStats.DamageSecondaryAttack.AddIncreased(player, 0.30f, "Test Style (Secondary +30%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageComboFinisher.AddIncreased(player, 0.25f, "Test Style (Finisher +25%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.StaggerDamage.AddIncreased(player, 0.50f, "Test Style (Stagger Power +50%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.BowDrawSpeed.AddIncreased(player, 0.20f, "Test Style (Bow Draw Speed +20%)", owner: BuffOwner);

            // 3. Situational & Target Contexts
            VikingLib.Stats.CharacterStats.DamageAgainstBosses.AddIncreased(player, 0.35f, "Test Hunter (Boss +35%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageAgainstStaggered.AddIncreased(player, 0.25f, "Test Executioner (Staggered +25%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageExecute.AddIncreased(player, 0.40f, "Test Cull (Execute +40%)", owner: BuffOwner);

            // 4. Weapon Families
            VikingLib.Stats.CharacterStats.DamageSwords.AddIncreased(player, 0.20f, "Test Mastery (Swords +20%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageBows.AddIncreased(player, 0.15f, "Test Mastery (Bows +15%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageUnarmed.AddIncreased(player, 0.25f, "Test Mastery (Unarmed +25%)", owner: BuffOwner);

            // 5. Damage Types & Archetypes
            VikingLib.Stats.CharacterStats.DamageFire.AddIncreased(player, 0.20f, "Test Elemental (Fire +20%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.DamageSlashing.AddIncreased(player, 0.15f, "Test Physical (Slashing +15%)", owner: BuffOwner);

            // 6. Action Resource Efficiencies
            VikingLib.Stats.CharacterStats.MeleeStaminaEfficiency.AddIncreased(player, 0.20f, "Test Endurance (Melee Eff +20%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.SecondaryAttackStaminaEfficiency.AddIncreased(player, 0.25f, "Test Technique (Secondary Eff +25%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.CrossbowReloadStaminaEfficiency.AddIncreased(player, 0.30f, "Test Reload (Crossbow Reload Eff +30%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.AttackEitrEfficiency.AddIncreased(player, 0.20f, "Test Mystic (Attack Eitr Eff +20%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.SprintEfficiency.AddIncreased(player, 0.25f, "Test Athletics (Sprint Eff +25%)", owner: BuffOwner);

            // 7. Defensive Resistances & Armor Efficiency
            VikingLib.Stats.CharacterStats.ResistanceFire.AddMultiplier(player, 0.80f, "Test Ward (Fire Taken x0.80)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.ResistancePhysical.AddMultiplier(player, 0.85f, "Test Ironclad (Physical Taken x0.85)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.ResistancePoison.AddMultiplier(player, 0.50f, "Test Antidote (Poison Taken x0.50)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.ArmorEfficiency.AddIncreased(player, 0.20f, "Test Plating (Armor Eff +20%)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.SlashArmorEfficiency.AddIncreased(player, 0.15f, "Test Mail (Slash Armor Eff +15%)", owner: BuffOwner);

            // 8. On-Hit Resource Procs
            VikingLib.Stats.CharacterStats.HealthOnKill.AddFlat(player, 5f, "Test Feast (Health On Kill +5)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.StaminaOnKill.AddFlat(player, 10f, "Test Momentum (Stamina On Kill +10)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.EitrOnKill.AddFlat(player, 5f, "Test Siphon (Eitr On Kill +5)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.StaminaOnCauseStagger.AddFlat(player, 8f, "Test Breaker (Stamina On Cause Stagger +8)", owner: BuffOwner);
            VikingLib.Stats.CharacterStats.HealthOnDamageTaken.AddFlat(player, 4f, "Test Retribution (Health On Damage Taken +4)", owner: BuffOwner);

            global::Console.instance?.Print("[VikingLib] Applied test buffs across combat taxonomy tags! Open Hugin's Compendium or hover weapons to inspect.");
        }

        private static bool _lastStandActive;

        private static void TestLastStandHandler(DamageContext ctx)
        {
            if (ctx.Target == Player.m_localPlayer)
            {
                ctx.DefyDeath("Test Last Stand");
            }
        }

        private static void ToggleLastStand()
        {
            _lastStandActive = !_lastStandActive;
            if (_lastStandActive) DamagePipeline.OnLethalHit += TestLastStandHandler;
            else DamagePipeline.OnLethalHit -= TestLastStandHandler;
            global::Console.instance?.Print($"[VikingLib] Test Last Stand is now {(_lastStandActive ? "ON (lethal hits leave you at 1 HP)" : "OFF")}.");
        }
    }

    /// <summary>
    /// In-game console command to inspect or adjust the Vigor long-term stamina system.
    /// Usage: vl_vigor [status | set &lt;0-100&gt; | drain &lt;staminaPts&gt; | reset]
    /// </summary>
    public class VigorConsoleCommand : ConsoleCommand
    {
        public override string Name => "vl_vigor";
        public override string Help => "Inspects or modifies Vigor. Usage: vl_vigor [status | set <0-100> | drain <staminaPts> | reset]";

        public override void Run(string[] args)
        {
            var player = Player.m_localPlayer;
            if (player == null)
            {
                global::Console.instance?.Print("[VikingLib] No local player found.");
                return;
            }

            if (args.Length > 0)
            {
                string cmd = args[0].Trim().ToLowerInvariant();
                switch (cmd)
                {
                    case "reset":
                        VikingLib.Vigor.VigorManager.SetVigor(player, 1.0f);
                        global::Console.instance?.Print("[VikingLib] Vigor restored to 100%.");
                        return;

                    case "set":
                        if (args.Length > 1 && float.TryParse(args[1], out float pct))
                        {
                            VikingLib.Vigor.VigorManager.SetVigor(player, pct / 100f);
                            global::Console.instance?.Print($"[VikingLib] Vigor set to {VikingLib.Vigor.VigorManager.GetVigor(player) * 100f:F1}%.");
                        }
                        else
                        {
                            global::Console.instance?.Print("[VikingLib] Usage: vl_vigor set <0-100>");
                        }
                        return;

                    case "drain":
                        if (args.Length > 1 && float.TryParse(args[1], out float stamPts) && stamPts >= 0f)
                        {
                            float cap = UnityEngine.Mathf.Max(1f, VikingLib.Vigor.VigorManager.GetVigorCapacity(player));
                            VikingLib.Vigor.VigorManager.ModifyVigor(player, -(stamPts / cap));
                            global::Console.instance?.Print($"[VikingLib] Simulated draining {stamPts:F0} stamina (cap {cap:F0}). Vigor is now {VikingLib.Vigor.VigorManager.GetVigor(player) * 100f:F1}%.");
                        }
                        else
                        {
                            global::Console.instance?.Print("[VikingLib] Usage: vl_vigor drain <staminaPts>");
                        }
                        return;

                    case "status":
                        break;

                    default:
                        global::Console.instance?.Print($"[VikingLib] Unknown argument '{cmd}'. Usage: vl_vigor [status | set <0-100> | drain <staminaPts> | reset]");
                        return;
                }
            }

            bool active = VikingLib.Vigor.VigorManager.IsActive;
            float vigor = VikingLib.Vigor.VigorManager.GetVigor(player);
            float vigorCap = VikingLib.Vigor.VigorManager.GetVigorCapacity(player);
            float regenMult = VikingLib.Vigor.VigorManager.GetRegenMultiplier(player);
            float capMult = VikingLib.Vigor.VigorManager.GetMaxStaminaMultiplier(player);
            float effMax = player.GetMaxStamina();
            float baseMax = capMult > 0.05f ? effMax / capMult : effMax;
            bool resting = VikingLib.Vigor.VigorManager.IsLyingInBed(player);
            bool sleeping = VikingLib.Vigor.VigorManager.IsTryingToSleep(player);

            global::Console.instance?.Print(
                $"[VikingLib] Vigor: {(active ? "ENABLED" : "DISABLED")} | " +
                $"Current: {vigor * 100f:F1}% | Capacity (B): {vigorCap:F0} pts | " +
                $"Regen Mult: x{regenMult:F2} | Cap Mult: x{capMult:F2} | " +
                $"MaxStamina: {effMax:F1} / {baseMax:F1} | " +
                $"Bed: {(resting ? (sleeping ? "Waiting to sleep" : "Resting") : "No")}");
        }
    }
}
