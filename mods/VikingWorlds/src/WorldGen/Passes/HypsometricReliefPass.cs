using System;

namespace VikingWorlds.WorldGen.Passes
{
    internal static class HypsometricReliefPass
    {
        public const int KnotCount = 6; // (0,0), P1, P2, P3, P4, (1,1)

        public static void Execute(float[] elevation, WorldMapConfig config)
        {
            float seaLevel = config.SeaLevel;
            int res = config.Resolution;

            // 1. Fast O(1) separable Gaussian land pre-smoothing (keeps coastlines & ocean locked)
            float cellSize = (config.WorldRadius * 2f) / Math.Max(1, res - 1);
            int radCells = Math.Clamp((int)Math.Round(config.ReliefSmoothRadius / Math.Max(1f, cellSize)), 0, 32);
            if (radCells > 0 && res >= 8)
            {
                int count = res * res;
                float[] a = new float[count];
                float[] b = new float[count];
                for (int i = 0; i < count; i++)
                {
                    float h = elevation[i] - seaLevel;
                    a[i] = h > 0f ? h : 0f;
                }

                int r = Math.Max(1, (int)Math.Round(radCells * 0.58f));
                float invWin = 1f / (2 * r + 1);

                for (int pass = 0; pass < 3; pass++)
                {
                    // Horizontal pass: a -> b
                    for (int gz = 0; gz < res; gz++)
                    {
                        int row = gz * res;
                        float sum = a[row] * r;
                        for (int k = 0; k <= r; k++) sum += a[row + Math.Min(res - 1, k)];

                        for (int gx = 0; gx < res; gx++)
                        {
                            b[row + gx] = sum * invWin;
                            int addIdx = Math.Min(res - 1, gx + r + 1);
                            int remIdx = Math.Max(0, gx - r);
                            sum += a[row + addIdx] - a[row + remIdx];
                        }
                    }

                    // Vertical pass: b -> a
                    for (int gx = 0; gx < res; gx++)
                    {
                        float sum = b[gx] * r;
                        for (int k = 0; k <= r; k++) sum += b[Math.Min(res - 1, k) * res + gx];

                        for (int gz = 0; gz < res; gz++)
                        {
                            a[gz * res + gx] = sum * invWin;
                            int addIdx = Math.Min(res - 1, gz + r + 1);
                            int remIdx = Math.Max(0, gz - r);
                            sum += b[addIdx * res + gx] - b[remIdx * res + gx];
                        }
                    }
                }

                for (int i = 0; i < count; i++)
                {
                    if (elevation[i] > seaLevel)
                    {
                        elevation[i] = seaLevel + Math.Max(0.02f, a[i]);
                    }
                }
            }

            // 2. Build input land CDF (2048-bin histogram)
            float maxLandAbove = 0f;
            int landCount = 0;
            for (int i = 0; i < elevation.Length; i++)
            {
                float h = elevation[i] - seaLevel;
                if (h > 0f)
                {
                    if (h > maxLandAbove) maxLandAbove = h;
                    landCount++;
                }
            }

            if (landCount == 0 || maxLandAbove <= 1e-4f) return;

            const int Bins = 2048;
            int[] hist = new int[Bins];
            float invMax = (Bins - 1) / maxLandAbove;

            for (int i = 0; i < elevation.Length; i++)
            {
                float h = elevation[i] - seaLevel;
                if (h > 0f)
                {
                    int b = Math.Clamp((int)(h * invMax), 0, Bins - 1);
                    hist[b]++;
                }
            }

            float[] cdf = new float[Bins];
            int accum = 0;
            float invLand = 1f / landCount;
            for (int b = 0; b < Bins; b++)
            {
                accum += hist[b];
                cdf[b] = accum * invLand;
            }

            // 3. Remap land percentiles through C1 monotone Target CDF
            float[] xs = new float[KnotCount];
            float[] ys = new float[KnotCount];
            float[] tangents = new float[KnotCount];
            PrepareKnots(config, xs, ys, tangents);

            float peakHeight = Math.Max(10f, config.MountainMaxHeight);

            for (int i = 0; i < elevation.Length; i++)
            {
                float h = elevation[i] - seaLevel;
                if (h <= 0f) continue;

                float fBin = h * invMax;
                int b0 = Math.Clamp((int)fBin, 0, Bins - 1);
                int b1 = Math.Min(Bins - 1, b0 + 1);
                float frac = fBin - b0;
                float p = cdf[b0] + (cdf[b1] - cdf[b0]) * frac;

                elevation[i] = seaLevel + Evaluate(p, xs, ys, tangents) * peakHeight;
            }
        }

