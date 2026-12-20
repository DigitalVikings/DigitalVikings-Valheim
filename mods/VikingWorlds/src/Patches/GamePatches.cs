using HarmonyLib;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Provides a safe (0, 0) world spawn fallback when <c>SkipPOIs</c> is enabled
    /// and <c>StartTemple</c> was not generated.
    /// </summary>
    [HarmonyPatch]
    public static class GamePatches
    {
        private static readonly AccessTools.FieldRef<Game, PlayerProfile> s_playerProfile =
            AccessTools.FieldRefAccess<Game, PlayerProfile>("m_playerProfile");

        [HarmonyPatch(
            typeof(Game),
            "FindSpawnPoint",
            new[] { typeof(Vector3), typeof(bool), typeof(float) },
            new[] { ArgumentType.Out, ArgumentType.Out, ArgumentType.Normal })]
        [HarmonyPostfix]
        private static void Game_FindSpawnPoint_Postfix(
            Game __instance,
            ref Vector3 point,
            bool usedLogoutPoint,
            ref bool __result)
        {
            if (__result || usedLogoutPoint || !ModConfig.Enabled.Value || __instance == null) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null || !map.Config.SkipPOIs) return;

            PlayerProfile profile = s_playerProfile(__instance);
            if (profile != null && (profile.HaveLogoutPoint() || profile.HaveCustomSpawnPoint()))
            {
                return;
            }

            if (ZNetScene.instance != null && ZNetScene.instance.IsAreaReady(Vector3.zero) && WorldGenerator.instance != null)
            {
                float h = WorldGenerator.instance.GetHeight(0f, 0f);
                point = new Vector3(0f, h + 1f, 0f);
                __result = true;
            }
        }
    }
}
