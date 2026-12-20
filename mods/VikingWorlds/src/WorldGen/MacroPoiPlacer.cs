using System;
using System.Collections.Generic;
using HarmonyLib;
using SoftReferenceableAssets;
using UnityEngine;
using VikingWorlds.Patches;

namespace VikingWorlds.WorldGen
{
    /// <summary>
    /// Tier 1 Macro-Grid Smart POI Placer.
    /// Queries <see cref="WorldMapData"/> to index all valid 64x64 m zones by biome,
    /// prioritizes Continental regions and region spreading for bosses/traders/dungeons,
    /// respects custom polar/outer-ring distances, and falls back to the flattest valid spots.
    /// </summary>
    internal static class MacroPoiPlacer
    {
        private struct ZoneCandidate
        {
            public Vector2s ZoneId;
            public float CenterX;
            public float CenterZ;
            public float DistFromOrigin;
            public float ElevAboveSea;
            public float Slope;
            public byte RegionId;
            public bool IsContinental;
        }

        private sealed class MacroZoneIndex
        {
            public readonly WorldMapData Map;
            public readonly List<ZoneCandidate>[] ByBiome;

            public MacroZoneIndex(WorldMapData map)
            {
                Map = map;
                ByBiome = new List<ZoneCandidate>[9];
                for (int i = 0; i < 9; i++)
                {
                    ByBiome[i] = new List<ZoneCandidate>(256);
                }

                float maxR = map.WorldRadius - 128f;
                float maxRSq = maxR * maxR;
                int maxZone = (int)(maxR / 64f);
                float sea = map.SeaLevel;
                WorldRegion[] regions = map.Regions;

                for (int zz = -maxZone; zz <= maxZone; zz++)
                {
                    float cz = zz * 64f;
                    float cz2 = cz * cz;
                    for (int zx = -maxZone; zx <= maxZone; zx++)
                    {
                        float cx = zx * 64f;
                        float rSq = cx * cx + cz2;
                        if (rSq > maxRSq) continue;

                        WorldBiome biome = map.SampleBiome(cx, cz);
                        float elevAboveSea = map.SampleElevation(cx, cz) - sea;
                        if (biome == WorldBiome.Ocean && elevAboveSea < -4f) continue;

                        byte rid = map.SampleRegionId(cx, cz);
                        bool isCont = regions != null && rid < regions.Length &&
                            (regions[rid].Preset == RegionPreset.Continental || regions[rid].Preset == RegionPreset.Starter);

                        ByBiome[(int)biome].Add(new ZoneCandidate
                        {
                            ZoneId = new Vector2s((short)zx, (short)zz),
                            CenterX = cx,
                            CenterZ = cz,
                            DistFromOrigin = (float)Math.Sqrt(rSq),
                            ElevAboveSea = elevAboveSea,
                            Slope = map.SampleSlope(cx, cz),
                            RegionId = rid,
                            IsContinental = isCont
                        });
                    }
                }
            }
        }

        private static readonly AccessTools.FieldRef<ZoneSystem, Dictionary<Vector2s, ZoneSystem.LocationInstance>> s_locationInstances =
            AccessTools.FieldRefAccess<ZoneSystem, Dictionary<Vector2s, ZoneSystem.LocationInstance>>("m_locationInstances");

        private static readonly Func<ZoneSystem, ZoneSystem.ZoneLocation, int> s_countNrOfLocation =
            AccessTools.MethodDelegate<Func<ZoneSystem, ZoneSystem.ZoneLocation, int>>(
                AccessTools.Method(typeof(ZoneSystem), "CountNrOfLocation", new[] { typeof(ZoneSystem.ZoneLocation) }));

        private static readonly Func<ZoneSystem, Vector2s, bool> s_isZoneGenerated =
            AccessTools.MethodDelegate<Func<ZoneSystem, Vector2s, bool>>(
                AccessTools.Method(typeof(ZoneSystem), "IsZoneGenerated", new[] { typeof(Vector2s) }));

        private static readonly Action<ZoneSystem, ZoneSystem.ZoneLocation, Vector3, bool> s_registerLocation =
            AccessTools.MethodDelegate<Action<ZoneSystem, ZoneSystem.ZoneLocation, Vector3, bool>>(
                AccessTools.Method(typeof(ZoneSystem), "RegisterLocation", new[] { typeof(ZoneSystem.ZoneLocation), typeof(Vector3), typeof(bool) }));

        private static readonly Func<ZoneSystem, AssetID, string, Vector3, float, bool, bool> s_haveLocationInRange =
            AccessTools.MethodDelegate<Func<ZoneSystem, AssetID, string, Vector3, float, bool, bool>>(
                AccessTools.Method(typeof(ZoneSystem), "HaveLocationInRange", new[] { typeof(AssetID), typeof(string), typeof(Vector3), typeof(float), typeof(bool) }));

        private static MacroZoneIndex? s_cachedIndex;

        public static void ClearCache()
        {
            s_cachedIndex = null;
        }

