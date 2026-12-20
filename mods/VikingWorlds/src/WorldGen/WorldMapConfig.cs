using VikingWorlds.WorldGen.Passes;

namespace VikingWorlds.WorldGen
{
    public enum WorldGenPreset
    {
        SmarterVanilla = 0,
        Archipelago = 1,
        Continental = 2,
        MinimalTerrainOnly = 3
    }

    /// <summary>
    /// Serializable configuration parameters and runtime layer toggles for <see cref="WorldMapGenerator"/>.
    /// </summary>
    public sealed class WorldMapConfig
    {
        public WorldGenPreset Preset { get; set; } = WorldGenPreset.SmarterVanilla;

        // Grid
        public int Resolution { get; set; } = 1024;
        public float WorldRadius { get; set; } = 10500f;
        public float SeaLevel { get; set; } = 0f;

        // Stage 1: Regions (Voronoi Sector Splitting)
        public int MidRegionCount { get; set; } = 16;
        public int CardinalRegionCount { get; set; } = 3;
        public int RegionSubCells { get; set; } = 12;
        public float RegionWarpStrength { get; set; } = 180f;
        public float RegionChannelWidth { get; set; } = 300f;
        public float RegionSizeVariation { get; set; } = 0.22f;
        public float RegionSeaShare { get; set; } = 0f;
        public float RegionArchipelagoShare { get; set; } = 0.50f;

        // Stage 2: Region-Driven Landmass
        public float RegionCoastFeather { get; set; } = 180f;
        public float RegionChannelDepth { get; set; } = 15f;
        public float[] PresetLandFraction { get; set; } = new[] { 0.55f, 0.68f, 0.36f, 0.06f };
        public float[] PresetFeatureScale { get; set; } = new[] { 1300f, 2200f, 780f, 550f };
        public float[] PresetWarpStrength { get; set; } = new[] { 340f, 550f, 140f, 140f };
        public float[] PresetRoughness { get; set; } = new[] { 0.50f, 0.48f, 0.50f, 0.50f };

        // Stage 1: Landmass
        public int PlateCount { get; set; } = 24;
        public float MacroScale { get; set; } = 2000f;
        public float MacroWeight { get; set; } = 0.32f;
        public float TargetLandFraction { get; set; } = 0.50f;
        public float IslandScale { get; set; } = 650f;
        public float LandRoughness { get; set; } = 0.50f;
        public float LandWarpStrength { get; set; } = 600f;
        public float CoastDetailStrength { get; set; } = 0.55f;
        public float[] VoronoiScales { get; set; } = new[] { 4000f, 2000f, 1000f, 500f };
        public float[] VoronoiWeights { get; set; } = new[] { 0.20f, 0.60f, 0.40f, 0.40f };
        public float[] VoronoiSparsities { get; set; } = new[] { 0f, 0f, 0f, 0f };
        public float[] FbmScales { get; set; } = new[] { 2800f, 1100f, 420f, 160f };
        public float[] FbmWeights { get; set; } = new[] { 0f, 0f, 0f, 0f };
        public float BaseElevationScale { get; set; } = 80f;
        public float SeaLaneScale { get; set; } = 4200f;
        public float SeaLaneWidth { get; set; } = 0.22f;
        public float SeaLaneStrength { get; set; } = 0.75f;
        public float SeaLaneMergeChance { get; set; } = 0.28f;
        public float ContinentWeight { get; set; } = 0.34f;
        public float ChannelCarveStrength { get; set; } = 0.18f;
        public float MountainPeakHeight { get; set; } = 145f;
        public float PolarRidgeMultiplier { get; set; } = 0.42f;
        public float StarterIslandRadius { get; set; } = 1320f;

        // Stage 2: Relief (Hypsometric Remapping)
        public int ReliefSmoothPasses { get; set; } = 3;
        public float ReliefSmoothRadius { get; set; } = 20f;
        public float[] ReliefCurveX { get; set; } = new[] { 0.50f, 0.78f, 0.92f, 0.97f };
        public float[] ReliefCurveY { get; set; } = new[] { 0.07f, 0.18f, 0.43f, 0.73f };
        public float LowlandShare { get; set; } = 0.55f;
        public float LowlandMaxHeight { get; set; } = 20f;
        public float HighlandShare { get; set; } = 0.30f;
        public float HighlandMaxHeight { get; set; } = 65f;
        public float MountainMaxHeight { get; set; } = 220f;
        public float MountainSlopePower { get; set; } = 1.6f;

        // Stage 3: Fixups
        public bool EnforceLandFraction { get; set; } = false;
        public bool EnforceOceanConnectivity { get; set; } = true;
        public bool EnforcePolarMoats { get; set; } = true;
        public bool EnforceSafeSpawn { get; set; } = true;
        public bool SplitLargeContinents { get; set; } = true;
        public float MaxContinentLandShare { get; set; } = 0.14f;
        public float OpeningRadius { get; set; } = 120f;
        public int MinIslandCells { get; set; } = 80;
        public float SpawnSafeRadius { get; set; } = 320f;
        public float StraitHalfWidth { get; set; } = 75f;
        public float StraitDepth { get; set; } = 10f;
        public float PolarMoatDistance { get; set; } = 7000f;
        public float PolarMoatWidth { get; set; } = 750f;
        public float PolarMoatWarp { get; set; } = 750f;

