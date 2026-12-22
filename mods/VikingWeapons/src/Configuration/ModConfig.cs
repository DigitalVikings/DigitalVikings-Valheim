using System.Collections.Generic;
using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingWeapons.Configuration
{
    public static partial class ModConfig
    {
        public const string SectionGeneral = "01 - General";

        public static ConfigEntry<bool> ModEnabled = null!;
        public static ConfigEntry<bool> EnableCombatFeedbackCues = null!;

        private static readonly HashSet<ConfigDefinition> s_boundDefinitions = new();
        private static Dictionary<ConfigDefinition, string>? s_orphanedEntries;
        private static bool s_migratedAny;

        public static void Init(ConfigFile config)
        {
            s_boundDefinitions.Clear();
            s_orphanedEntries = ConfigHelper.GetOrphanedEntries(config);
            s_migratedAny = false;

            InitGeneral(config);
            InitCombatMechanics(config);
            InitBlockingGuard(config);
            InitArmorDurability(config);
            InitSwords(config);
            InitAxes(config);
            InitBattleaxes(config);
            InitClubs(config);
            InitSledges(config);
            InitPolearms(config);
            InitSpears(config);
            InitKnives(config);
            InitFists(config);

            ConfigHelper.SaveIfMigrated(config, s_migratedAny);
            PurgeHistoricalKeys(config);
            s_orphanedEntries = null;

            config.SettingChanged += (_, _) =>
            {
                Families.WeaponFamilyOverhauls.RegisterAll();
                Combat.CombatOverhaulPreset.Apply();
            };
        }

        private static void InitGeneral(ConfigFile config)
        {
            ModEnabled = Bind(
                config,
                SectionGeneral,
                "ModEnabled",
                true,
                "Master toggle for VikingWeapons.",
                order: 100,
                legacySections: new[] { "0. General" }
            );
            EnableCombatFeedbackCues = Bind(
                config,
                SectionGeneral,
                "EnableCombatFeedbackCues",
                true,
                "Enables subtle audio and visual cues for Mace Stagger Executioner.",
                order: 90,
                isAdminOnly: false
            );
        }

        private static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = true,
            bool isAdvanced = false,
            params string[] legacySections)
        {
            var entry = ConfigHelper.Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                s_orphanedEntries,
                ref s_migratedAny,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly,
                isAdvanced: isAdvanced,
                legacySections: legacySections
            );
            s_boundDefinitions.Add(entry.Definition);
            return entry;
        }

        private static void PurgeHistoricalKeys(ConfigFile config)
        {
            var obsoleteDefs = new List<ConfigDefinition>();
            foreach (var def in config.Keys)
            {
                if (!s_boundDefinitions.Contains(def))
                {
                    obsoleteDefs.Add(def);
                }
            }

            foreach (var def in obsoleteDefs)
            {
                config.Remove(def);
            }

            var orphaned = ConfigHelper.GetOrphanedEntries(config);
            int orphanedCount = 0;
            if (orphaned != null)
            {
                var orphanedToRemove = new List<ConfigDefinition>();
                foreach (var kvp in orphaned)
                {
                    if (kvp.Key.Section.StartsWith("0. ") ||
                        kvp.Key.Section.StartsWith("1. ") ||
                        kvp.Key.Section.StartsWith("2. ") ||
                        kvp.Key.Section.StartsWith("3. ") ||
                        kvp.Key.Section.StartsWith("4. ") ||
                        kvp.Key.Section.StartsWith("5. ") ||
                        kvp.Key.Section.StartsWith("6. ") ||
                        kvp.Key.Section.StartsWith("7. ") ||
                        kvp.Key.Section.StartsWith("8. ") ||
                        kvp.Key.Section.StartsWith("9. ") ||
                        kvp.Key.Section == "12 - Combat Overhaul" ||
                        kvp.Key.Section == "11 - Shields")
                    {
                        orphanedToRemove.Add(kvp.Key);
                    }
                }
                foreach (var def in orphanedToRemove)
                {
                    orphaned.Remove(def);
                    orphanedCount++;
                }
            }

            if (obsoleteDefs.Count > 0 || orphanedCount > 0)
            {
                config.Save();
                VikingWeaponsPlugin.Log.LogInfo($"[ModConfig] Cleaned {obsoleteDefs.Count} obsolete config entries and {orphanedCount} orphaned keys from previous schema.");
            }
        }
    }
}
