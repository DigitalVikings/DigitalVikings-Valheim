using HarmonyLib;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Honors the per-world <c>SkipClutter</c> runtime layer toggle on <see cref="ClutterSystem"/>.
    /// </summary>
    [HarmonyPatch]
    public static class ClutterSystemPatches
    {
        [HarmonyPatch(typeof(ClutterSystem), "LateUpdate")]
        [HarmonyPrefix]
        private static bool ClutterSystem_LateUpdate_Prefix(ClutterSystem __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.Config.SkipClutter)
            {
                __instance.ClearAll();
                return false;
            }
            return true;
        }
    }
}
