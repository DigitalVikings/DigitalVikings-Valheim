using System;
using UnityEngine;
using VikingWorlds.WorldGen;

namespace VikingWorlds.UI
{
    /// <summary>
    /// Renders <see cref="WorldMapData"/> into a <c>512x512</c> <see cref="Texture2D"/>
    /// for the World-Gen Studio preview across all <see cref="MapPreviewView"/> modes.
    /// </summary>
    public static class MapPreviewRenderer
    {
        public const int PreviewSize = 512;

        public static void RenderToTexture(WorldMapData map, MapPreviewView view, Texture2D target, Color32[] buffer)
        {
            if (map == null || target == null) return;

            int res = map.Resolution;
            float sea = map.SeaLevel;

            for (int py = 0; py < PreviewSize; py++)
            {
                // Keep North (+Z) at top (Texture2D y=0 is bottom, so py maps directly to gz!)
                int gz = Math.Min(res - 1, (py * res) / PreviewSize);
                int row = gz * res;
                int outRow = py * PreviewSize;

                for (int px = 0; px < PreviewSize; px++)
                {
                    int gx = Math.Min(res - 1, (px * res) / PreviewSize);
                    int idx = row + gx;

                    float elev = map.Elevation[idx];
                    float shade = ComputeHillshade(map.Elevation, res, gx, gz, map.CellSize);

                    Color32 col = view switch
                    {
                        MapPreviewView.Elevation => RenderElevationPixel(elev, sea, shade),
                        MapPreviewView.Hydrology => RenderWatershedHydrologyPixel(map, gx, gz, shade),
                        MapPreviewView.Moisture => RenderMoisturePixel(elev, sea, map.Moisture[idx], shade),
                        MapPreviewView.Temperature => RenderTemperaturePixel(elev, sea, map.Temperature[idx], shade),
                        MapPreviewView.Biomes => RenderBiomePixel((WorldBiome)map.BiomeId[idx], elev, sea, map.RiverFlow[idx], shade),
                        MapPreviewView.Regions => RenderRegionPixel(map, idx, gx, gz),
                        _ => RenderElevationPixel(elev, sea, shade)
                    };

                    buffer[outRow + px] = col;
                }
            }

            if (view == MapPreviewView.Regions && map.Regions != null && map.Regions.Length > 0)
            {
                DrawRegionSiteMarkers(map, buffer);
            }

            target.SetPixels32(buffer);
            target.Apply(updateMipmaps: false, makeNoLongerReadable: false);
        }

