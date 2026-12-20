namespace VikingWorlds.WorldGen
{
    /// <summary>
    /// Per-pass timing breakdown (in milliseconds) and conditional fixup telemetry
    /// for <see cref="WorldMapGenerator.Generate"/>.
    /// </summary>
    public sealed class WorldGenTimings
    {
        public double LandmassMs { get; internal set; }
        public double FixupsMs { get; internal set; }
        public double ErosionMs { get; internal set; }
        public double HydrologyMs { get; internal set; }
        public double ClimateMs { get; internal set; }
        public double SlicMs { get; internal set; }
        public double BiomeMs { get; internal set; }
        public double TotalMs { get; internal set; }

        public bool LandCalibrated { get; internal set; }
        public int OceanStraitsCarved { get; internal set; }
        public int PolarGapsCarved { get; internal set; }
        public bool StarterBlackForestNudged { get; internal set; }
        public int RetryCount { get; internal set; }

        public double StreamLandPct { get; internal set; }
        public double LakeLandPct { get; internal set; }
    }
}
