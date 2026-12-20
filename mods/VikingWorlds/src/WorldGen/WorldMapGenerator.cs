using System;
using System.Diagnostics;

namespace VikingWorlds.WorldGen
{
    /// <summary>
    /// Data-driven, stage-resumable Smarter Vanilla WorldGen pipeline orchestrator.
    /// </summary>
    public static class WorldMapGenerator
    {
        private const int MaxAttempts = 4;

        public static WorldMapData Generate(int seed, WorldMapConfig? config = null, WorldGenTimings? timings = null)
        {
            config ??= WorldMapConfig.CreateDefault();
            if (config.Resolution < 16)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "Resolution must be at least 16.");
            }
            if (config.WorldRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "WorldRadius must be positive.");
            }

            var totalSw = Stopwatch.StartNew();
            WorldMapData? bestMap = null;
            int maxAttempts = config.AutoRetryOnFail ? MaxAttempts : 1;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                int attemptSeed = attempt == 0 ? seed : unchecked(seed + attempt * 10007);
                if (timings != null)
                {
                    timings.LandCalibrated = false;
                    timings.OceanStraitsCarved = 0;
                    timings.PolarGapsCarved = 0;
                    timings.StarterBlackForestNudged = false;
                    timings.RetryCount = attempt;
                }

                WorldMapData candidate = WorldMapData.CreateInitialized(attemptSeed, config.Clone());
                RunStagesUpTo(candidate, WorldGenPipeline.Stages.Count, timings);
                bestMap = candidate;

                if (!config.AutoRetryOnFail || WorldQualityEvaluator.Evaluate(candidate).Passed)
                {
                    break;
                }
            }

            totalSw.Stop();
            if (timings != null) timings.TotalMs = totalSw.Elapsed.TotalMilliseconds;

            return bestMap!;
        }

        public static void RunStagesUpTo(WorldMapData map, int targetStageIndex, WorldGenTimings? timings = null)
        {
            int clampedTarget = Math.Min(targetStageIndex, WorldGenPipeline.Stages.Count);
            for (int stageIdx = map.CompletedStageIndex + 1; stageIdx <= clampedTarget; stageIdx++)
            {
                RunStage(map, stageIdx, timings);
            }
        }

        public static void RunStage(WorldMapData map, int stageIndex, WorldGenTimings? timings = null)
        {
            if (stageIndex < 1 || stageIndex > WorldGenPipeline.Stages.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(stageIndex), $"Stage index {stageIndex} is out of range [1..{WorldGenPipeline.Stages.Count}].");
            }

            IWorldGenStage stage = WorldGenPipeline.Stages[stageIndex - 1];
            var sw = Stopwatch.StartNew();
            stage.Run(map, timings);
            sw.Stop();

            map.CompletedStageIndex = stageIndex;
            map.CompletedStageId = stage.Id;

            if (timings != null)
            {
                switch (stage.Id)
                {
                    case "landmass": timings.LandmassMs = sw.Elapsed.TotalMilliseconds; break;
                    case "fixups": timings.FixupsMs = sw.Elapsed.TotalMilliseconds; break;
                    case "relief":
                    case "erosion": timings.ErosionMs = sw.Elapsed.TotalMilliseconds; break;
                    case "hydrology": timings.HydrologyMs = sw.Elapsed.TotalMilliseconds; break;
                    case "climate": timings.ClimateMs = sw.Elapsed.TotalMilliseconds; break;
                    case "biomes": timings.BiomeMs = sw.Elapsed.TotalMilliseconds; break;
                }
            }
        }
    }
}
