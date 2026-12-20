using System;

namespace VikingWorlds.WorldGen.Passes
{
    internal static class ClimatePass
    {
        public static void Execute(
            float[] elevation,
            float[] riverFlow,
            float[] moisture,
            float[] temperature,
            int seed,
            WorldMapConfig config)
        {
            int res = config.Resolution;
            float radius = config.WorldRadius;
            float cellSize = (radius * 2f) / (res - 1);
            float seaLevel = config.SeaLevel;

            // Prevailing wind direction (WindAngleRadians or WindAngleDegrees >= 0, else seeded)
            float windAngle = config.WindAngleRadians
                ?? (config.WindAngleDegrees >= 0f
                    ? config.WindAngleDegrees * (float)(Math.PI / 180.0)
                    : (((seed & 0xFF) / 255f - 0.5f) * 0.85f));
            float orographicStrength = FastNoise.Clamp(config.OrographicRainStrength, 0f, 1f);
            float moistureBias = config.MoistureBias;
            float tempBias = config.TemperatureBias;
            float windX = (float)Math.Cos(windAngle);
            float windZ = (float)Math.Sin(windAngle);

            float maxAbs = Math.Max(Math.Abs(windX), Math.Abs(windZ));
            float stepX = windX / maxAbs;
            float stepZ = windZ / maxAbs;

            // Lateral perpendicular vector for cross-wind moisture diffusion (eliminates horizontal streaks)
            float perpX = -stepZ * 0.85f;
            float perpZ = stepX * 0.85f;

            int startX = stepX >= 0f ? 0 : res - 1;
            int endX = stepX >= 0f ? res : -1;
            int incX = stepX >= 0f ? 1 : -1;

            int startZ = stepZ >= 0f ? 0 : res - 1;
            int endZ = stepZ >= 0f ? res : -1;
            int incZ = stepZ >= 0f ? 1 : -1;

            float[] airMoisture = new float[res * res];

            for (int gz = startZ; gz != endZ; gz += incZ)
            {
                int row = gz * res;
                for (int gx = startX; gx != endX; gx += incX)
                {
                    int idx = row + gx;
                    float elev = elevation[idx];

                    float ux = gx - stepX;
                    float uz = gz - stepZ;

                    float upwindAir;
                    float upwindElev;
                    if (ux < 1f || ux >= res - 2 || uz < 1f || uz >= res - 2)
                    {
                        upwindAir = 0.88f;
                        upwindElev = seaLevel;
                    }
                    else
                    {
                        // Sample strictly from already-computed upwind cells (no uninitialized forward reads)
                        float aDiag = SampleGridBilinear(airMoisture, res, ux, uz);
                        float aX = airMoisture[row + (gx - incX)];
                        float aZ = airMoisture[(gz - incZ) * res + gx];
                        upwindAir = aDiag * 0.50f + (aX + aZ) * 0.25f;
                        upwindElev = SampleGridBilinear(elevation, res, ux, uz);
                    }

                    if (elev <= seaLevel)
                    {
                        // Fast ocean evaporation recharges air moisture and erases leeward wakes over open sea
                        float recharged = FastNoise.Lerp(upwindAir, 0.94f, 0.24f);
                        airMoisture[idx] = recharged;
                        moisture[idx] = recharged;
                    }
                    else
                    {
                        float dElev = Math.Max(0f, elev - Math.Max(seaLevel, upwindElev));
                        // Orographic uplift mainly depletes moisture on steep hills/mountains
                        float orographicPrecip = elev > seaLevel + 24f ? FastNoise.Clamp01(dElev * 0.022f) : 0f;
                        float baseDecay = 0.0014f;
                        float precip = Math.Min(upwindAir, baseDecay + orographicPrecip * upwindAir * orographicStrength);

                        float nextAir = FastNoise.Clamp01(upwindAir - precip);
                        airMoisture[idx] = nextAir;

                        float wz = -radius + gz * cellSize;
                        float wx = -radius + gx * cellSize;
                        float localNoise = FastNoise.Fbm(wx * 0.00055f, wz * 0.00055f, seed + 3001, octaves: 3) * 0.14f;
                        float riverBoost = riverFlow[idx] * 0.28f;
                        // Coastal humidity boost for low-lying shorelines
                        float coastalBoost = (1f - FastNoise.SmoothStep(seaLevel, seaLevel + 18f, elev)) * 0.18f;

                        float groundM = nextAir * 0.86f + orographicPrecip * 0.25f + riverBoost + coastalBoost + localNoise + moistureBias;
                        moisture[idx] = FastNoise.Clamp01(groundM);
                    }
                }
            }

            // Light 3x3 diffusion pass on land moisture for smooth regional climate gradients
            float[] smoothed = new float[res * res];
            Buffer.BlockCopy(moisture, 0, smoothed, 0, res * res * sizeof(float));
            for (int gz = 1; gz < res - 1; gz++)
            {
                int row = gz * res;
                for (int gx = 1; gx < res - 1; gx++)
                {
                    int idx = row + gx;
                    if (elevation[idx] <= seaLevel) continue;

                    float avg = (
                        moisture[idx - res - 1] + moisture[idx - res] + moisture[idx - res + 1] +
                        moisture[idx - 1]       + moisture[idx] * 2f  + moisture[idx + 1] +
                        moisture[idx + res - 1] + moisture[idx + res] + moisture[idx + res + 1]) * 0.1f;
                    smoothed[idx] = avg;
                }
            }
            Buffer.BlockCopy(smoothed, 0, moisture, 0, res * res * sizeof(float));

            // Temperature pass: latitude (North = freezing DeepNorth, South = scorching AshLands) + altitude lapse rate
            for (int gz = 0; gz < res; gz++)
            {
                float wz = -radius + gz * cellSize;
                float latNorm = wz / radius;
                int row = gz * res;

                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    int idx = row + gx;
                    float elev = elevation[idx];

                    float baseTemp = 0.60f - latNorm * 0.48f;
                    float altAboveSea = Math.Max(0f, elev - seaLevel);
                    float lapse = (altAboveSea / 140f) * 0.54f;
                    float climateNoise = FastNoise.Fbm(wx * 0.00045f, wz * 0.00045f, seed + 4513, octaves: 3) * 0.07f;

                    temperature[idx] = FastNoise.Clamp01(baseTemp - lapse + climateNoise + tempBias);
                }
            }
        }

        private static float SampleGridBilinear(float[] data, int res, float gx, float gz)
        {
            if (gx < 0f) gx = 0f;
            else if (gx > res - 1.001f) gx = res - 1.001f;
            if (gz < 0f) gz = 0f;
            else if (gz > res - 1.001f) gz = res - 1.001f;

            int x0 = (int)gx;
            int z0 = (int)gz;
            int x1 = x0 + 1;
            int z1 = z0 + 1;
            float tx = gx - x0;
            float tz = gz - z0;

            int r0 = z0 * res;
            int r1 = z1 * res;

            float v0 = data[r0 + x0] + (data[r0 + x1] - data[r0 + x0]) * tx;
            float v1 = data[r1 + x0] + (data[r1 + x1] - data[r1 + x0]) * tx;
            return v0 + (v1 - v0) * tz;
        }
    }
}
