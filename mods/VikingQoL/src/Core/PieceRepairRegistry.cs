using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace VikingQoL.Core
{
    /// <summary>
    /// Zero-scan spatial 16m cell registry tracking live WearNTear building pieces via lifecycle hooks.
    /// Lazily patched when RadiusBuildingRepair is active; seeds from WearNTear.GetAllInstances() on activation.
    /// Never calls FindObjectsOfType or FindObjectsByType.
    /// </summary>
    public static class PieceRepairRegistry
    {
        private const float CellSize = 16f;

        private static readonly Dictionary<Vector2Int, List<WearNTear>> SpatialGrid = new Dictionary<Vector2Int, List<WearNTear>>();
        private static readonly Dictionary<WearNTear, Vector2Int> CellByPiece = new Dictionary<WearNTear, Vector2Int>();
        private static bool _seeded;

        private static Vector2Int WorldToCell(Vector3 pos)
        {
            return new Vector2Int(
                Mathf.FloorToInt(pos.x / CellSize),
                Mathf.FloorToInt(pos.z / CellSize));
        }

        public static void EnsureSeeded()
        {
            if (_seeded)
            {
                return;
            }

            _seeded = true;
            List<WearNTear>? all = WearNTear.GetAllInstances();
            if (all == null)
            {
                return;
            }

            for (int i = 0; i < all.Count; i++)
            {
                Register(all[i]);
            }
        }

        public static void Register(WearNTear? piece)
        {
            if (piece == null || !piece || CellByPiece.ContainsKey(piece))
            {
                return;
            }

            if (Player.IsPlacementGhost(piece.gameObject))
            {
                return;
            }

            Vector2Int cell = WorldToCell(piece.transform.position);
            if (!SpatialGrid.TryGetValue(cell, out List<WearNTear>? bucket))
            {
                bucket = new List<WearNTear>(8);
                SpatialGrid[cell] = bucket;
            }

            bucket.Add(piece);
            CellByPiece[piece] = cell;
        }

        public static void Unregister(WearNTear? piece)
        {
            if (piece == null)
            {
                return;
            }

            if (CellByPiece.TryGetValue(piece, out Vector2Int cell))
            {
                CellByPiece.Remove(piece);
                if (SpatialGrid.TryGetValue(cell, out List<WearNTear>? bucket))
                {
                    bucket.Remove(piece);
                    if (bucket.Count == 0)
                    {
                        SpatialGrid.Remove(cell);
                    }
                }
            }
        }

        public static void QueryDamagedInRadius(Vector3 origin, float radius, List<WearNTear> results)
        {
            results.Clear();
            if (radius <= 0f)
            {
                return;
            }

            EnsureSeeded();

            float radiusSq = radius * radius;
            int minX = Mathf.FloorToInt((origin.x - radius) / CellSize);
            int maxX = Mathf.FloorToInt((origin.x + radius) / CellSize);
            int minZ = Mathf.FloorToInt((origin.z - radius) / CellSize);
            int maxZ = Mathf.FloorToInt((origin.z + radius) / CellSize);

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                    if (!SpatialGrid.TryGetValue(cell, out List<WearNTear>? bucket))
                    {
                        continue;
                    }

                    for (int i = bucket.Count - 1; i >= 0; i--)
                    {
                        WearNTear wnt = bucket[i];
                        if (wnt == null || !wnt)
                        {
                            bucket.RemoveAt(i);
                            if (!object.ReferenceEquals(wnt, null))
                            {
                                CellByPiece.Remove(wnt);
                            }
                            continue;
                        }

                        if ((wnt.transform.position - origin).sqrMagnitude > radiusSq)
                        {
                            continue;
                        }

                        if (wnt.GetHealthPercentage() < 1f)
                        {
                            results.Add(wnt);
                        }
                    }
                }
            }
        }

        public static void ClearAll()
        {
            SpatialGrid.Clear();
            CellByPiece.Clear();
            _seeded = false;
        }

        [HarmonyPatch(typeof(WearNTear), "Awake")]
        internal static class WearNTearAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(WearNTear __instance)
            {
                Register(__instance);
            }
        }

        [HarmonyPatch(typeof(WearNTear), "OnDestroy")]
        internal static class WearNTearOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(WearNTear __instance)
            {
                Unregister(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Shutdown))]
        internal static class ZNetSceneShutdownPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                ClearAll();
            }
        }
    }
}
