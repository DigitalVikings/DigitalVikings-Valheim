using System;
using System.Collections.Generic;

namespace VikingWorlds.WorldGen.Passes
{
    internal static class LandmassFixups
    {
        public static void Execute(float[] elevation, WorldMapConfig config, WorldGenTimings? timings, int seed = 0)
        {
            int res = config.Resolution;
            float radius = config.WorldRadius;
            float cellSize = (radius * 2f) / (res - 1);
            float seaLevel = config.SeaLevel;

            if (config.EnforceSafeSpawn)
            {
                EnforceSpawnSafety(elevation, res, radius, cellSize, seaLevel, config.SpawnSafeRadius);
            }
            if (config.EnforcePolarMoats)
            {
                float moatDepth = Math.Max(10f, config.StraitDepth + 2f);
                CarveWarpedMoatArc(elevation, res, radius, cellSize, seaLevel, seed, isNorth: true, config.PolarMoatDistance, config.PolarMoatWidth, config.PolarMoatWarp, moatDepth, timings);
                CarveWarpedMoatArc(elevation, res, radius, cellSize, seaLevel, seed, isNorth: false, config.PolarMoatDistance, config.PolarMoatWidth, config.PolarMoatWarp, moatDepth, timings);
            }
            if (config.SplitLargeContinents)
            {
                RemoveSmallIslands(elevation, res, seaLevel, config.MinIslandCells, config.StraitDepth);
            }
            if (config.EnforceOceanConnectivity)
            {
                EnsureAllSeasConnected(elevation, res, seaLevel, minStraitCells: 40, fillTinyPuddles: true, config.StraitHalfWidth, config.StraitDepth, cellSize, timings);
            }
        }