        private static Color32 RenderElevationPixel(float elev, float sea, float shade)
        {
            float r, g, b;
            if (elev <= sea)
            {
                float t = Clamp01((sea - elev) / 90f);
                r = Lerp(62f, 12f, t);
                g = Lerp(135f, 34f, t);
                b = Lerp(185f, 78f, t);
            }
            else
            {
                float h = elev - sea;
                if (h < 35f)
                {
                    float t = h / 35f;
                    r = Lerp(76f, 138f, t);
                    g = Lerp(148f, 168f, t);
                    b = Lerp(68f, 84f, t);
                }
                else if (h < 95f)
                {
                    float t = (h - 35f) / 60f;
                    r = Lerp(138f, 140f, t);
                    g = Lerp(168f, 108f, t);
                    b = Lerp(84f, 76f, t);
                }
                else
                {
                    float t = Clamp01((h - 95f) / 85f);
                    r = Lerp(140f, 245f, t);
                    g = Lerp(108f, 248f, t);
                    b = Lerp(76f, 252f, t);
                }

                float factor = 0.72f + shade * 0.45f;
                r *= factor;
                g *= factor;
                b *= factor;
            }
            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        public static Color32 RenderWatershedHydrologyPixel(WorldMapData map, int gx, int gz, float shade)
        {
            int res = map.Resolution;
            int idx = gz * res + gx;
            float elev = map.Elevation[idx];
            float sea = map.SeaLevel;

            if (elev <= sea)
            {
                float t = Clamp01((sea - elev) / 90f);
                return new Color32(ClampByte(Lerp(32f, 12f, t)), ClampByte(Lerp(72f, 28f, t)), ClampByte(Lerp(120f, 68f, t)), 255);
            }

            if (map.Watersheds == null || map.Watersheds.Length == 0)
            {
                return RenderHydrologyPixel(elev, sea, map.RiverFlow[idx], map.WaterDepth[idx], shade);
            }

            int wsId = map.WatershedId[idx];
            float factor = 0.78f + shade * 0.30f;
            float r, g, b;

            if (wsId > 0)
            {
                float hue = (wsId * 0.61803398875f) % 1f;
                float sat = 0.42f + ((wsId * 17) % 5) * 0.03f;
                float val = 0.62f + ((wsId * 29) % 4) * 0.04f;
                HsvToRgb(hue, sat, val, out float hr, out float hg, out float hb);
                r = hr * 255f * factor;
                g = hg * 255f * factor;
                b = hb * 255f * factor;
            }
            else
            {
                r = 98f * factor;
                g = 108f * factor;
                b = 96f * factor;
            }

            // Crisp 1px watershed divide lines
            bool isDivide = false;
            if (gx + 1 < res)
            {
                int eastIdx = idx + 1;
                if (map.Elevation[eastIdx] > sea)
                {
                    int eastWs = map.WatershedId[eastIdx];
                    if (eastWs != wsId && (wsId > 0 || eastWs > 0)) isDivide = true;
                }
            }
            if (!isDivide && gz + 1 < res)
            {
                int northIdx = idx + res;
                if (map.Elevation[northIdx] > sea)
                {
                    int northWs = map.WatershedId[northIdx];
                    if (northWs != wsId && (wsId > 0 || northWs > 0)) isDivide = true;
                }
            }
            if (isDivide)
            {
                r *= 0.38f;
                g *= 0.38f;
                b *= 0.38f;
            }

            // Log-scaled upstream drainage area overlay (only inside kept watersheds)
            if (wsId > 0)
            {
                float cellArea = map.CellSize * map.CellSize;
                float cells = map.UpstreamArea[idx] / cellArea;
                if (cells >= 4f)
                {
                    float t = Clamp01(((float)Math.Log10(cells) - 0.60206f) / (3.39794f - 0.60206f));
                    float sr, sg, sb;
                    if (t <= 0.72f)
                    {
                        float u = t / 0.72f;
                        sr = Lerp(75f, 20f, u);
                        sg = Lerp(195f, 145f, u);
                        sb = Lerp(240f, 255f, u);
                    }
                    else
                    {
                        float u = (t - 0.72f) / 0.28f;
                        sr = Lerp(20f, 200f, u);
                        sg = Lerp(145f, 248f, u);
                        sb = 255f;
                    }

                    float blend = 0.28f + 0.70f * t;
                    r = Lerp(r, sr, blend);
                    g = Lerp(g, sg, blend);
                    b = Lerp(b, sb, blend);
                }
            }

            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        private static void HsvToRgb(float h, float s, float v, out float r, out float g, out float b)
        {
            float h6 = h * 6f;
            int i = (int)Math.Floor(h6) % 6;
            float f = h6 - (float)Math.Floor(h6);
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);
            switch (i)
            {
                case 0: r = v; g = t; b = p; break;
                case 1: r = q; g = v; b = p; break;
                case 2: r = p; g = v; b = t; break;
                case 3: r = p; g = q; b = v; break;
                case 4: r = t; g = p; b = v; break;
                default: r = v; g = p; b = q; break;
            }
        }

        private static Color32 RenderHydrologyPixel(float elev, float sea, float river, float waterDepth, float shade)
        {
            if (elev <= sea)
            {
                float t = Clamp01((sea - elev) / 90f);
                return new Color32(ClampByte(Lerp(32f, 12f, t)), ClampByte(Lerp(72f, 28f, t)), ClampByte(Lerp(120f, 68f, t)), 255);
            }

            float factor = 0.70f + shade * 0.42f;
            float r = 92f * factor;
            float g = 112f * factor;
            float b = 82f * factor;

            if (waterDepth > 0.08f)
            {
                float depthT = Clamp01(waterDepth / 6.0f);
                r = Lerp(48f, 18f, depthT);
                g = Lerp(192f, 108f, depthT);
                b = Lerp(238f, 188f, depthT);
            }
            else if (river > 0.02f)
            {
                float blend = Math.Max(0.45f, Clamp01(river * 1.45f));
                r = Lerp(r, 42f, blend);
                g = Lerp(g, 148f, blend);
                b = Lerp(b, 225f, blend);
            }
            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        private static Color32 RenderMoisturePixel(float elev, float sea, float moist, float shade)
        {
            if (elev <= sea) return new Color32(22, 48, 82, 255);

            float r, g, b;
            if (moist < 0.5f)
            {
                float t = moist * 2f;
                r = Lerp(212f, 118f, t);
                g = Lerp(166f, 168f, t);
                b = Lerp(88f, 82f, t);
            }
            else
            {
                float t = (moist - 0.5f) * 2f;
                r = Lerp(118f, 32f, t);
                g = Lerp(168f, 142f, t);
                b = Lerp(82f, 172f, t);
            }

            float factor = 0.75f + shade * 0.38f;
            return new Color32(ClampByte(r * factor), ClampByte(g * factor), ClampByte(b * factor), 255);
        }

        private static Color32 RenderTemperaturePixel(float elev, float sea, float temp, float shade)
        {
            if (elev <= sea) return new Color32(22, 48, 82, 255);

            float r, g, b;
            if (temp < 0.5f)
            {
                float t = temp * 2f;
                r = Lerp(165f, 118f, t);
                g = Lerp(215f, 178f, t);
                b = Lerp(248f, 112f, t);
            }
            else
            {
                float t = (temp - 0.5f) * 2f;
                r = Lerp(118f, 224f, t);
                g = Lerp(178f, 82f, t);
                b = Lerp(112f, 44f, t);
            }

            float factor = 0.75f + shade * 0.38f;
            return new Color32(ClampByte(r * factor), ClampByte(g * factor), ClampByte(b * factor), 255);
        }

        private static Color32 RenderBiomePixel(WorldBiome biome, float elev, float sea, float river, float shade)
        {
            GetBiomeColor(biome, out byte r0, out byte g0, out byte b0);
            float r = r0, g = g0, b = b0;

            if (biome == WorldBiome.Ocean)
            {
                float depthNorm = Clamp01((sea - elev) / 85f);
                float factor = 1.05f - depthNorm * 0.45f;
                r *= factor;
                g *= factor;
                b *= factor;
            }
            else
            {
                float factor = 0.72f + shade * 0.42f;
                r *= factor;
                g *= factor;
                b *= factor;

                if (river > 0.02f)
                {
                    float blend = Math.Max(0.45f, Clamp01(river * 1.45f));
                    r = Lerp(r, 42f, blend);
                    g = Lerp(g, 118f, blend);
                    b = Lerp(b, 178f, blend);
                }
            }

            return new Color32(ClampByte(r), ClampByte(g), ClampByte(b), 255);
        }

        private static float ComputeHillshade(float[] elev, int res, int gx, int gz, float cellSize)
        {
            int x0 = gx > 0 ? gx - 1 : 0;
            int x1 = gx < res - 1 ? gx + 1 : res - 1;
            int z0 = gz > 0 ? gz - 1 : 0;
            int z1 = gz < res - 1 ? gz + 1 : res - 1;

            float dx = (elev[gz * res + x1] - elev[gz * res + x0]) / (2f * cellSize);
            float dz = (elev[z1 * res + gx] - elev[z0 * res + gx]) / (2f * cellSize);

            float nx = -dx * 2.2f;
            float nz = -dz * 2.2f;
            float ny = 1f;
            float invLen = 1f / (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            float dot = (nx * -0.55f + ny * 0.65f + nz * 0.52f) * invLen;
            return Clamp01(dot * 0.85f + 0.25f);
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

        private static Color32 RenderRegionPixel(WorldMapData map, int idx, int gx, int gz)
        {
            float radius = map.WorldRadius;
            float wx = -radius + gx * map.CellSize;
            float wz = -radius + gz * map.CellSize;
            float r = (float)Math.Sqrt(wx * wx + wz * wz);

            if (r > radius)
            {
                return Math.Abs(r - radius) < 65f
                    ? new Color32(82, 98, 118, 255)
                    : new Color32(14, 22, 34, 255);
            }

            WorldRegion[] regions = map.Regions;
            if (regions == null || regions.Length == 0)
            {
                return new Color32(28, 36, 46, 255);
            }

            byte rid = map.RegionId[idx];
            if (rid >= regions.Length) rid = 0;
            WorldRegion reg = regions[rid];

            float channelHalf = map.Config.RegionChannelWidth * 0.5f;
            float widthNoise = WorldGen.FastNoise.Fbm(wx * 0.00045f, wz * 0.00045f, unchecked(map.Seed + 9941), octaves: 2);
            float localChHalf = channelHalf * WorldGen.FastNoise.Clamp(1.0f + widthNoise * 0.65f, 0.45f, 1.75f);
            float borderDist = map.RegionBorderDist[idx];

            if (localChHalf > 1f && borderDist < localChHalf)
            {
                float t = Clamp01(borderDist / localChHalf);
                return new Color32(
                    ClampByte(Lerp(16f, 36f, t)),
                    ClampByte(Lerp(48f, 92f, t)),
                    ClampByte(Lerp(88f, 138f, t)),
                    255);
            }

            GetRegionPresetColor(reg.Preset, out float cr, out float cg, out float cb);
            float shade = 0.88f + ((reg.Id * 37) % 11) * 0.024f;
            cr *= shade;
            cg *= shade;
            cb *= shade;

            if (r > radius * 0.82f && reg.Role != RegionRole.Core && reg.Role != RegionRole.Mid)
            {
                GetRoleTint(reg.Role, out float tr, out float tg, out float tb);
                cr = Lerp(cr, tr, 0.16f);
                cg = Lerp(cg, tg, 0.16f);
                cb = Lerp(cb, tb, 0.16f);
            }

            if (borderDist < 38f)
            {
                cr *= 0.45f;
                cg *= 0.45f;
                cb *= 0.45f;
            }

            return new Color32(ClampByte(cr), ClampByte(cg), ClampByte(cb), 255);
        }

        private static void DrawRegionSiteMarkers(WorldMapData map, Color32[] buffer)
        {
            float invSpan = 1f / (map.WorldRadius * 2f);
            for (int i = 0; i < map.Regions.Length; i++)
            {
                WorldRegion reg = map.Regions[i];
                int cx = (int)Math.Round(((reg.CenterX + map.WorldRadius) * invSpan) * (PreviewSize - 1));
                int cy = (int)Math.Round(((reg.CenterZ + map.WorldRadius) * invSpan) * (PreviewSize - 1));

                GetRoleTint(reg.Role, out float rr, out float rg, out float rb);
                var centerCol = new Color32(ClampByte(rr), ClampByte(rg), ClampByte(rb), 255);
                var outlineCol = new Color32(12, 14, 18, 255);

                for (int dy = -2; dy <= 2; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= PreviewSize) continue;
                    int row = py * PreviewSize;
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int px = cx + dx;
                        if (px < 0 || px >= PreviewSize) continue;
                        bool isInner = Math.Abs(dx) <= 1 && Math.Abs(dy) <= 1;
                        buffer[row + px] = isInner ? centerCol : outlineCol;
                    }
                }
            }
        }

        private static void GetRegionPresetColor(RegionPreset preset, out float r, out float g, out float b)
        {
            switch (preset)
            {
                case RegionPreset.Starter:     r = 156f; g = 182f; b = 74f;  break;
                case RegionPreset.Continental: r = 192f; g = 134f; b = 72f;  break;
                case RegionPreset.Archipelago: r = 66f;  g = 162f; b = 130f; break;
                default:                       r = 128f; g = 128f; b = 128f; break;
            }
        }

        private static void GetRoleTint(RegionRole role, out float r, out float g, out float b)
        {
            switch (role)
            {
                case RegionRole.Core:  r = 250f; g = 225f; b = 110f; break;
                case RegionRole.North: r = 185f; g = 225f; b = 250f; break;
                case RegionRole.South: r = 215f; g = 78f;  b = 56f;  break;
                case RegionRole.East:  r = 230f; g = 180f; b = 72f;  break;
                case RegionRole.West:  r = 155f; g = 118f; b = 195f; break;
                default:               r = 235f; g = 235f; b = 235f; break;
            }
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
        private static byte ClampByte(float v) => v <= 0f ? (byte)0 : (v >= 255f ? (byte)255 : (byte)v);
    }
}