        public static void PrepareKnots(WorldMapConfig config, float[] xs, float[] ys, float[] tangents)
        {
            xs[0] = 0f;
            ys[0] = 0f;
            xs[5] = 1f;
            ys[5] = 1f;

            float prevX = 0f;
            float prevY = 0f;
            for (int i = 0; i < 4; i++)
            {
                float minX = prevX + 0.04f;
                float maxX = 1f - (4 - i) * 0.04f;
                float x = FastNoise.Clamp(config.ReliefCurveX[i], minX, maxX);
                float y = FastNoise.Clamp(config.ReliefCurveY[i], prevY, 1f);
                xs[i + 1] = x;
                ys[i + 1] = y;
                prevX = x;
                prevY = y;
            }

            BuildTangents(xs, ys, tangents);
        }

        /// <summary>
        /// Fritsch-Carlson C1 monotone cubic Hermite tangents for 6 sorted knots.
        /// </summary>
        public static void BuildTangents(float[] xs, float[] ys, float[] tangents)
        {
            float[] d = new float[KnotCount - 1];
            for (int k = 0; k < KnotCount - 1; k++)
            {
                float dx = Math.Max(1e-5f, xs[k + 1] - xs[k]);
                d[k] = (ys[k + 1] - ys[k]) / dx;
            }

            tangents[0] = d[0];
            tangents[KnotCount - 1] = d[KnotCount - 2];
            for (int k = 1; k < KnotCount - 1; k++)
            {
                tangents[k] = (d[k - 1] <= 0f || d[k] <= 0f) ? 0f : 0.5f * (d[k - 1] + d[k]);
            }

            for (int k = 0; k < KnotCount - 1; k++)
            {
                if (d[k] <= 1e-6f)
                {
                    tangents[k] = 0f;
                    tangents[k + 1] = 0f;
                    continue;
                }

                float alpha = tangents[k] / d[k];
                float beta = tangents[k + 1] / d[k];
                float sumSq = alpha * alpha + beta * beta;
                if (sumSq > 9f)
                {
                    float tau = 3f / (float)Math.Sqrt(sumSq);
                    tangents[k] = tau * alpha * d[k];
                    tangents[k + 1] = tau * beta * d[k];
                }
            }
        }

        public static float Evaluate(float u, float[] xs, float[] ys, float[] tangents)
        {
            if (u <= 0f) return 0f;
            if (u >= 1f) return 1f;

            int k = 0;
            for (int i = 0; i < KnotCount - 1; i++)
            {
                if (u <= xs[i + 1])
                {
                    k = i;
                    break;
                }
            }

            float h = Math.Max(1e-5f, xs[k + 1] - xs[k]);
            float t = (u - xs[k]) / h;
            float t2 = t * t;
            float t3 = t2 * t;

            float h00 = 2f * t3 - 3f * t2 + 1f;
            float h10 = t3 - 2f * t2 + t;
            float h01 = -2f * t3 + 3f * t2;
            float h11 = t3 - t2;

            float val = h00 * ys[k] + h10 * h * tangents[k] + h01 * ys[k + 1] + h11 * h * tangents[k + 1];
            return FastNoise.Clamp01(val);
        }
    }
}
