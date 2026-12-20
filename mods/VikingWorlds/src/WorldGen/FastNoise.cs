using System;
using System.Runtime.CompilerServices;

namespace VikingWorlds.WorldGen
{
    /// <summary>
    /// Lightweight, stateless, zero-allocation 2D Simplex noise, fBm, ridged multifractal,
    /// and domain-warping utilities with no UnityEngine dependency.
    /// </summary>
    public static class FastNoise
    {
        private const float F2 = 0.3660254037844386f;  // 0.5 * (sqrt(3) - 1)
        private const float G2 = 0.21132486540518713f; // (3 - sqrt(3)) / 6

        private static readonly float[] GradX =
        {
             1f, -1f,  1f, -1f,  1f, -1f,  0f,  0f,
             0.70710678f, -0.70710678f,  0.70710678f, -0.70710678f,
             0.92387953f, -0.92387953f,  0.38268343f, -0.38268343f
        };

        private static readonly float[] GradY =
        {
             0f,  0f,  1f,  1f, -1f, -1f,  1f, -1f,
             0.70710678f,  0.70710678f, -0.70710678f, -0.70710678f,
             0.38268343f,  0.38268343f, -0.92387953f,  0.92387953f
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FastFloor(float x)
        {
            int xi = (int)x;
            return x < xi ? xi - 1 : xi;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Hash2(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)x * 0x9E3779B1u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)y * 0xC2B2AE35u;
                h = (h ^ (h >> 13)) * 0x27D4EB2Fu;
                return (int)(h ^ (h >> 15));
            }
        }

        /// <summary>
        /// 2D Simplex noise returning values approximately in [-1, 1].
        /// </summary>
        public static float Simplex2D(float x, float y, int seed)
        {
            float s = (x + y) * F2;
            int i = FastFloor(x + s);
            int j = FastFloor(y + s);

            float t = (i + j) * G2;
            float x0 = x - (i - t);
            float y0 = y - (j - t);

            int i1, j1;
            if (x0 > y0)
            {
                i1 = 1;
                j1 = 0;
            }
            else
            {
                i1 = 0;
                j1 = 1;
            }

            float x1 = x0 - i1 + G2;
            float y1 = y0 - j1 + G2;
            float x2 = x0 - 1f + 2f * G2;
            float y2 = y0 - 1f + 2f * G2;

            float n0 = 0f, n1 = 0f, n2 = 0f;

            float t0 = 0.5f - x0 * x0 - y0 * y0;
            if (t0 > 0f)
            {
                int g0 = Hash2(i, j, seed) & 15;
                float t02 = t0 * t0;
                n0 = t02 * t02 * (GradX[g0] * x0 + GradY[g0] * y0);
            }

            float t1 = 0.5f - x1 * x1 - y1 * y1;
            if (t1 > 0f)
            {
                int g1 = Hash2(i + i1, j + j1, seed) & 15;
                float t12 = t1 * t1;
                n1 = t12 * t12 * (GradX[g1] * x1 + GradY[g1] * y1);
            }

            float t2 = 0.5f - x2 * x2 - y2 * y2;
            if (t2 > 0f)
            {
                int g2 = Hash2(i + 1, j + 1, seed) & 15;
                float t22 = t2 * t2;
                n2 = t22 * t22 * (GradX[g2] * x2 + GradY[g2] * y2);
            }

            return 70f * (n0 + n1 + n2);
        }

        /// <summary>
        /// Normalized fractional Brownian motion (fBm) returning values in [-1, 1].
        /// </summary>
        public static float Fbm(float x, float y, int seed, int octaves, float lacunarity = 2.0f, float gain = 0.5f)
        {
            float sum = 0f;
            float amp = 1f;
            float freq = 1f;
            float maxAmp = 0f;

            for (int o = 0; o < octaves; o++)
            {
                sum += Simplex2D(x * freq, y * freq, seed + o * 1013) * amp;
                maxAmp += amp;
                amp *= gain;
                freq *= lacunarity;
            }

            return maxAmp > 0f ? sum / maxAmp : 0f;
        }

