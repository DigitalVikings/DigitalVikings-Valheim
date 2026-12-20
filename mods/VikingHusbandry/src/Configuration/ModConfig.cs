using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;

namespace VikingHusbandry.Configuration
{
    public static class ModConfig
    {
        public static ConfigEntry<bool> ModEnabled { get; private set; } = null!;

        // 02 - Companion Stances
        public static ConfigEntry<bool> EnableStances { get; private set; } = null!;
        public static ConfigEntry<bool> AllowBoarCommands { get; private set; } = null!;
        public static ConfigEntry<float> GuardLeashRadius { get; private set; } = null!;

        // 03 - Rodeo Subdual
        public static ConfigEntry<bool> EnableRodeoSubdual { get; private set; } = null!;
        public static ConfigEntry<float> RodeoStaminaDrain { get; private set; } = null!;
        public static ConfigEntry<float> RodeoDuration { get; private set; } = null!;
        public static ConfigEntry<float> BuckDamage { get; private set; } = null!;
        public static ConfigEntry<float> DownedDuration { get; private set; } = null!;

        // 04 - Troughs & Paddocks
        public static ConfigEntry<bool> EnableTroughs { get; private set; } = null!;
        public static ConfigEntry<float> ScentRadius { get; private set; } = null!;
        public static ConfigEntry<bool> AntiChuteHorizontalOnly { get; private set; } = null!;
        public static ConfigEntry<float> PaddockRadius { get; private set; } = null!;

        // 05 - Livestock Fattening
        public static ConfigEntry<bool> EnableFattening { get; private set; } = null!;
        public static ConfigEntry<float> MaxFattenBonus { get; private set; } = null!;
        public static ConfigEntry<float> FatteningHalfLife { get; private set; } = null!;

