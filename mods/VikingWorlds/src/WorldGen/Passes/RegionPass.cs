using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace VikingWorlds.WorldGen
{
    public enum RegionRole : byte
    {
        Core = 0,
        Mid = 1,
        North = 2,
        South = 3,
        East = 4,
        West = 5
    }

    public enum RegionPreset : byte
    {
        Starter = 0,
        Continental = 1,
        Archipelago = 2
    }

    public struct WorldRegion
    {
        public byte Id;
        public RegionRole Role;
        public RegionPreset Preset;
        public float CenterX;
        public float CenterZ;
        public float SizeBias;
        public int SeedOffset;
    }
}

namespace VikingWorlds.WorldGen.Passes
{
    /// <summary>
    /// Stage 1: Partitions the world disc into composite multi-cell Voronoi supercells
    /// using an O(1) indexed jittered-hex lattice, compactness-aware agglomeration,
    /// gentle curl border wiggle, and shoreline-graph anti-clustering.
    /// </summary>
    public static class RegionPass
    {
        public static void Execute(WorldMapData map)
        {
            WorldMapConfig cfg = map.Config;
            int res = map.Resolution;
            float radius = map.WorldRadius;
            float cellSize = map.CellSize;

            var rng = new Random(unchecked(map.Seed ^ 0x51A7E29D));

            int midCount = ClampInt(cfg.MidRegionCount, 4, 24);
            int cardinalCount = ClampInt(cfg.CardinalRegionCount, 2, 4);
            int subPerRegion = ClampInt(cfg.RegionSubCells, 2, 40);
            float warpAmp = FastNoise.Clamp(cfg.RegionWarpStrength, 0f, 750f);
            float sizeVar = FastNoise.Clamp01(cfg.RegionSizeVariation);
            float archShare = FastNoise.Clamp(cfg.RegionArchipelagoShare, 0f, 1.0f);

            int totalRegions = 1 + midCount + 4 * cardinalCount;
            var regions = new WorldRegion[totalRegions];
            byte nextId = 0;

            // 1. Core (Starter)
            float coreAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
            float coreDist = (float)(rng.NextDouble() * 260.0);
            regions[nextId] = new WorldRegion
            {
                Id = nextId,
                Role = RegionRole.Core,
                Preset = RegionPreset.Starter,
                CenterX = (float)Math.Cos(coreAngle) * coreDist,
                CenterZ = (float)Math.Sin(coreAngle) * coreDist,
                SizeBias = 0f,
                SeedOffset = rng.Next()
            };
            nextId++;

            // 2. Even Two-Band Mid Zone
            int innerMid = midCount / 2;
            int outerMid = midCount - innerMid;
            float baseAngle = (float)(rng.NextDouble() * Math.PI * 2.0);

            int nArch = ClampInt((int)Math.Round(midCount * archShare), 0, midCount);
            var midPresets = new List<RegionPreset>(midCount);
            for (int i = 0; i < nArch; i++) midPresets.Add(RegionPreset.Archipelago);
            while (midPresets.Count < midCount) midPresets.Add(RegionPreset.Continental);
            Shuffle(midPresets, rng);

            int midIdx = 0;
            float dThetaInner = (float)(Math.PI * 2.0 / Math.Max(1, innerMid));
            for (int k = 0; k < innerMid; k++)
            {
                float theta = baseAngle + k * dThetaInner + NextSigned(rng) * (dThetaInner * 0.22f);
                float r = radius * 0.35f + NextSigned(rng) * (radius * 0.055f);
                regions[nextId] = new WorldRegion
                {
                    Id = nextId,
                    Role = RegionRole.Mid,
                    Preset = midPresets[midIdx++],
                    CenterX = (float)Math.Cos(theta) * r,
                    CenterZ = (float)Math.Sin(theta) * r,
                    SizeBias = 0f,
                    SeedOffset = rng.Next()
                };
                nextId++;
            }

            float dThetaOuter = (float)(Math.PI * 2.0 / Math.Max(1, outerMid));
            float outerBaseAngle = baseAngle + dThetaOuter * 0.5f;
            for (int k = 0; k < outerMid; k++)
            {
                float theta = outerBaseAngle + k * dThetaOuter + NextSigned(rng) * (dThetaOuter * 0.22f);
                float r = radius * 0.56f + NextSigned(rng) * (radius * 0.055f);
                regions[nextId] = new WorldRegion
                {
                    Id = nextId,
                    Role = RegionRole.Mid,
                    Preset = midPresets[midIdx++],
                    CenterX = (float)Math.Cos(theta) * r,
                    CenterZ = (float)Math.Sin(theta) * r,
                    SizeBias = 0f,
                    SeedOffset = rng.Next()
                };
                nextId++;
            }

            // 3. Cardinal Edges: East (0), North (pi/2), West (pi), South (3pi/2) — all Continental
            float outerR = radius * 0.81f;
            float halfPi = (float)(Math.PI * 0.5);
            float subArc = halfPi / cardinalCount;

            var cardinals = new (RegionRole role, float angle)[]
            {
                (RegionRole.East,  0f),
                (RegionRole.North, halfPi),
                (RegionRole.West,  (float)Math.PI),
                (RegionRole.South, (float)(Math.PI * 1.5))
            };

            for (int c = 0; c < cardinals.Length; c++)
            {
                for (int j = 0; j < cardinalCount; j++)
                {
                    float offset = (-0.5f * (cardinalCount - 1) + j) * subArc;
                    float theta = cardinals[c].angle + offset + NextSigned(rng) * (subArc * 0.16f);
                    float r = outerR + NextSigned(rng) * (radius * 0.035f);
                    regions[nextId] = new WorldRegion
                    {
                        Id = nextId,
                        Role = cardinals[c].role,
                        Preset = RegionPreset.Continental,
                        CenterX = (float)Math.Cos(theta) * r,
                        CenterZ = (float)Math.Sin(theta) * r,
                        SizeBias = 0f,
                        SeedOffset = rng.Next()
                    };
                    nextId++;
                }
            }

            // 4. Generate Indexed Jittered-Hex Sub-Cells Covering the Disc
            int targetSub = totalRegions * subPerRegion;
            float discR = radius * 1.06f;
            float hexSpacing = (float)Math.Sqrt((2.0 / Math.Sqrt(3.0)) * (Math.PI * discR * discR) / targetSub);
            float rowStep = hexSpacing * 0.8660254f;

            int maxRow = (int)Math.Ceiling(discR / rowStep);
            int maxCol = (int)Math.Ceiling(discR / hexSpacing);
            int gridW = 2 * maxCol + 1;
            int gridH = 2 * maxRow + 1;
            var cellToSub = new int[gridW * gridH];
            for (int i = 0; i < cellToSub.Length; i++) cellToSub[i] = -1;

            var subXList = new List<float>(targetSub + 32);
            var subZList = new List<float>(targetSub + 32);

            // Pin sub-cell 0 at (0, 0) hex slot for Core
            subXList.Add(NextSigned(rng) * Math.Min(120f, hexSpacing * 0.2f));
            subZList.Add(NextSigned(rng) * Math.Min(120f, hexSpacing * 0.2f));
            cellToSub[maxRow * gridW + maxCol] = 0;

            for (int rIdx = -maxRow; rIdx <= maxRow; rIdx++)
            {
                float bz = rIdx * rowStep;
                float xShift = (rIdx & 1) != 0 ? hexSpacing * 0.5f : 0f;
                for (int cIdx = -maxCol; cIdx <= maxCol; cIdx++)
                {
                    if (rIdx == 0 && cIdx == 0) continue;

                    float bx = cIdx * hexSpacing + xShift;
                    float px = bx + NextSigned(rng) * (hexSpacing * 0.30f);
                    float pz = bz + NextSigned(rng) * (hexSpacing * 0.30f);
                    if (px * px + pz * pz <= discR * discR)
                    {
                        int subIdx = subXList.Count;
                        subXList.Add(px);
                        subZList.Add(pz);
                        cellToSub[(rIdx + maxRow) * gridW + (cIdx + maxCol)] = subIdx;
                    }
                }
            }

            int subCount = subXList.Count;
            float[] subX = subXList.ToArray();
            float[] subZ = subZList.ToArray();

            // 5. Direct Hex-Grid Adjacency Graph
            List<int>[] subAdj = BuildHexAdjacency(cellToSub, gridW, gridH, subX, subZ, hexSpacing);

            // 6. Compactness-Aware Contiguous Supercell Agglomeration
            int[] owner = AgglomerateSupercells(regions, subX, subZ, subAdj, subPerRegion, sizeVar, hexSpacing, radius, rng);

            // Recompute macro region centers as centroids of their owned sub-cells
            var sumX = new float[totalRegions];
            var sumZ = new float[totalRegions];
            var cnt = new int[totalRegions];
            for (int k = 0; k < subCount; k++)
            {
                int o = owner[k];
                sumX[o] += subX[k];
                sumZ[o] += subZ[k];
                cnt[o]++;
            }
            for (int r = 0; r < totalRegions; r++)
            {
                if (cnt[r] > 0)
                {
                    regions[r].CenterX = sumX[r] / cnt[r];
                    regions[r].CenterZ = sumZ[r] / cnt[r];
                }
            }

            // 7. Per-cell O(1) Local Hex Window Lookup + Light Curl Border Wiggle
            byte[] regionId = map.RegionId;
            float[] borderDist = map.RegionBorderDist;
            int curlSeed = unchecked(map.Seed + 31337);
            int searchRad = ClampInt((int)Math.Ceiling((cfg.RegionChannelWidth * 0.85f + 400f) / Math.Max(150f, hexSpacing)), 2, 4);
            float fallbackDist = hexSpacing * searchRad;

            Parallel.For(0, res, gz =>
            {
                float wz = -radius + gz * cellSize;
                int row = gz * res;

                for (int gx = 0; gx < res; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    AdvectCurl(wx, wz, curlSeed, warpAmp, out float sx, out float sz);

                    int baseRow = (int)Math.Round(sz / rowStep);
                    float xShift = (baseRow & 1) != 0 ? hexSpacing * 0.5f : 0f;
                    int baseCol = (int)Math.Round((sx - xShift) / hexSpacing);

                    int rMin = Math.Max(-maxRow, baseRow - searchRad);
                    int rMax = Math.Min(maxRow, baseRow + searchRad);
                    int cMin = Math.Max(-maxCol, baseCol - searchRad);
                    int cMax = Math.Min(maxCol, baseCol + searchRad);

                    int bestReg = 0;
                    float d1 = float.MaxValue;
                    float dOther = float.MaxValue;

                    for (int rIdx = rMin; rIdx <= rMax; rIdx++)
                    {
                        int gridRow = (rIdx + maxRow) * gridW;
                        for (int cIdx = cMin; cIdx <= cMax; cIdx++)
                        {
                            int k = cellToSub[gridRow + (cIdx + maxCol)];
                            if (k < 0) continue;

                            float dx = sx - subX[k];
                            float dz = sz - subZ[k];
                            float d = (float)Math.Sqrt(dx * dx + dz * dz);
                            int o = owner[k];

                            if (d < d1)
                            {
                                if (o != bestReg && d1 < dOther)
                                {
                                    dOther = d1;
                                }
                                d1 = d;
                                bestReg = o;
                            }
                            else if (o != bestReg && d < dOther)
                            {
                                dOther = d;
                            }
                        }
                    }

                    int idx = row + gx;
                    regionId[idx] = (byte)bestReg;
                    borderDist[idx] = dOther < float.MaxValue ? (dOther - d1) * 0.5f : fallbackDist;
                }
            });

            // 8. Exact Shoreline-Graph Anti-Clustering Solver
            OptimizeMidPresets(regions, regionId, res, radius, cellSize, midCount);
            map.Regions = regions;
        }

