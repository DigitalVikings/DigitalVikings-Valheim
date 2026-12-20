using System;

namespace VikingWorlds.WorldGen.Passes
{
    internal static class ErosionPass
    {
        private const int ErosionRadius = 3;
        private const int MaxDropletSteps = 36;
        private const float Inertia = 0.08f;
        private const float SedimentCapacityFactor = 4.0f;
        private const float MinSedimentCapacity = 0.01f;
        private const float ErodeSpeed = 0.30f;
        private const float DepositSpeed = 0.30f;
        private const float EvaporateSpeed = 0.025f;
        private const float Gravity = 4.0f;
        private const float InitialWaterVolume = 1.0f;
        private const float InitialSpeed = 1.0f;

        public static void Execute(float[] elevation, int seed, WorldMapConfig config)
        {
            int res = config.Resolution;
            int droplets = config.ErosionDroplets;
            if (droplets <= 0 || res < 16) return;

            int maxSteps = Math.Max(4, config.MaxDropletSteps);
            float erodeSpeed = FastNoise.Clamp(config.ErodeSpeed, 0.01f, 1.0f);
            float depositSpeed = FastNoise.Clamp(config.DepositSpeed, 0.01f, 1.0f);
            float seaLevel = config.SeaLevel;

            // Precompute circular erosion brush offsets & normalized weights
            int maxBrush = (ErosionRadius * 2 + 1) * (ErosionRadius * 2 + 1);
            int[] brushDx = new int[maxBrush];
            int[] brushDz = new int[maxBrush];
            float[] brushWeights = new float[maxBrush];
            int brushCount = 0;
            float weightSum = 0f;

            for (int dz = -ErosionRadius; dz <= ErosionRadius; dz++)
            {
                for (int dx = -ErosionRadius; dx <= ErosionRadius; dx++)
                {
                    float distSq = dx * dx + dz * dz;
                    if (distSq < ErosionRadius * ErosionRadius)
                    {
                        float w = 1f - (float)Math.Sqrt(distSq) / ErosionRadius;
                        brushDx[brushCount] = dx;
                        brushDz[brushCount] = dz;
                        brushWeights[brushCount] = w;
                        weightSum += w;
                        brushCount++;
                    }
                }
            }

            for (int i = 0; i < brushCount; i++)
            {
                brushWeights[i] /= weightSum;
            }

            // Deterministic XorShift32 PRNG (zero allocation)
            uint rng = (uint)seed ^ 0x9E3779B9u;
            if (rng == 0) rng = 0x6D2B79F5u;

            int margin = ErosionRadius + 2;
            int span = res - margin * 2;
            if (span <= 1) return;

            for (int d = 0; d < droplets; d++)
            {
                float posX = margin + NextFloat(ref rng) * span;
                float posZ = margin + NextFloat(ref rng) * span;

                // Quick skip if spawned deep underwater
                int startIdx = (int)posZ * res + (int)posX;
                if (elevation[startIdx] < seaLevel - 2f)
                {
                    // Try one more random sample to concentrate droplets on land
                    posX = margin + NextFloat(ref rng) * span;
                    posZ = margin + NextFloat(ref rng) * span;
                    if (elevation[(int)posZ * res + (int)posX] < seaLevel - 2f)
                    {
                        continue;
                    }
                }

                float dirX = 0f;
                float dirZ = 0f;
                float speed = InitialSpeed;
                float water = InitialWaterVolume;
                float sediment = 0f;

                for (int step = 0; step < maxSteps; step++)
                {
                    int nodeX = (int)posX;
                    int nodeZ = (int)posZ;
                    if (nodeX < margin || nodeX >= res - margin || nodeZ < margin || nodeZ >= res - margin)
                    {
                        break;
                    }

                    float cellOffsetX = posX - nodeX;
                    float cellOffsetZ = posZ - nodeZ;

                    int idx00 = nodeZ * res + nodeX;
                    float h00 = elevation[idx00];
                    float h10 = elevation[idx00 + 1];
                    float h01 = elevation[idx00 + res];
                    float h11 = elevation[idx00 + res + 1];

                    float gradX = (h10 - h00) * (1f - cellOffsetZ) + (h11 - h01) * cellOffsetZ;
                    float gradZ = (h01 - h00) * (1f - cellOffsetX) + (h11 - h10) * cellOffsetX;
                    float height = h00 * (1f - cellOffsetX) * (1f - cellOffsetZ)
                                 + h10 * cellOffsetX * (1f - cellOffsetZ)
                                 + h01 * (1f - cellOffsetX) * cellOffsetZ
                                 + h11 * cellOffsetX * cellOffsetZ;

                    dirX = dirX * Inertia - gradX * (1f - Inertia);
                    dirZ = dirZ * Inertia - gradZ * (1f - Inertia);

                    float lenSq = dirX * dirX + dirZ * dirZ;
                    if (lenSq < 1e-8f)
                    {
                        float angle = NextFloat(ref rng) * 6.2831853f;
                        dirX = (float)Math.Cos(angle);
                        dirZ = (float)Math.Sin(angle);
                    }
                    else
                    {
                        float invLen = 1f / (float)Math.Sqrt(lenSq);
                        dirX *= invLen;
                        dirZ *= invLen;
                    }

                    posX += dirX;
                    posZ += dirZ;

                    int newNodeX = (int)posX;
                    int newNodeZ = (int)posZ;
                    if (newNodeX < margin || newNodeX >= res - margin || newNodeZ < margin || newNodeZ >= res - margin)
                    {
                        break;
                    }

                    float newOffX = posX - newNodeX;
                    float newOffZ = posZ - newNodeZ;
                    int nIdx00 = newNodeZ * res + newNodeX;
                    float newHeight = elevation[nIdx00] * (1f - newOffX) * (1f - newOffZ)
                                    + elevation[nIdx00 + 1] * newOffX * (1f - newOffZ)
                                    + elevation[nIdx00 + res] * (1f - newOffX) * newOffZ
                                    + elevation[nIdx00 + res + 1] * newOffX * newOffZ;

                    float deltaHeight = newHeight - height;
                    float capacity = Math.Max(-deltaHeight * speed * water * SedimentCapacityFactor, MinSedimentCapacity);

                    if (sediment > capacity || deltaHeight > 0f)
                    {
                        float amountToDeposit = deltaHeight > 0f
                            ? Math.Min(deltaHeight, sediment)
                            : (sediment - capacity) * depositSpeed;

                        sediment -= amountToDeposit;

                        elevation[idx00] += amountToDeposit * (1f - cellOffsetX) * (1f - cellOffsetZ);
                        elevation[idx00 + 1] += amountToDeposit * cellOffsetX * (1f - cellOffsetZ);
                        elevation[idx00 + res] += amountToDeposit * (1f - cellOffsetX) * cellOffsetZ;
                        elevation[idx00 + res + 1] += amountToDeposit * cellOffsetX * cellOffsetZ;
                    }
                    else
                    {
                        float amountToErode = Math.Min((capacity - sediment) * erodeSpeed, -deltaHeight);
                        for (int b = 0; b < brushCount; b++)
                        {
                            int bIdx = (nodeZ + brushDz[b]) * res + (nodeX + brushDx[b]);
                            float deltaErode = amountToErode * brushWeights[b];
                            float cur = elevation[bIdx];
                            // Don't erode deep ocean floor
                            if (cur > seaLevel - 4f)
                            {
                                float actual = Math.Min(deltaErode, cur - (seaLevel - 4f));
                                elevation[bIdx] = cur - actual;
                                sediment += actual;
                            }
                        }
                    }

                    float speedSq = speed * speed + deltaHeight * Gravity;
                    speed = speedSq > 0f ? (float)Math.Sqrt(speedSq) : 0f;
                    water *= (1f - EvaporateSpeed);

                    if (newHeight <= seaLevel - 0.5f)
                    {
                        break;
                    }
                }
            }
        }

        private static float NextFloat(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0x00FFFFFFu) * (1f / 16777216f);
        }
    }
}