        // 06 - Genetics & Breeding
        public static ConfigEntry<bool> EnablePartnerStarInheritance { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            var orphanedEntries = GetOrphanedEntries(config);
            bool migratedAny = false;

            ModEnabled = Bind(
                config,
                "01 - General",
                "Enabled",
                true,
                "Master switch to enable or disable all features of VikingHusbandry.",
                orphanedEntries,
                ref migratedAny,
                order: 100,
                isAdminOnly: true,
                legacySections: "1 - General"
            );

            EnableStances = Bind(
                config,
                "02 - Companion Stances",
                "EnableStances",
                true,
                "Enable cycling through 4 companion stances (Follow Aggressive, Follow Passive, Stay Guard, Stay Passive) on interaction.",
                orphanedEntries,
                ref migratedAny,
                order: 90,
                isAdminOnly: true,
                legacySections: "2 - Companion Stances"
            );

            AllowBoarCommands = Bind(
                config,
                "02 - Companion Stances",
                "AllowBoarCommands",
                true,
                "Allow boars to be commanded like wolves and asksvin instead of only petted.",
                orphanedEntries,
                ref migratedAny,
                order: 85,
                isAdminOnly: true,
                legacySections: "2 - Companion Stances"
            );

            GuardLeashRadius = Bind(
                config,
                "02 - Companion Stances",
                "GuardLeashRadius",
                18.0f,
                "Maximum distance (in meters) a guarding creature can pursue enemies before leashing back to its guard post.",
                orphanedEntries,
                ref migratedAny,
                order: 80,
                isAdminOnly: true,
                legacySections: "2 - Companion Stances"
            );

            EnableRodeoSubdual = Bind(
                config,
                "03 - Rodeo Subdual",
                "EnableRodeoSubdual",
                true,
                "Enable active rodeo subdual on staggered or unaware wild creatures.",
                orphanedEntries,
                ref migratedAny,
                order: 70,
                isAdminOnly: true,
                legacySections: "3 - Rodeo Subdual"
            );

            RodeoStaminaDrain = Bind(
                config,
                "03 - Rodeo Subdual",
                "RodeoStaminaDrain",
                10.0f,
                "Player stamina drained per second while holding onto a thrashing beast.",
                orphanedEntries,
                ref migratedAny,
                order: 65,
                isAdminOnly: true,
                legacySections: "3 - Rodeo Subdual"
            );

            RodeoDuration = Bind(
                config,
                "03 - Rodeo Subdual",
                "RodeoDuration",
                10.0f,
                "Total seconds of mounted struggle required to reach 100% subdual progress and down the beast.",
                orphanedEntries,
                ref migratedAny,
                order: 60,
                isAdminOnly: true,
                legacySections: "3 - Rodeo Subdual"
            );

            BuckDamage = Bind(
                config,
                "03 - Rodeo Subdual",
                "BuckDamage",
                5.0f,
                "Blunt damage taken by the player when bucked off due to stamina exhaustion or releasing grip.",
                orphanedEntries,
                ref migratedAny,
                order: 55,
                isAdminOnly: true,
                legacySections: "3 - Rodeo Subdual"
            );

            DownedDuration = Bind(
                config,
                "03 - Rodeo Subdual",
                "DownedDuration",
                20.0f,
                "Duration in seconds that the creature remains collapsed in the Downed state awaiting food.",
                orphanedEntries,
                ref migratedAny,
                order: 50,
                isAdminOnly: true,
                legacySections: "3 - Rodeo Subdual"
            );

            EnableTroughs = Bind(
                config,
                "04 - Troughs & Paddocks",
                "EnableTroughs",
                true,
                "Allow wooden chests to be toggled into Feeding Troughs via Alt + E.",
                orphanedEntries,
                ref migratedAny,
                order: 40,
                isAdminOnly: true,
                legacySections: "4 - Troughs & Paddocks"
            );

            ScentRadius = Bind(
                config,
                "04 - Troughs & Paddocks",
                "ScentRadius",
                20.0f,
                "Radius (in meters) within which hungry livestock can detect food inside troughs or on the ground through fences.",
                orphanedEntries,
                ref migratedAny,
                order: 35,
                isAdminOnly: true,
                legacySections: "4 - Troughs & Paddocks"
            );

            AntiChuteHorizontalOnly = Bind(
                config,
                "04 - Troughs & Paddocks",
                "AntiChuteHorizontalOnly",
                true,
                "Enforce procreation density checks using a 2D horizontal cylinder, preventing vertical breeding chute exploits.",
                orphanedEntries,
                ref migratedAny,
                order: 30,
                isAdminOnly: true,
                legacySections: "4 - Troughs & Paddocks"
            );

            PaddockRadius = Bind(
                config,
                "04 - Troughs & Paddocks",
                "PaddockRadius",
                20.0f,
                "Horizontal radius (in meters) checked around troughs or breeding pairs for population capping.",
                orphanedEntries,
                ref migratedAny,
                order: 25,
                isAdminOnly: true,
                legacySections: "4 - Troughs & Paddocks"
            );

            EnableFattening = Bind(
                config,
                "05 - Livestock Fattening",
                "EnableFattening",
                true,
                "Tamed animals gain fattening bonus when eating from feeding troughs, increasing item drop yield and drop chances upon slaughter.",
                orphanedEntries,
                ref migratedAny,
                order: 20,
                isAdminOnly: true,
                legacySections: "5 - Livestock Fattening"
            );

            MaxFattenBonus = Bind(
                config,
                "05 - Livestock Fattening",
                "MaxFattenBonus",
                1.0f,
                "Maximum bonus loot multiplier from fattening (1.0 = +100% max extra drops / 2x yield with diminishing returns).",
                orphanedEntries,
                ref migratedAny,
                order: 15,
                isAdminOnly: true,
                legacySections: "5 - Livestock Fattening"
            );

            FatteningHalfLife = Bind(
                config,
                "05 - Livestock Fattening",
                "FatteningHalfLife",
                8.0f,
                "Amount of trough food consumed required to reach ~63% of the maximum fattening bonus.",
                orphanedEntries,
                ref migratedAny,
                order: 10,
                isAdminOnly: true,
                legacySections: "5 - Livestock Fattening"
            );

            EnablePartnerStarInheritance = Bind(
                config,
                "06 - Genetics & Breeding",
                "EnablePartnerStarInheritance",
                true,
                "When breeding, offspring have a 50% chance to inherit the star level of the nearby partner creature instead of exclusively inheriting from the mother.",
                orphanedEntries,
                ref migratedAny,
                order: 5,
                isAdminOnly: true,
                legacySections: "6 - Genetics & Breeding"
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
                            VikingHusbandryPlugin.Log?.LogWarning(
                                $"[VikingHusbandry] Failed to migrate config '{legacySection}.{key}' -> '{section}.{key}': {ex.Message}");
                        }
                        break;
                    }
                }
            }

            return entry;
        }
    }
}