        private static List<int>[] BuildHexAdjacency(int[] cellToSub, int gridW, int gridH, float[] subX, float[] subZ, float hexSpacing)
        {
            int subCount = subX.Length;
            var adj = new List<int>[subCount];
            for (int i = 0; i < subCount; i++) adj[i] = new List<int>(8);

            float maxDistSq = (hexSpacing * 1.55f) * (hexSpacing * 1.55f);

            for (int r = 0; r < gridH; r++)
            {
                int rowOff = r * gridW;
                for (int c = 0; c < gridW; c++)
                {
                    int a = cellToSub[rowOff + c];
                    if (a < 0) continue;

                    for (int dr = -1; dr <= 1; dr++)
                    {
                        int nr = r + dr;
                        if (nr < 0 || nr >= gridH) continue;
                        int nRowOff = nr * gridW;
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            if (dr == 0 && dc == 0) continue;
                            int nc = c + dc;
                            if (nc < 0 || nc >= gridW) continue;
                            int b = cellToSub[nRowOff + nc];
                            if (b <= a) continue;

                            float dx = subX[a] - subX[b];
                            float dz = subZ[a] - subZ[b];
                            if (dx * dx + dz * dz <= maxDistSq)
                            {
                                adj[a].Add(b);
                                adj[b].Add(a);
                            }
                        }
                    }
                }
            }

