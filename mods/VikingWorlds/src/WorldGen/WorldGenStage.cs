using System;
using System.Collections.Generic;
using VikingWorlds.WorldGen.Passes;

namespace VikingWorlds.WorldGen
{
    public enum MapPreviewView
    {
        Elevation = 0,
        Hydrology = 1,
        Moisture = 2,
        Temperature = 3,
        Biomes = 4,
        Regions = 5
    }

    /// <summary>
    /// Data-driven descriptor for a single stage in <see cref="WorldGenPipeline"/>.
    /// </summary>
    public interface IWorldGenStage
    {
        string Id { get; }
        string DisplayName { get; }
        IReadOnlyList<MapPreviewView> UnlockedViews { get; }
        void Run(WorldMapData map, WorldGenTimings? timings = null);
    }

    internal sealed class DelegateWorldGenStage : IWorldGenStage
    {
        private readonly Action<WorldMapData, WorldGenTimings?> _action;

        public string Id { get; }
        public string DisplayName { get; }
        public IReadOnlyList<MapPreviewView> UnlockedViews { get; }

        public DelegateWorldGenStage(
            string id,
            string displayName,
            MapPreviewView[] unlockedViews,
            Action<WorldMapData, WorldGenTimings?> action)
        {
            Id = id;
            DisplayName = displayName;
            UnlockedViews = unlockedViews;
            _action = action;
        }

        public void Run(WorldMapData map, WorldGenTimings? timings = null) => _action(map, timings);
    }

    /// <summary>
    /// Ordered registry of world generation stages. UI steppers and project storage
    /// iterate this registry dynamically so stages can be added, removed, or reordered.
    /// </summary>
    public static class WorldGenPipeline
    {
        public static readonly IReadOnlyList<IWorldGenStage> Stages = new IWorldGenStage[]
        {
            new DelegateWorldGenStage(
                "regions",
                "Regions",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation },
                (map, _) =>
                {
                    RegionPass.Execute(map);
                }),
            new DelegateWorldGenStage(
                "landmass",
                "Landmass",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation },
                (map, _) =>
                {
                    LandmassPass.Execute(map);
                    SyncFallbackBiomes(map);
                }),
            new DelegateWorldGenStage(
                "relief",
                "Relief",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation },
                (map, _) =>
                {
                    HypsometricReliefPass.Execute(map.Elevation, map.Config);
                    SyncFallbackBiomes(map);
                }),
            new DelegateWorldGenStage(
                "fixups",
                "Fixups",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation },
                (map, t) =>
                {
                    LandmassFixups.Execute(map.Elevation, map.Config, t, map.Seed);
                    SyncFallbackBiomes(map);
                }),
            new DelegateWorldGenStage(
                "climate",
                "Climate",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation, MapPreviewView.Moisture, MapPreviewView.Temperature },
                (map, _) =>
                {
                    ClimatePass.Execute(map.Elevation, map.RiverFlow, map.Moisture, map.Temperature, map.Seed, map.Config);
                }),
            new DelegateWorldGenStage(
                "biomes",
                "Biomes",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation, MapPreviewView.Moisture, MapPreviewView.Temperature, MapPreviewView.Biomes },
                (map, t) =>
                {
                    BiomePass.Execute(map.Elevation, map.Moisture, map.Temperature, map.BiomeId, map.Seed, map.Config, t);
                }),
            new DelegateWorldGenStage(
                "sculpt",
                "Sculpt",
                new[] { MapPreviewView.Regions, MapPreviewView.Elevation, MapPreviewView.Moisture, MapPreviewView.Temperature, MapPreviewView.Biomes },
                (map, _) =>
                {
                    BiomeSculptPass.Execute(map.Elevation, map.BiomeId, map.Seed, map.Config);
                })
        };

        public static int GetStageIndex(string? stageId)
        {
            if (string.IsNullOrEmpty(stageId) || string.Equals(stageId, "init", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            for (int i = 0; i < Stages.Count; i++)
            {
                if (string.Equals(Stages[i].Id, stageId, StringComparison.OrdinalIgnoreCase))
                {
                    return i + 1; // 1-based stage index
                }
            }

            return 0;
        }

        public static string GetStageId(int stageIndex)
        {
            if (stageIndex <= 0) return "init";
            if (stageIndex > Stages.Count) return Stages[Stages.Count - 1].Id;
            return Stages[stageIndex - 1].Id;
        }

        public static bool IsViewUnlocked(int completedStageIndex, MapPreviewView view)
        {
            if (completedStageIndex <= 0)
            {
                return view == MapPreviewView.Elevation;
            }

            int idx = Math.Min(completedStageIndex, Stages.Count) - 1;
            IReadOnlyList<MapPreviewView> unlocked = Stages[idx].UnlockedViews;
            for (int i = 0; i < unlocked.Count; i++)
            {
                if (unlocked[i] == view) return true;
            }
            return false;
        }

        internal static void SyncFallbackBiomes(WorldMapData map)
        {
            float sea = map.SeaLevel;
            float[] elev = map.Elevation;
            byte[] biomes = map.BiomeId;
            for (int i = 0; i < biomes.Length; i++)
            {
                biomes[i] = elev[i] <= sea ? (byte)WorldBiome.Ocean : (byte)WorldBiome.Meadows;
            }
        }
    }
}
