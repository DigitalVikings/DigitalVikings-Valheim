using System;
using System.IO;
using VikingWorlds.WorldGen;

namespace WorldGenPreview
{
    internal static class Program
    {
        private static string ResolveDefaultOutputDir()
        {
            string? dir = AppContext.BaseDirectory;
            while (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "VikingWorlds.csproj")))
                {
                    return Path.Combine(dir, "prototypes");
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "VikingWorlds", "prototypes"));
        }

        private static int Main(string[] args)
        {
            string outDir = args.Length > 0 ? args[0] : ResolveDefaultOutputDir();
            Directory.CreateDirectory(outDir);

            var config = new WorldMapConfig
            {
                Resolution = 1024,
                WorldRadius = 10500f,
                SeaLevel = 0f,
                ErosionDroplets = 200_000
            };

            Console.WriteLine($"Generating Smarter Vanilla WorldGen Previews ({config.Resolution}x{config.Resolution}, +/-{config.WorldRadius:N0} m)...");
            Console.WriteLine();

            var timings42 = new WorldGenTimings();
            WorldMapData map42 = WorldMapGenerator.Generate(42, config, timings42);
            PrintReport(42, map42, timings42);

            RenderBiomes(map42, Path.Combine(outDir, "seed42_biomes.png"));
            RenderElevation(map42, Path.Combine(outDir, "seed42_elevation.png"));
            RenderClimate(map42, Path.Combine(outDir, "seed42_climate.png"));

            Console.WriteLine();

            var timings1337 = new WorldGenTimings();
            WorldMapData map1337 = WorldMapGenerator.Generate(1337, config, timings1337);
            PrintReport(1337, map1337, timings1337);

            RenderBiomes(map1337, Path.Combine(outDir, "seed1337_biomes.png"));

            Console.WriteLine();
            Console.WriteLine($"PNG previews written to: {outDir}");
            Console.WriteLine();

            RunTwentySeedBenchmark(config);
            return 0;
        }

        private static void RunTwentySeedBenchmark(WorldMapConfig config)
        {
            const int SeedCount = 20;
            Console.WriteLine($"=== 20-Seed Quality Benchmark (seeds 1..{SeedCount}) ===");

            int passed = 0;
            int calibratedCount = 0;
            int totalStraits = 0;
            int totalPolarGaps = 0;
            int bfNudgedCount = 0;
            int totalRetries = 0;
            double sumTotalMs = 0;
            double sumStreamPct = 0;
            double sumLakePct = 0;

            double[] minPct = new double[9];
            double[] maxPct = new double[9];
            double[] sumPct = new double[9];
            for (int b = 0; b < 9; b++) { minPct[b] = double.MaxValue; maxPct[b] = double.MinValue; }

            for (int s = 1; s <= SeedCount; s++)
            {
                var t = new WorldGenTimings();
                WorldMapData map = WorldMapGenerator.Generate(s, config, t);
                WorldQualityReport rep = WorldQualityEvaluator.Evaluate(map);

                if (rep.Passed) passed++;
                else Console.WriteLine($"  [FAIL] Seed {s}: {rep.FailureReason}");

                if (t.LandCalibrated) calibratedCount++;
                totalStraits += t.OceanStraitsCarved;
                totalPolarGaps += t.PolarGapsCarved;
                if (t.StarterBlackForestNudged) bfNudgedCount++;
                totalRetries += t.RetryCount;
                sumTotalMs += t.TotalMs;
                sumStreamPct += t.StreamLandPct;
                sumLakePct += t.LakeLandPct;

                for (int b = 0; b < 9; b++)
                {
                    double pct = rep.BiomePercentages[b];
                    if (pct < minPct[b]) minPct[b] = pct;
                    if (pct > maxPct[b]) maxPct[b] = pct;
                    sumPct[b] += pct;
                }
            }

            Console.WriteLine($"Pass Rate: {passed}/{SeedCount} ({100.0 * passed / SeedCount:F0}%) | Avg Total: {sumTotalMs / SeedCount:F1} ms");
            Console.WriteLine(
                $"Fixups Triggered: LandCalibrated={calibratedCount}/{SeedCount}, " +
                $"OceanStraitsCarved={totalStraits}, PolarGapsCarved={totalPolarGaps}, " +
                $"StarterBFNudged={bfNudgedCount}, Retries={totalRetries}");
            Console.WriteLine(
                $"Avg Hydrology (% of land cells): Streams={sumStreamPct / SeedCount:F2}%, Lakes={sumLakePct / SeedCount:F2}%");
            Console.WriteLine("Biome % (Min / Avg / Max across 20 seeds):");
            for (byte b = 0; b <= (byte)WorldBiome.DeepNorth; b++)
            {
                Console.WriteLine(
                    $"  {((WorldBiome)b).GetDisplayName(),-12}: {minPct[b],5:F2}% / {sumPct[b] / SeedCount,5:F2}% / {maxPct[b],5:F2}%");
            }
        }

        private static void PrintReport(int seed, WorldMapData map, WorldGenTimings t)
        {
            Console.WriteLine($"=== Seed {seed} ===");
            Console.WriteLine(
                $"Timings: Total={t.TotalMs:F1} ms " +
                $"(Landmass={t.LandmassMs:F1} ms, Fixups={t.FixupsMs:F1} ms, Erosion={t.ErosionMs:F1} ms, " +
                $"Hydrology={t.HydrologyMs:F1} ms, Climate={t.ClimateMs:F1} ms, " +
                $"Biome={t.BiomeMs:F1} ms [SLIC={t.SlicMs:F1} ms])");

            int total = map.BiomeId.Length;
            int[] counts = new int[16];
            for (int i = 0; i < total; i++)
            {
                counts[map.BiomeId[i]]++;
            }

            Console.WriteLine($"Origin (0,0): Biome={map.SampleBiome(0f, 0f)}, Elev={map.SampleElevation(0f, 0f):F1} m | Hydrology (% of land): Streams={t.StreamLandPct:F2}%, Lakes={t.LakeLandPct:F2}%");
            Console.WriteLine("Biome Breakdown:");
            for (byte b = 0; b <= (byte)WorldBiome.DeepNorth; b++)
            {
                double pct = 100.0 * counts[b] / total;
                Console.WriteLine($"  {((WorldBiome)b).GetDisplayName(),-12}: {pct,6:F2}% ({counts[b]:N0} cells)");
            }
        }

        private static void RenderBiomes(WorldMapData map, string path)
        {
            int res = map.Resolution;
            byte[] rgb = new byte[res * res * 3];
            float sea = map.SeaLevel;

            for (int py = 0; py < res; py++)
            {
                int gz = res - 1 - py; // North (+Z) at top
                int row = gz * res;
                int outRow = py * res * 3;

                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    var biome = (WorldBiome)map.BiomeId[idx];
                    float elev = map.Elevation[idx];
                    float river = map.RiverFlow[idx];

                    GetBiomeColor(biome, out byte r, out byte g, out byte b);

                    // Subtle hillshade for land relief
                    float shade = ComputeHillshade(map.Elevation, res, gx, gz, map.CellSize);
                    if (biome == WorldBiome.Ocean)
                    {
                        // Bathymetry shading in ocean
                        float depthNorm = FastNoise.Clamp01((sea - elev) / 85f);
                        float factor = 1.05f - depthNorm * 0.45f;
                        r = ClampByte(r * factor);
                        g = ClampByte(g * factor);
                        b = ClampByte(b * factor);
                    }
                    else
                    {
                        float factor = 0.72f + shade * 0.42f;
                        r = ClampByte(r * factor);
                        g = ClampByte(g * factor);
                        b = ClampByte(b * factor);

                        // River & inland lake overlay
                        if (river > 0.02f)
                        {
                            float blend = Math.Max(0.45f, FastNoise.Clamp01(river * 1.45f));
                            r = ClampByte(FastNoise.Lerp(r, 42f, blend));
                            g = ClampByte(FastNoise.Lerp(g, 118f, blend));
                            b = ClampByte(FastNoise.Lerp(b, 178f, blend));
                        }
                    }

                    int o = outRow + gx * 3;
                    rgb[o] = r;
                    rgb[o + 1] = g;
                    rgb[o + 2] = b;
                }
            }

            TinyPng.WriteRgb24(path, res, res, rgb);
        }

        private static void RenderElevation(WorldMapData map, string path)
        {
            int res = map.Resolution;
            byte[] rgb = new byte[res * res * 3];
            float sea = map.SeaLevel;

            for (int py = 0; py < res; py++)
            {
                int gz = res - 1 - py;
                int row = gz * res;
                int outRow = py * res * 3;

                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    float elev = map.Elevation[idx];
                    float shade = ComputeHillshade(map.Elevation, res, gx, gz, map.CellSize);

                    float r, g, b;
                    if (elev <= sea)
                    {
                        float t = FastNoise.Clamp01((sea - elev) / 90f);
                        r = FastNoise.Lerp(62f, 12f, t);
                        g = FastNoise.Lerp(135f, 34f, t);
                        b = FastNoise.Lerp(185f, 78f, t);
                    }
                    else
                    {
                        float h = elev - sea;
                        if (h < 35f)
                        {
                            float t = h / 35f;
                            r = FastNoise.Lerp(76f, 138f, t);
                            g = FastNoise.Lerp(148f, 168f, t);
                            b = FastNoise.Lerp(68f, 84f, t);
                        }
                        else if (h < 95f)
                        {
                            float t = (h - 35f) / 60f;
                            r = FastNoise.Lerp(138f, 140f, t);
                            g = FastNoise.Lerp(168f, 108f, t);
                            b = FastNoise.Lerp(84f, 76f, t);
                        }
                        else
                        {
                            float t = FastNoise.Clamp01((h - 95f) / 85f);
                            r = FastNoise.Lerp(140f, 245f, t);
                            g = FastNoise.Lerp(108f, 248f, t);
                            b = FastNoise.Lerp(76f, 252f, t);
                        }

                        float factor = 0.72f + shade * 0.45f;
                        r *= factor;
                        g *= factor;
                        b *= factor;
                    }

                    int o = outRow + gx * 3;
                    rgb[o] = ClampByte(r);
                    rgb[o + 1] = ClampByte(g);
                    rgb[o + 2] = ClampByte(b);
                }
            }

            TinyPng.WriteRgb24(path, res, res, rgb);
        }

        private static void RenderClimate(WorldMapData map, string path)
        {
            int res = map.Resolution;
            byte[] rgb = new byte[res * res * 3];
            float sea = map.SeaLevel;

            for (int py = 0; py < res; py++)
            {
                int gz = res - 1 - py;
                int row = gz * res;
                int outRow = py * res * 3;

                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    float elev = map.Elevation[idx];
                    float moist = map.Moisture[idx];
                    float shade = ComputeHillshade(map.Elevation, res, gx, gz, map.CellSize);

                    float r, g, b;
                    if (elev <= sea)
                    {
                        r = 22f;
                        g = 48f;
                        b = 82f;
                    }
                    else
                    {
                        // Dry ochre/tan (rain shadow) -> temperate green -> wet teal/cyan
                        if (moist < 0.5f)
                        {
                            float t = moist * 2f;
                            r = FastNoise.Lerp(212f, 118f, t);
                            g = FastNoise.Lerp(166f, 168f, t);
                            b = FastNoise.Lerp(88f, 82f, t);
                        }
                        else
                        {
                            float t = (moist - 0.5f) * 2f;
                            r = FastNoise.Lerp(118f, 32f, t);
                            g = FastNoise.Lerp(168f, 142f, t);
                            b = FastNoise.Lerp(82f, 172f, t);
                        }

                        float factor = 0.75f + shade * 0.38f;
                        r *= factor;
                        g *= factor;
                        b *= factor;
                    }

                    int o = outRow + gx * 3;
                    rgb[o] = ClampByte(r);
                    rgb[o + 1] = ClampByte(g);
                    rgb[o + 2] = ClampByte(b);
                }
            }

            TinyPng.WriteRgb24(path, res, res, rgb);
        }

        private static float ComputeHillshade(float[] elev, int res, int gx, int gz, float cellSize)
        {
            int x0 = gx > 0 ? gx - 1 : 0;
            int x1 = gx < res - 1 ? gx + 1 : res - 1;
            int z0 = gz > 0 ? gz - 1 : 0;
            int z1 = gz < res - 1 ? gz + 1 : res - 1;

            float dx = (elev[gz * res + x1] - elev[gz * res + x0]) / (2f * cellSize);
            float dz = (elev[z1 * res + gx] - elev[z0 * res + gx]) / (2f * cellSize);

            // Light from NW (-0.6, +0.6, +0.53)
            float nx = -dx * 2.2f;
            float nz = -dz * 2.2f;
            float ny = 1f;
            float invLen = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            float dot = (nx * -0.55f + ny * 0.65f + nz * 0.52f) * invLen;
            return FastNoise.Clamp01(dot * 0.85f + 0.25f);
        }

        private static void GetBiomeColor(WorldBiome biome, out byte r, out byte g, out byte b)
        {
            switch (biome)
            {
                case WorldBiome.Ocean:       r = 38;  g = 92;  b = 148; break;
                case WorldBiome.Meadows:     r = 112; g = 166; b = 68;  break;
                case WorldBiome.BlackForest: r = 56;  g = 104; b = 52;  break;
                case WorldBiome.Swamp:       r = 96;  g = 94;  b = 64;  break;
                case WorldBiome.Mountain:    r = 224; g = 230; b = 238; break;
                case WorldBiome.Plains:      r = 188; g = 164; b = 82;  break;
                case WorldBiome.Mistlands:   r = 98;  g = 86;  b = 118; break;
                case WorldBiome.AshLands:    r = 146; g = 52;  b = 42;  break;
                case WorldBiome.DeepNorth:   r = 208; g = 226; b = 240; break;
                default:                     r = 255; g = 0;   b = 255; break;
            }
        }

        private static byte ClampByte(float v)
        {
            if (v <= 0f) return 0;
            if (v >= 255f) return 255;
            return (byte)v;
        }
    }
}