            return adj;
        }

        private static int[] AgglomerateSupercells(
            WorldRegion[] regions,
            float[] subX,
            float[] subZ,
            List<int>[] subAdj,
            int subPerRegion,
            float sizeVar,
            float hexSpacing,
            float radius,
            Random rng)
        {
            int totalRegions = regions.Length;
            int subCount = subX.Length;
            var owner = new int[subCount];
            for (int i = 0; i < subCount; i++) owner[i] = -1;

            var ownedSub = new List<int>[totalRegions];
            var targetSize = new int[totalRegions];
            var driftX = new float[totalRegions];
            var driftZ = new float[totalRegions];

            int minTarget = Math.Max(2, (int)Math.Round(subPerRegion * 0.55f));
            int maxTarget = Math.Max(minTarget + 1, (int)Math.Round(subPerRegion * 1.45f) + 1);

            for (int r = 0; r < totalRegions; r++)
            {
                ownedSub[r] = new List<int>(maxTarget + 2);
                int delta = (int)Math.Round(NextSigned(rng) * sizeVar * Math.Max(1f, subPerRegion * 0.35f));
                targetSize[r] = ClampInt(subPerRegion + delta, minTarget, maxTarget);
                double da = rng.NextDouble() * Math.PI * 2.0;
                driftX[r] = (float)Math.Cos(da);
                driftZ[r] = (float)Math.Sin(da);
            }

            int remaining = subCount;

            owner[0] = 0;
            ownedSub[0].Add(0);
            remaining--;

            for (int r = 1; r < totalRegions; r++)
            {
                int bestK = -1;
                float bestSq = float.MaxValue;
                for (int k = 0; k < subCount; k++)
                {
                    if (owner[k] >= 0) continue;
                    float dx = subX[k] - regions[r].CenterX;
                    float dz = subZ[k] - regions[r].CenterZ;
                    float dSq = dx * dx + dz * dz;
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        bestK = k;
                    }
                }
                if (bestK >= 0)
                {
                    owner[bestK] = r;
                    ownedSub[r].Add(bestK);
                    remaining--;
                }
            }

