using System;
using System.Diagnostics;

namespace VikingWorlds.WorldGen.Passes
{
    /// <summary>
    /// Fast SLIC-style superpixel biome classifier with physical suitability scoring,
    /// whole-superpixel quota/balance control, and starter BlackForest guarantee.
    /// </summary>
    public sealed class SuperpixelBiomeClassifier : IBiomeClassifier
    {
        private const int DefaultSpacing = 19;
        private const int SlicIterations = 3;
        private const float Disqualified = -1e9f;

        public void Classify(
            float[] elevation,
            float[] moisture,
            float[] temperature,
            byte[] biomeId,
            int seed,
            WorldMapConfig config,
            WorldGenTimings? timings = null)
        {
            var slicSw = Stopwatch.StartNew();

            int spacing = Math.Max(6, Math.Min(48, config.SuperpixelSpacing > 0 ? config.SuperpixelSpacing : DefaultSpacing));
            int res = config.Resolution;
            int count = res * res;
            float radius = config.WorldRadius;
            float cellSize = (radius * 2f) / (res - 1);
            float invTwoCell = 1f / (2f * cellSize);
            float seaLevel = config.SeaLevel;

            // 1. Precompute slope and apply strict Ocean gate
            float[] slope = new float[count];
            int[] labels = new int[count];

            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                int zPrev = gz > 0 ? gz - 1 : 0;
                int zNext = gz < res - 1 ? gz + 1 : res - 1;

                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    if (elevation[idx] <= seaLevel)
                    {
                        biomeId[idx] = (byte)WorldBiome.Ocean;
                        labels[idx] = -2;
                        continue;
                    }

                    labels[idx] = -1;
                    int xPrev = gx > 0 ? gx - 1 : 0;
                    int xNext = gx < res - 1 ? gx + 1 : res - 1;
                    float dx = (elevation[row + xNext] - elevation[row + xPrev]) * invTwoCell;
                    float dz = (elevation[zNext * res + gx] - elevation[zPrev * res + gx]) * invTwoCell;
                    slope[idx] = (float)Math.Sqrt(dx * dx + dz * dz);
                }
            }

            // 2. Seed SLIC cluster centers on a jittered grid over land
            int gridDim = (res + spacing - 1) / spacing;
            int maxClusters = gridDim * gridDim;

            float[] cX = new float[maxClusters];
            float[] cZ = new float[maxClusters];
            float[] cElev = new float[maxClusters];
            float[] cMoist = new float[maxClusters];
            float[] cTemp = new float[maxClusters];
            int clusterCount = 0;

            int halfS = spacing / 2;
            for (int bz = 0; bz < gridDim; bz++)
            {
                for (int bx = 0; bx < gridDim; bx++)
                {
                    uint h = Hash(bx, bz, seed + 8191);
                    int jx = (int)(((h & 0xFFu) / 255f - 0.5f) * (spacing * 0.6f));
                    int jz = (int)((((h >> 8) & 0xFFu) / 255f - 0.5f) * (spacing * 0.6f));

                    int sx = ClampInt(bx * spacing + halfS + jx, 1, res - 2);
                    int sz = ClampInt(bz * spacing + halfS + jz, 1, res - 2);
                    int sIdx = sz * res + sx;

                    if (elevation[sIdx] <= seaLevel)
                    {
                        int bestIdx = -1;
                        int bestD2 = int.MaxValue;
                        int minX = Math.Max(0, sx - halfS);
                        int maxX = Math.Min(res - 1, sx + halfS);
                        int minZ = Math.Max(0, sz - halfS);
                        int maxZ = Math.Min(res - 1, sz + halfS);

                        for (int nz = minZ; nz <= maxZ; nz++)
                        {
                            int nRow = nz * res;
                            for (int nx = minX; nx <= maxX; nx++)
                            {
                                int nIdx = nRow + nx;
                                if (elevation[nIdx] > seaLevel)
                                {
                                    int d2 = (nx - sx) * (nx - sx) + (nz - sz) * (nz - sz);
                                    if (d2 < bestD2)
                                    {
                                        bestD2 = d2;
                                        bestIdx = nIdx;
                                    }
                                }
                            }
                        }

                        if (bestIdx < 0) continue;
                        sIdx = bestIdx;
                        sx = sIdx % res;
                        sz = sIdx / res;
                    }

                    cX[clusterCount] = sx;
                    cZ[clusterCount] = sz;
                    cElev[clusterCount] = elevation[sIdx];
                    cMoist[clusterCount] = moisture[sIdx];
                    cTemp[clusterCount] = temperature[sIdx];
                    clusterCount++;
                }
            }