        private static MacroZoneIndex GetOrBuildIndex(WorldMapData map)
        {
            if (s_cachedIndex != null && ReferenceEquals(s_cachedIndex.Map, map))
            {
                return s_cachedIndex;
            }
            s_cachedIndex = new MacroZoneIndex(map);
            return s_cachedIndex;
        }

        public static int PlaceLocation(ZoneSystem zs, ZoneSystem.ZoneLocation location, WorldMapData map)
        {
            int placed = s_countNrOfLocation(zs, location);
            if ((location.m_unique && placed > 0) || placed >= location.m_quantity)
            {
                return 0;
            }

            MacroZoneIndex index = GetOrBuildIndex(map);
            Dictionary<Vector2s, ZoneSystem.LocationInstance> instances = s_locationInstances(zs);
            string locName = !string.IsNullOrEmpty(location.m_name) ? location.m_name : location.m_prefab.m_assetID.ToString();

            var candidates = new List<ZoneCandidate>(512);
            for (int b = 0; b <= (int)WorldBiome.DeepNorth; b++)
            {
                Heightmap.Biome vb = WorldGeneratorPatches.ToValheimBiome((WorldBiome)b);
                if ((location.m_biome & vb) != 0)
                {
                    candidates.AddRange(index.ByBiome[b]);
                }
            }

            if (candidates.Count == 0)
            {
                if (location.m_prioritized)
                {
                    VikingWorldsPlugin.Log.LogWarning($"[MacroPoiPlacer] No biome candidates for '{locName}' (biome={location.m_biome}).");
                }
                return 0;
            }

            bool bypassRingDist = (location.m_biome & (Heightmap.Biome.AshLands | Heightmap.Biome.DeepNorth | Heightmap.Biome.Mistlands)) != 0;
            bool isProgression = location.m_prioritized || IsProgressionLocation(locName);
            var rng = new System.Random(WorldGenerator.instance.GetSeed() ^ locName.GetStableHashCode());

            if (location.m_centerFirst)
            {
                candidates.Sort((a, b) =>
                {
                    float da = a.DistFromOrigin + (float)rng.NextDouble() * 120f;
                    float db = b.DistFromOrigin + (float)rng.NextDouble() * 120f;
                    return da.CompareTo(db);
                });
            }
            else if (isProgression)
            {
                var cont = new List<ZoneCandidate>(candidates.Count);
                var nonCont = new List<ZoneCandidate>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].IsContinental) cont.Add(candidates[i]);
                    else nonCont.Add(candidates[i]);
                }
                Shuffle(cont, rng);
                Shuffle(nonCont, rng);
                candidates.Clear();
                candidates.AddRange(cont);
                candidates.AddRange(nonCont);
            }
            else
            {
                Shuffle(candidates, rng);
            }

            float maxRadius = Mathf.Max(location.m_exteriorRadius, location.m_interiorRadius);
            float jitterMax = Mathf.Max(0f, 32f - maxRadius);
            var usedRegions = new HashSet<byte>();
            int newlyPlaced = 0;

            int subSweeps = isProgression ? 2 : 1;
            for (int sweep = 0; sweep < subSweeps && placed < location.m_quantity; sweep++)
            {
                bool enforceDistinctRegion = isProgression && sweep == 0;

                for (int i = 0; i < candidates.Count && placed < location.m_quantity; i++)
                {
                    ZoneCandidate c = candidates[i];
                    if (enforceDistinctRegion && usedRegions.Contains(c.RegionId)) continue;
                    if (instances.ContainsKey(c.ZoneId) || s_isZoneGenerated(zs, c.ZoneId)) continue;

                    if (!bypassRingDist)
                    {
                        if (location.m_minDistance != 0f && c.DistFromOrigin < location.m_minDistance - 45f) continue;
                        if (location.m_maxDistance != 0f && c.DistFromOrigin > location.m_maxDistance + 45f) continue;
                        if (location.m_minDistanceFromCenter > 0f && c.DistFromOrigin < location.m_minDistanceFromCenter - 45f) continue;
                        if (location.m_maxDistanceFromCenter > 0f && c.DistFromOrigin > location.m_maxDistanceFromCenter + 45f) continue;
                    }

                    if (c.ElevAboveSea < location.m_minAltitude - 12f || c.ElevAboveSea > location.m_maxAltitude + 12f) continue;

                    Heightmap.BiomeArea area = WorldGenerator.instance.GetBiomeArea(new Vector3(c.CenterX, 0f, c.CenterZ));
                    if ((location.m_biomeArea & area) == 0) continue;

                    for (int attempt = 0; attempt < 3; attempt++)
                    {
                        float px = c.CenterX;
                        float pz = c.CenterZ;
                        if (attempt > 0 && jitterMax > 0.5f)
                        {
                            px += (float)(rng.NextDouble() * 2.0 - 1.0) * jitterMax;
                            pz += (float)(rng.NextDouble() * 2.0 - 1.0) * jitterMax;
                        }

                        Vector3 p = new Vector3(px, 0f, pz);
                        float dist = Mathf.Sqrt(px * px + pz * pz);

                        if (!bypassRingDist)
                        {
                            if (location.m_minDistance != 0f && dist < location.m_minDistance) continue;
                            if (location.m_maxDistance != 0f && dist > location.m_maxDistance) continue;
                            if (location.m_minDistanceFromCenter > 0f && dist < location.m_minDistanceFromCenter) continue;
                            if (location.m_maxDistanceFromCenter > 0f && dist > location.m_maxDistanceFromCenter) continue;
                        }

                        Heightmap.Biome biome = WorldGenerator.instance.GetBiome(p);
                        if ((location.m_biome & biome) == 0) continue;

                        p.y = WorldGenerator.instance.GetHeight(px, pz, out Color mask);
                        float alt = p.y - 30f;
                        if (alt < location.m_minAltitude || alt > location.m_maxAltitude) continue;

                        if (location.m_inForest)
                        {
                            float ff = WorldGenerator.GetForestFactor(p);
                            if (ff < location.m_forestTresholdMin || ff > location.m_forestTresholdMax) continue;
                        }

                        WorldGenerator.instance.GetTerrainDelta(p, location.m_exteriorRadius, out float delta, out _);
                        if (delta > location.m_maxTerrainDelta || delta < location.m_minTerrainDelta) continue;

                        if (location.m_minDistanceFromSimilar > 0f &&
                            s_haveLocationInRange(zs, location.m_prefab.m_assetID, location.m_group, p, location.m_minDistanceFromSimilar, false))
                        {
                            continue;
                        }
                        if (location.m_maxDistanceFromSimilar > 0f &&
                            !s_haveLocationInRange(zs, location.m_prefab.m_assetID, location.m_groupMax, p, location.m_maxDistanceFromSimilar, true))
                        {
                            continue;
                        }

                        float veg = mask.a;
                        if (location.m_minimumVegetation > 0f && veg <= location.m_minimumVegetation) continue;
                        if (location.m_maximumVegetation < 1f && veg >= location.m_maximumVegetation) continue;

                        s_registerLocation(zs, location, p, false);
                        placed++;
                        newlyPlaced++;
                        usedRegions.Add(c.RegionId);
                        break;
                    }
                }
            }

            // Pass 2: Smart flattest-spot fallback for progression locations
            if (isProgression && placed < location.m_quantity)
            {
                float relaxedMaxDelta = Math.Max(location.m_maxTerrainDelta * 2.2f + 2f, 8f);
                var fallbackList = new List<(Vector3 pos, float delta, byte rid)>(64);

                for (int i = 0; i < candidates.Count && fallbackList.Count < 256; i++)
                {
                    ZoneCandidate c = candidates[i];
                    if (instances.ContainsKey(c.ZoneId) || s_isZoneGenerated(zs, c.ZoneId)) continue;

                    Vector3 p = new Vector3(c.CenterX, 0f, c.CenterZ);
                    if ((location.m_biome & WorldGenerator.instance.GetBiome(p)) == 0) continue;

                    p.y = WorldGenerator.instance.GetHeight(p.x, p.z, out _);
                    float alt = p.y - 30f;
                    if (alt < location.m_minAltitude - 6f || alt > location.m_maxAltitude + 6f) continue;

                    if (location.m_minDistanceFromSimilar > 0f &&
                        s_haveLocationInRange(zs, location.m_prefab.m_assetID, location.m_group, p, location.m_minDistanceFromSimilar, false))
                    {
                        continue;
                    }

                    WorldGenerator.instance.GetTerrainDelta(p, location.m_exteriorRadius, out float delta, out _);
                    if (delta <= relaxedMaxDelta)
                    {
                        fallbackList.Add((p, delta, c.RegionId));
                    }
                }

                fallbackList.Sort((a, b) => a.delta.CompareTo(b.delta));
                for (int i = 0; i < fallbackList.Count && placed < location.m_quantity; i++)
                {
                    var item = fallbackList[i];
                    Vector2s zid = ZoneSystem.GetZone(item.pos);
                    if (instances.ContainsKey(zid)) continue;

                    if (location.m_minDistanceFromSimilar > 0f &&
                        s_haveLocationInRange(zs, location.m_prefab.m_assetID, location.m_group, item.pos, location.m_minDistanceFromSimilar, false))
                    {
                        continue;
                    }

                    s_registerLocation(zs, location, item.pos, false);
                    placed++;
                    newlyPlaced++;
                }
            }

            if (location.m_prioritized || placed < location.m_quantity)
            {
                VikingWorldsPlugin.Log.LogInfo($"[MacroPoiPlacer] '{locName}': placed {placed}/{location.m_quantity} (+{newlyPlaced} new).");
            }

            return newlyPlaced;
        }

        private static bool IsProgressionLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("StartTemple", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Eikthyr", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("GDKing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Bonemass", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Dragonqueen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("GoblinKing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Mistlands_DvergrBoss", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Fader", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Vendor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Hildir", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("BogWitch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Crypt", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("TrollCave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("FrostCaves", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("InfestedMine", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("DvergrTown", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("CharredFortress", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("GoblinCamp", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
