using System;
using System.Runtime.CompilerServices;

namespace VikingWorlds.WorldGen
{
    public struct WorldRiverSpring
    {
        public float X;
        public float Z;
        public float Flow;
    }

    public struct WorldWatershed
    {
        public int Id;
        public int OutletX;
        public int OutletZ;
        public int CellCount;
        public float AreaSqM;
    }

    /// <summary>
    /// Thread-safe, flat-array world map representation with zero-allocation
    /// bilinear and nearest-neighbor sampling in world coordinates (meters).
    /// </summary>
    public sealed class WorldMapData
    {
        public int Seed { get; }
        public int Resolution { get; }
        public float WorldRadius { get; }
        public float SeaLevel { get; }
        public float CellSize { get; }
        public WorldMapConfig Config { get; }

        public int CompletedStageIndex { get; internal set; }
        public string CompletedStageId { get; internal set; } = "init";

        public float[] Elevation { get; }
        public float[] Moisture { get; }
        public float[] Temperature { get; }
        public float[] RiverFlow { get; }
        public float[] WaterDepth { get; }
        public byte[] BiomeId { get; }
        public byte[] RegionId { get; }
        public float[] RegionBorderDist { get; }
        public WorldRegion[] Regions { get; internal set; } = Array.Empty<WorldRegion>();
        public WorldRiverSpring[] RiverSprings { get; internal set; } = Array.Empty<WorldRiverSpring>();
        public WorldRiverSegment[] RiverSegments { get; private set; } = Array.Empty<WorldRiverSegment>();
        public RiverSplineIndex? RiverIndex { get; private set; }
        public int[] WatershedId { get; }
        public float[] UpstreamArea { get; }
        public WorldWatershed[] Watersheds { get; internal set; } = Array.Empty<WorldWatershed>();

        public void SetRiverSegments(WorldRiverSegment[] segments)
        {
            RiverSegments = segments ?? Array.Empty<WorldRiverSegment>();
            RiverIndex = RiverSegments.Length > 0 ? new RiverSplineIndex(RiverSegments, WorldRadius) : null;
        }

        private readonly float _invCellSize;
        private readonly int _maxIndex;

        internal WorldMapData(
            int seed,
            int resolution,
            float worldRadius,
            float seaLevel,
            float[] elevation,
            float[] moisture,
            float[] temperature,
            float[] riverFlow,
            byte[] biomeId,
            WorldMapConfig? config = null,
            int completedStageIndex = 7)
        {
            Seed = seed;
            Resolution = resolution;
            WorldRadius = worldRadius;
            SeaLevel = seaLevel;
            CellSize = (worldRadius * 2f) / (resolution - 1);
            _invCellSize = 1f / CellSize;
            _maxIndex = resolution - 1;
            Config = config ?? WorldMapConfig.CreateDefault();
            CompletedStageIndex = completedStageIndex;
            CompletedStageId = WorldGenPipeline.GetStageId(completedStageIndex);

            Elevation = elevation;
            Moisture = moisture;
            Temperature = temperature;
            RiverFlow = riverFlow;
            WaterDepth = new float[elevation.Length];
            BiomeId = biomeId;
            RegionId = new byte[elevation.Length];
            RegionBorderDist = new float[elevation.Length];
            WatershedId = new int[elevation.Length];
            UpstreamArea = new float[elevation.Length];
        }

