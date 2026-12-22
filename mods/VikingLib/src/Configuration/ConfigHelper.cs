using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;

namespace VikingLib.Configuration
{
    /// <summary>
    /// Shared configuration binding and lossless section-migration helpers backed by Jotunn's
    /// <see cref="global::ConfigurationManagerAttributes"/>.
    /// </summary>
    public static class ConfigHelper
    {
        /// <summary>
        /// Retrieves the internal orphaned entries dictionary from a BepInEx <see cref="ConfigFile"/>
        /// so settings renamed or moved from legacy sections can be migrated losslessly.
        /// </summary>
        public static Dictionary<ConfigDefinition, string>? GetOrphanedEntries(ConfigFile config)
        {
            if (config == null) return null;

            try
            {
                var getter = AccessTools.PropertyGetter(typeof(ConfigFile), "OrphanedEntries");
                return getter?.Invoke(config, null) as Dictionary<ConfigDefinition, string>;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Binds a configuration entry with Jotunn <see cref="global::ConfigurationManagerAttributes"/> metadata.
        /// </summary>
        public static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false,
            bool isAdvanced = false)
        {
            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly,
                IsAdvanced = isAdvanced
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            return config.Bind(section, key, defaultValue, configDesc);
        }

        /// <summary>
        /// Binds a configuration entry with Jotunn <see cref="global::ConfigurationManagerAttributes"/> metadata
        /// and migrates any matching orphaned value from <paramref name="legacySections"/>.
        /// </summary>
        public static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = false,
            params string[] legacySections)
            => Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                orphanedEntries,
                ref migratedAny,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly,
                isAdvanced: false,
                legacySections: legacySections);

        /// <summary>
        /// Binds a configuration entry with Jotunn <see cref="global::ConfigurationManagerAttributes"/> metadata
        /// (including <see cref="global::ConfigurationManagerAttributes.IsAdvanced"/>)
        /// and migrates any matching orphaned value from <paramref name="legacySections"/>.
        /// </summary>
        public static ConfigEntry<T> Bind<T>(
            ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            int order,
            AcceptableValueBase? acceptableValues,
            bool isAdminOnly,
            bool isAdvanced,
            params string[] legacySections)
        {
            var entry = Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly,
                isAdvanced: isAdvanced);

            if (orphanedEntries != null && legacySections != null && legacySections.Length > 0)
            {
                foreach (var legacySection in legacySections)
                {
                    if (string.IsNullOrEmpty(legacySection)) continue;

                    var legacyDef = new ConfigDefinition(legacySection, key);
                    if (orphanedEntries.TryGetValue(legacyDef, out string rawValue))
                    {
                        try
                        {
                            T migratedValue = TomlTypeConverter.ConvertToValue<T>(rawValue);
                            entry.Value = migratedValue;
                            orphanedEntries.Remove(legacyDef);
                            migratedAny = true;
                        }
                        catch (Exception ex)
                        {
                            VikingLibPlugin.Log?.LogWarning(
                                $"[ConfigHelper] Failed to migrate config '{legacySection}.{key}' -> '{section}.{key}': {ex.Message}");
                        }
                        break;
                    }
                }
            }

            return entry;
        }

        /// <summary>
        /// Purges any remaining orphaned entries belonging to deprecated sections after migration.
        /// </summary>
        public static void PurgeOrphanedSections(
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            params string[] sections)
        {
            if (orphanedEntries == null || sections == null || sections.Length == 0 || orphanedEntries.Count == 0)
            {
                return;
            }

            var targetSet = new HashSet<string>(sections, StringComparer.OrdinalIgnoreCase);
            var toRemove = new List<ConfigDefinition>();
            foreach (var def in orphanedEntries.Keys)
            {
                if (targetSet.Contains(def.Section))
                {
                    toRemove.Add(def);
                }
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                orphanedEntries.Remove(toRemove[i]);
                migratedAny = true;
            }
        }

        /// <summary>
        /// Purges specific deprecated keys from retained or legacy sections after migration.
        /// </summary>
        public static void PurgeOrphanedKeys(
            Dictionary<ConfigDefinition, string>? orphanedEntries,
            ref bool migratedAny,
            params (string Section, string Key)[] keys)
        {
            if (orphanedEntries == null || keys == null || keys.Length == 0 || orphanedEntries.Count == 0)
            {
                return;
            }

            for (int i = 0; i < keys.Length; i++)
            {
                var def = new ConfigDefinition(keys[i].Section, keys[i].Key);
                if (orphanedEntries.Remove(def))
                {
                    migratedAny = true;
                }
            }
        }

        /// <summary>
        /// Saves the configuration file if one or more legacy entries were migrated.
        /// </summary>
        public static void SaveIfMigrated(ConfigFile config, bool migratedAny)
        {
            if (migratedAny && config != null)
            {
                config.Save();
            }
        }
    }
}