            float invAnchorScale = 1f / Math.Max(200f, hexSpacing * Math.Max(2.5f, (float)Math.Sqrt(subPerRegion) * 1.6f));
            while (remaining > 0)
            {
                int bestR = -1;
                float bestPriority = float.MaxValue;
                bool anyUnderTarget = false;

                for (int pass = 0; pass < 2 && bestR < 0; pass++)
                {
                    bool enforceCap = pass == 0;
                    for (int r = 0; r < totalRegions; r++)
                    {
                        if (enforceCap && ownedSub[r].Count >= targetSize[r]) continue;
                        if (!HasUnclaimedNeighbor(ownedSub[r], subAdj, owner)) continue;

                        if (enforceCap) anyUnderTarget = true;
                        float prio = enforceCap
                            ? (float)ownedSub[r].Count / targetSize[r] + (float)rng.NextDouble() * 0.12f
                            : ownedSub[r].Count + (float)rng.NextDouble() * 0.25f;
                        if (prio < bestPriority)
                        {
                            bestPriority = prio;
                            bestR = r;
                        }
                    }
                    if (anyUnderTarget) break;
                }

                if (bestR < 0) break;

                int bestCand = -1;
                float bestScore = float.MinValue;
                List<int> mine = ownedSub[bestR];
                float ax = regions[bestR].CenterX;
                float az = regions[bestR].CenterZ;
                RegionRole role = regions[bestR].Role;

                for (int i = 0; i < mine.Count; i++)
                {
                    List<int> nbrs = subAdj[mine[i]];
                    for (int j = 0; j < nbrs.Count; j++)
                    {
                        int cand = nbrs[j];
                        if (owner[cand] >= 0) continue;

                        float dx = subX[cand] - ax;
                        float dz = subZ[cand] - az;
                        float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                        float score = -dist * invAnchorScale;

                        if (dist > 1f)
                        {
                            score += 0.45f * ((dx * driftX[bestR] + dz * driftZ[bestR]) / dist);
                        }

                        int adjOwned = 0;
                        List<int> candNbrs = subAdj[cand];
                        for (int n = 0; n < candNbrs.Count; n++)
                        {
                            if (owner[candNbrs[n]] == bestR) adjOwned++;
                        }
                        score += 0.45f * adjOwned;

                        if (role != RegionRole.Core && role != RegionRole.Mid)
                        {
                            float cr = (float)Math.Sqrt(subX[cand] * subX[cand] + subZ[cand] * subZ[cand]);
                            if (cr < radius * 0.62f) score -= 2.5f;
                            if (!IsInCardinalSector(subX[cand], subZ[cand], role)) score -= 2.0f;
                        }
                        else if (role == RegionRole.Mid)
                        {
                            float cr = (float)Math.Sqrt(subX[cand] * subX[cand] + subZ[cand] * subZ[cand]);
                            if (cr > radius * 0.84f) score -= 1.2f;
                        }

                        score += (float)rng.NextDouble() * 0.45f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestCand = cand;
                        }
                    }
                }

