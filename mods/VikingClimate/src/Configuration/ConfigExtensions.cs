using BepInEx.Configuration;
using VikingLib.Configuration;

namespace VikingClimate.Configuration
{
    internal static class ConfigExtensions
    {
        public static ConfigEntry<T> BindSynced<T>(
            this ConfigFile config,
            string section,
            string key,
            T defaultValue,
            string description,
            int order = 0,
            AcceptableValueBase? acceptableValues = null,
            bool isAdminOnly = true)
        {
            return ConfigHelper.Bind(
                config,
                section,
                key,
                defaultValue,
                description,
                order: order,
                acceptableValues: acceptableValues,
                isAdminOnly: isAdminOnly);
        }
    }
}
