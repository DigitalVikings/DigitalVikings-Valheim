using System;

namespace VikingWorlds.WorldGen
{
    public sealed class WorldQualityReport
    {
        public bool Passed { get; internal set; }
        public double LandFractionInDisc { get; internal set; }
        public double MainOceanConnectivity { get; internal set; }
        public bool OriginIsMeadows { get; internal set; }
        public bool BlackForestNearSpawn { get; internal set; }
        public bool BiomesBalanced { get; internal set; }
        public bool PolarSeparated { get; internal set; }
        public double[] BiomePercentages { get; internal set; } = new double[9];
        public string FailureReason { get; internal set; } = string.Empty;
    }

    /// <summary>
    /// Evaluates generated <see cref="WorldMapData"/> against structural, hydrological,
    /// gameplay-viability, and biome-balance quality gates.
    /// </summary>
    public static class WorldQualityEvaluator
    {
        public static WorldQualityReport Evaluate(WorldMapData map)
        {
            int res = map.Resolution;
            int count = res * res;
            float radius = map.WorldRadius;
            float cellSize = map.CellSize;
            float seaLevel = map.SeaLevel;

            var report = new WorldQualityReport();

            // 1. Land fraction within r <= 10,000 m
            const float CalibRadiusSq = 10000f * 10000f;
            int discTotal = 0;
            int discLand = 0;
            int[] biomeCounts = new int[9];

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    byte b = map.BiomeId[idx];
                    if (b < 9) biomeCounts[b]++;

                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 <= CalibRadiusSq)
                    {
                        discTotal++;
                        if (map.Elevation[idx] > seaLevel) discLand++;
                    }
                }
            }

            report.LandFractionInDisc = discTotal > 0 ? (double)discLand / discTotal : 0.0;
            for (int b = 0; b < 9; b++)
            {
                report.BiomePercentages[b] = 100.0 * biomeCounts[b] / count;
            }

            // 2. Main sea-level ocean connectivity (>= 98%)
            report.MainOceanConnectivity = ComputeOceanConnectivity(map.Elevation, res, seaLevel);

            // 3. Starter island viability: (0,0) is Meadows, BlackForest within 1,500 m
            report.OriginIsMeadows = map.SampleBiome(0f, 0f) == WorldBiome.Meadows;
            report.BlackForestNearSpawn = HasBiomeWithinRadius(map, 1500f, WorldBiome.BlackForest);

            // 4. Biome balance bounds (% of total disc)
            double[] p = report.BiomePercentages;
            bool balanced =
                p[(int)WorldBiome.Meadows] >= 1.35 && p[(int)WorldBiome.Meadows] <= 3.5 &&
                p[(int)WorldBiome.BlackForest] >= 1.75 && p[(int)WorldBiome.BlackForest] <= 4.2 &&
                p[(int)WorldBiome.Swamp] >= 1.15 && p[(int)WorldBiome.Swamp] <= 3.0 &&
                p[(int)WorldBiome.Mountain] >= 0.95 && p[(int)WorldBiome.Mountain] <= 2.4 &&
                p[(int)WorldBiome.Plains] >= 1.20 && p[(int)WorldBiome.Plains] <= 3.2 &&
                p[(int)WorldBiome.Mistlands] >= 2.20 && p[(int)WorldBiome.Mistlands] <= 5.5 &&
                p[(int)WorldBiome.AshLands] >= 1.80 && p[(int)WorldBiome.AshLands] <= 4.8 &&
                p[(int)WorldBiome.DeepNorth] >= 1.80 && p[(int)WorldBiome.DeepNorth] <= 4.8;
            report.BiomesBalanced = balanced;

            // 5. Polar separation (AshLands and DeepNorth separated from mid-world)
            report.PolarSeparated =
                IsPolarSeparated(map.Elevation, res, radius, cellSize, seaLevel, isNorth: true) &&
                IsPolarSeparated(map.Elevation, res, radius, cellSize, seaLevel, isNorth: false);

            bool landOk = report.LandFractionInDisc >= 0.24 && report.LandFractionInDisc <= 0.28;
            bool oceanOk = report.MainOceanConnectivity >= 0.98;

            report.Passed = landOk && oceanOk && report.OriginIsMeadows && report.BlackForestNearSpawn && report.BiomesBalanced && report.PolarSeparated;
            if (!report.Passed)
            {
                if (!landOk) report.FailureReason = $"LandFraction={report.LandFractionInDisc:P1}";
                else if (!oceanOk) report.FailureReason = $"OceanConn={report.MainOceanConnectivity:P1}";
                else if (!report.OriginIsMeadows) report.FailureReason = $"Origin={map.SampleBiome(0f, 0f)}";
                else if (!report.BlackForestNearSpawn) report.FailureReason = "NoBlackForestNearSpawn";
                else if (!report.PolarSeparated) report.FailureReason = "PolarBridged";
                else report.FailureReason = "BiomeBalance";
            }

            return report;
        }

        private static double ComputeOceanConnectivity(float[] elevation, int res, float seaLevel)
        {
            int count = res * res;
            bool[] visited = new bool[count];
            int[] queue = new int[count];
            int head = 0;
            int tail = 0;
            int totalOcean = 0;

            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                bool edgeZ = gz == 0 || gz == res - 1;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    if (elevation[idx] <= seaLevel)
                    {
                        totalOcean++;
                        if (edgeZ || gx == 0 || gx == res - 1)
                        {
                            visited[idx] = true;
                            queue[tail++] = idx;
                        }
                    }
                }
            }

            while (head < tail)
            {
                int cur = queue[head++];
                int cx = cur % res;
                int cz = cur / res;

                if (cx > 0) { int n = cur - 1; if (!visited[n] && elevation[n] <= seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cx < res - 1) { int n = cur + 1; if (!visited[n] && elevation[n] <= seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cz > 0) { int n = cur - res; if (!visited[n] && elevation[n] <= seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cz < res - 1) { int n = cur + res; if (!visited[n] && elevation[n] <= seaLevel) { visited[n] = true; queue[tail++] = n; } }
            }

            return totalOcean > 0 ? (double)tail / totalOcean : 1.0;
        }

        private static bool HasBiomeWithinRadius(WorldMapData map, float maxDist, WorldBiome target)
        {
            int res = map.Resolution;
            float radius = map.WorldRadius;
            float cellSize = map.CellSize;
            float maxDistSq = maxDist * maxDist;
            int center = res / 2;
            int span = (int)Math.Ceiling(maxDist / cellSize) + 1;
            int minG = Math.Max(0, center - span);
            int maxG = Math.Min(res - 1, center + span);

            for (int gz = minG; gz <= maxG; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = minG; gx <= maxG; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz * wz <= maxDistSq && map.BiomeId[row + gx] == (byte)target)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsPolarSeparated(float[] elevation, int res, float radius, float cellSize, float seaLevel, bool isNorth)
        {
            int count = res * res;
            bool[] visited = new bool[count];
            int[] queue = new int[count];
            int head = 0;
            int tail = 0;

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                if (isNorth ? wz <= 6350f : wz >= -6350f) continue;

                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    if (elevation[idx] > seaLevel)
                    {
                        visited[idx] = true;
                        queue[tail++] = idx;
                    }
                }
            }

            while (head < tail)
            {
                int cur = queue[head++];
                int cx = cur % res;
                int cz = cur / res;
                float wz = -radius + cz * cellSize;
                if (isNorth ? wz < 5250f : wz > -5250f) return false;

                if (cx > 0) { int n = cur - 1; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cx < res - 1) { int n = cur + 1; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cz > 0) { int n = cur - res; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                if (cz < res - 1) { int n = cur + res; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
            }

            return true;
        }
    }
}
