using HarmonyLib;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.Water;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Hooks Valheim's heightmap lifecycle and unified liquid-level queries into
    /// <see cref="ZoneWaterManager"/> so inland lakes and rivers support swimming,
    /// boat buoyancy, and live terrain digging/damming.
    /// </summary>
    [HarmonyPatch]
    public static class InlandWaterPatches
    {
        [HarmonyPatch(typeof(Heightmap), "Regenerate")]
        [HarmonyPostfix]
        private static void Heightmap_Regenerate_Postfix(Heightmap __instance)
        {
            if (!ModConfig.Enabled.Value) return;
            ZoneWaterManager.OnHeightmapRegenerated(__instance);
        }

        [HarmonyPatch(typeof(Heightmap), "OnDestroy")]
        [HarmonyPrefix]
        private static void Heightmap_OnDestroy_Prefix(Heightmap __instance)
        {
            ZoneWaterManager.OnHeightmapDestroyed(__instance);
        }

        [HarmonyPatch(typeof(WaterVolume), "Start")]
        [HarmonyPostfix]
        private static void WaterVolume_Start_Postfix(WaterVolume __instance)
        {
            if (!ModConfig.Enabled.Value || !ZoneWaterManager.EnableRuntimeHydraulics) return;
            if (__instance != null && __instance.m_waterSurface != null)
            {
                InlandWaterVolume.TryCaptureNativeWaterMaterial(__instance.m_waterSurface.sharedMaterial);
            }
        }

        [HarmonyPatch(typeof(WaterVolume), nameof(WaterVolume.GetWaterSurface), typeof(Vector3), typeof(float))]
        [HarmonyPostfix]
        private static void WaterVolume_GetWaterSurface_Postfix(Vector3 point, ref float __result)
        {
            if (!ModConfig.Enabled.Value || !ZoneWaterManager.EnableRuntimeHydraulics) return;
            if (ZoneWaterManager.TryGetWaterSurface(point, out float inlandY, out _) && inlandY > __result)
            {
                __result = inlandY;
            }
        }

        [HarmonyPatch(typeof(Floating), nameof(Floating.GetLiquidLevel), typeof(Vector3), typeof(float), typeof(LiquidType))]
        [HarmonyPostfix]
        private static void Floating_GetLiquidLevel_Postfix(Vector3 p, LiquidType type, ref float __result)
        {
            if (!ModConfig.Enabled.Value || !ZoneWaterManager.EnableRuntimeHydraulics) return;
            if (type != LiquidType.All && type != LiquidType.Water) return;

            if (ZoneWaterManager.TryGetWaterSurface(p, out float inlandY, out _) && inlandY > __result)
            {
                __result = inlandY;
            }
        }

        [HarmonyPatch(typeof(Game), "OnDestroy")]
        [HarmonyPrefix]
        private static void Game_OnDestroy_Prefix()
        {
            ZoneWaterManager.Cleanup();
        }
    }
}