        /// <summary>
        /// Creates a Stage 0 (Initialized) blank sea-level world with a safe spawn platform
        /// around (0, 0) so even Stage 0 is safely loadable in 3D.
        /// </summary>
        public static WorldMapData CreateInitialized(int seed, WorldMapConfig? config = null)
        {
            config ??= WorldMapConfig.CreateDefault();
            int res = config.Resolution;
            int count = res * res;
            float radius = config.WorldRadius;
            float cellSize = (radius * 2f) / (res - 1);
            float sea = config.SeaLevel;

            float[] elevation = new float[count];
            float[] moisture = new float[count];
            float[] temperature = new float[count];
            float[] riverFlow = new float[count];
            byte[] biomeId = new byte[count];

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    float dist = (float)Math.Sqrt(wx * wx + wz * wz);
                    int idx = row + gx;

                    if (dist < 360f)
                    {
                        float t = 1f - FastNoise.SmoothStep(150f, 360f, dist);
                        float h = FastNoise.Lerp(sea - 12f, sea + 13f, t);
                        elevation[idx] = h;
                        biomeId[idx] = h > sea ? (byte)WorldBiome.Meadows : (byte)WorldBiome.Ocean;
                    }
                    else
                    {
                        elevation[idx] = sea - 18f;
                        biomeId[idx] = (byte)WorldBiome.Ocean;
                    }

                    moisture[idx] = 0.5f;
                    temperature[idx] = 0.5f;
                }
            }

