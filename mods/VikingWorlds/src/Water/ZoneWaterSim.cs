using System;
using System.Collections.Generic;
using UnityEngine;
using VikingWorlds.WorldGen;

namespace VikingWorlds.Water
{
    /// <summary>
    /// Per-zone 32x32 (2 m cell) LISFLOOD-FP (Bates et al., 2010) Local Inertia 2D Shallow Water solver.
    /// Uses staggered face unit-discharges (Qx, Qz), exact sill flow depth, Manning bed roughness,
    /// and pure catchment-scaled discharge boundaries at headwater springs and unloaded upstream inlets.
    /// </summary>
    public sealed class ZoneWaterSim
    {
        public const int GridSize = 32;
        public const int CellCount = GridSize * GridSize;
        public const float CellSize = 2.0f;
        public const float OceanLevel = 30.0f;
        public const float MinVisibleDepth = 0.04f;

        private const float Gravity = 9.81f;
        private const float ManningN = 0.045f;
        private const float ManningN2 = ManningN * ManningN;
        private const float MinFlowDepth = 0.001f;

        private const float CalmDeltaThreshold = 0.0008f;
        private const float CalmVelThreshold = 0.02f;
        private const float MeshDirtyThreshold = 0.004f;
        private const float SleepDelaySeconds = 2.0f;

        public int ZoneX { get; }
        public int ZoneZ { get; }
        public long ZoneKey { get; }
        public float OriginX { get; }
        public float OriginZ { get; }

        public bool IsSleeping { get; private set; }
        public bool MeshDirty { get; set; }
        public bool HasWater { get; private set; }
        public float MinSurfaceY { get; private set; } = OceanLevel;
        public float MaxSurfaceY { get; private set; } = OceanLevel;

        public readonly float[] TerrainY = new float[CellCount];
        public readonly float[] Depth = new float[CellCount];
        public readonly float[] Qx = new float[CellCount];
        public readonly float[] Qz = new float[CellCount];
        public readonly float[] InflowRate = new float[CellCount];
        public readonly byte[] InletEdge = new byte[CellCount];

        public readonly float[] VelX = new float[CellCount];
        public readonly float[] VelZ = new float[CellCount];

        private readonly float[] _prevDepth = new float[CellCount];
        private float _calmTimer;
        private bool _hasActiveInlets;

        public ZoneWaterSim(int zoneX, int zoneZ, long zoneKey)
        {
            ZoneX = zoneX;
            ZoneZ = zoneZ;
            ZoneKey = zoneKey;
            OriginX = zoneX * 64f - 32f;
            OriginZ = zoneZ * 64f - 32f;
        }