        // Stage 3: Erosion
        public int ErosionDroplets { get; set; } = 200_000;
        public float ErodeSpeed { get; set; } = 0.30f;
        public float DepositSpeed { get; set; } = 0.30f;
        public int MaxDropletSteps { get; set; } = 36;

        // Stage 4: Hydrology
        public float MinRiverFlow { get; set; } = 28f;
        public float RiverCarveDepth { get; set; } = 12.0f;
        public bool EnableLakes { get; set; } = true;
        public bool EnableEstuaries { get; set; } = true;
        public float MinWatershedAreaKm2 { get; set; } = 0.40f;
        public int MaxWatershedsPerContinent { get; set; } = 2;
        public bool ContinentalWatershedsOnly { get; set; } = true;

        // Stage 5: Climate
        public float WindAngleDegrees { get; set; } = -1f; // -1 = seeded
        public float? WindAngleRadians { get; set; }
        public float MoistureBias { get; set; } = 0f;
        public float TemperatureBias { get; set; } = 0f;
        public float OrographicRainStrength { get; set; } = 0.24f;

        // Stage 6: Biomes
        public int SuperpixelSpacing { get; set; } = 19;
        public bool EnableQuotaControl { get; set; } = true;
        public float PolarStartDist { get; set; } = 7000f;
        public float MistlandsMinDist { get; set; } = 6000f;
        public float PlainsMinDist { get; set; } = 2600f;
        public float SwampMinDist { get; set; } = 1800f;
        public float[] BiomeWeights { get; set; } = { 1.0f, 1.1f, 0.9f, 0.8f, 1.0f, 0.65f };
        public IBiomeClassifier? BiomeClassifier { get; set; }

        // Stage 7: Post-Biome Sculpt
        public float SwampDepressStrength { get; set; } = 1.0f;

        // Per-World Runtime Layer Toggles
        public bool SkipVegetation { get; set; } = false;
        public bool SkipPOIs { get; set; } = false;
        public bool SkipCreatures { get; set; } = false;
        public bool SkipClutter { get; set; } = false;
        public bool SkipAltBiomes { get; set; } = false;
        public bool DisableFog { get; set; } = false;
        public bool DisableClouds { get; set; } = false;
        public bool DisableYggdrasil { get; set; } = false;
        public bool EnableMicroNoise { get; set; } = true;
        public float MicroNoiseStrength { get; set; } = 1.0f;

        public bool AutoRetryOnFail { get; set; } = true;

        public static WorldMapConfig CreateDefault() => new WorldMapConfig();

        public static WorldMapConfig CreatePreset(WorldGenPreset preset)
        {
            var cfg = new WorldMapConfig { Preset = preset };
            switch (preset)
            {
                case WorldGenPreset.Archipelago:
                    cfg.TargetLandFraction = 0.22f;
                    cfg.ContinentWeight = 0.16f;
                    cfg.ChannelCarveStrength = 0.36f;
                    cfg.MountainPeakHeight = 125f;
                    break;
                case WorldGenPreset.Continental:
                    cfg.TargetLandFraction = 0.34f;
                    cfg.ContinentWeight = 0.52f;
                    cfg.ChannelCarveStrength = 0.12f;
                    cfg.MountainPeakHeight = 165f;
                    break;
                case WorldGenPreset.MinimalTerrainOnly:
                    cfg.SkipVegetation = true;
                    cfg.SkipPOIs = true;
                    cfg.SkipCreatures = true;
                    cfg.SkipClutter = true;
                    cfg.SkipAltBiomes = true;
                    cfg.DisableFog = true;
                    cfg.DisableClouds = true;
                    cfg.DisableYggdrasil = true;
                    break;
            }
            return cfg;
        }

        public WorldMapConfig Clone()
        {
            var copy = (WorldMapConfig)MemberwiseClone();
            copy.VoronoiScales = (float[])VoronoiScales.Clone();
            copy.VoronoiWeights = (float[])VoronoiWeights.Clone();
            copy.VoronoiSparsities = (float[])VoronoiSparsities.Clone();
            copy.FbmScales = (float[])FbmScales.Clone();
            copy.FbmWeights = (float[])FbmWeights.Clone();
            copy.ReliefCurveX = (float[])ReliefCurveX.Clone();
            copy.ReliefCurveY = (float[])ReliefCurveY.Clone();
            copy.PresetLandFraction = (float[])PresetLandFraction.Clone();
            copy.PresetFeatureScale = (float[])PresetFeatureScale.Clone();
            copy.PresetWarpStrength = (float[])PresetWarpStrength.Clone();
            copy.PresetRoughness = (float[])PresetRoughness.Clone();
            copy.BiomeWeights = (float[])BiomeWeights.Clone();
            return copy;
        }
    }
}