        /// <summary>
        /// Ridged multifractal noise returning values in [0, 1] with sharp mountain-ridge crests.
        /// </summary>
        public static float RidgedFbm(float x, float y, int seed, int octaves, float lacunarity = 2.1f, float gain = 0.5f)
        {
            float sum = 0f;
            float amp = 1f;
            float freq = 1f;
            float maxAmp = 0f;
            float weight = 1f;

            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Math.Abs(Simplex2D(x * freq, y * freq, seed + o * 1619));
                n = n * n * weight;
                weight = Clamp01(n * 1.8f);
                sum += n * amp;
                maxAmp += amp;
                amp *= gain;
                freq *= lacunarity;
            }

            return maxAmp > 0f ? sum / maxAmp : 0f;
        }

        /// <summary>
        /// Applies 2-channel fBm domain warping to (x, y).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void DomainWarp(
            float x,
            float y,
            int seed,
            float strength,
            float frequency,
            out float wx,
            out float wy,
            int octaves = 3)
        {
            float dx = Fbm(x * frequency + 13.7f, y * frequency - 29.3f, seed + 7919, octaves);
            float dy = Fbm(x * frequency - 41.1f, y * frequency + 17.9f, seed + 15485, octaves);
            wx = x + dx * strength;
            wy = y + dy * strength;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float HashToSigned(int hash) => ((hash & 0xFFFF) / 65535f) * 2f - 1f;

        /// <summary>
        /// Grid-accelerated O(9) 2D Cellular (Voronoi) noise on a jittered hexagonal lattice,
        /// returning F1, F2, and cell hashes.
        /// </summary>
        public static void Cellular2D(
            float x,
            float y,
            int seed,
            out float f1,
            out float f2,
            out int hash1,
            out int hash2)
        {
            Cellular2D(x, y, seed, 0f, out f1, out f2, out hash1, out hash2);
        }

        /// <summary>
        /// Grid-accelerated 2D Cellular (Voronoi) noise on a jittered hexagonal lattice
        /// with optional cell-drop sparsity in [0, 1).
        /// </summary>
        public static void Cellular2D(
            float x,
            float y,
            int seed,
            float sparsity,
            out float f1,
            out float f2,
            out int hash1,
            out int hash2)
        {
            const float HexY = 0.8660254f;
            int iy = FastFloor(y / HexY);
            float rowShift = (iy & 1) != 0 ? 0.5f : 0f;
            int ix = FastFloor(x - rowShift);
            int searchRad = sparsity > 0.30f ? 2 : 1;

            float d1Sq = 6.25f;
            float d2Sq = 6.25f;
            hash1 = 0;
            hash2 = 0;

            for (int dy = -searchRad; dy <= searchRad; dy++)
            {
                int cy = iy + dy;
                float hexOffsetX = (cy & 1) != 0 ? 0.5f : 0f;
                for (int dx = -searchRad; dx <= searchRad; dx++)
                {
                    int cx = ix + dx;
                    if (sparsity > 0.001f)
                    {
                        int dropHash = Hash2(cx, cy, seed + 8831);
                        if (((dropHash & 0xFFFF) / 65535f) < sparsity) continue;
                    }

                    int h1 = Hash2(cx, cy, seed);
                    int h2 = Hash2(cx, cy, seed + 4919);

                    float sx = cx + hexOffsetX + 0.08f + ((h1 & 0xFFFF) / 65535f) * 0.84f;
                    float sy = (cy + 0.08f + ((h2 & 0xFFFF) / 65535f) * 0.84f) * HexY;

                    float vx = sx - x;
                    float vy = sy - y;
                    float dSq = vx * vx + vy * vy;

                    if (dSq < d1Sq)
                    {
                        d2Sq = d1Sq;
                        hash2 = hash1;
                        d1Sq = dSq;
                        hash1 = h1;
                    }
                    else if (dSq < d2Sq)
                    {
                        d2Sq = dSq;
                        hash2 = h1;
                    }
                }
            }

            f1 = (float)Math.Sqrt(d1Sq);
            f2 = (float)Math.Sqrt(d2Sq);
        }
    }
}
