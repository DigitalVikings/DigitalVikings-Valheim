using HarmonyLib;
using RestedRites.Configuration;
using RestedRites.Services;

namespace RestedRites.Patches
{
    [HarmonyPatch(typeof(Player))]
    public static class PlayerLifecyclePatch
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(Player.OnSpawned))]
        public static void OnSpawned_Postfix(Player __instance)
        {
            if (!ModConfig.ModEnabled.Value || __instance == null || __instance != Player.m_localPlayer)
            {
                return;
            }

            RestedBuffManager.OnPlayerSpawned(__instance);
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(Player.Save))]
        public static void Save_Prefix(Player __instance)
        {
            if (!ModConfig.ModEnabled.Value || __instance == null)
            {
                return;
            }

            RestedBuffManager.SaveToCustomData(__instance);
        }
    }
}