        private static void CalibrateLandFraction(
            float[] elevation,
            int res,
            float radius,
            float cellSize,
            float seaLevel,
            float targetLandFraction,
            WorldGenTimings? timings)
        {
            const float CalibRadiusSq = 10000f * 10000f;
            int totalInDisc = 0;
            int landInDisc = 0;

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 <= CalibRadiusSq)
                    {
                        totalInDisc++;
                        if (elevation[row + gx] > seaLevel)
                        {
                            landInDisc++;
                        }
                    }
                }
            }

            if (totalInDisc == 0) return;

            float frac = (float)landInDisc / totalInDisc;
            float targetFrac = FastNoise.Clamp(targetLandFraction, 0.12f, 0.65f);
            if (Math.Abs(frac - targetFrac) <= 0.018f)
            {
                return;
            }

            // Binary search elevation offset targeting TargetLandFraction within r <= 10,000 m
            float lo = -26f;
            float hi = 26f;
            float bestOffset = 0f;

            for (int iter = 0; iter < 12; iter++)
            {
                float mid = (lo + hi) * 0.5f;
                int count = 0;

                for (int gz = 0; gz < res; gz++)
                {
                    float wz = -radius + gz * cellSize;
                    float wz2 = wz * wz;
                    int row = gz * res;
                    for (int gx = 0; gx < res; gx++)
                    {
                        float wx = -radius + gx * cellSize;
                        if (wx * wx + wz2 <= CalibRadiusSq)
                        {
                            if (elevation[row + gx] + mid > seaLevel)
                            {
                                count++;
                            }
                        }
                    }
                }

                float midFrac = (float)count / totalInDisc;
                bestOffset = mid;
                if (midFrac < targetFrac)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid;
                }
            }

            float edgeStart = radius * 0.90f;
            float edgeEnd = radius * 0.99f;

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    float dist = (float)Math.Sqrt(wx * wx + wz2);
                    float edgeAtten = 1f - FastNoise.SmoothStep(edgeStart, edgeEnd, dist);
                    elevation[row + gx] += bestOffset * edgeAtten;
                }
            }

            if (timings != null) timings.LandCalibrated = true;
        }

        private static void EnforceSpawnSafety(
            float[] elevation,
            int res,
            float radius,
            float cellSize,
            float seaLevel,
            float spawnSafeRadius)
        {
            float safeRadius = Math.Max(80f, spawnSafeRadius);
            float targetElev = seaLevel + 12.0f;
            int center = res / 2;
            int span = (int)Math.Ceiling((safeRadius + 20f) / cellSize) + 1;
            int minG = Math.Max(0, center - span);
            int maxG = Math.Min(res - 1, center + span);

            for (int gz = minG; gz <= maxG; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = minG; gx <= maxG; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    float dist = (float)Math.Sqrt(wx * wx + wz * wz);
                    if (dist >= safeRadius) continue;

                    float t = 1f - FastNoise.SmoothStep(safeRadius * 0.40f, safeRadius, dist);
                    int idx = row + gx;
                    float cur = elevation[idx];
                    float clamped = FastNoise.Clamp(cur, seaLevel + 8f, seaLevel + 16f);
                    elevation[idx] = FastNoise.Lerp(cur, FastNoise.Lerp(clamped, targetElev, 0.50f), t);
                }
            }
        }

        internal static void EnsureAllSeasConnected(
            float[] elevation,
            int res,
            float seaLevel,
            int minStraitCells,
            bool fillTinyPuddles,
            float straitHalfWidth,
            float straitDepth,
            float cellSize,
            WorldGenTimings? timings)
        {
            int count = res * res;
            int[] comp = new int[count];
            for (int i = 0; i < count; i++) comp[i] = -1;

            int[] queue = new int[count];
            int head = 0;
            int tail = 0;

            // Seed main outer ocean (comp = 0) from grid boundaries
            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                bool edgeZ = gz == 0 || gz == res - 1;
                for (int gx = 0; gx < res; gx++)
                {
                    if (!edgeZ && gx != 0 && gx != res - 1) continue;
                    int idx = row + gx;
                    if (elevation[idx] <= seaLevel && comp[idx] == -1)
                    {
                        comp[idx] = 0;
                        queue[tail++] = idx;
                    }
                }
            }

            FloodOceanBfs(elevation, res, seaLevel, comp, queue, ref head, ref tail, compId: 0);

            int nextCompId = 1;
            for (int start = 0; start < count; start++)
            {
                if (elevation[start] > seaLevel || comp[start] != -1) continue;

                head = 0;
                tail = 0;
                comp[start] = nextCompId;
                queue[tail++] = start;
                FloodOceanBfs(elevation, res, seaLevel, comp, queue, ref head, ref tail, nextCompId);

                if (tail >= minStraitCells)
                {
                    if (CarveLowestSaddleChannel(elevation, res, seaLevel, queue, tail, idx => comp[idx] == 0, straitHalfWidth, straitDepth, cellSize, comp))
                    {
                        for (int i = 0; i < tail; i++)
                        {
                            comp[queue[i]] = 0;
                        }
                        if (timings != null) timings.OceanStraitsCarved++;
                    }
                }
                else if (fillTinyPuddles)
                {
                    for (int i = 0; i < tail; i++)
                    {
                        elevation[queue[i]] = seaLevel + 0.35f;
                    }
                }

                nextCompId++;
            }
        }

        private static void FloodOceanBfs(
            float[] elevation,
            int res,
            float seaLevel,
            int[] comp,
            int[] queue,
            ref int head,
            ref int tail,
            int compId)
        {
            while (head < tail)
            {
                int cur = queue[head++];
                int cx = cur % res;
                int cz = cur / res;

                if (cx > 0)
                {
                    int n = cur - 1;
                    if (comp[n] == -1 && elevation[n] <= seaLevel) { comp[n] = compId; queue[tail++] = n; }
                }
                if (cx < res - 1)
                {
                    int n = cur + 1;
                    if (comp[n] == -1 && elevation[n] <= seaLevel) { comp[n] = compId; queue[tail++] = n; }
                }
                if (cz > 0)
                {
                    int n = cur - res;
                    if (comp[n] == -1 && elevation[n] <= seaLevel) { comp[n] = compId; queue[tail++] = n; }
                }
                if (cz < res - 1)
                {
                    int n = cur + res;
                    if (comp[n] == -1 && elevation[n] <= seaLevel) { comp[n] = compId; queue[tail++] = n; }
                }
            }
        }

        private static bool CarveLowestSaddleChannel(
            float[] elevation,
            int res,
            float seaLevel,
            int[] startCells,
            int startCount,
            Func<int, bool> isTarget,
            float halfWidth,
            float depth,
            float cellSize,
            int[]? markCompZero = null)
        {
            int count = res * res;
            float[] distCost = new float[count];
            int[] parent = new int[count];
            for (int i = 0; i < count; i++)
            {
                distCost[i] = float.MaxValue;
                parent[i] = -1;
            }

            var heap = new CostHeap(Math.Max(1024, startCount));
            for (int i = 0; i < startCount; i++)
            {
                int idx = startCells[i];
                distCost[idx] = 0f;
                heap.Push(0f, idx);
            }

            int targetIdx = -1;
            int maxExpansions = 200_000;
            int expansions = 0;

            while (heap.Count > 0 && expansions++ < maxExpansions)
            {
                heap.Pop(out float curCost, out int cur);
                if (curCost > distCost[cur]) continue;

                if (isTarget(cur))
                {
                    targetIdx = cur;
                    break;
                }

                int cx = cur % res;
                int cz = cur / res;

                TryStep(cur - 1, cur, cx > 0);
                TryStep(cur + 1, cur, cx < res - 1);
                TryStep(cur - res, cur, cz > 0);
                TryStep(cur + res, cur, cz < res - 1);

                void TryStep(int nIdx, int prevIdx, bool inBounds)
                {
                    if (!inBounds) return;
                    int nx = nIdx % res;
                    int nz = nIdx / res;
                    float landAbove = Math.Max(0f, elevation[nIdx] - seaLevel);
                    // Slight spatial noise perturbation encourages naturally meandering saddle paths
                    float wiggleCost = (FastNoise.Simplex2D(nx * 0.055f, nz * 0.055f, 991) * 0.5f + 0.5f) * 0.22f;
                    float stepCost = curCost + 0.14f + wiggleCost + landAbove * landAbove * 0.25f;
                    if (stepCost < distCost[nIdx])
                    {
                        distCost[nIdx] = stepCost;
                        parent[nIdx] = prevIdx;
                        heap.Push(stepCost, nIdx);
                    }
                }
            }

            if (targetIdx < 0) return false;

            // Backtrack and carve a deep, wide, organically meandering fjord channel
            int radCells = Math.Clamp((int)Math.Ceiling(halfWidth / Math.Max(1f, cellSize)), 2, 10);
            int walk = targetIdx;
            int stepIdx = 0;
            while (walk >= 0)
            {
                int baseX = walk % res;
                int baseZ = walk / res;
                float jx = FastNoise.Simplex2D(baseX * 0.09f, stepIdx * 0.14f, 1301) * 1.4f;
                float jz = FastNoise.Simplex2D(stepIdx * 0.14f, baseZ * 0.09f, 2609) * 1.4f;
                int wx = Math.Clamp((int)(baseX + jx + 0.5f), 0, res - 1);
                int wz = Math.Clamp((int)(baseZ + jz + 0.5f), 0, res - 1);

                CarveChannelDisc(elevation, res, seaLevel, wx, wz, radCells, depth, markCompZero);
                walk = parent[walk];
                stepIdx++;
            }

            return true;
        }

        private static void CarveChannelDisc(
            float[] elevation,
            int res,
            float seaLevel,
            int centerX,
            int centerZ,
            int radCells,
            float depth,
            int[]? markCompZero = null)
        {
            for (int dz = -radCells; dz <= radCells; dz++)
            {
                int nz = centerZ + dz;
                if ((uint)nz >= (uint)res) continue;
                int nRow = nz * res;
                for (int dx = -radCells; dx <= radCells; dx++)
                {
                    int nx = centerX + dx;
                    if ((uint)nx >= (uint)res) continue;
                    float dNorm = (float)Math.Sqrt(dx * dx + dz * dz) / radCells;
                    if (dNorm > 1f) continue;

                    float profile = 1f - FastNoise.SmoothStep(0.50f, 1.0f, dNorm);
                    float targetDepth = seaLevel - depth * profile;
                    int nIdx = nRow + nx;

                    if (dNorm <= 0.72f)
                    {
                        if (elevation[nIdx] > targetDepth)
                        {
                            elevation[nIdx] = targetDepth;
                        }
                    }
                    else
                    {
                        elevation[nIdx] = Math.Min(elevation[nIdx], FastNoise.Lerp(elevation[nIdx], targetDepth, profile));
                    }

                    if (markCompZero != null && elevation[nIdx] <= seaLevel)
                    {
                        markCompZero[nIdx] = 0;
                    }
                }
            }
        }

        private static void RemoveSmallIslands(
            float[] elevation,
            int res,
            float seaLevel,
            int minIslandCells,
            float straitDepth)
        {
            if (minIslandCells <= 0 || res < 8) return;

            int count = res * res;
            bool[] visited = new bool[count];
            int[] queue = new int[count];
            float sinkDepth = seaLevel - Math.Max(2.5f, straitDepth * 0.5f);

            for (int start = 0; start < count; start++)
            {
                if (visited[start] || elevation[start] <= seaLevel) continue;

                int head = 0;
                int tail = 0;
                visited[start] = true;
                queue[tail++] = start;

                while (head < tail)
                {
                    int cur = queue[head++];
                    int cx = cur % res;
                    int cz = cur / res;
                    if (cx > 0) { int n = cur - 1; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                    if (cx < res - 1) { int n = cur + 1; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                    if (cz > 0) { int n = cur - res; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                    if (cz < res - 1) { int n = cur + res; if (!visited[n] && elevation[n] > seaLevel) { visited[n] = true; queue[tail++] = n; } }
                }

                if (tail < minIslandCells)
                {
                    for (int i = 0; i < tail; i++)
                    {
                        elevation[queue[i]] = sinkDepth;
                    }
                }
            }
        }

        public static float ComputePolarCoord(float wx, float wz, float radius, int seed, bool isNorth, float moatWarp)
        {
            float absWz = Math.Abs(wz);
            float xNorm = wx / radius;
            float arcCurve = xNorm * xNorm * 1100f;
            float warpSeedOffset = isNorth ? 17.3f : -29.1f;
            int noiseSeed = seed + (isNorth ? 4111 : 5227);
            float warp = moatWarp > 1f
                ? FastNoise.Fbm(wx * 0.00028f + warpSeedOffset, wz * 0.00018f, noiseSeed, octaves: 3) * moatWarp
                : 0f;
            return absWz + arcCurve + warp;
        }

        private static void CarveWarpedMoatArc(
            float[] elevation,
            int res,
            float radius,
            float cellSize,
            float seaLevel,
            int seed,
            bool isNorth,
            float centerDist,
            float moatWidth,
            float moatWarp,
            float moatDepth,
            WorldGenTimings? timings)
        {
            float halfW = Math.Max(100f, moatWidth * 0.5f);
            bool carvedAny = false;

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                if (isNorth ? wz <= 0f : wz >= 0f) continue;

                int row = gz * res;

                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    float polarCoord = ComputePolarCoord(wx, wz, radius, seed, isNorth, moatWarp);
                    float distFromCenter = Math.Abs(polarCoord - centerDist);

                    if (distFromCenter < halfW)
                    {
                        float band = 1f - FastNoise.SmoothStep(halfW * 0.40f, halfW, distFromCenter);
                        float target = seaLevel - moatDepth * band;
                        int idx = row + gx;
                        if (elevation[idx] > target)
                        {
                            elevation[idx] = Math.Min(elevation[idx], FastNoise.Lerp(elevation[idx], target, band));
                            carvedAny = true;
                        }
                    }
                }
            }

            if (carvedAny && timings != null) timings.PolarGapsCarved++;
        }

        private struct HeapItem
        {
            public float Cost;
            public int Index;
        }

        private sealed class CostHeap
        {
            private HeapItem[] _items;
            public int Count { get; private set; }

            public CostHeap(int capacity)
            {
                _items = new HeapItem[Math.Max(64, capacity)];
            }

            public void Push(float cost, int index)
            {
                if (Count == _items.Length)
                {
                    Array.Resize(ref _items, _items.Length * 2);
                }

                int i = Count++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_items[p].Cost <= cost) break;
                    _items[i] = _items[p];
                    i = p;
                }
                _items[i] = new HeapItem { Cost = cost, Index = index };
            }

            public void Pop(out float cost, out int index)
            {
                HeapItem root = _items[0];
                cost = root.Cost;
                index = root.Index;

                int last = --Count;
                if (last > 0)
                {
                    HeapItem item = _items[last];
                    int i = 0;
                    int half = last >> 1;
                    while (i < half)
                    {
                        int c = (i << 1) + 1;
                        int r = c + 1;
                        if (r < last && _items[r].Cost < _items[c].Cost) c = r;
                        if (_items[c].Cost >= item.Cost) break;
                        _items[i] = _items[c];
                        i = c;
                    }
                    _items[i] = item;
                }
            }
        }
    }
}