            return new WorldMapData(
                seed,
                res,
                radius,
                sea,
                elevation,
                moisture,
                temperature,
                riverFlow,
                biomeId,
                config,
                completedStageIndex: 0);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void WorldToGrid(float wx, float wz, out float gx, out float gz)
        {
            gx = (wx + WorldRadius) * _invCellSize;
            gz = (wz + WorldRadius) * _invCellSize;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void GridToWorld(int gx, int gz, out float wx, out float wz)
        {
            wx = -WorldRadius + gx * CellSize;
            wz = -WorldRadius + gz * CellSize;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleElevation(float wx, float wz) => SampleBilinear(Elevation, wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleMoisture(float wx, float wz) => SampleBilinear(Moisture, wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleTemperature(float wx, float wz) => SampleBilinear(Temperature, wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleRiverFlow(float wx, float wz) => SampleBilinear(RiverFlow, wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleWaterDepth(float wx, float wz) => SampleBilinear(WaterDepth, wx, wz);

        /// <summary>
        /// Samples the true Stage 5 water surface elevation (Elevation + WaterDepth)
        /// by averaging only over wet corners so dry hillsides are never smeared.
        /// </summary>
        public bool TrySampleWaterSurface(float wx, float wz, out float waterSurfaceElev)
        {
            float gx = (wx + WorldRadius) * _invCellSize;
            float gz = (wz + WorldRadius) * _invCellSize;

            if (gx <= 0f) gx = 0f;
            else if (gx >= _maxIndex) gx = _maxIndex - 0.0001f;

            if (gz <= 0f) gz = 0f;
            else if (gz >= _maxIndex) gz = _maxIndex - 0.0001f;

            int x0 = (int)gx;
            int z0 = (int)gz;
            int x1 = x0 + 1;
            int z1 = z0 + 1;
            if (x1 > _maxIndex) x1 = _maxIndex;
            if (z1 > _maxIndex) z1 = _maxIndex;

            float tx = gx - x0;
            float tz = gz - z0;

            int row0 = z0 * Resolution;
            int row1 = z1 * Resolution;

            float w00 = (1f - tx) * (1f - tz);
            float w10 = tx * (1f - tz);
            float w01 = (1f - tx) * tz;
            float w11 = tx * tz;

            float sumSurf = 0f;
            float sumWeight = 0f;

            int i00 = row0 + x0;
            if (WaterDepth[i00] >= 0.08f) { sumSurf += (Elevation[i00] + WaterDepth[i00]) * w00; sumWeight += w00; }

            int i10 = row0 + x1;
            if (WaterDepth[i10] >= 0.08f) { sumSurf += (Elevation[i10] + WaterDepth[i10]) * w10; sumWeight += w10; }

            int i01 = row1 + x0;
            if (WaterDepth[i01] >= 0.08f) { sumSurf += (Elevation[i01] + WaterDepth[i01]) * w01; sumWeight += w01; }

            int i11 = row1 + x1;
            if (WaterDepth[i11] >= 0.08f) { sumSurf += (Elevation[i11] + WaterDepth[i11]) * w11; sumWeight += w11; }

            if (sumWeight < 0.15f)
            {
                waterSurfaceElev = 0f;
                return false;
            }

            waterSurfaceElev = sumSurf / sumWeight;
            return true;
        }

        /// <summary>
        /// Samples terrain slope (rise / run, dimensionless) at world coordinates (wx, wz).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleSlope(float wx, float wz)
        {
            float step = CellSize;
            float hL = SampleElevation(wx - step, wz);
            float hR = SampleElevation(wx + step, wz);
            float hD = SampleElevation(wx, wz - step);
            float hU = SampleElevation(wx, wz + step);
            float dx = (hR - hL) / (2f * step);
            float dz = (hU - hD) / (2f * step);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte SampleBiomeId(float wx, float wz)
        {
            int ix = (int)((wx + WorldRadius) * _invCellSize + 0.5f);
            int iz = (int)((wz + WorldRadius) * _invCellSize + 0.5f);
            if (ix < 0) ix = 0;
            else if (ix > _maxIndex) ix = _maxIndex;
            if (iz < 0) iz = 0;
            else if (iz > _maxIndex) iz = _maxIndex;
            return BiomeId[iz * Resolution + ix];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public WorldBiome SampleBiome(float wx, float wz) => (WorldBiome)SampleBiomeId(wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public byte SampleRegionId(float wx, float wz)
        {
            int ix = (int)((wx + WorldRadius) * _invCellSize + 0.5f);
            int iz = (int)((wz + WorldRadius) * _invCellSize + 0.5f);
            if (ix < 0) ix = 0;
            else if (ix > _maxIndex) ix = _maxIndex;
            if (iz < 0) iz = 0;
            else if (iz > _maxIndex) iz = _maxIndex;
            return RegionId[iz * Resolution + ix];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleRegionBorderDist(float wx, float wz) => SampleBilinear(RegionBorderDist, wx, wz);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int SampleWatershedId(float wx, float wz)
        {
            int ix = (int)((wx + WorldRadius) * _invCellSize + 0.5f);
            int iz = (int)((wz + WorldRadius) * _invCellSize + 0.5f);
            if (ix < 0) ix = 0;
            else if (ix > _maxIndex) ix = _maxIndex;
            if (iz < 0) iz = 0;
            else if (iz > _maxIndex) iz = _maxIndex;
            return WatershedId[iz * Resolution + ix];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float SampleUpstreamArea(float wx, float wz)
        {
            int ix = (int)((wx + WorldRadius) * _invCellSize + 0.5f);
            int iz = (int)((wz + WorldRadius) * _invCellSize + 0.5f);
            if (ix < 0) ix = 0;
            else if (ix > _maxIndex) ix = _maxIndex;
            if (iz < 0) iz = 0;
            else if (iz > _maxIndex) iz = _maxIndex;
            return UpstreamArea[iz * Resolution + ix];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float SampleBilinear(float[] data, float wx, float wz)
        {
            float gx = (wx + WorldRadius) * _invCellSize;
            float gz = (wz + WorldRadius) * _invCellSize;

            if (gx <= 0f) gx = 0f;
            else if (gx >= _maxIndex) gx = _maxIndex - 0.0001f;

            if (gz <= 0f) gz = 0f;
            else if (gz >= _maxIndex) gz = _maxIndex - 0.0001f;

            int x0 = (int)gx;
            int z0 = (int)gz;
            int x1 = x0 + 1;
            int z1 = z0 + 1;
            if (x1 > _maxIndex) x1 = _maxIndex;
            if (z1 > _maxIndex) z1 = _maxIndex;

            float tx = gx - x0;
            float tz = gz - z0;

            int row0 = z0 * Resolution;
            int row1 = z1 * Resolution;

            float v00 = data[row0 + x0];
            float v10 = data[row0 + x1];
            float v01 = data[row1 + x0];
            float v11 = data[row1 + x1];

            float v0 = v00 + (v10 - v00) * tx;
            float v1 = v01 + (v11 - v01) * tx;
            return v0 + (v1 - v0) * tz;
        }
    }
}
