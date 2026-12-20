using System;
using System.Collections.Generic;

namespace VikingWorlds.WorldGen.Passes
{
    internal static class HydrologyPass
    {
        private static readonly int[] Dx = { -1, 0, 1, -1, 1, -1, 0, 1 };
        private static readonly int[] Dz = { -1, -1, -1, 0, 0, 1, 1, 1 };
        private static readonly float[] InvDist =
        {
            0.70710678f, 1f, 0.70710678f,
            1f,              1f,
            0.70710678f, 1f, 0.70710678f
        };

        public static void Execute(float[] elevation, float[] riverFlow, float[] waterDepth, int[] watershedId, float[] upstreamArea, byte[] regionId, WorldRegion[] regions, out WorldRiverSpring[] riverSprings, out WorldRiverSegment[] riverSegments, out WorldWatershed[] watersheds, int seed, WorldMapConfig config, WorldGenTimings? timings = null)
        {
            int res = config.Resolution;
            int count = res * res;
            float seaLevel = config.SeaLevel;
            Array.Clear(waterDepth, 0, count);
            Array.Clear(watershedId, 0, count);
            Array.Clear(upstreamArea, 0, count);
            riverSprings = Array.Empty<WorldRiverSpring>();
            riverSegments = Array.Empty<WorldRiverSegment>();
            watersheds = Array.Empty<WorldWatershed>();

            // 1. Priority-Flood pit resolving so every land cell has a continuous downhill path to ocean
            float[] filled = new float[count];
            Buffer.BlockCopy(elevation, 0, filled, 0, count * sizeof(float));

            bool[] visited = new bool[count];
            var heap = new MinHeap(count / 4);

            int landCount = 0;
            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                bool isEdgeZ = gz == 0 || gz == res - 1;
                for (int gx = 0; gx < res; gx++)
                {
                    int idx = row + gx;
                    if (isEdgeZ || gx == 0 || gx == res - 1 || filled[idx] <= seaLevel)
                    {
                        visited[idx] = true;
                        heap.Push(filled[idx], idx);
                    }
                    else
                    {
                        landCount++;
                    }
                }
            }

            while (heap.Count > 0)
            {
                heap.Pop(out float curElev, out int curIdx);
                int cx = curIdx % res;
                int cz = curIdx / res;

                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + Dx[k];
                    int nz = cz + Dz[k];
                    if ((uint)nx >= (uint)res || (uint)nz >= (uint)res) continue;

                    int nIdx = nz * res + nx;
                    if (visited[nIdx]) continue;

                    visited[nIdx] = true;
                    float eps = 1e-4f + (FastNoise.Simplex2D(nx * 0.045f, nz * 0.045f, seed + 4409) * 0.5f + 0.5f) * 3e-4f;
                    float minSpill = curElev + eps;
                    if (filled[nIdx] < minSpill)
                    {
                        filled[nIdx] = minSpill;
                    }
                    heap.Push(filled[nIdx], nIdx);
                }
            }

            if (landCount == 0) return;

            // 2. Sort land cells descending by filled elevation for catchment-driven D8 flow accumulation
            int[] landIndices = new int[landCount];
            float[] landKeys = new float[landCount];
            float[] flow = new float[count];
            int[] upstreamCells = new int[count];

            int cursor = 0;
            for (int gz = 0; gz < res; gz++)
            {
                int row = gz * res;
                for (int gx = 0; gx < res; gx++)
                {
                    int i = row + gx;
                    float elev = elevation[i];
                    if (elev > seaLevel)
                    {
                        landIndices[cursor] = i;
                        landKeys[cursor] = -filled[i]; // negate so Array.Sort orders highest first
                        upstreamCells[i] = 1;
                        // Catchment-driven runoff: orographic elevation boost + subtle regional precipitation variation
                        float elevFactor = FastNoise.Clamp01((elev - seaLevel) / 48f) * 0.65f;
                        float precipNoise = FastNoise.Simplex2D(gx * 0.012f, gz * 0.012f, seed + 2203) * 0.22f;
                        flow[i] = Math.Max(0.45f, 0.85f + elevFactor + precipNoise);
                        cursor++;
                    }
                }
            }