            if (clusterCount == 0)
            {
                slicSw.Stop();
                if (timings != null) timings.SlicMs = slicSw.Elapsed.TotalMilliseconds;
                return;
            }

            // 3. Run SLIC local-window iterations
            float[] bestDist = new float[count];
            float[] sumX = new float[clusterCount];
            float[] sumZ = new float[clusterCount];
            float[] sumElev = new float[clusterCount];
            float[] sumMoist = new float[clusterCount];
            float[] sumTemp = new float[clusterCount];
            int[] counts = new int[clusterCount];

            float invSSq = 1f / (spacing * spacing);
            const float InvElevScale = 1f / 26f;
            const float InvMoistScale = 1f / 0.22f;
            const float InvTempScale = 1f / 0.22f;

            for (int iter = 0; iter < SlicIterations; iter++)
            {
                for (int i = 0; i < count; i++)
                {
                    if (labels[i] != -2)
                    {
                        bestDist[i] = float.MaxValue;
                    }
                }

                for (int k = 0; k < clusterCount; k++)
                {
                    int cxInt = (int)(cX[k] + 0.5f);
                    int czInt = (int)(cZ[k] + 0.5f);
                    int minX = Math.Max(0, cxInt - spacing);
                    int maxX = Math.Min(res - 1, cxInt + spacing);
                    int minZ = Math.Max(0, czInt - spacing);
                    int maxZ = Math.Min(res - 1, czInt + spacing);

                    float kx = cX[k];
                    float kz = cZ[k];
                    float ke = cElev[k];
                    float km = cMoist[k];
                    float kt = cTemp[k];

                    for (int gz = minZ; gz <= maxZ; gz++)
                    {
                        int row = gz * res;
                        float dz = gz - kz;
                        float dz2 = dz * dz;

                        for (int gx = minX; gx <= maxX; gx++)
                        {
                            int idx = row + gx;
                            if (labels[idx] == -2) continue;

                            float dx = gx - kx;
                            float dSpatial = (dx * dx + dz2) * invSSq;
                            float dElev = (elevation[idx] - ke) * InvElevScale;
                            float dMoist = (moisture[idx] - km) * InvMoistScale;
                            float dTemp = (temperature[idx] - kt) * InvTempScale;

                            float d = dSpatial + dElev * dElev * 1.6f + dMoist * dMoist * 0.8f + dTemp * dTemp * 0.8f;
                            if (d < bestDist[idx])
                            {
                                bestDist[idx] = d;
                                labels[idx] = k;
                            }
                        }
                    }
                }

                if (iter < SlicIterations - 1)
                {
                    Array.Clear(sumX, 0, clusterCount);
                    Array.Clear(sumZ, 0, clusterCount);
                    Array.Clear(sumElev, 0, clusterCount);
                    Array.Clear(sumMoist, 0, clusterCount);
                    Array.Clear(sumTemp, 0, clusterCount);
                    Array.Clear(counts, 0, clusterCount);

                    for (int gz = 0; gz < res; gz++)
                    {
                        int row = gz * res;
                        for (int gx = 0; gx < res; gx++)
                        {
                            int idx = row + gx;
                            int k = labels[idx];
                            if (k >= 0)
                            {
                                sumX[k] += gx;
                                sumZ[k] += gz;
                                sumElev[k] += elevation[idx];
                                sumMoist[k] += moisture[idx];
                                sumTemp[k] += temperature[idx];
                                counts[k]++;
                            }
                        }
                    }

                    for (int k = 0; k < clusterCount; k++)
                    {
                        int c = counts[k];
                        if (c > 0)
                        {
                            float invC = 1f / c;
                            cX[k] = sumX[k] * invC;
                            cZ[k] = sumZ[k] * invC;
                            cElev[k] = sumElev[k] * invC;
                            cMoist[k] = sumMoist[k] * invC;
                            cTemp[k] = sumTemp[k] * invC;
                        }
                    }
                }
            }

