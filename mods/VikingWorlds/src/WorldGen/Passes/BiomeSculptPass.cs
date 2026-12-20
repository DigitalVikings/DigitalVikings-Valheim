using System;

namespace VikingWorlds.WorldGen.Passes
{
    /// <summary>
    /// Stage 7: Post-biome terrain sculpting pass.
    /// Depresses Swamp interiors into flooded marshland with organic hummocks and pools
    /// while feathering smoothly at biome borders.
    /// </summary>
    internal static class BiomeSculptPass
    {
        public static void Execute(float[] elevation, byte[] biomeId, int seed, WorldMapConfig config)
        {
            float strength = FastNoise.Clamp01(config.SwampDepressStrength);
            if (strength <= 0.001f) return;

            int res = config.Resolution;
            int count = res * res;
            float radius = config.WorldRadius;
            float cellSize = (radius * 2f) / (res - 1);
            float seaLevel = config.SeaLevel;

            float[] maskA = new float[count];
            float[] maskB = new float[count];

            bool anySwamp = false;
            for (int i = 0; i < count; i++)
            {
                if (biomeId[i] == (byte)WorldBiome.Swamp)
                {
                    maskA[i] = 1f;
                    anySwamp = true;
                }
            }
            if (!anySwamp) return;

            // Two 3x3 box-blur passes for smooth border feathering (no cliffs)
            BoxBlur3x3(maskA, maskB, res);
            BoxBlur3x3(maskB, maskA, res);

            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    float w = maskA[idx];
                    if (w <= 0.01f) continue;
                    if (biomeId[idx] != (byte)WorldBiome.Swamp && w <= 0.15f) continue;

                    float targetElev = seaLevel - 0.15f;

                    float blend = w * strength;
                    float lerped = FastNoise.Lerp(elevation[idx], targetElev, blend);
                    if (lerped < elevation[idx])
                    {
                        elevation[idx] = lerped;
                    }
                }
            }
        }

        private static void BoxBlur3x3(float[] src, float[] dst, int res)
        {
            for (int gz = 0; gz < res; gz++)
            {
                int z0 = gz > 0 ? gz - 1 : 0;
                int z1 = gz;
                int z2 = gz < res - 1 ? gz + 1 : res - 1;
                int r0 = z0 * res;
                int r1 = z1 * res;
                int r2 = z2 * res;

                for (int gx = 0; gx < res; gx++)
                {
                    int x0 = gx > 0 ? gx - 1 : 0;
                    int x1 = gx;
                    int x2 = gx < res - 1 ? gx + 1 : res - 1;

                    dst[r1 + x1] = (
                        src[r0 + x0] + src[r0 + x1] + src[r0 + x2] +
                        src[r1 + x0] + src[r1 + x1] + src[r1 + x2] +
                        src[r2 + x0] + src[r2 + x1] + src[r2 + x2]) * (1f / 9f);
                }
            }
        }
    }
}
