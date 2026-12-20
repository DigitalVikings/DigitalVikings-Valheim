using System;
using System.Collections;
using System.Diagnostics;
using HarmonyLib;
using SoftReferenceableAssets;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Prevents vegetation/trees and POI locations from spawning inside carved riverbeds
    /// or inland lakes, and honors per-world <c>SkipVegetation</c> / <c>SkipPOIs</c> toggles.
    /// </summary>
    [HarmonyPatch]
    public static class ZoneSystemPatches
    {
        private const float VegetationRiverThreshold = 0.04f;
        private const float PoiRiverThreshold = 0.02f;

        [HarmonyPatch(typeof(ZoneSystem), "PlaceVegetation")]
        [HarmonyPrefix]
        private static bool ZoneSystem_PlaceVegetation_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.Config.SkipVegetation)
            {
                return false;
            }
            return true;
        }

        [HarmonyPatch(
            typeof(ZoneSystem),
            "GenerateLocationsTimeSliced",
            typeof(ZoneSystem.ZoneLocation),
            typeof(Stopwatch),
            typeof(ZPackage))]
        [HarmonyPrefix]
        private static bool ZoneSystem_GenerateLocationsTimeSliced_Prefix(
            ZoneSystem __instance,
            ZoneSystem.ZoneLocation location,
            ZPackage iterationsPkg,
            ref IEnumerator __result,
            bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value) return true;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && location != null)
            {
                bool ungeneratedBiomes = map.CompletedStageIndex < WorldGenPipeline.Stages.Count
                    && (location.m_biome & ~(Heightmap.Biome.Meadows | Heightmap.Biome.Ocean)) != 0;

                if (!map.Config.SkipPOIs && !ungeneratedBiomes)
                {
                    MacroPoiPlacer.PlaceLocation(__instance, location, map);
                }

                if (iterationsPkg != null)
                {
                    iterationsPkg.Clear();
                    iterationsPkg.Write(0);
                    iterationsPkg.SetPos(0);
                }
                __result = EmptyEnumerator();
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(ZoneSystem), "Start")]
        [HarmonyPostfix]
        private static void ZoneSystem_Start_Postfix(ZoneSystem __instance)
        {
            if (!ModConfig.Enabled.Value || __instance == null) return;
            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null || __instance.m_vegetation == null) return;

            // Calibrate altitude-gated Mountain resources (e.g. Silver veins) to actual Mountain relief
            var mtnAlts = new System.Collections.Generic.List<float>(1024);
            int count = map.Elevation.Length;
            float sea = map.SeaLevel;
            for (int i = 0; i < count; i += 4)
            {
                if (map.BiomeId[i] == (byte)WorldBiome.Mountain)
                {
                    mtnAlts.Add(map.Elevation[i] - sea);
                }
            }

            if (mtnAlts.Count < 16) return;
            mtnAlts.Sort();
            float p75Alt = mtnAlts[(int)(mtnAlts.Count * 0.75f)];
            if (p75Alt <= 35f || p75Alt >= 130f) return;

            int calibrated = 0;
            foreach (ZoneSystem.ZoneVegetation veg in __instance.m_vegetation)
            {
                if (veg == null || !veg.m_enable) continue;
                if (veg.m_biome == Heightmap.Biome.Mountain && veg.m_minAltitude > p75Alt * 0.85f)
                {
                    veg.m_minAltitude = Mathf.Max(42f, p75Alt * 0.72f);
                    calibrated++;
                }
            }

            if (calibrated > 0)
            {
                VikingWorldsPlugin.Log.LogInfo($"[ZoneSystemPatches] Calibrated {calibrated} Mountain resource(s) to p75={p75Alt:0.0}m.");
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), "OnDestroy")]
        [HarmonyPrefix]
        private static void ZoneSystem_OnDestroy_Prefix()
        {
            MacroPoiPlacer.ClearCache();
        }

        private static IEnumerator EmptyEnumerator()
        {
            yield break;
        }

        [HarmonyPatch(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.TryLoadCache), typeof(World))]
        [HarmonyPrefix]
        private static bool AltBiomeWorldData_TryLoadCache_Prefix(World world, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && (WorldGeneratorPatches.ActiveMap != null || (world != null && WorldCompatibilityPatches.IsVikingWorld(world))))
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(AltBiomeWorldData), nameof(AltBiomeWorldData.GenerateAltBiomes))]
        [HarmonyPrefix]
        private static bool AltBiomeWorldData_GenerateAltBiomes_Prefix(bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ModConfig.Enabled.Value && WorldGeneratorPatches.ActiveMap != null && WorldGeneratorPatches.ActiveMap.Config.SkipAltBiomes)
            {
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(ZoneSystem), "InsideClearArea")]
        [HarmonyPostfix]
        private static void ZoneSystem_InsideClearArea_Postfix(Vector3 point, ref bool __result)
        {
            if (__result || !ModConfig.Enabled.Value) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.SampleRiverFlow(point.x, point.z) > VegetationRiverThreshold)
            {
                __result = true;
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), "GetTerrainDelta")]
        [HarmonyPostfix]
        private static void ZoneSystem_GetTerrainDelta_Postfix(Vector3 center, float radius, ref float delta)
        {
            if (!ModConfig.Enabled.Value || delta > 9000f) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null) return;

            if (map.SampleRiverFlow(center.x, center.z) > PoiRiverThreshold
                || (radius > 0f && (
                    map.SampleRiverFlow(center.x + radius, center.z) > PoiRiverThreshold
                    || map.SampleRiverFlow(center.x - radius, center.z) > PoiRiverThreshold
                    || map.SampleRiverFlow(center.x, center.z + radius) > PoiRiverThreshold
                    || map.SampleRiverFlow(center.x, center.z - radius) > PoiRiverThreshold)))
            {
                delta = 9999f;
            }
        }

        [HarmonyPatch(typeof(ZoneSystem), "HaveLocationInRange", typeof(AssetID), typeof(string), typeof(Vector3), typeof(float), typeof(bool))]
        [HarmonyPostfix]
        private static void ZoneSystem_HaveLocationInRange_Postfix(Vector3 p, ref bool __result)
        {
            if (__result || !ModConfig.Enabled.Value) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map != null && map.SampleRiverFlow(p.x, p.z) > PoiRiverThreshold)
            {
                __result = true;
            }
        }
    }
}
