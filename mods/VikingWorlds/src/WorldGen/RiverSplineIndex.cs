using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace VikingWorlds.WorldGen
{
    public struct WorldRiverSegment
    {
        public float Ax, Az, Bx, Bz;
        public float BedA, BedB;
        public float InnerWA, InnerWB;
        public float BankWA, BankWB;
        public float WaterDA, WaterDB;
    }

    /// <summary>
    /// Compact O(1) spatial bucket index over <see cref="WorldRiverSegment"/>s
    /// for 1 m-resolution river channel carving and water-surface sampling.
    /// </summary>
    public sealed class RiverSplineIndex
    {
        private const float BucketSize = 128f;
        private const float InvBucketSize = 1f / BucketSize;

        private readonly WorldRiverSegment[] _segments;
        private readonly float _worldRadius;
        private readonly int _gridWidth;
        private readonly int[]?[] _buckets;

        public RiverSplineIndex(WorldRiverSegment[] segments, float worldRadius)
        {
            _segments = segments ?? Array.Empty<WorldRiverSegment>();
            _worldRadius = worldRadius;
            _gridWidth = (int)Math.Ceiling((worldRadius * 2f) * InvBucketSize) + 1;
            _buckets = new int[_gridWidth * _gridWidth][];

            if (_segments.Length == 0) return;

            var lists = new List<int>[_buckets.Length];
            for (int i = 0; i < _segments.Length; i++)
            {
                WorldRiverSegment s = _segments[i];
                float pad = Math.Max(s.BankWA, s.BankWB);
                float minX = Math.Min(s.Ax, s.Bx) - pad;
                float maxX = Math.Max(s.Ax, s.Bx) + pad;
                float minZ = Math.Min(s.Az, s.Bz) - pad;
                float maxZ = Math.Max(s.Az, s.Bz) + pad;

                int bx0 = ClampBucket((int)Math.Floor((minX + worldRadius) * InvBucketSize));
                int bx1 = ClampBucket((int)Math.Floor((maxX + worldRadius) * InvBucketSize));
                int bz0 = ClampBucket((int)Math.Floor((minZ + worldRadius) * InvBucketSize));
                int bz1 = ClampBucket((int)Math.Floor((maxZ + worldRadius) * InvBucketSize));

                for (int bz = bz0; bz <= bz1; bz++)
                {
                    int row = bz * _gridWidth;
                    for (int bx = bx0; bx <= bx1; bx++)
                    {
                        int bIdx = row + bx;
                        if (lists[bIdx] == null) lists[bIdx] = new List<int>(4);
                        lists[bIdx].Add(i);
                    }
                }
            }

            for (int i = 0; i < lists.Length; i++)
            {
                if (lists[i] != null)
                {
                    _buckets[i] = lists[i].ToArray();
                }
            }
        }

        public bool ApplyChannelCarve(float wx, float wz, ref float elevM, out float channelMask)
        {
            int[]? bucket = GetBucket(wx, wz);
            if (bucket == null)
            {
                channelMask = 0f;
                return false;
            }

            float minH = elevM;
            float maxMask = 0f;

            for (int i = 0; i < bucket.Length; i++)
            {
                WorldRiverSegment s = _segments[bucket[i]];
                float t = ProjectT(wx, wz, s);
                float px = s.Ax + (s.Bx - s.Ax) * t;
                float pz = s.Az + (s.Bz - s.Az) * t;
                float dx = wx - px;
                float dz = wz - pz;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);

                float bankW = s.BankWA + (s.BankWB - s.BankWA) * t;
                if (d >= bankW) continue;

                float innerW = s.InnerWA + (s.InnerWB - s.InnerWA) * t;
                float bedY = s.BedA + (s.BedB - s.BedA) * t;

                float targetH;
                if (d <= innerW)
                {
                    float u = d / innerW;
                    targetH = bedY + u * u * 0.9f;
                }
                else
                {
                    float bt = FastNoise.SmoothStep(innerW, bankW, d);
                    targetH = FastNoise.Lerp(bedY + 0.9f, elevM, bt);
                }

                if (targetH < minH) minH = targetH;

                float m = 1f - FastNoise.SmoothStep(innerW * 0.8f, bankW, d);
                if (m > maxMask) maxMask = m;
            }

            if (minH < elevM)
            {
                elevM = minH;
                channelMask = maxMask;
                return true;
            }

            channelMask = 0f;
            return false;
        }

        public bool TrySampleRiverWaterSurface(float wx, float wz, out float waterSurfaceElev)
        {
            int[]? bucket = GetBucket(wx, wz);
            if (bucket == null)
            {
                waterSurfaceElev = 0f;
                return false;
            }

            float maxSurf = float.MinValue;
            for (int i = 0; i < bucket.Length; i++)
            {
                WorldRiverSegment s = _segments[bucket[i]];
                float t = ProjectT(wx, wz, s);
                float px = s.Ax + (s.Bx - s.Ax) * t;
                float pz = s.Az + (s.Bz - s.Az) * t;
                float dx = wx - px;
                float dz = wz - pz;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);

                float innerW = s.InnerWA + (s.InnerWB - s.InnerWA) * t;
                if (d <= innerW * 1.1f)
                {
                    float bedY = s.BedA + (s.BedB - s.BedA) * t;
                    float waterD = s.WaterDA + (s.WaterDB - s.WaterDA) * t;
                    float surf = bedY + waterD;
                    if (surf > maxSurf) maxSurf = surf;
                }
            }

            if (maxSurf > float.MinValue)
            {
                waterSurfaceElev = maxSurf;
                return true;
            }

            waterSurfaceElev = 0f;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int[]? GetBucket(float wx, float wz)
        {
            int bx = (int)Math.Floor((wx + _worldRadius) * InvBucketSize);
            int bz = (int)Math.Floor((wz + _worldRadius) * InvBucketSize);
            if ((uint)bx >= (uint)_gridWidth || (uint)bz >= (uint)_gridWidth) return null;
            return _buckets[bz * _gridWidth + bx];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ClampBucket(int b) => b < 0 ? 0 : (b >= _gridWidth ? _gridWidth - 1 : b);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float ProjectT(float wx, float wz, in WorldRiverSegment s)
        {
            float abx = s.Bx - s.Ax;
            float abz = s.Bz - s.Az;
            float lenSq = abx * abx + abz * abz;
            if (lenSq <= 1e-4f) return 0f;
            float t = ((wx - s.Ax) * abx + (wz - s.Az) * abz) / lenSq;
            return t < 0f ? 0f : (t > 1f ? 1f : t);
        }
    }
}