            Array.Sort(landKeys, landIndices, 0, landCount);

            int[] downstream = new int[count];
            for (int i = 0; i < count; i++) downstream[i] = -1;

            for (int i = 0; i < landCount; i++)
            {
                int idx = landIndices[i];
                int cx = idx % res;
                int cz = idx / res;
                float curElev = filled[idx];

                int bestNeighbor = -1;
                float bestSlope = 0f;

                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + Dx[k];
                    int nz = cz + Dz[k];
                    if ((uint)nx >= (uint)res || (uint)nz >= (uint)res) continue;

                    int nIdx = nz * res + nx;
                    float drop = (curElev - filled[nIdx]) * InvDist[k];
                    if (drop > bestSlope)
                    {
                        bestSlope = drop;
                        bestNeighbor = nIdx;
                    }
                }

                if (bestNeighbor >= 0)
                {
                    downstream[idx] = bestNeighbor;
                    flow[bestNeighbor] += flow[idx];
                    upstreamCells[bestNeighbor] += upstreamCells[idx];
                }
            }

            float cellSize = (config.WorldRadius * 2f) / (res - 1);
            float cellAreaSqM = cellSize * cellSize;
            for (int i = 0; i < landCount; i++)
            {
                int idx = landIndices[i];
                upstreamArea[idx] = upstreamCells[idx] * cellAreaSqM;
            }

            // Partition watersheds by walking landIndices in reverse (ocean -> inland)
            int[] rawWs = new int[count];
            var rawBasins = new List<(int outletIdx, int cellCount)>(1024);
            for (int i = landCount - 1; i >= 0; i--)
            {
                int idx = landIndices[i];
                int ds = downstream[idx];
                if (ds < 0 || elevation[ds] <= seaLevel)
                {
                    int rawId = rawBasins.Count + 1;
                    rawBasins.Add((idx, upstreamCells[idx]));
                    rawWs[idx] = rawId;
                }
                else
                {
                    rawWs[idx] = rawWs[ds];
                }
            }

            float minAreaSqM = Math.Max(0.01f, config.MinWatershedAreaKm2) * 1_000_000f;
            int maxPerContinent = Math.Max(1, config.MaxWatershedsPerContinent);
            var candidates = new List<(int rawId, int outletIdx, int cellCount, byte rid)>(256);
            for (int b = 0; b < rawBasins.Count; b++)
            {
                var (outletIdx, cellCount) = rawBasins[b];
                float areaSqM = cellCount * cellAreaSqM;
                if (areaSqM < minAreaSqM) continue;

                byte rid = (regionId != null && outletIdx < regionId.Length) ? regionId[outletIdx] : (byte)0;
                if (config.ContinentalWatershedsOnly && regions != null && rid < regions.Length)
                {
                    if (regions[rid].Preset == RegionPreset.Archipelago) continue;
                }

                candidates.Add((b + 1, outletIdx, cellCount, rid));
            }
            candidates.Sort((a, b) => b.cellCount.CompareTo(a.cellCount));

            var perRegionCount = new Dictionary<byte, int>(32);
            var kept = new List<(int rawId, int outletIdx, int cellCount)>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                var c = candidates[i];
                perRegionCount.TryGetValue(c.rid, out int cnt);
                if (cnt >= maxPerContinent) continue;
                perRegionCount[c.rid] = cnt + 1;
                kept.Add((c.rawId, c.outletIdx, c.cellCount));
            }

            int[] remap = new int[rawBasins.Count + 1];
            for (int i = 0; i < remap.Length; i++) remap[i] = -1;

            watersheds = new WorldWatershed[kept.Count];
            for (int i = 0; i < kept.Count; i++)
            {
                var (rawId, outletIdx, cellCount) = kept[i];
                int newId = i + 1;
                remap[rawId] = newId;
                watersheds[i] = new WorldWatershed
                {
                    Id = newId,
                    OutletX = outletIdx % res,
                    OutletZ = outletIdx / res,
                    CellCount = cellCount,
                    AreaSqM = cellCount * cellAreaSqM
                };
            }

            for (int i = 0; i < landCount; i++)
            {
                int idx = landIndices[i];
                watershedId[idx] = remap[rawWs[idx]];
            }

            // Compute distance-to-coast (in cells) by walking landIndices in reverse (ocean -> inland)
            int[] distToCoast = new int[count];
            for (int i = landCount - 1; i >= 0; i--)
            {
                int idx = landIndices[i];
                int ds = downstream[idx];
                if (ds < 0 || elevation[ds] <= seaLevel)
                {
                    distToCoast[idx] = 1;
                }
                else
                {
                    distToCoast[idx] = distToCoast[ds] + 1;
                }
            }

            // Propagate river mask downhill from foothill/valley sources (skipping steep mountain cliffs & tiny coastal stubs)
            float minRiverFlow = Math.Max(4f, config.MinRiverFlow);
            bool[] isRiver = new bool[count];
            for (int i = 0; i < landCount; i++)
            {
                int idx = landIndices[i];
                if (isRiver[idx]) continue;
                if (flow[idx] < minRiverFlow) continue;
                if (distToCoast[idx] < 7 && flow[idx] < minRiverFlow * 2.5f) continue;

                int ds = downstream[idx];
                float localSlope = ds >= 0 ? Math.Max(0f, (elevation[idx] - elevation[ds]) / cellSize) : 0f;
                if (elevation[idx] > seaLevel + 55f || localSlope > 0.18f) continue;

                int cur = idx;
                while (cur >= 0 && elevation[cur] > seaLevel && !isRiver[cur])
                {
                    isRiver[cur] = true;
                    cur = downstream[cur];
                }
            }

            // 3. Vectorize river tree, smooth/meander, enforce monotonic downhill bed, and capsule-carve
            float riverCarveDepth = Math.Max(0f, config.RiverCarveDepth);
            float logMin = (float)Math.Log10(minRiverFlow);
            bool enableLakes = config.EnableLakes;
            float radius = config.WorldRadius;

            var springsList = new List<WorldRiverSpring>(128);
            var polylines = ExtractRiverPolylines(
                isRiver, downstream, elevation, flow, res, radius, cellSize, seaLevel, springsList);
            riverSprings = springsList.ToArray();

            polylines.Sort((a, b) => b.MaxFlow.CompareTo(a.MaxFlow));

            for (int p = 0; p < polylines.Count; p++)
            {
                SmoothAndMeanderPolyline(polylines[p].Nodes, elevation, res, radius, cellSize, seed);
                EnforceMonotonicBed(polylines[p].Nodes, elevation, res, radius, cellSize, seaLevel, minRiverFlow, logMin, riverCarveDepth);
            }

            float[] carvedElev = new float[count];
            Buffer.BlockCopy(elevation, 0, carvedElev, 0, count * sizeof(float));
            float[] riverWaterSurf = new float[count];
            for (int i = 0; i < count; i++) riverWaterSurf[i] = float.MinValue;
            Array.Clear(riverFlow, 0, count);

            for (int p = 0; p < polylines.Count; p++)
            {
                List<RiverNode> poly = polylines[p].Nodes;
                for (int k = 0; k < poly.Count - 1; k++)
                {
                    StampRiverCapsule(
                        poly[k], poly[k + 1],
                        elevation, carvedElev, riverFlow, riverWaterSurf,
                        res, radius, cellSize);
                }
            }

            // 3b. Compact bowl-shaped lakes & unified WaterDepth
            int streamCells = 0;
            int lakeCells = 0;
            for (int i = 0; i < count; i++)
            {
                float origElev = elevation[i];

                if (origElev <= seaLevel)
                {
                    riverFlow[i] = 0f;
                    waterDepth[i] = 0f;
                    continue;
                }

                float lakeDepth = filled[i] - origElev;
                float lWaterDepth = 0f;

                if (enableLakes && !isRiver[i] && origElev > seaLevel + 2.0f && lakeDepth > 0.90f && lakeDepth < 16f && flow[i] >= 6f)
                {
                    float bowlCarve = Math.Min(4.5f, (lakeDepth - 0.7f) * 0.85f);
                    if (elevation[i] > seaLevel + 0.5f)
                    {
                        elevation[i] = Math.Max(seaLevel + 0.5f, elevation[i] - bowlCarve);
                    }

                    float lakeSignal = FastNoise.Clamp01(0.52f + (lakeDepth - 0.7f) * 0.22f);
                    if (lakeSignal > riverFlow[i]) riverFlow[i] = lakeSignal;

                    lWaterDepth = Math.Max(0f, filled[i] - elevation[i]);
                    lakeCells++;
                }
                else if (riverFlow[i] > 0.01f)
                {
                    streamCells++;
                }

                if (elevation[i] > seaLevel)
                {
                    float rDepth = riverWaterSurf[i] > carvedElev[i]
                        ? Math.Min(5.0f, riverWaterSurf[i] - carvedElev[i])
                        : 0f;
                    waterDepth[i] = Math.Min(16f, Math.Max(lWaterDepth, rDepth));
                }
                else
                {
                    waterDepth[i] = 0f;
                }
            }

            // Export crisp 1 m runtime river segments directly on natural terrain (no 1024x1024 double-carving)
            var confluenceBedY = new Dictionary<int, float>(256);
            var segList = new List<WorldRiverSegment>(polylines.Count * 16);
            for (int p = 0; p < polylines.Count; p++)
            {
                RiverPolyline rp = polylines[p];
                List<RiverNode> poly = rp.Nodes;
                float prevFineBed = float.MaxValue;
                var fineBeds = new float[poly.Count];
                for (int k = 0; k < poly.Count; k++)
                {
                    RiverNode n = poly[k];
                    float terrY = SampleElev(elevation, res, radius, cellSize, n.X, n.Z);
                    float fineCarve = 2.4f + n.Norm * 3.1f;
                    float elevScale = 0.35f + 0.65f * FastNoise.SmoothStep(seaLevel, seaLevel + 10f, terrY);
                    float targetBed = terrY - fineCarve * elevScale;
                    float minAllowed = terrY > seaLevel + 3.0f ? seaLevel + 0.1f : seaLevel - 3.0f;
                    float bed = k == 0
                        ? Math.Max(minAllowed, targetBed)
                        : Math.Max(minAllowed, Math.Min(prevFineBed - 0.02f, targetBed));
                    fineBeds[k] = bed;
                    prevFineBed = bed;

                    if (n.CellIdx >= 0 && !confluenceBedY.ContainsKey(n.CellIdx))
                    {
                        confluenceBedY[n.CellIdx] = bed;
                    }
                }

                if (rp.EndCellIdx >= 0 && confluenceBedY.TryGetValue(rp.EndCellIdx, out float targetEndBed))
                {
                    int rampCount = Math.Min(4, poly.Count);
                    int startIdx = poly.Count - rampCount;
                    float delta = targetEndBed - fineBeds[poly.Count - 1];
                    for (int k = startIdx; k < poly.Count; k++)
                    {
                        float t = rampCount > 1 ? (float)(k - startIdx) / (rampCount - 1) : 1f;
                        fineBeds[k] += delta * t;
                    }
                }

                for (int k = 0; k < poly.Count - 1; k++)
                {
                    RiverNode a = poly[k];
                    RiverNode b = poly[k + 1];
                    float innerA = 2.5f + a.Norm * 5.5f;
                    float innerB = 2.5f + b.Norm * 5.5f;
                    float carveA = 2.4f + a.Norm * 3.1f;
                    float carveB = 2.4f + b.Norm * 3.1f;
                    segList.Add(new WorldRiverSegment
                    {
                        Ax = a.X,
                        Az = a.Z,
                        Bx = b.X,
                        Bz = b.Z,
                        BedA = fineBeds[k],
                        BedB = fineBeds[k + 1],
                        InnerWA = innerA,
                        InnerWB = innerB,
                        BankWA = innerA + 3.0f + a.Norm * 5.0f,
                        BankWB = innerB + 3.0f + b.Norm * 5.0f,
                        WaterDA = carveA * 0.65f,
                        WaterDB = carveB * 0.65f
                    });
                }
            }
            riverSegments = segList.ToArray();

            if (timings != null && landCount > 0)
            {
                timings.StreamLandPct = 100.0 * streamCells / landCount;
                timings.LakeLandPct = 100.0 * lakeCells / landCount;
            }

            // 4. Sea-level estuaries: widen and deepen high-flow river mouths into sailable coastal inlets (60-120 m wide)
            if (config.EnableEstuaries)
            {
                const float MinEstuaryFlow = 120f;
                float estuaryMaxElev = seaLevel + 3.0f;
                float[] estuaryTarget = new float[count];
                Buffer.BlockCopy(elevation, 0, estuaryTarget, 0, count * sizeof(float));

                for (int gz = 4; gz < res - 4; gz++)
                {
                    int row = gz * res;
                    for (int gx = 4; gx < res - 4; gx++)
                    {
                        int idx = row + gx;
                        if (flow[idx] < MinEstuaryFlow) continue;
                        if (elevation[idx] <= seaLevel || elevation[idx] > estuaryMaxElev) continue;

                        int rad = flow[idx] >= 400f ? 2 : 1;
                        float radSq = rad * rad + 0.5f;

                        for (int dz = -rad; dz <= rad; dz++)
                        {
                            int nRow = (gz + dz) * res;
                            for (int dx = -rad; dx <= rad; dx++)
                            {
                                float d2 = dx * dx + dz * dz;
                                if (d2 > radSq) continue;

                                float t = 1f - (float)Math.Sqrt(d2) / (rad + 0.6f);
                                float targetDepth = seaLevel - 0.6f - t * 2.6f;
                                int nIdx = nRow + gx + dx;
                                if (estuaryTarget[nIdx] > targetDepth)
                                {
                                    estuaryTarget[nIdx] = targetDepth;
                                }
                            }
                        }
                    }
                }

                Buffer.BlockCopy(estuaryTarget, 0, elevation, 0, count * sizeof(float));
            }

            for (int i = 0; i < count; i++)
            {
                if (elevation[i] <= seaLevel || waterDepth[i] < 0.08f)
                {
                    waterDepth[i] = 0f;
                }
            }

            // 5. 8-connected coastal propagation over 4 passes so RiverFlow stays plateaued across
            //    the shoreline and only fades out once already underwater (<= -2.5 m).
            float[] flowCopy = new float[count];
            float[] decays = { 0.92f, 0.86f, 0.80f, 0.72f };
            for (int pass = 0; pass < 4; pass++)
            {
                Buffer.BlockCopy(riverFlow, 0, flowCopy, 0, count * sizeof(float));
                float decay = decays[pass];
                for (int gz = 1; gz < res - 1; gz++)
                {
                    int row = gz * res;
                    for (int gx = 1; gx < res - 1; gx++)
                    {
                        int idx = row + gx;
                        if (elevation[idx] > seaLevel + 4.5f || elevation[idx] <= seaLevel - 2.5f) continue;

                        float maxNb = flowCopy[idx];
                        for (int k = 0; k < 8; k++)
                        {
                            float nb = flowCopy[(gz + Dz[k]) * res + (gx + Dx[k])];
                            if (nb > maxNb) maxNb = nb;
                        }

                        if (maxNb >= 0.14f && maxNb * decay > riverFlow[idx])
                        {
                            riverFlow[idx] = maxNb * decay;
                        }
                    }
                }
            }
        }

        private struct RiverNode
        {
            public int CellIdx;
            public float X;
            public float Z;
            public float Flow;
            public float BedY;
            public float InnerW;
            public float BankW;
            public float WaterD;
            public float Norm;
        }

        private sealed class RiverPolyline
        {
            public List<RiverNode> Nodes = new List<RiverNode>(32);
            public float MaxFlow;
            public int EndCellIdx = -1;
        }

        private static List<RiverPolyline> ExtractRiverPolylines(
            bool[] isRiver,
            int[] downstream,
            float[] elevation,
            float[] flow,
            int res,
            float radius,
            float cellSize,
            float seaLevel,
            List<WorldRiverSpring> springsOut)
        {
            int count = res * res;
            var inDegree = new int[count];
            for (int i = 0; i < count; i++)
            {
                if (isRiver[i] && downstream[i] >= 0 && isRiver[downstream[i]])
                {
                    inDegree[downstream[i]]++;
                }
            }

            var polylines = new List<RiverPolyline>();
            var clusteredHeadwaters = new List<(float X, float Z, float Elev)>(32);

            for (int i = 0; i < count; i++)
            {
                if (!isRiver[i]) continue;
                if (inDegree[i] != 0 && inDegree[i] < 2) continue;

                if (inDegree[i] == 0)
                {
                    int hgx = i % res;
                    int hgz = i / res;
                    float hx = -radius + hgx * cellSize;
                    float hz = -radius + hgz * cellSize;

                    bool tooClose = false;
                    for (int s = 0; s < springsOut.Count; s++)
                    {
                        float dx = hx - springsOut[s].X;
                        float dz = hz - springsOut[s].Z;
                        if (dx * dx + dz * dz < 110f * 110f)
                        {
                            tooClose = true;
                            clusteredHeadwaters.Add((springsOut[s].X, springsOut[s].Z, elevation[i]));
                            break;
                        }
                    }
                    if (tooClose) continue;
                }

                var rp = new RiverPolyline();
                int cur = i;
                int steps = 0;
                while (cur >= 0 && steps++ < 4096)
                {
                    int gx = cur % res;
                    int gz = cur / res;
                    if (flow[cur] > rp.MaxFlow) rp.MaxFlow = flow[cur];
                    rp.Nodes.Add(new RiverNode
                    {
                        CellIdx = cur,
                        X = -radius + gx * cellSize,
                        Z = -radius + gz * cellSize,
                        Flow = flow[cur]
                    });

                    if (elevation[cur] <= seaLevel) break;
                    int next = downstream[cur];
                    if (next < 0) break;
                    if (cur != i && inDegree[cur] >= 2)
                    {
                        rp.EndCellIdx = cur;
                        break;
                    }
                    cur = next;
                }

                if (rp.Nodes.Count >= 3 || (rp.Nodes.Count >= 2 && rp.EndCellIdx >= 0))
                {
                    polylines.Add(rp);
                    if (inDegree[i] == 0)
                    {
                        springsOut.Add(new WorldRiverSpring
                        {
                            X = rp.Nodes[0].X,
                            Z = rp.Nodes[0].Z,
                            Flow = rp.Nodes[0].Flow
                        });
                    }
                }
            }

            return polylines;
        }

        private static void SmoothAndMeanderPolyline(List<RiverNode> poly, float[] elevation, int res, float radius, float cellSize, int seed)
        {
            // Flat-basin meander (endpoints pinned)
            for (int i = 1; i < poly.Count - 1; i++)
            {
                RiverNode prev = poly[i - 1];
                RiverNode cur = poly[i];
                RiverNode next = poly[i + 1];

                float dx = next.X - prev.X;
                float dz = next.Z - prev.Z;
                float len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len < 1f) continue;

                float ePrev = SampleElev(elevation, res, radius, cellSize, prev.X, prev.Z);
                float eNext = SampleElev(elevation, res, radius, cellSize, next.X, next.Z);
                float slope = Math.Abs(eNext - ePrev) / len;
                if (slope < 0.045f)
                {
                    float flatT = 1f - slope / 0.045f;
                    float nx = -dz / len;
                    float nz = dx / len;
                    float m = FastNoise.Simplex2D(cur.X * 0.0022f, cur.Z * 0.0022f, seed + 7717) * 38f * flatT;
                    cur.X += nx * m;
                    cur.Z += nz * m;
                    poly[i] = cur;
                }
            }

            // 2 passes of Chaikin corner-cutting with pinned endpoints
            for (int pass = 0; pass < 2; pass++)
            {
                if (poly.Count < 3) break;
                var smoothed = new List<RiverNode>(poly.Count * 2);
                smoothed.Add(poly[0]);

                for (int i = 0; i < poly.Count - 1; i++)
                {
                    RiverNode a = poly[i];
                    RiverNode b = poly[i + 1];
                    if (i > 0)
                    {
                        smoothed.Add(new RiverNode
                        {
                            CellIdx = -1,
                            X = a.X * 0.75f + b.X * 0.25f,
                            Z = a.Z * 0.75f + b.Z * 0.25f,
                            Flow = a.Flow * 0.75f + b.Flow * 0.25f
                        });
                    }
                    if (i < poly.Count - 2)
                    {
                        smoothed.Add(new RiverNode
                        {
                            CellIdx = -1,
                            X = a.X * 0.25f + b.X * 0.75f,
                            Z = a.Z * 0.25f + b.Z * 0.75f,
                            Flow = a.Flow * 0.25f + b.Flow * 0.75f
                        });
                    }
                }

                smoothed.Add(poly[poly.Count - 1]);
                poly.Clear();
                poly.AddRange(smoothed);
            }
        }

        private static void EnforceMonotonicBed(
            List<RiverNode> poly,
            float[] elevation,
            int res,
            float radius,
            float cellSize,
            float seaLevel,
            float minRiverFlow,
            float logMin,
            float riverCarveDepth)
        {
            float prevBedY = float.MaxValue;
            for (int k = 0; k < poly.Count; k++)
            {
                RiverNode n = poly[k];
                float terrY = SampleElev(elevation, res, radius, cellSize, n.X, n.Z);
                float logF = (float)Math.Log10(Math.Max(minRiverFlow, n.Flow));
                float norm = FastNoise.Clamp01((logF - logMin) / 2.20f);
                float carveD = (0.35f + 0.65f * (float)Math.Pow(norm, 0.85f)) * riverCarveDepth;
                float elevFactor = 0.25f + 0.75f * FastNoise.SmoothStep(seaLevel, seaLevel + 14f, terrY);
                carveD *= elevFactor;
                float targetBed = terrY - carveD;

                float minAllowed = terrY > seaLevel + 3.5f ? seaLevel + 0.2f : seaLevel - 2.5f;
                float bedY = k == 0
                    ? Math.Max(minAllowed, targetBed)
                    : Math.Max(minAllowed, Math.Min(prevBedY - 0.03f, targetBed));

                if (k == poly.Count - 1 && terrY <= seaLevel)
                {
                    bedY = Math.Min(bedY, seaLevel - Math.Min(3.0f, 1.2f + norm * 1.8f));
                }

                n.BedY = bedY;
                n.InnerW = 5f + norm * 8f;
                n.BankW = n.InnerW + 10f + norm * 14f;
                n.WaterD = 1.40f + norm * 3.40f;
                n.Norm = norm;
                poly[k] = n;
                prevBedY = bedY;
            }
        }

        private static void StampRiverCapsule(
            RiverNode a,
            RiverNode b,
            float[] origElev,
            float[] carvedElev,
            float[] riverFlow,
            float[] riverWaterSurf,
            int res,
            float radius,
            float cellSize)
        {
            float maxBank = Math.Max(a.BankW, b.BankW);
            float minX = Math.Min(a.X, b.X) - maxBank;
            float maxX = Math.Max(a.X, b.X) + maxBank;
            float minZ = Math.Min(a.Z, b.Z) - maxBank;
            float maxZ = Math.Max(a.Z, b.Z) + maxBank;

            float invCell = 1f / cellSize;
            int gx0 = Math.Max(0, (int)Math.Floor((minX + radius) * invCell));
            int gx1 = Math.Min(res - 1, (int)Math.Ceiling((maxX + radius) * invCell));
            int gz0 = Math.Max(0, (int)Math.Floor((minZ + radius) * invCell));
            int gz1 = Math.Min(res - 1, (int)Math.Ceiling((maxZ + radius) * invCell));

            float abx = b.X - a.X;
            float abz = b.Z - a.Z;
            float abLenSq = abx * abx + abz * abz;
            float invAbLenSq = abLenSq > 1e-4f ? 1f / abLenSq : 0f;

            for (int gz = gz0; gz <= gz1; gz++)
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;
                for (int gx = gx0; gx <= gx1; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    float t = invAbLenSq > 0f
                        ? FastNoise.Clamp01(((wx - a.X) * abx + (wz - a.Z) * abz) * invAbLenSq)
                        : 0f;

                    float px = a.X + abx * t;
                    float pz = a.Z + abz * t;
                    float dx = wx - px;
                    float dz = wz - pz;
                    float d = (float)Math.Sqrt(dx * dx + dz * dz);

                    float bankW = FastNoise.Lerp(a.BankW, b.BankW, t);
                    if (d >= bankW) continue;

                    float innerW = FastNoise.Lerp(a.InnerW, b.InnerW, t);
                    float bedY = FastNoise.Lerp(a.BedY, b.BedY, t);
                    float waterD = FastNoise.Lerp(a.WaterD, b.WaterD, t);
                    float norm = FastNoise.Lerp(a.Norm, b.Norm, t);

                    int idx = row + gx;
                    float targetH;
                    if (d <= innerW)
                    {
                        float u = d / innerW;
                        targetH = bedY + u * u * 2.2f;
                    }
                    else
                    {
                        float bt = FastNoise.SmoothStep(innerW, bankW, d);
                        targetH = FastNoise.Lerp(bedY + 2.2f, origElev[idx], bt);
                    }

                    if (targetH < carvedElev[idx])
                    {
                        carvedElev[idx] = targetH;
                    }

                    if (d <= innerW)
                    {
                        float rf = 0.25f + 0.75f * norm;
                        if (rf > riverFlow[idx]) riverFlow[idx] = rf;

                        float surf = bedY + waterD;
                        if (surf > riverWaterSurf[idx]) riverWaterSurf[idx] = surf;
                    }
                }
            }
        }

        private static float SampleElev(float[] elev, int res, float radius, float cellSize, float wx, float wz)
        {
            float invCell = 1f / cellSize;
            float gx = FastNoise.Clamp((wx + radius) * invCell, 0f, res - 1.0001f);
            float gz = FastNoise.Clamp((wz + radius) * invCell, 0f, res - 1.0001f);
            int x0 = (int)gx;
            int z0 = (int)gz;
            float tx = gx - x0;
            float tz = gz - z0;
            int row0 = z0 * res;
            int row1 = (z0 + 1) * res;
            float v0 = elev[row0 + x0] + (elev[row0 + x0 + 1] - elev[row0 + x0]) * tx;
            float v1 = elev[row1 + x0] + (elev[row1 + x0 + 1] - elev[row1 + x0]) * tx;
            return v0 + (v1 - v0) * tz;
        }

        private struct HeapNode
        {
            public float Elev;
            public int Index;
        }

        private sealed class MinHeap
        {
            private HeapNode[] _items;
            public int Count { get; private set; }

            public MinHeap(int initialCapacity)
            {
                _items = new HeapNode[Math.Max(64, initialCapacity)];
            }

            public void Push(float elev, int index)
            {
                if (Count == _items.Length)
                {
                    Array.Resize(ref _items, _items.Length * 2);
                }

                int i = Count++;
                while (i > 0)
                {
                    int parent = (i - 1) >> 1;
                    if (_items[parent].Elev <= elev) break;
                    _items[i] = _items[parent];
                    i = parent;
                }
                _items[i] = new HeapNode { Elev = elev, Index = index };
            }

            public void Pop(out float elev, out int index)
            {
                HeapNode root = _items[0];
                elev = root.Elev;
                index = root.Index;

                int last = --Count;
                if (last > 0)
                {
                    HeapNode item = _items[last];
                    int i = 0;
                    int half = last >> 1;
                    while (i < half)
                    {
                        int child = (i << 1) + 1;
                        int right = child + 1;
                        if (right < last && _items[right].Elev < _items[child].Elev)
                        {
                            child = right;
                        }
                        if (_items[child].Elev >= item.Elev) break;
                        _items[i] = _items[child];
                        i = child;
                    }
                    _items[i] = item;
                }
            }
        }
    }
}
