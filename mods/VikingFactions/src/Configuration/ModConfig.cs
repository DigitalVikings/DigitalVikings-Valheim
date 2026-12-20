using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;

namespace VikingFactions.Configuration
{
    public static class ModConfig
    {
        // 01 - General
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;

        // 02 - Wayfarers & Mead Hall
        public static ConfigEntry<bool> EnableWayfarers { get; private set; } = null!;
        public static ConfigEntry<int> MinHospitalityComfort { get; private set; } = null!;
        public static ConfigEntry<int> ComfortPerWayfarerCap { get; private set; } = null!;
        public static ConfigEntry<float> WayfarerSpawnIntervalSeconds { get; private set; } = null!;
        public static ConfigEntry<float> WayfarerMealIntervalSeconds { get; private set; } = null!;

        // 03 - Marauders & Retaliation Camps
        public static ConfigEntry<bool> EnableMarauderHeists { get; private set; } = null!;
        public static ConfigEntry<bool> InterceptVanillaRaids { get; private set; } = null!;
        public static ConfigEntry<int> MaxStacksPerRaider { get; private set; } = null!;
        public static ConfigEntry<float> RaiderSiphonSecondsPerStack { get; private set; } = null!;
        public static ConfigEntry<float> RaiderCarrySpeedMultiplier { get; private set; } = null!;
        public static ConfigEntry<bool> RaidersRespectWards { get; private set; } = null!;
        public static ConfigEntry<float> CampSpawnMinDistance { get; private set; } = null!;
        public static ConfigEntry<float> CampSpawnMaxDistance { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = GetOrphanedEntries(config);
            bool migratedAny = false;

            // 01 - General
            ModEnabled = Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of VikingFactions.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: "1 - General"
            );

            // 02 - Wayfarers & Mead Hall
            EnableWayfarers = Bind(
                config,
                "02 - Wayfarers & Mead Hall",
                "EnableWayfarers",
                true,
                "Enable friendly Wayfarer travelers to visit qualifying Mead Halls and settlements.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: true,
                legacySections: "2 - Wayfarers & Mead Hall"
            );

            MinHospitalityComfort = Bind(
                config,
                "02 - Wayfarers & Mead Hall",
                "MinHospitalityComfort",
                4,
                "Minimum comfort level near a lit hearth with roof cover required to attract Wayfarers.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                acceptableValues: new AcceptableValueRange<int>(1, 20),
                isAdminOnly: true,
                legacySections: "2 - Wayfarers & Mead Hall"
            );

            ComfortPerWayfarerCap = Bind(
                config,
                "02 - Wayfarers & Mead Hall",
                "ComfortPerWayfarerCap",
                3,
                "Comfort points required per simultaneous Wayfarer guest (e.g. Comfort 12 allows up to 4 Wayfarers).",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                acceptableValues: new AcceptableValueRange<int>(1, 10),
                isAdminOnly: true,
                legacySections: "2 - Wayfarers & Mead Hall"
            );

            WayfarerSpawnIntervalSeconds = Bind(
                config,
                "02 - Wayfarers & Mead Hall",
                "WayfarerSpawnIntervalSeconds",
                300f,
                "Minimum interval in seconds between new Wayfarer arrivals at a qualifying Mead Hall.",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                acceptableValues: new AcceptableValueRange<float>(30f, 3600f),
                isAdminOnly: true,
                legacySections: "2 - Wayfarers & Mead Hall"
            );

            WayfarerMealIntervalSeconds = Bind(
                config,
                "02 - Wayfarers & Mead Hall",
                "WayfarerMealIntervalSeconds",
                1200f,
                "Interval in seconds between Wayfarer meals consumed from nearby communal chests.",
                orphanedEntries,
                ref migratedAny,
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(120f, 7200f),
                isAdminOnly: true,
                legacySections: "2 - Wayfarers & Mead Hall"
            );

            // 03 - Marauders & Retaliation Camps
            EnableMarauderHeists = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "EnableMarauderHeists",
                true,
                "Enable Marauder warbands, heist chest siphoning, and procedural retaliation camps.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            InterceptVanillaRaids = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "InterceptVanillaRaids",
                true,
                "Convert eligible vanilla base raid events into physicalized VikingFactions camps and marching warbands.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            MaxStacksPerRaider = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "MaxStacksPerRaider",
                3,
                "Maximum number of item stacks a single raider can siphon before retreating to camp.",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                acceptableValues: new AcceptableValueRange<int>(1, 10),
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            RaiderSiphonSecondsPerStack = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "RaiderSiphonSecondsPerStack",
                4.5f,
                "Seconds a raider must channel at an unlocked chest to siphon one stack of items.",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                acceptableValues: new AcceptableValueRange<float>(1f, 20f),
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            RaiderCarrySpeedMultiplier = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "RaiderCarrySpeedMultiplier",
                0.85f,
                "Movement speed multiplier applied to raiders carrying stolen loot.",
                orphanedEntries,
                ref migratedAny,
                order: 50,
                acceptableValues: new AcceptableValueRange<float>(0.3f, 1.0f),
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            RaidersRespectWards = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "RaidersRespectWards",
                true,
                "If true, raiders will not siphon chests that lie inside an active player ward area.",
                orphanedEntries,
                ref migratedAny,
                order: 45,
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            CampSpawnMinDistance = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "CampSpawnMinDistance",
                250f,
                "Minimum distance in meters from the target settlement to spawn a procedural raider camp.",
                orphanedEntries,
                ref migratedAny,
                order: 40,
                acceptableValues: new AcceptableValueRange<float>(120f, 400f),
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            CampSpawnMaxDistance = Bind(
                config,
                "03 - Marauders & Retaliation Camps",
                "CampSpawnMaxDistance",
                450f,
                "Maximum distance in meters from the target settlement to spawn a procedural raider camp.",
                orphanedEntries,
                ref migratedAny,
                order: 30,
                acceptableValues: new AcceptableValueRange<float>(200f, 800f),
                isAdminOnly: true,
                legacySections: "3 - Marauders & Retaliation Camps"
            );

            if (migratedAny)
            {
                config.Save();
            }
        }

        private static Dictionary<ConfigDefinition, string>? GetOrphanedEntries(ConfigFile config)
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

        private static ConfigEntry<T> Bind<T>(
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
        {
            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            var entry = config.Bind(section, key, defaultValue, configDesc);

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
                            VikingFactionsPlugin.Log?.LogWarning(
                                $"[VikingFactions] Failed to migrate config '{legacySection}.{key}' -> '{section}.{key}': {ex.Message}");
                        }
                        break;
                    }
                }
            }

            return entry;
        }
    }
}