            // 4. Nearest-cluster propagation for any unassigned land pixels
            for (int pass = 0; pass < 4; pass++)
            {
                bool anyChanged = false;
                for (int gz = 1; gz < res - 1; gz++)
                {
                    int row = gz * res;
                    for (int gx = 1; gx < res - 1; gx++)
                    {
                        int idx = row + gx;
                        if (labels[idx] != -1) continue;

                        int n = labels[idx - 1];
                        if (n < 0) n = labels[idx + 1];
                        if (n < 0) n = labels[idx - res];
                        if (n < 0) n = labels[idx + res];
                        if (n >= 0)
                        {
                            labels[idx] = n;
                            anyChanged = true;
                        }
                    }
                }
                if (!anyChanged) break;
            }

            slicSw.Stop();
            if (timings != null) timings.SlicMs = slicSw.Elapsed.TotalMilliseconds;

            // 5. Aggregate physical properties per superpixel and compute physical suitability scores
            Array.Clear(sumX, 0, clusterCount);
            Array.Clear(sumZ, 0, clusterCount);
            Array.Clear(sumElev, 0, clusterCount);
            Array.Clear(sumMoist, 0, clusterCount);
            Array.Clear(sumTemp, 0, clusterCount);
            Array.Clear(counts, 0, clusterCount);
            float[] sumSlope = new float[clusterCount];

            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    int k = labels[idx];
                    if (k >= 0)
                    {
                        sumX[k] += gx;
                        sumZ[k] += gz;
                        sumElev[k] += elevation[idx];
                        sumMoist[k] += moisture[idx];
                        sumTemp[k] += temperature[idx];
                        sumSlope[k] += slope[idx];
                        counts[k]++;
                    }
                }
            }

            float[] scores = new float[clusterCount * 9];
            float[] clusterDist = new float[clusterCount];
            byte[] clusterBiome = new byte[clusterCount];
            bool[] clusterLocked = new bool[clusterCount];
            int[] biomeCells = new int[9];

            for (int k = 0; k < clusterCount; k++)
            {
                int c = counts[k];
                if (c == 0) continue;

                float invC = 1f / c;
                float wx = -radius + (sumX[k] * invC) * cellSize;
                float wz = -radius + (sumZ[k] * invC) * cellSize;
                float dist = (float)Math.Sqrt(wx * wx + wz * wz);
                clusterDist[k] = dist;

                ComputeSuitabilityScores(
                    wx,
                    wz,
                    dist,
                    sumElev[k] * invC,
                    sumMoist[k] * invC,
                    sumTemp[k] * invC,
                    sumSlope[k] * invC,
                    seaLevel,
                    seed,
                    config,
                    scores,
                    k * 9);

                // Lock immediate spawn superpixel to Meadows
                if (dist < 240f)
                {
                    clusterBiome[k] = (byte)WorldBiome.Meadows;
                    clusterLocked[k] = true;
                    biomeCells[(byte)WorldBiome.Meadows] += c;
                    continue;
                }

                byte bestB = (byte)WorldBiome.BlackForest;
                float bestScore = Disqualified;
                int sOff = k * 9;
                for (byte b = 1; b <= (byte)WorldBiome.DeepNorth; b++)
                {
                    if (scores[sOff + b] > bestScore)
                    {
                        bestScore = scores[sOff + b];
                        bestB = b;
                    }
                }

                clusterBiome[k] = bestB;
                if (bestB == (byte)WorldBiome.AshLands || bestB == (byte)WorldBiome.DeepNorth)
                {
                    clusterLocked[k] = true;
                }
                biomeCells[bestB] += c;
            }

            // 6. Whole-superpixel quota/balance control
            if (config.EnableQuotaControl)
            {
                ApplyQuotaControl(clusterCount, counts, scores, clusterBiome, clusterLocked, biomeCells, config);
            }

            // 7. Ensure Starter Island (<= 1,500 m) has BlackForest access
            EnsureStarterBlackForest(clusterCount, counts, clusterDist, scores, clusterBiome, clusterLocked, timings);

            // 8. Assign biome IDs to all land pixels
            Span<float> ptScores = stackalloc float[9];
            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    int k = labels[idx];
                    if (k == -2) continue;

                    if (k >= 0)
                    {
                        biomeId[idx] = clusterBiome[k];
                    }
                    else
                    {
                        float wx = -radius + gx * cellSize;
                        float dist = (float)Math.Sqrt(wx * wx + wz * wz);
                        ComputeSuitabilityScoresArr(wx, wz, dist, elevation[idx], moisture[idx], temperature[idx], slope[idx], seaLevel, seed, config, ptScores);
                        byte bestB = (byte)WorldBiome.Meadows;
                        float bestS = Disqualified;
                        for (byte b = 1; b <= (byte)WorldBiome.DeepNorth; b++)
                        {
                            if (ptScores[b] > bestS) { bestS = ptScores[b]; bestB = b; }
                        }
                        biomeId[idx] = bestB;
                    }
                }
            }
        }

        private static void ApplyQuotaControl(
            int clusterCount,
            int[] counts,
            float[] scores,
            byte[] clusterBiome,
            bool[] clusterLocked,
            int[] biomeCells,
            WorldMapConfig config)
        {
            int nonPolarLand = 0;
            for (byte b = 1; b <= (byte)WorldBiome.Mistlands; b++)
            {
                nonPolarLand += biomeCells[b];
            }
            if (nonPolarLand == 0) return;

            float[] weights = config.BiomeWeights;
            float sumW = 0f;
            for (int i = 0; i < 6; i++)
            {
                sumW += Math.Max(0.05f, weights[i]);
            }

            // Dynamic min/max quotas relative to actual non-polar land cells
            Span<int> minCells = stackalloc int[9];
            Span<int> maxCells = stackalloc int[9];
            for (byte b = 1; b <= (byte)WorldBiome.Mistlands; b++)
            {
                float share = Math.Max(0.05f, weights[b - 1]) / sumW;
                minCells[b] = (int)(nonPolarLand * share * 0.72f);
                maxCells[b] = (int)(nonPolarLand * share * 1.28f);
            }

            // Step A: Cap over-represented biomes by converting borderline superpixels to next-best valid biome
            for (int iter = 0; iter < 120; iter++)
            {
                byte overBiome = 0;
                int maxExcess = 0;
                for (byte b = 1; b <= (byte)WorldBiome.Mistlands; b++)
                {
                    int excess = biomeCells[b] - maxCells[b];
                    if (excess > maxExcess)
                    {
                        maxExcess = excess;
                        overBiome = b;
                    }
                }
                if (overBiome == 0) break;

                int bestK = -1;
                byte bestTarget = 0;
                float smallestMargin = float.MaxValue;

                for (int k = 0; k < clusterCount; k++)
                {
                    if (clusterLocked[k] || counts[k] == 0 || clusterBiome[k] != overBiome) continue;
                    int sOff = k * 9;
                    float curScore = scores[sOff + overBiome];

                    for (byte alt = 1; alt <= (byte)WorldBiome.Mistlands; alt++)
                    {
                        if (alt == overBiome) continue;
                        if (biomeCells[alt] + counts[k] > maxCells[alt]) continue;
                        float altScore = scores[sOff + alt];
                        if (altScore <= -1e6f) continue;

                        float margin = curScore - altScore;
                        if (margin < smallestMargin)
                        {
                            smallestMargin = margin;
                            bestK = k;
                            bestTarget = alt;
                        }
                    }
                }

                if (bestK < 0) break;

                biomeCells[overBiome] -= counts[bestK];
                biomeCells[bestTarget] += counts[bestK];
                clusterBiome[bestK] = bestTarget;
            }

            // Step B: Boost under-represented biomes from surplus biomes
            for (int iter = 0; iter < 120; iter++)
            {
                byte underBiome = 0;
                int maxDeficit = 0;
                for (byte b = 1; b <= (byte)WorldBiome.Mistlands; b++)
                {
                    int deficit = minCells[b] - biomeCells[b];
                    if (deficit > maxDeficit)
                    {
                        maxDeficit = deficit;
                        underBiome = b;
                    }
                }
                if (underBiome == 0) break;

                int bestK = -1;
                float smallestPenalty = float.MaxValue;

                for (int k = 0; k < clusterCount; k++)
                {
                    if (clusterLocked[k] || counts[k] == 0) continue;
                    byte curB = clusterBiome[k];
                    if (curB == underBiome) continue;
                    if (biomeCells[curB] - counts[k] < minCells[curB]) continue;

                    int sOff = k * 9;
                    float targetScore = scores[sOff + underBiome];
                    if (targetScore <= -1e6f) continue;

                    float penalty = scores[sOff + curB] - targetScore;
                    if (penalty < smallestPenalty)
                    {
                        smallestPenalty = penalty;
                        bestK = k;
                    }
                }

                if (bestK < 0) break;

                byte oldB = clusterBiome[bestK];
                biomeCells[oldB] -= counts[bestK];
                biomeCells[underBiome] += counts[bestK];
                clusterBiome[bestK] = underBiome;
            }
        }

        private static void EnsureStarterBlackForest(
            int clusterCount,
            int[] counts,
            float[] clusterDist,
            float[] scores,
            byte[] clusterBiome,
            bool[] clusterLocked,
            WorldGenTimings? timings)
        {
            for (int k = 0; k < clusterCount; k++)
            {
                if (counts[k] > 0 && clusterDist[k] <= 1500f && clusterBiome[k] == (byte)WorldBiome.BlackForest)
                {
                    return;
                }
            }

            int bestK = -1;
            float bestScore = float.MinValue;
            for (int k = 0; k < clusterCount; k++)
            {
                if (clusterLocked[k] || counts[k] == 0) continue;
                if (clusterDist[k] < 400f || clusterDist[k] > 1500f) continue;

                float bfScore = scores[k * 9 + (int)WorldBiome.BlackForest];
                if (bfScore > bestScore)
                {
                    bestScore = bfScore;
                    bestK = k;
                }
            }

            if (bestK >= 0)
            {
                clusterBiome[bestK] = (byte)WorldBiome.BlackForest;
                if (timings != null) timings.StarterBlackForestNudged = true;
            }
        }

        private static void ComputeSuitabilityScores(
            float wx,
            float wz,
            float dist,
            float elev,
            float moist,
            float temp,
            float slope,
            float seaLevel,
            int seed,
            WorldMapConfig config,
            float[] dst,
            int offset)
        {
            Span<float> tmp = stackalloc float[9];
            ComputeSuitabilityScoresArr(wx, wz, dist, elev, moist, temp, slope, seaLevel, seed, config, tmp);
            for (int i = 0; i < 9; i++) dst[offset + i] = tmp[i];
        }

        private static void ComputeSuitabilityScoresArr(
            float wx,
            float wz,
            float dist,
            float elev,
            float moist,
            float temp,
            float slope,
            float seaLevel,
            int seed,
            WorldMapConfig config,
            Span<float> s)
        {
            float regionNoise = FastNoise.Fbm(wx * 0.00045f, wz * 0.00045f, seed + 6101, octaves: 3);
            float effDist = dist + regionNoise * 500f;

            for (int i = 0; i < 9; i++) s[i] = Disqualified;

            // Polar zones (locked 1:1 to LandmassPass polar moats when EnforcePolarMoats is enabled)
            if (config.EnforcePolarMoats)
            {
                if (wz > 0f && LandmassFixups.ComputePolarCoord(wx, wz, config.WorldRadius, seed, isNorth: true, config.PolarMoatWarp) > config.PolarMoatDistance)
                {
                    s[(int)WorldBiome.DeepNorth] = 100f;
                    return;
                }
                if (wz < 0f && LandmassFixups.ComputePolarCoord(wx, wz, config.WorldRadius, seed, isNorth: false, config.PolarMoatWarp) > config.PolarMoatDistance)
                {
                    s[(int)WorldBiome.AshLands] = 100f;
                    return;
                }
            }
            else
            {
                float polarWarp = config.PolarStartDist;
                float polarHard = polarWarp + 550f;
                FastNoise.DomainWarp(wx, wz, seed + 101, strength: 820f, frequency: 0.00026f, out _, out float dwz, octaves: 3);
                if (dwz > polarWarp || wz > polarHard)
                {
                    s[(int)WorldBiome.DeepNorth] = 100f;
                    return;
                }
                if (dwz < -polarWarp || wz < -polarHard)
                {
                    s[(int)WorldBiome.AshLands] = 100f;
                    return;
                }
            }

            // Mountain
            if (elev > seaLevel + 24f)
            {
                s[(int)WorldBiome.Mountain] = (elev - (seaLevel + 38f)) * 0.25f + (0.35f - temp) * 4f;
                if (elev > seaLevel + 38f || (elev > seaLevel + 29f && temp < 0.32f))
                {
                    s[(int)WorldBiome.Mountain] += 5f;
                }
            }

            // Meadows
            if (effDist < 5400f && elev < seaLevel + 34f && slope < 0.24f)
            {
                float starterBonus = effDist < 1350f ? 6f : 0f;
                s[(int)WorldBiome.Meadows] = starterBonus
                    + (1f - FastNoise.SmoothStep(2200f, 5400f, effDist)) * 2.5f
                    + (1f - FastNoise.SmoothStep(seaLevel + 14f, seaLevel + 34f, elev)) * 2.0f
                    + (1f - Math.Abs(moist - 0.62f) * 2.5f);
            }

            // BlackForest
            if (elev < seaLevel + 48f)
            {
                s[(int)WorldBiome.BlackForest] = 1.5f
                    + FastNoise.SmoothStep(seaLevel + 12f, seaLevel + 28f, elev) * 2.2f
                    + FastNoise.SmoothStep(800f, 2400f, effDist) * 1.4f
                    - FastNoise.SmoothStep(4500f, 6800f, effDist) * 1.5f;
            }

            // Swamp
            float swampMin = config.SwampMinDist;
            if (effDist > swampMin && elev < seaLevel + 15f && slope < 0.16f && moist > 0.65f)
            {
                s[(int)WorldBiome.Swamp] = (moist - 0.80f) * 14f
                    + (1f - FastNoise.SmoothStep(seaLevel + 4f, seaLevel + 14f, elev)) * 2.5f
                    + (0.12f - slope) * 15f;
            }

            // Plains
            float plainsMin = config.PlainsMinDist;
            if (effDist > plainsMin && elev < seaLevel + 48f && temp > 0.34f)
            {
                s[(int)WorldBiome.Plains] = (0.83f - moist) * 10f
                    + (temp - 0.38f) * 8f
                    + FastNoise.SmoothStep(plainsMin, plainsMin + 1700f, effDist) * 1.8f;
            }

            // Mistlands
            float mistMin = config.MistlandsMinDist;
            if (effDist > mistMin && (elev > seaLevel + 9f || slope > 0.08f) && moist > 0.42f)
            {
                s[(int)WorldBiome.Mistlands] = FastNoise.SmoothStep(mistMin, mistMin + 1400f, effDist) * 3.2f
                    + (moist - 0.50f) * 4f
                    + slope * 8f;
            }

            // Gentle score bias from per-biome weights
            float[] bw = config.BiomeWeights;
            for (byte b = 1; b <= (byte)WorldBiome.Mistlands; b++)
            {
                if (s[b] > -1e6f)
                {
                    s[b] += (float)Math.Log(Math.Max(0.1f, bw[b - 1])) * 2.2f;
                }
            }
        }

        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        private static uint Hash(int x, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)x * 0x9E3779B1u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)z * 0xC2B2AE35u;
                h = (h ^ (h >> 13)) * 0x27D4EB2Fu;
                return h ^ (h >> 15);
            }
        }
    }
}
