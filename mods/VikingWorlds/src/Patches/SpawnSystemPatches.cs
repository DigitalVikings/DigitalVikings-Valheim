using HarmonyLib;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Honors the per-world <c>SkipCreatures</c> runtime layer toggle on <see cref="SpawnSystem"/>.
    /// </summary>
    [HarmonyPatch]
    public static class SpawnSystemPatches
    {
        [HarmonyPatch(typeof(SpawnSystem), "UpdateSpawning")]
        [HarmonyPrefix]
        private static bool SpawnSystem_UpdateSpawning_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.Config.SkipCreatures)
            {
                return false;
            }
            return true;
        }
    }
}
