using System;
using BepInEx.Configuration;

namespace VikingWorlds.Configuration
{
    public static class ModConfig
    {
        private const string SecGeneral = "01 - General";
        private const string SecDebugUi = "02 - Debug UI";

        public static ConfigEntry<bool> Enabled { get; private set; } = null!;
        public static ConfigEntry<bool> MinimapDebugMenu { get; private set; } = null!;

        public static void Init(ConfigFile config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            Enabled = Bind(
                config,
                SecGeneral,
                "Enabled",
                true,
                "Master switch enabling VikingWorlds.",
                order: 100,
                isAdminOnly: true
            );

            MinimapDebugMenu = Bind(
                config,
                SecDebugUi,
                "MinimapDebugMenu",
                true,
                "Show the in-game Minimap Filter Debug Menu on the large map for VikingWorlds worlds (Normal, Elevation, Hydrology, Moisture, Temperature, Biomes Flat + cursor telemetry).",
                order: 100,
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
            bool isAdminOnly = true)
        {
            ValidateSanitizedName(section, nameof(section));
            ValidateSanitizedName(key, nameof(key));

            var tags = new global::ConfigurationManagerAttributes
            {
                Order = order,
                Category = section,
                IsAdminOnly = isAdminOnly
            };
            var configDesc = new ConfigDescription(description, acceptableValues, tags);
            return config.Bind(section, key, defaultValue, configDesc);
        }

        private static void ValidateSanitizedName(string value, string paramName)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '=' || c == '\n' || c == '\t' || c == '\\' || c == '"' || c == '\'' || c == '[' || c == ']')
                {
                    throw new ArgumentException($"Config identifier '{value}' contains forbidden BepInEx character '{c}'.", paramName);
                }
            }
        }
    }
}