                if (bestCand < 0) break;
                owner[bestCand] = bestR;
                ownedSub[bestR].Add(bestCand);
                remaining--;
            }

            if (remaining > 0)
            {
                for (int k = 0; k < subCount; k++)
                {
                    if (owner[k] >= 0) continue;
                    int nearestOwner = 0;
                    float bestSq = float.MaxValue;
                    for (int m = 0; m < subCount; m++)
                    {
                        if (owner[m] < 0) continue;
                        float dx = subX[k] - subX[m];
                        float dz = subZ[k] - subZ[m];
                        float dSq = dx * dx + dz * dz;
                        if (dSq < bestSq)
                        {
                            bestSq = dSq;
                            nearestOwner = owner[m];
                        }
                    }
                    owner[k] = nearestOwner;
                    ownedSub[nearestOwner].Add(k);
                }
            }

            // 1-pass spike smoothing for high sub-cell counts
            if (subPerRegion >= 8)
            {
                var counts = new int[totalRegions];
                for (int k = 1; k < subCount; k++)
                {
                    int cur = owner[k];
                    if (cur < 0 || ownedSub[cur].Count <= 2) continue;

                    List<int> nbrs = subAdj[k];
                    int sameCount = 0;
                    int majR = -1;
                    int majCount = 0;

                    for (int j = 0; j < nbrs.Count; j++)
                    {
                        int no = owner[nbrs[j]];
                        if (no < 0) continue;
                        if (no == cur) sameCount++;
                        counts[no]++;
                        if (no != cur && counts[no] > majCount)
                        {
                            majCount = counts[no];
                            majR = no;
                        }
                    }

                    for (int j = 0; j < nbrs.Count; j++)
                    {
                        int no = owner[nbrs[j]];
                        if (no >= 0) counts[no] = 0;
                    }

                    if (sameCount <= 1 && majCount >= 4 && majR >= 0)
                    {
                        bool curCardinal = regions[cur].Role != RegionRole.Core && regions[cur].Role != RegionRole.Mid;
                        bool majCardinal = regions[majR].Role != RegionRole.Core && regions[majR].Role != RegionRole.Mid;
                        if (curCardinal == majCardinal)
                        {
                            owner[k] = majR;
                        }
                    }
                }
            }

            return owner;
        }

        private static bool HasUnclaimedNeighbor(List<int> owned, List<int>[] subAdj, int[] owner)
        {
            for (int i = 0; i < owned.Count; i++)
            {
                List<int> nbrs = subAdj[owned[i]];
                for (int j = 0; j < nbrs.Count; j++)
                {
                    if (owner[nbrs[j]] < 0) return true;
                }
            }
            return false;
        }

        private static bool IsInCardinalSector(float x, float z, RegionRole role)
        {
            float absX = Math.Abs(x);
            float absZ = Math.Abs(z);
            return role switch
            {
                RegionRole.East => x > 0f && absZ <= x * 1.43f,
                RegionRole.West => x < 0f && absZ <= -x * 1.43f,
                RegionRole.North => z > 0f && absX <= z * 1.43f,
                RegionRole.South => z < 0f && absX <= -z * 1.43f,
                _ => true
            };
        }

        private static void AdvectCurl(float wx, float wz, int seed, float warpAmp, out float sx, out float sz)
        {
            if (warpAmp <= 0.01f)
            {
                sx = wx;
                sz = wz;
                return;
            }

            int steps = ClampInt((int)Math.Ceiling(warpAmp / 260f), 1, 3);
            float stepSize = warpAmp / steps;
            const float f1 = 1f / 2400f;
            const float f2 = 1f / 1150f;
            const float eps = 90f;
            const float invNorm = 1f / (2f * eps * (0.72f * f1 + 0.28f * f2));

            float x = wx;
            float z = wz;
            for (int s = 0; s < steps; s++)
            {
                float pN = StreamPsi(x, z + eps, seed, f1, f2);
                float pS = StreamPsi(x, z - eps, seed, f1, f2);
                float pE = StreamPsi(x + eps, z, seed, f1, f2);
                float pW = StreamPsi(x - eps, z, seed, f1, f2);

                float vx = (pN - pS) * invNorm;
                float vz = -(pE - pW) * invNorm;

                x += vx * stepSize;
                z += vz * stepSize;
            }

            sx = x;
            sz = z;
        }

        private static float StreamPsi(float x, float z, int seed, float f1, float f2)
        {
            return 0.72f * FastNoise.Simplex2D(x * f1, z * f1, seed)
                 + 0.28f * FastNoise.Simplex2D(x * f2 + 17.3f, z * f2 - 11.7f, seed + 4099);
        }

        private static void OptimizeMidPresets(WorldRegion[] regions, byte[] regionId, int res, float radius, float cellSize, int midCount)
        {
            int n = regions.Length;
            if (midCount < 2 || n < 3) return;

            var adj = new int[n, n];
            var totalBorder = new int[n];
            float radiusSq = radius * radius;

            for (int gz = 0; gz < res - 1; gz++)
            {
                float wz = -radius + gz * cellSize;
                float wz2 = wz * wz;
                int row = gz * res;
                for (int gx = 0; gx < res - 1; gx++)
                {
                    float wx = -radius + gx * cellSize;
                    if (wx * wx + wz2 > radiusSq) continue;

                    int idx = row + gx;
                    byte r0 = regionId[idx];
                    byte rRight = regionId[idx + 1];
                    byte rUp = regionId[idx + res];

                    if (r0 != rRight)
                    {
                        adj[r0, rRight]++;
                        adj[rRight, r0]++;
                        totalBorder[r0]++;
                        totalBorder[rRight]++;
                    }
                    if (r0 != rUp)
                    {
                        adj[r0, rUp]++;
                        adj[rUp, r0]++;
                        totalBorder[r0]++;
                        totalBorder[rUp]++;
                    }
                }
            }

            double currentCost = ComputeClusterCost(regions, adj, totalBorder);
            int midEnd = Math.Min(1 + midCount, n);

            for (int pass = 0; pass < 64; pass++)
            {
                int bestA = -1;
                int bestB = -1;
                double bestCost = currentCost;

                for (int a = 1; a < midEnd; a++)
                {
                    for (int b = a + 1; b < midEnd; b++)
                    {
                        if (regions[a].Preset == regions[b].Preset) continue;

                        (regions[a].Preset, regions[b].Preset) = (regions[b].Preset, regions[a].Preset);
                        double cost = ComputeClusterCost(regions, adj, totalBorder);
                        if (cost < bestCost - 1e-9)
                        {
                            bestCost = cost;
                            bestA = a;
                            bestB = b;
                        }
                        (regions[a].Preset, regions[b].Preset) = (regions[b].Preset, regions[a].Preset);
                    }
                }

                if (bestA >= 0)
                {
                    (regions[bestA].Preset, regions[bestB].Preset) = (regions[bestB].Preset, regions[bestA].Preset);
                    currentCost = bestCost;
                }
                else
                {
                    break;
                }
            }
        }

        private static double ComputeClusterCost(WorldRegion[] regions, int[,] adj, int[] totalBorder)
        {
            int n = regions.Length;
            double sumSq = 0.0;
            double maxFrac = 0.0;

            for (int i = 1; i < n; i++)
            {
                int tb = totalBorder[i];
                if (tb <= 0) continue;

                int same = 0;
                RegionPreset p = regions[i].Preset;
                for (int j = 0; j < n; j++)
                {
                    if (j != i && regions[j].Preset == p)
                    {
                        same += adj[i, j];
                    }
                }

                double frac = (double)same / tb;
                sumSq += frac * frac;
                if (frac > maxFrac) maxFrac = frac;
            }

            return sumSq + 2.0 * maxFrac;
        }

        private static float NextSigned(Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        private static void Shuffle<T>(List<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
