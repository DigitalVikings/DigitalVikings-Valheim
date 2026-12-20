using System;
using System.Collections.Generic;
using UnityEngine;
using VikingWorlds.Patches;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Water
{
    /// <summary>
    /// Singleton streaming manager for per-zone inland water simulations.
    /// Allocates zero memory/CPU for dry or open-ocean zones, ticks awake wet zones
    /// at 20 Hz, and lazily spawns/wakes neighbors when water spills across zone seams.
    /// </summary>
    public sealed class ZoneWaterManager : MonoBehaviour
    {
        private const float SimStepSeconds = 0.05f; // 20 Hz

        public static bool EnableRuntimeHydraulics = false;

        private static ZoneWaterManager? s_instance;
        private static readonly Dictionary<long, Heightmap> s_loadedHeightmaps = new Dictionary<long, Heightmap>(64);
        private static readonly Dictionary<long, ZoneWaterSim> s_wetZones = new Dictionary<long, ZoneWaterSim>(32);
        private static readonly Dictionary<long, InlandWaterVolume> s_volumes = new Dictionary<long, InlandWaterVolume>(32);
        private static readonly List<ZoneWaterSim> s_simSnapshot = new List<ZoneWaterSim>(32);
        private static readonly List<(int zx, int zz)> s_pendingSpills = new List<(int zx, int zz)>(8);

        private float _accumulator;

        public static long GetZoneKey(int zx, int zz) => ((long)zx << 32) | (uint)zz;

        public static void WorldToZone(float x, float z, out int zx, out int zz)
        {
            zx = Mathf.FloorToInt((x + 32f) / 64f);
            zz = Mathf.FloorToInt((z + 32f) / 64f);
        }

        public static void OnHeightmapRegenerated(Heightmap? hm)
        {
            if (!EnableRuntimeHydraulics) return;
            if (hm == null || hm.m_width != 64) return;

            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null || map.CompletedStageIndex < WorldGenPipeline.GetStageIndex("hydrology"))
            {
                return;
            }

            Vector3 pos = hm.transform.position;
            WorldToZone(pos.x, pos.z, out int zx, out int zz);
            long key = GetZoneKey(zx, zz);
            s_loadedHeightmaps[key] = hm;

            if (s_wetZones.TryGetValue(key, out ZoneWaterSim existing))
            {
                existing.RefreshTerrain(hm);
                WakeNeighbors(zx, zz);
                return;
            }

            if (ZoneHasStage5Water(zx, zz, map))
            {
                EnsureDriver();
                CreateWetZone(zx, zz, key, hm, map);
            }
            WakeNeighbors(zx, zz);
        }

        public static void OnHeightmapDestroyed(Heightmap? hm)
        {
            if (hm == null || hm.m_width != 64) return;

            Vector3 pos = hm.transform.position;
            WorldToZone(pos.x, pos.z, out int zx, out int zz);
            long key = GetZoneKey(zx, zz);

            s_loadedHeightmaps.Remove(key);
            s_wetZones.Remove(key);
            if (s_volumes.TryGetValue(key, out InlandWaterVolume vol))
            {
                if (vol != null) Destroy(vol.gameObject);
                s_volumes.Remove(key);
            }
        }

        public static bool TryGetWaterSurface(Vector3 pos, out float surfaceY, out Vector2 velocity)
        {
            WorldToZone(pos.x, pos.z, out int zx, out int zz);
            if (s_wetZones.TryGetValue(GetZoneKey(zx, zz), out ZoneWaterSim sim))
            {
                return sim.TrySampleSurface(pos.x, pos.z, out surfaceY, out velocity);
            }

            surfaceY = -10000f;
            velocity = Vector2.zero;
            return false;
        }

        public static bool TryGetGlobalCell(int gx, int gz, out float terrainY, out float depth, out bool isWet)
        {
            int zx = gx >= 0 ? gx / 32 : (gx - 31) / 32;
            int zz = gz >= 0 ? gz / 32 : (gz - 31) / 32;
            int cx = gx - zx * 32;
            int cz = gz - zz * 32;
            long key = GetZoneKey(zx, zz);

            if (s_wetZones.TryGetValue(key, out ZoneWaterSim sim))
            {
                int idx = cz * ZoneWaterSim.GridSize + cx;
                terrainY = sim.TerrainY[idx];
                depth = sim.Depth[idx];
                isWet = depth >= ZoneWaterSim.MinVisibleDepth && terrainY + depth > ZoneWaterSim.OceanLevel + 0.02f;
                return true;
            }

            if (s_loadedHeightmaps.TryGetValue(key, out Heightmap hm) && hm != null)
            {
                terrainY = hm.GetHeight(cx * 2 + 1, cz * 2 + 1);
                depth = 0f;
                isWet = false;
                return true;
            }

            terrainY = ZoneWaterSim.OceanLevel;
            depth = 0f;
            isWet = false;
            return false;
        }

        public static void RefreshAllMaterials(Material mat)
        {
            foreach (var kvp in s_volumes)
            {
                if (kvp.Value != null) kvp.Value.ApplyMaterial(mat);
            }
        }

        public static void Cleanup()
        {
            foreach (var kvp in s_volumes)
            {
                if (kvp.Value != null) Destroy(kvp.Value.gameObject);
            }
            s_volumes.Clear();
            s_wetZones.Clear();
            s_loadedHeightmaps.Clear();
            s_simSnapshot.Clear();
            s_pendingSpills.Clear();

            if (s_instance != null)
            {
                Destroy(s_instance.gameObject);
                s_instance = null;
            }

            InlandWaterVolume.DestroySharedMaterial();
        }

        private void Update()
        {
            InlandWaterVolume.UpdateMaterialTime(Time.time);
        }

        private void FixedUpdate()
        {
            _accumulator += Time.fixedDeltaTime;
            if (_accumulator < SimStepSeconds) return;

            // Cap catch-up to 2 steps per FixedUpdate to avoid spiral of death
            int steps = 0;
            while (_accumulator >= SimStepSeconds && steps < 2)
            {
                _accumulator -= SimStepSeconds;
                StepSimulation(SimStepSeconds);
                steps++;
            }
            if (_accumulator > SimStepSeconds) _accumulator = 0f;
        }

        private static void StepSimulation(float dt)
        {
            WorldMapData? map = WorldGeneratorPatches.ActiveMap;
            if (map == null || s_wetZones.Count == 0) return;

            s_simSnapshot.Clear();
            foreach (var kvp in s_wetZones)
            {
                s_simSnapshot.Add(kvp.Value);
            }

            // Pass 1: BeginTick (snapshot + clear velocity)
            for (int i = 0; i < s_simSnapshot.Count; i++)
            {
                ZoneWaterSim sim = s_simSnapshot[i];
                if (sim.IsSleeping) continue;
                sim.BeginTick();
            }

            // Pass 2: 2 LISFLOOD-FP substeps (0.025 s each)
            s_pendingSpills.Clear();
            float subDt = dt * 0.5f;
            for (int sub = 0; sub < 2; sub++)
            {
                for (int i = 0; i < s_simSnapshot.Count; i++)
                {
                    ZoneWaterSim sim = s_simSnapshot[i];
                    if (sim.IsSleeping) continue;

                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX + 1, sim.ZoneZ), out ZoneWaterSim? right);
                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX, sim.ZoneZ + 1), out ZoneWaterSim? up);

                    bool spillR = false, spillU = false;
                    sim.StepFluxes(subDt, right, up, ref spillR, ref spillU);
                    if (spillR) s_pendingSpills.Add((sim.ZoneX + 1, sim.ZoneZ));
                    if (spillU) s_pendingSpills.Add((sim.ZoneX, sim.ZoneZ + 1));
                }

                for (int i = 0; i < s_simSnapshot.Count; i++)
                {
                    ZoneWaterSim sim = s_simSnapshot[i];
                    if (sim.IsSleeping) continue;

                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX - 1, sim.ZoneZ), out ZoneWaterSim? left);
                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX + 1, sim.ZoneZ), out ZoneWaterSim? right);
                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX, sim.ZoneZ - 1), out ZoneWaterSim? down);
                    s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX, sim.ZoneZ + 1), out ZoneWaterSim? up);

                    bool spillL = false, spillD = false;
                    sim.StepDepths(subDt, left, right, down, up, ref spillL, ref spillD);
                    if (spillL) s_pendingSpills.Add((sim.ZoneX - 1, sim.ZoneZ));
                    if (spillD) s_pendingSpills.Add((sim.ZoneX, sim.ZoneZ - 1));
                }
            }

            // Pass 3: EndTick (mesh dirtiness + calm sleep)
            for (int i = 0; i < s_simSnapshot.Count; i++)
            {
                ZoneWaterSim sim = s_simSnapshot[i];
                if (sim.IsSleeping) continue;
                sim.EndTick(dt);
            }

            // Lazily spawn loaded dry neighbors when water spills across a seam
            for (int i = 0; i < s_pendingSpills.Count; i++)
            {
                (int zx, int zz) = s_pendingSpills[i];
                long nKey = GetZoneKey(zx, zz);
                if (!s_wetZones.ContainsKey(nKey) && s_loadedHeightmaps.TryGetValue(nKey, out Heightmap hm) && hm != null)
                {
                    CreateWetZone(zx, zz, nKey, hm, map);
                }
            }

            // Pass 3: Sync neighbor seam dirtiness & rebuild dirty meshes
            for (int i = 0; i < s_simSnapshot.Count; i++)
            {
                ZoneWaterSim sim = s_simSnapshot[i];
                if (!sim.MeshDirty) continue;

                if (s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX - 1, sim.ZoneZ), out ZoneWaterSim? l)) l.MeshDirty = true;
                if (s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX + 1, sim.ZoneZ), out ZoneWaterSim? r)) r.MeshDirty = true;
                if (s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX, sim.ZoneZ - 1), out ZoneWaterSim? d)) d.MeshDirty = true;
                if (s_wetZones.TryGetValue(GetZoneKey(sim.ZoneX, sim.ZoneZ + 1), out ZoneWaterSim? u)) u.MeshDirty = true;
            }

            for (int i = 0; i < s_simSnapshot.Count; i++)
            {
                ZoneWaterSim sim = s_simSnapshot[i];
                if (!sim.MeshDirty) continue;

                if (s_volumes.TryGetValue(sim.ZoneKey, out InlandWaterVolume vol) && vol != null)
                {
                    vol.RebuildMesh(sim);
                }
                sim.MeshDirty = false;
            }
        }

        private static bool ZoneHasStage5Water(int zx, int zz, WorldMapData map)
        {
            float ox = zx * 64f - 32f;
            float oz = zz * 64f - 32f;
            for (int iz = 0; iz < 16; iz++)
            {
                float wz = oz + (iz + 0.5f) * 4f;
                for (int ix = 0; ix < 16; ix++)
                {
                    float wx = ox + (ix + 0.5f) * 4f;
                    if ((map.RiverIndex != null && map.RiverIndex.TrySampleRiverWaterSurface(wx, wz, out _)) ||
                        map.SampleWaterDepth(wx, wz) >= ZoneWaterSim.MinVisibleDepth)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void CreateWetZone(int zx, int zz, long key, Heightmap hm, WorldMapData map)
        {
            var sim = new ZoneWaterSim(zx, zz, key);
            sim.Initialize(hm, map);
            s_wetZones[key] = sim;

            var go = new GameObject($"InlandWater_{zx}_{zz}");
            var vol = go.AddComponent<InlandWaterVolume>();
            vol.Initialize(sim);
            s_volumes[key] = vol;
        }

        private static void WakeNeighbors(int zx, int zz)
        {
            if (s_wetZones.TryGetValue(GetZoneKey(zx - 1, zz), out ZoneWaterSim l)) { l.Wake(); l.MeshDirty = true; }
            if (s_wetZones.TryGetValue(GetZoneKey(zx + 1, zz), out ZoneWaterSim r)) { r.Wake(); r.MeshDirty = true; }
            if (s_wetZones.TryGetValue(GetZoneKey(zx, zz - 1), out ZoneWaterSim d)) { d.Wake(); d.MeshDirty = true; }
            if (s_wetZones.TryGetValue(GetZoneKey(zx, zz + 1), out ZoneWaterSim u)) { u.Wake(); u.MeshDirty = true; }
        }

        private static void EnsureDriver()
        {
            if (s_instance != null) return;
            var go = new GameObject("VikingWorlds_WaterManager");
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<ZoneWaterManager>();
        }
    }
}
