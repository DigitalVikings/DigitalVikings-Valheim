using System;
using System.Threading.Tasks;

namespace VikingWorlds.WorldGen.Passes
{
    /// <summary>
    /// Stage 2: Generates per-region domain-warped multi-octave fBm terrain,
    /// independently quantile-calibrated to each region preset's target land fraction,
    /// with noise-modulated warped ocean channels separating all regions.
    /// </summary>
    internal static class LandmassPass
    {
        private const int HistBins = 512;

        public static void Execute(WorldMapData map)
        {
            if (map.Regions == null || map.Regions.Length == 0)
            {
                RegionPass.Execute(map);
            }

            WorldMapConfig cfg = map.Config;
            WorldRegion[] regions = map.Regions!;
            int regionCount = regions.Length;

            int res = map.Resolution;
            int totalCells = res * res;
            float radius = map.WorldRadius;
            float cellSize = map.CellSize;
            float seaLevel = map.SeaLevel;

            float channelHalf = Math.Max(0f, cfg.RegionChannelWidth * 0.5f);
            float feather = Math.Max(60f, cfg.RegionCoastFeather);
            float channelDepth = Math.Max(5f, cfg.RegionChannelDepth);
            float elevScale = Math.Max(10f, cfg.BaseElevationScale);
            float edgeStart = radius * 0.90f;
            float edgeEnd = radius * 0.99f;
            float edgeStartSq = edgeStart * edgeStart;

            byte[] regionId = map.RegionId;
            float[] borderDist = map.RegionBorderDist;
            float[] rawNoise = new float[totalCells];

            // Pass A: Per-region domain-warped 5-octave fBm
            Parallel.For(0, res, gz =>
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;

                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    int idx = row + gx;

                    byte rid = regionId[idx];
                    if (rid >= regionCount) rid = 0;
                    WorldRegion reg = regions[rid];

                    int p = (int)reg.Preset;
                    if (p < 0 || p > 2) p = 1;

                    float scale = Math.Max(100f, cfg.PresetFeatureScale[p]);
                    float invScale = 1f / scale;
                    float warp = Math.Max(0f, cfg.PresetWarpStrength[p]);
                    float rough = FastNoise.Clamp(cfg.PresetRoughness[p], 0.25f, 0.80f);
                    int regSeed = unchecked(map.Seed ^ (reg.SeedOffset * 16777619));

                    float dwx = wx;
                    float dwz = wz;
                    if (warp > 0.5f)
                    {
                        FastNoise.DomainWarp(wx, wz, regSeed + 101, warp, 0.40f * invScale, out dwx, out dwz, octaves: 2);
                    }

                    float n = FastNoise.Fbm(dwx * invScale, dwz * invScale, regSeed + 313, octaves: 5, lacunarity: 2.0f, gain: rough);

                    if (reg.Preset == RegionPreset.Starter)
                    {
                        float distFromOrigin = (float)Math.Sqrt(wx * wx + wz * wz);
                        n += 0.40f * (1f - FastNoise.SmoothStep(250f, 1650f, distFromOrigin));
                    }
                    else if (reg.Preset == RegionPreset.Continental)
                    {
                        n += 0.22f * FastNoise.SmoothStep(channelHalf, channelHalf + 1800f, borderDist[idx]);
                    }

                    rawNoise[idx] = n;
                }
            });

