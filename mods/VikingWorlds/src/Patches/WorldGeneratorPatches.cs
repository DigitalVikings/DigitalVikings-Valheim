using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using VikingWorlds.Configuration;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Patches
{
    /// <summary>
    /// Thread-safe, zero-allocation Harmony integration wiring <see cref="WorldMapGenerator"/>
    /// into Valheim's <see cref="WorldGenerator"/>.
    /// </summary>
    [HarmonyPatch]
    public static class WorldGeneratorPatches
    {
        private const float ValheimWaterLevel = 30.0f;
        private const float ValheimHeightMultiplier = 200.0f;
        private const float NormalizedSeaLevel = ValheimWaterLevel / ValheimHeightMultiplier; // 0.15f

        private static readonly AccessTools.FieldRef<WorldGenerator, World> s_worldRef =
            AccessTools.FieldRefAccess<WorldGenerator, World>("m_world");

        public static WorldMapData? ActiveMap { get; private set; }

        [HarmonyPatch(typeof(WorldGenerator), "Pregenerate")]
        [HarmonyPrefix]
        private static bool WorldGenerator_Pregenerate_Prefix(WorldGenerator __instance, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.Enabled.Value || __instance == null) return true;

            World world = s_worldRef(__instance);
            if (world == null || world.m_menu)
            {
                ActiveMap = null;
                return true;
            }

            if (!WorldCompatibilityPatches.IsVikingWorld(world))
            {
                ActiveMap = null;
                VikingWorldsPlugin.Log.LogWarning($"[WorldGen] Skipping VikingWorlds Pregenerate for '{world.m_name}' (not tagged as VikingWorld).");
                return true;
            }

            if (WorldMapPersistence.TryLoad(world, out WorldMapData? loaded) && loaded != null)
            {
                ActiveMap = loaded;
                VikingWorldsPlugin.Log.LogInfo(
                    $"[WorldGen] Loaded project '{world.m_name}' (Stage {loaded.CompletedStageIndex}: {loaded.CompletedStageId}, seed={loaded.Seed}).");
                return false;
            }

            var timings = new WorldGenTimings();
            WorldMapData generated = WorldMapGenerator.Generate(world.m_seed, timings: timings);
            ActiveMap = generated;
            WorldMapPersistence.Save(world, generated);

            VikingWorldsPlugin.Log.LogInfo(
                $"[WorldGen] Generated '{world.m_name}' (seed={world.m_seed}) in {timings.TotalMs:F1} ms " +
                $"(Retries={timings.RetryCount}, Streams={timings.StreamLandPct:F1}%, Lakes={timings.LakeLandPct:F1}%).");

            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.Deitialize))]
        [HarmonyPostfix]
        private static void WorldGenerator_Deitialize_Postfix()
        {
            ActiveMap = null;
        }

        [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.GetBiome), typeof(float), typeof(float), typeof(float), typeof(bool))]
        [HarmonyPrefix]
        private static bool WorldGenerator_GetBiome_Prefix(
            WorldGenerator __instance,
            float wx,
            float wy,
            ref Heightmap.Biome __result,
            bool __runOriginal)
        {
            if (!__runOriginal) return false;
            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            World world = s_worldRef(__instance);
            if (world != null && world.m_menu) return true;

            __result = ToValheimBiome(map.SampleBiome(wx, wy));
            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.GetForestFactor), typeof(Vector3))]
        [HarmonyPostfix]
        private static void WorldGenerator_GetForestFactor_Postfix(Vector3 pos, ref float __result)
        {
            if (!ModConfig.Enabled.Value) return;
            WorldMapData? map = ActiveMap;
            if (map == null) return;

            float moist = map.SampleMoisture(pos.x, pos.z);
            float slope = map.SampleSlope(pos.x, pos.z);
            float macroFactor = 1.38f - moist * 0.65f + VikingWorlds.WorldGen.FastNoise.Clamp01(slope * 2.2f) * 0.42f;
            __result = __result * 0.55f + macroFactor * 0.45f;
        }

        [HarmonyPatch(typeof(WorldGenerator), "GetBaseHeight", typeof(float), typeof(float), typeof(bool))]
        [HarmonyPrefix]
        private static bool WorldGenerator_GetBaseHeight_Prefix(
            WorldGenerator __instance,
            float wx,
            float wy,
            bool menuTerrain,
            ref float __result,
            bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (menuTerrain) return true;

            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            World world = s_worldRef(__instance);
            if (world != null && world.m_menu) return true;

            float elevM = map.SampleElevation(wx, wy);
            if (Water.ZoneWaterManager.EnableRuntimeHydraulics)
            {
                map.RiverIndex?.ApplyChannelCarve(wx, wy, ref elevM, out _);
            }
            __result = NormalizedSeaLevel + elevM / ValheimHeightMultiplier;
            return false;
        }

        [HarmonyPatch(
            typeof(WorldGenerator),
            nameof(WorldGenerator.GetBiomeHeight),
            new[] { typeof(Heightmap.Biome), typeof(float), typeof(float), typeof(Color), typeof(bool), typeof(bool) },
            new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal, ArgumentType.Normal })]
        [HarmonyPrefix]
        private static bool WorldGenerator_GetBiomeHeight_Prefix(
            WorldGenerator __instance,
            Heightmap.Biome biome,
            float wx,
            float wy,
            out Color mask,
            ref float __result,
            bool __runOriginal)
        {
            mask = Color.black;
            if (!__runOriginal) return false;

            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            World world = s_worldRef(__instance);
            if (world != null && world.m_menu) return true;

            if (wx * wx + wy * wy > 10500f * 10500f)
            {
                __result = -2f * ValheimHeightMultiplier;
                return false;
            }

            float elevM = map.SampleElevation(wx, wy);
            float river = map.SampleRiverFlow(wx, wy);
            float micro = map.Config.EnableMicroNoise && map.Config.MicroNoiseStrength > 0.001f
                ? ComputeMicroNoise(wx, wy, elevM, river, biome, map.Seed, map.Config.MicroNoiseStrength)
                : 0f;

            float carvedElevM = elevM;
            if (Water.ZoneWaterManager.EnableRuntimeHydraulics && map.RiverIndex != null)
            {
                if (map.RiverIndex.ApplyChannelCarve(wx, wy, ref carvedElevM, out float channelMask))
                {
                    micro *= (1f - channelMask * 0.85f);
                }
            }
            else if (Water.ZoneWaterManager.EnableRuntimeHydraulics && river > 0.02f)
            {
                float t = VikingWorlds.WorldGen.FastNoise.SmoothStep(0.02f, 0.55f, river);
                float riverCarve = t * 2.4f;
                float coastalBlend = VikingWorlds.WorldGen.FastNoise.SmoothStep(2.0f, 6.5f, elevM);
                float minFloor = VikingWorlds.WorldGen.FastNoise.Lerp(-3.0f, 0.35f, coastalBlend);
                carvedElevM = Math.Max(minFloor, elevM - riverCarve);
            }

            if (biome == Heightmap.Biome.AshLands)
            {
                mask = new Color(0.25f, 0f, 0.35f, elevM > 18f ? 0.15f : 0f);
            }
            else if (biome == Heightmap.Biome.DeepNorth)
            {
                mask = new Color(0f, 0f, 0f, 1f);
            }
            else if (biome == Heightmap.Biome.Mistlands)
            {
                float slope = map.SampleSlope(wx, wy);
                mask = new Color(0f, VikingWorlds.WorldGen.FastNoise.Clamp01(0.4f + slope * 0.8f), 0f, 0f);
            }

            float finalElevM = carvedElevM + micro;
            if (biome == Heightmap.Biome.Swamp)
            {
                float marshBlend = 1f - VikingWorlds.WorldGen.FastNoise.SmoothStep(0.5f, 4.5f, carvedElevM);
                if (marshBlend > 0.001f)
                {
                    double sx = wx + 100000.0;
                    double sy = wy + 100000.0;
                    float marshElevM = -2.6f
                        + (float)(DUtils.PerlinNoise(sx * 0.04, sy * 0.04) * DUtils.PerlinNoise(sx * 0.08, sy * 0.08)) * 6.0f
                        + (float)DUtils.PerlinNoise(sx * 0.10, sy * 0.10) * 2.0f
                        + (float)DUtils.PerlinNoise(sx * 0.40, sy * 0.40) * 0.6f;
                    finalElevM = VikingWorlds.WorldGen.FastNoise.Lerp(finalElevM, marshElevM, marshBlend);
                }
            }

            __result = ValheimWaterLevel + finalElevM;
            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), "AddRivers", typeof(float), typeof(float), typeof(float))]
        [HarmonyPrefix]
        private static bool WorldGenerator_AddRivers_Prefix(float h, ref float __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (ActiveMap == null || !ModConfig.Enabled.Value) return true;

            __result = h;
            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), "GetAshlandsHeight",
            new[] { typeof(float), typeof(float), typeof(Color), typeof(bool) },
            new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
        [HarmonyPrefix]
        private static bool WorldGenerator_GetAshlandsHeight_Prefix(
            float wx,
            float wy,
            out Color mask,
            ref float __result,
            bool __runOriginal)
        {
            mask = Color.black;
            if (!__runOriginal) return false;

            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            float elevM = map.SampleElevation(wx, wy);
            mask = new Color(0.25f, 0f, 0.35f, elevM > 18f ? 0.15f : 0f);
            __result = NormalizedSeaLevel + elevM / ValheimHeightMultiplier;
            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.IsAshlands), typeof(float), typeof(float))]
        [HarmonyPrefix]
        private static bool WorldGenerator_IsAshlands_Prefix(float x, float y, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            __result = map.SampleBiome(x, y) == WorldBiome.AshLands;
            return false;
        }

        [HarmonyPatch(typeof(WorldGenerator), nameof(WorldGenerator.IsDeepnorth), typeof(float), typeof(float))]
        [HarmonyPrefix]
        private static bool WorldGenerator_IsDeepnorth_Prefix(float x, float y, ref bool __result, bool __runOriginal)
        {
            if (!__runOriginal) return false;
            WorldMapData? map = ActiveMap;
            if (map == null || !ModConfig.Enabled.Value) return true;

            __result = map.SampleBiome(x, y) == WorldBiome.DeepNorth;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float ComputeMicroNoise(float wx, float wy, float elevM, float river, Heightmap.Biome biome, int seed, float strength)
        {
            float amp = biome switch
            {
                Heightmap.Biome.Meadows => 0.70f,
                Heightmap.Biome.Swamp => 0.55f,
                Heightmap.Biome.Plains => 0.75f,
                Heightmap.Biome.BlackForest => 1.15f,
                Heightmap.Biome.AshLands => 1.30f,
                Heightmap.Biome.DeepNorth => 1.15f,
                Heightmap.Biome.Mountain => 2.10f,
                Heightmap.Biome.Mistlands => 1.95f,
                _ => 0.40f
            };

            float riverDamp = 1f - VikingWorlds.WorldGen.FastNoise.Clamp01(river * 2.5f);
            float distSq = wx * wx + wy * wy;
            float spawnDamp = distSq < 25f * 25f
                ? 0.25f + 0.75f * VikingWorlds.WorldGen.FastNoise.SmoothStep(8f, 25f, (float)Math.Sqrt(distSq))
                : 1f;

            float n1 = VikingWorlds.WorldGen.FastNoise.Simplex2D(wx * 0.028f, wy * 0.028f, seed + 9001) * 1.15f;
            float n2 = VikingWorlds.WorldGen.FastNoise.Simplex2D(wx * 0.075f, wy * 0.075f, seed + 9002) * 0.70f;
            float n3 = VikingWorlds.WorldGen.FastNoise.Simplex2D(wx * 0.19f, wy * 0.19f, seed + 9003) * 0.35f;

            float detail = n1 + n2 + n3;
            if (biome == Heightmap.Biome.Mountain || biome == Heightmap.Biome.Mistlands)
            {
                float ridge = (1f - Math.Abs(n2)) * 0.65f;
                detail += ridge;
            }

            return detail * amp * strength * riverDamp * spawnDamp;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static Heightmap.Biome ToValheimBiome(WorldBiome biome) => biome switch
        {
            WorldBiome.Ocean => Heightmap.Biome.Ocean,
            WorldBiome.Meadows => Heightmap.Biome.Meadows,
            WorldBiome.BlackForest => Heightmap.Biome.BlackForest,
            WorldBiome.Swamp => Heightmap.Biome.Swamp,
            WorldBiome.Mountain => Heightmap.Biome.Mountain,
            WorldBiome.Plains => Heightmap.Biome.Plains,
            WorldBiome.Mistlands => Heightmap.Biome.Mistlands,
            WorldBiome.AshLands => Heightmap.Biome.AshLands,
            WorldBiome.DeepNorth => Heightmap.Biome.DeepNorth,
            _ => Heightmap.Biome.Ocean
        };
    }
}