        public void Initialize(Heightmap hm, WorldMapData map)
        {
            HasWater = false;

            for (int cz = 0; cz < GridSize; cz++)
            {
                int row = cz * GridSize;
                for (int cx = 0; cx < GridSize; cx++)
                {
                    TerrainY[row + cx] = hm.GetHeight(cx * 2 + 1, cz * 2 + 1);
                }
            }

            Array.Clear(Depth, 0, CellCount);
            Array.Clear(Qx, 0, CellCount);
            Array.Clear(Qz, 0, CellCount);
            Array.Clear(InflowRate, 0, CellCount);
            Array.Clear(InletEdge, 0, CellCount);
            Array.Clear(VelX, 0, CellCount);
            Array.Clear(VelZ, 0, CellCount);

            var westInlets = new List<int>(8);
            var eastInlets = new List<int>(8);
            var southInlets = new List<int>(8);
            var northInlets = new List<int>(8);

            for (int cz = 0; cz < GridSize; cz++)
            {
                float wz = OriginZ + (cz + 0.5f) * CellSize;
                int row = cz * GridSize;
                for (int cx = 0; cx < GridSize; cx++)
                {
                    float wx = OriginX + (cx + 0.5f) * CellSize;
                    int idx = row + cx;
                    float ty = TerrainY[idx];

                    float splineSurfElev = 0f;
                    bool hasSplineSurf = map.RiverIndex != null && map.RiverIndex.TrySampleRiverWaterSurface(wx, wz, out splineSurfElev);
                    if (ty > OceanLevel + 0.05f && (hasSplineSurf || map.TrySampleWaterSurface(wx, wz, out float mapSurfElev)))
                    {
                        float effectiveSurf = hasSplineSurf ? splineSurfElev : 0f;
                        if (!hasSplineSurf)
                        {
                            map.TrySampleWaterSurface(wx, wz, out effectiveSurf);
                        }
                        float targetSurfY = effectiveSurf + OceanLevel;
                        float rawD = Math.Min(16f, targetSurfY - ty);
                        if (rawD >= MinVisibleDepth)
                        {
                            float rf = map.SampleRiverFlow(wx, wz);
                            bool isRiver = hasSplineSurf || rf > 0.15f;

                            if (isRiver)
                            {
                                float maxSlope = 0.005f;
                                if (cx > 0) maxSlope = Math.Max(maxSlope, Math.Abs(ty - TerrainY[idx - 1]) / CellSize);
                                if (cx < GridSize - 1) maxSlope = Math.Max(maxSlope, Math.Abs(ty - TerrainY[idx + 1]) / CellSize);
                                if (cz > 0) maxSlope = Math.Max(maxSlope, Math.Abs(ty - TerrainY[idx - GridSize]) / CellSize);
                                if (cz < GridSize - 1) maxSlope = Math.Max(maxSlope, Math.Abs(ty - TerrainY[idx + GridSize]) / CellSize);

                                float qTotal = ComputeDischargeFromArea(map.SampleUpstreamArea(wx, wz));
                                float qUnit = qTotal / 6f;
                                float hn = (float)Math.Pow(qUnit * ManningN / Math.Sqrt(maxSlope), 0.6);
                                Depth[idx] = Math.Min(rawD, Math.Max(0.35f, Math.Min(2.4f, hn)));
                            }
                            else
                            {
                                Depth[idx] = rawD;
                            }

                            if (isRiver && (cx == 0 || cx == GridSize - 1 || cz == 0 || cz == GridSize - 1) && Depth[idx] >= 0.12f)
                            {
                                if (cx == 0 || cx == GridSize - 1)
                                {
                                    float minTrans = ty;
                                    if (cz > 0 && TerrainY[idx - GridSize] < minTrans) minTrans = TerrainY[idx - GridSize];
                                    if (cz < GridSize - 1 && TerrainY[idx + GridSize] < minTrans) minTrans = TerrainY[idx + GridSize];
                                    if (ty <= minTrans + 1.0f)
                                    {
                                        if (cx == 0 && IsUpstreamRiverCell(OriginX - 10f, wz, ty, targetSurfY, map))
                                        {
                                            InletEdge[idx] |= 1;
                                            westInlets.Add(idx);
                                        }
                                        if (cx == GridSize - 1 && IsUpstreamRiverCell(OriginX + 74f, wz, ty, targetSurfY, map))
                                        {
                                            InletEdge[idx] |= 2;
                                            eastInlets.Add(idx);
                                        }
                                    }
                                }

                                if (cz == 0 || cz == GridSize - 1)
                                {
                                    float minTrans = ty;
                                    if (cx > 0 && TerrainY[idx - 1] < minTrans) minTrans = TerrainY[idx - 1];
                                    if (cx < GridSize - 1 && TerrainY[idx + 1] < minTrans) minTrans = TerrainY[idx + 1];
                                    if (ty <= minTrans + 1.0f)
                                    {
                                        if (cz == 0 && IsUpstreamRiverCell(wx, OriginZ - 10f, ty, targetSurfY, map))
                                        {
                                            InletEdge[idx] |= 4;
                                            southInlets.Add(idx);
                                        }
                                        if (cz == GridSize - 1 && IsUpstreamRiverCell(wx, OriginZ + 74f, ty, targetSurfY, map))
                                        {
                                            InletEdge[idx] |= 8;
                                            northInlets.Add(idx);
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            AssignEdgeInletRates(westInlets, map);
            AssignEdgeInletRates(eastInlets, map);
            AssignEdgeInletRates(southInlets, map);
            AssignEdgeInletRates(northInlets, map);

            // Permanent local headwater springs inside this zone
            WorldRiverSpring[] springs = map.RiverSprings;
            if (springs != null)
            {
                for (int s = 0; s < springs.Length; s++)
                {
                    WorldRiverSpring sp = springs[s];
                    if (sp.X < OriginX || sp.X >= OriginX + 64f || sp.Z < OriginZ || sp.Z >= OriginZ + 64f) continue;

                    int scx = Math.Max(0, Math.Min(GridSize - 1, (int)((sp.X - OriginX) / CellSize)));
                    int scz = Math.Max(0, Math.Min(GridSize - 1, (int)((sp.Z - OriginZ) / CellSize)));
                    int bestIdx = scz * GridSize + scx;
                    float bestTy = TerrainY[bestIdx];

                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int ncz = scz + dz;
                        if ((uint)ncz >= GridSize) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int ncx = scx + dx;
                            if ((uint)ncx >= GridSize) continue;
                            int nIdx = ncz * GridSize + ncx;
                            if (TerrainY[nIdx] < bestTy)
                            {
                                bestTy = TerrainY[nIdx];
                                bestIdx = nIdx;
                            }
                        }
                    }

                    if (bestTy > OceanLevel + 0.05f)
                    {
                        float areaSqM = Math.Max(map.SampleUpstreamArea(sp.X, sp.Z), sp.Flow * map.CellSize * map.CellSize);
                        float qTotal = ComputeDischargeFromArea(areaSqM);

                        int secondIdx = -1;
                        float secondTy = bestTy + 0.35f;
                        int bcx = bestIdx % GridSize;
                        int bcz = bestIdx / GridSize;
                        if (bcx > 0 && TerrainY[bestIdx - 1] <= secondTy) { secondTy = TerrainY[bestIdx - 1]; secondIdx = bestIdx - 1; }
                        if (bcx < GridSize - 1 && TerrainY[bestIdx + 1] <= secondTy) { secondTy = TerrainY[bestIdx + 1]; secondIdx = bestIdx + 1; }
                        if (bcz > 0 && TerrainY[bestIdx - GridSize] <= secondTy) { secondTy = TerrainY[bestIdx - GridSize]; secondIdx = bestIdx - GridSize; }
                        if (bcz < GridSize - 1 && TerrainY[bestIdx + GridSize] <= secondTy) { secondIdx = bestIdx + GridSize; }

                        int splitCount = secondIdx >= 0 ? 2 : 1;
                        float rate = qTotal / (splitCount * CellSize * CellSize);

                        InletEdge[bestIdx] |= 16;
                        InflowRate[bestIdx] = Math.Max(InflowRate[bestIdx], rate);
                        Depth[bestIdx] = Math.Max(Depth[bestIdx], 0.45f);

                        if (secondIdx >= 0)
                        {
                            InletEdge[secondIdx] |= 16;
                            InflowRate[secondIdx] = Math.Max(InflowRate[secondIdx], rate);
                            Depth[secondIdx] = Math.Max(Depth[secondIdx], 0.45f);
                        }
                    }
                }
            }

            PreSettle();
            MeshDirty = true;
            IsSleeping = false;
            _calmTimer = 0f;
        }

        private void AssignEdgeInletRates(List<int> inlets, WorldMapData map)
        {
            if (inlets.Count == 0) return;

            float maxArea = 0f;
            for (int i = 0; i < inlets.Count; i++)
            {
                int idx = inlets[i];
                int cx = idx % GridSize;
                int cz = idx / GridSize;
                float wx = OriginX + (cx + 0.5f) * CellSize;
                float wz = OriginZ + (cz + 0.5f) * CellSize;
                float a = map.SampleUpstreamArea(wx, wz);
                if (a > maxArea) maxArea = a;
            }

            float qTotal = ComputeDischargeFromArea(maxArea);
            float ratePerCell = qTotal / (inlets.Count * CellSize * CellSize);
            for (int i = 0; i < inlets.Count; i++)
            {
                int idx = inlets[i];
                InflowRate[idx] = Math.Max(InflowRate[idx], ratePerCell);
            }
        }

        private static float ComputeDischargeFromArea(float areaSqM)
        {
            float areaKm2 = Math.Max(0.004f, areaSqM / 1_000_000f);
            float q = 1.5f + 8.0f * (float)Math.Pow(areaKm2 / 0.25f, 0.65);
            return Mathf.Clamp(q, 1.5f, 24.0f);
        }

        public void RefreshTerrain(Heightmap hm)
        {
            for (int cz = 0; cz < GridSize; cz++)
            {
                int row = cz * GridSize;
                for (int cx = 0; cx < GridSize; cx++)
                {
                    TerrainY[row + cx] = hm.GetHeight(cx * 2 + 1, cz * 2 + 1);
                }
            }
            Wake();
        }

        public void Wake()
        {
            IsSleeping = false;
            _calmTimer = 0f;
        }

        public void BeginTick()
        {
            if (IsSleeping) return;

            Buffer.BlockCopy(Depth, 0, _prevDepth, 0, CellCount * sizeof(float));
            _hasActiveInlets = false;
        }

        public void StepFluxes(float dt, ZoneWaterSim? right, ZoneWaterSim? up, ref bool spillR, ref bool spillU)
        {
            if (IsSleeping) return;

            for (int cz = 0; cz < GridSize; cz++)
            {
                int row = cz * GridSize;
                for (int cx = 0; cx < GridSize; cx++)
                {
                    int idx = row + cx;
                    float zA = TerrainY[idx];
                    float dA = Depth[idx];
                    bool oceanA = zA <= OceanLevel;
                    float effZA = oceanA ? OceanLevel : zA;
                    float effHA = oceanA ? OceanLevel : zA + dA;

                    // East face: (cx, cz) -> (cx + 1, cz)
                    if (cx < GridSize - 1)
                    {
                        int idxB = idx + 1;
                        Qx[idx] = ComputeFaceFlux(dt, effZA, effHA, dA, TerrainY[idxB], Depth[idxB], Qx[idx]);
                    }
                    else if (right != null)
                    {
                        int idxB = row;
                        float q = ComputeFaceFlux(dt, effZA, effHA, dA, right.TerrainY[idxB], right.Depth[idxB], Qx[idx]);
                        Qx[idx] = q;
                        if (Math.Abs(q) > 0.001f) right.Wake();
                    }
                    else
                    {
                        if ((InletEdge[idx] & 2) != 0 || oceanA || dA <= MinFlowDepth)
                        {
                            Qx[idx] = 0f;
                        }
                        else
                        {
                            float qOut = ComputeFreeOutflow(dt, dA);
                            Qx[idx] = qOut;
                            if (qOut > 0.02f) spillR = true;
                        }
                    }

                    // North face: (cx, cz) -> (cx, cz + 1)
                    if (cz < GridSize - 1)
                    {
                        int idxB = idx + GridSize;
                        Qz[idx] = ComputeFaceFlux(dt, effZA, effHA, dA, TerrainY[idxB], Depth[idxB], Qz[idx]);
                    }
                    else if (up != null)
                    {
                        int idxB = cx;
                        float q = ComputeFaceFlux(dt, effZA, effHA, dA, up.TerrainY[idxB], up.Depth[idxB], Qz[idx]);
                        Qz[idx] = q;
                        if (Math.Abs(q) > 0.001f) up.Wake();
                    }
                    else
                    {
                        if ((InletEdge[idx] & 8) != 0 || oceanA || dA <= MinFlowDepth)
                        {
                            Qz[idx] = 0f;
                        }
                        else
                        {
                            float qOut = ComputeFreeOutflow(dt, dA);
                            Qz[idx] = qOut;
                            if (qOut > 0.02f) spillU = true;
                        }
                    }
                }
            }
        }

        private static float ComputeFaceFlux(float dt, float effZA, float effHA, float dA, float zB, float dB, float qOld)
        {
            bool oceanB = zB <= OceanLevel;
            float effZB = oceanB ? OceanLevel : zB;
            float effHB = oceanB ? OceanLevel : zB + dB;

            float hFlow = Math.Max(effHA, effHB) - Math.Max(effZA, effZB);
            if (hFlow <= MinFlowDepth) return 0f;

            float slope = (effHB - effHA) / CellSize;
            float hPow = (float)Math.Pow(hFlow, 7.0 / 3.0);
            float denom = 1f + Gravity * dt * ManningN2 * Math.Abs(qOld) / Math.Max(1e-6f, hPow);
            float qNew = (qOld - Gravity * hFlow * dt * slope) / denom;

            float qCrit = hFlow * (float)Math.Sqrt(Gravity * hFlow);
            if (qNew > qCrit) qNew = qCrit;
            else if (qNew < -qCrit) qNew = -qCrit;

            if (qNew > 0f)
            {
                if (dA <= MinFlowDepth) return 0f;
                float maxQ = 0.25f * dA * CellSize / dt;
                if (qNew > maxQ) qNew = maxQ;
            }
            else if (qNew < 0f)
            {
                if (dB <= MinFlowDepth) return 0f;
                float maxQ = 0.25f * dB * CellSize / dt;
                if (qNew < -maxQ) qNew = -maxQ;
            }

            return qNew;
        }

        private static float ComputeFreeOutflow(float dt, float d)
        {
            float qManning = (float)Math.Pow(d, 5.0 / 3.0) * 0.1414f / ManningN;
            float qCrit = d * (float)Math.Sqrt(Gravity * d);
            float qMax = 0.25f * d * CellSize / dt;
            return Math.Min(qMax, Math.Min(qCrit, qManning));
        }

        public void StepDepths(float dt, ZoneWaterSim? left, ZoneWaterSim? right, ZoneWaterSim? down, ZoneWaterSim? up, ref bool spillL, ref bool spillD)
        {
            if (IsSleeping) return;

            float dtOverDx = dt / CellSize;

            for (int cz = 0; cz < GridSize; cz++)
            {
                int row = cz * GridSize;
                for (int cx = 0; cx < GridSize; cx++)
                {
                    int idx = row + cx;
                    float ty = TerrainY[idx];
                    float dOld = Depth[idx];

                    float qEast = Qx[idx];
                    float qNorth = Qz[idx];

                    float qWest;
                    if (cx > 0)
                    {
                        qWest = Qx[idx - 1];
                    }
                    else if (left != null)
                    {
                        qWest = left.Qx[row + (GridSize - 1)];
                        if (Math.Abs(qWest) > 0.001f) left.Wake();
                    }
                    else
                    {
                        if ((InletEdge[idx] & 1) != 0 || ty <= OceanLevel || dOld <= MinFlowDepth)
                        {
                            qWest = 0f;
                        }
                        else
                        {
                            float qOut = ComputeFreeOutflow(dt, dOld);
                            qWest = -qOut;
                            if (qOut > 0.02f) spillL = true;
                        }
                    }

                    float qSouth;
                    if (cz > 0)
                    {
                        qSouth = Qz[idx - GridSize];
                    }
                    else if (down != null)
                    {
                        qSouth = down.Qz[(GridSize - 1) * GridSize + cx];
                        if (Math.Abs(qSouth) > 0.001f) down.Wake();
                    }
                    else
                    {
                        if ((InletEdge[idx] & 4) != 0 || ty <= OceanLevel || dOld <= MinFlowDepth)
                        {
                            qSouth = 0f;
                        }
                        else
                        {
                            float qOut = ComputeFreeOutflow(dt, dOld);
                            qSouth = -qOut;
                            if (qOut > 0.02f) spillD = true;
                        }
                    }

                    float d = dOld - (qEast - qWest + qNorth - qSouth) * dtOverDx;

                    float inflow = InflowRate[idx];
                    if (inflow > 0f)
                    {
                        byte mask = InletEdge[idx];
                        bool active =
                            (mask & 16) != 0 ||
                            ((mask & 1) != 0 && left == null) ||
                            ((mask & 2) != 0 && right == null) ||
                            ((mask & 4) != 0 && down == null) ||
                            ((mask & 8) != 0 && up == null);

                        if (active)
                        {
                            d += inflow * dt;
                            _hasActiveInlets = true;
                        }
                    }

                    if (d < 0f) d = 0f;

                    if (ty <= OceanLevel + 0.02f || ty + d <= OceanLevel + 0.04f)
                    {
                        d = 0f;
                        Qx[idx] = 0f;
                        Qz[idx] = 0f;
                    }

                    Depth[idx] = d;
                    if (d >= MinVisibleDepth)
                    {
                        VelX[idx] = 0.5f * (qWest + qEast) / d;
                        VelZ[idx] = 0.5f * (qSouth + qNorth) / d;
                    }
                    else
                    {
                        VelX[idx] = 0f;
                        VelZ[idx] = 0f;
                    }
                }
            }
        }

        public void EndTick(float dt)
        {
            if (IsSleeping) return;

            float maxDelta = 0f;
            float maxVel = 0f;
            bool anyWater = false;
            float minY = float.MaxValue;
            float maxY = float.MinValue;

            for (int i = 0; i < CellCount; i++)
            {
                float d = Depth[i];
                float delta = Math.Abs(d - _prevDepth[i]);
                if (delta > maxDelta) maxDelta = delta;

                if (d >= MinVisibleDepth)
                {
                    anyWater = true;
                    float h = TerrainY[i] + d;
                    if (h < minY) minY = h;
                    if (h > maxY) maxY = h;

                    float v = Math.Abs(VelX[i]) + Math.Abs(VelZ[i]);
                    if (v > maxVel) maxVel = v;
                }
            }

            HasWater = anyWater;
            MinSurfaceY = anyWater ? minY : OceanLevel;
            MaxSurfaceY = anyWater ? maxY : OceanLevel;

            if (maxDelta > MeshDirtyThreshold)
            {
                MeshDirty = true;
            }

            if (!_hasActiveInlets && maxDelta < CalmDeltaThreshold && maxVel < CalmVelThreshold)
            {
                _calmTimer += dt;
                if (_calmTimer >= SleepDelaySeconds)
                {
                    IsSleeping = true;
                }
            }
            else
            {
                _calmTimer = 0f;
            }
        }

        private void PreSettle()
        {
            bool dummy = false;
            BeginTick();
            for (int step = 0; step < 12; step++)
            {
                StepFluxes(0.025f, null, null, ref dummy, ref dummy);
                StepDepths(0.025f, null, null, null, null, ref dummy, ref dummy);
            }
            EndTick(0.05f);
            _calmTimer = 0f;
        }

        private static bool IsUpstreamRiverCell(float outX, float outZ, float selfTy, float selfSurfY, WorldMapData map)
        {
            if (map.RiverIndex != null && map.RiverIndex.TrySampleRiverWaterSurface(outX, outZ, out float splineSurf))
            {
                return splineSurf + OceanLevel >= selfSurfY + 0.01f;
            }
            if (!map.TrySampleWaterSurface(outX, outZ, out float outSurf)) return false;
            if (outSurf + OceanLevel >= selfSurfY + 0.01f) return true;
            return map.SampleElevation(outX, outZ) + OceanLevel >= selfTy + 0.01f;
        }

        public bool TrySampleSurface(float wx, float wz, out float surfaceY, out Vector2 velocity)
        {
            int cx = (int)((wx - OriginX) / CellSize);
            int cz = (int)((wz - OriginZ) / CellSize);
            if ((uint)cx >= GridSize || (uint)cz >= GridSize)
            {
                surfaceY = -10000f;
                velocity = Vector2.zero;
                return false;
            }

            int idx = cz * GridSize + cx;
            float d = Depth[idx];
            if (d < MinVisibleDepth)
            {
                surfaceY = -10000f;
                velocity = Vector2.zero;
                return false;
            }

            float sy = TerrainY[idx] + d;
            if (sy <= OceanLevel + 0.02f)
            {
                surfaceY = -10000f;
                velocity = Vector2.zero;
                return false;
            }

            surfaceY = sy;
            velocity = new Vector2(VelX[idx], VelZ[idx]);
            return true;
        }
    }
}