            // Pass B: Per-region independent quantile calibration
            float[] minVal = new float[regionCount];
            float[] maxVal = new float[regionCount];
            int[] counts = new int[regionCount];
            for (int r = 0; r < regionCount; r++)
            {
                minVal[r] = float.MaxValue;
                maxVal[r] = float.MinValue;
            }

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 > edgeStartSq) continue;

                    int idx = row + gx;
                    if (borderDist[idx] < channelHalf) continue;

                    byte rid = regionId[idx];
                    if (rid >= regionCount) rid = 0;

                    float v = rawNoise[idx];
                    if (v < minVal[rid]) minVal[rid] = v;
                    if (v > maxVal[rid]) maxVal[rid] = v;
                    counts[rid]++;
                }
            }

            int[] hist = new int[regionCount * HistBins];
            float[] invRange = new float[regionCount];
            for (int r = 0; r < regionCount; r++)
            {
                float span = maxVal[r] - minVal[r];
                invRange[r] = span > 1e-5f ? (HistBins - 1) / span : 0f;
            }

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 > edgeStartSq) continue;

                    int idx = row + gx;
                    if (borderDist[idx] < channelHalf) continue;

                    byte rid = regionId[idx];
                    if (rid >= regionCount) rid = 0;

                    int bin = (int)((rawNoise[idx] - minVal[rid]) * invRange[rid]);
                    if (bin < 0) bin = 0;
                    else if (bin >= HistBins) bin = HistBins - 1;
                    hist[rid * HistBins + bin]++;
                }
            }

            float[] threshold = new float[regionCount];
            float[] halfSpan = new float[regionCount];
            for (int r = 0; r < regionCount; r++)
            {
                if (counts[r] <= 0 || maxVal[r] <= minVal[r])
                {
                    threshold[r] = 0f;
                    halfSpan[r] = 1f;
                    continue;
                }

                int p = (int)regions[r].Preset;
                if (p < 0 || p > 3) p = 1;
                float landFrac = FastNoise.Clamp(cfg.PresetLandFraction[p], 0.01f, 0.96f);
                int targetBelow = (int)Math.Round((1f - landFrac) * counts[r]);

                int acc = 0;
                int foundBin = HistBins - 1;
                int baseOffset = r * HistBins;
                for (int b = 0; b < HistBins; b++)
                {
                    acc += hist[baseOffset + b];
                    if (acc >= targetBelow)
                    {
                        foundBin = b;
                        break;
                    }
                }

                float binWidth = (maxVal[r] - minVal[r]) / HistBins;
                threshold[r] = minVal[r] + (foundBin + 0.5f) * binWidth;
                halfSpan[r] = Math.Max(0.10f, (maxVal[r] - minVal[r]) * 0.5f);
            }

            // Pass C: Channel envelope, world-edge falloff, and meter scaling
            float[] elevation = map.Elevation;
            int jitterSeed = unchecked(map.Seed + 8819);
            int widthSeed = unchecked(map.Seed + 9941);

            Parallel.For(0, res, gz =>
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;

                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    int idx = row + gx;

                    byte rid = regionId[idx];
                    if (rid >= regionCount) rid = 0;

                    float shifted = (rawNoise[idx] - threshold[rid]) / halfSpan[rid];
                    float h = seaLevel + shifted * elevScale;

                    if (channelHalf > 1f)
                    {
                        float bd = borderDist[idx];
                        float widthNoise = FastNoise.Fbm(wx * 0.00045f, wz * 0.00045f, widthSeed, octaves: 2);
                        float localChHalf = channelHalf * FastNoise.Clamp(1.0f + widthNoise * 0.65f, 0.45f, 1.75f);

                        if (bd < localChHalf)
                        {
                            float tCh = FastNoise.Clamp01(bd / Math.Max(1f, localChHalf));
                            float channelCap = FastNoise.Lerp(seaLevel - channelDepth, seaLevel - 2.0f, tCh * tCh);
                            if (channelCap < h) h = channelCap;
                        }
                        else
                        {
                            float coastJitter = FastNoise.Fbm(wx * 0.0012f, wz * 0.0012f, jitterSeed, octaves: 2) * feather * 0.35f;
                            float featherEnd = Math.Max(localChHalf + 35f, localChHalf + feather + coastJitter);
                            float coastMask = FastNoise.SmoothStep(localChHalf, featherEnd, bd);
                            if (coastMask < 1f)
                            {
                                float edgeH = seaLevel - 2.0f;
                                if (h > edgeH)
                                {
                                    h = FastNoise.Lerp(edgeH, h, (float)Math.Sqrt(coastMask));
                                }
                            }
                        }
                    }

                    float dist = (float)Math.Sqrt(wx * wx + wz2);
                    float edgeT = FastNoise.SmoothStep(edgeStart, edgeEnd, dist);
                    if (edgeT > 0f)
                    {
                        h = FastNoise.Lerp(h, seaLevel - 65f, edgeT);
                    }

                    elevation[idx] = h;
                }
            });
        }
    }
}
