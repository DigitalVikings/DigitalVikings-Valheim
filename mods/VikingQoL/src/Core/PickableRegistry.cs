using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VikingQoL.Core
{
    /// <summary>
    /// Zero-scan spatial 16m cell registry tracking live Pickable instances via lifecycle hooks.
    /// Lazily patched when RadiusHarvest is active; seeds from ZNetScene.m_instances if enabled mid-session.
    /// Never calls FindObjectsOfType or FindObjectsByType.
    /// </summary>
    public static class PickableRegistry
    {
        private const float CellSize = 16f;

        private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? ZNetInstancesRef =
            CreateZNetInstancesRef();

        private static readonly Dictionary<Vector2Int, List<Pickable>> SpatialGrid =
            new Dictionary<Vector2Int, List<Pickable>>();

        private static readonly Dictionary<Pickable, Vector2Int> CellByPickable =
            new Dictionary<Pickable, Vector2Int>();

        private static readonly Dictionary<ZNetView, Pickable> PickableByNView =
            new Dictionary<ZNetView, Pickable>();

        private static bool _seeded;

        private static AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? CreateZNetInstancesRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(ZNetScene), "m_instances");
            return f != null ? AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances") : null;
        }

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
            if (ZNetScene.instance == null || ZNetInstancesRef == null)
            {
                return;
            }

            Dictionary<ZDO, ZNetView> instances = ZNetInstancesRef(ZNetScene.instance);
            if (instances == null)
            {
                return;
            }

            foreach (ZNetView nview in instances.Values)
            {
                if (nview == null || !nview)
                {
                    continue;
                }

                Pickable? pickable = nview.GetComponent<Pickable>();
                if (pickable != null)
                {
                    Register(pickable);
                }
            }
        }

        public static void Register(Pickable? pickable)
        {
            if (pickable == null || !pickable || CellByPickable.ContainsKey(pickable))
            {
                return;
            }

            if (Player.IsPlacementGhost(pickable.gameObject))
            {
                return;
            }

            ZNetView? nview = pickable.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid())
            {
                return;
            }

            Vector2Int cell = WorldToCell(pickable.transform.position);
            if (!SpatialGrid.TryGetValue(cell, out List<Pickable>? bucket))
            {
                bucket = new List<Pickable>(8);
                SpatialGrid[cell] = bucket;
            }

            bucket.Add(pickable);
            CellByPickable[pickable] = cell;
            PickableByNView[nview] = pickable;
        }

        public static void Unregister(Pickable? pickable)
        {
            if (pickable == null)
            {
                return;
            }

            if (CellByPickable.TryGetValue(pickable, out Vector2Int cell))
            {
                CellByPickable.Remove(pickable);
                if (SpatialGrid.TryGetValue(cell, out List<Pickable>? bucket))
                {
                    bucket.Remove(pickable);
                    if (bucket.Count == 0)
                    {
                        SpatialGrid.Remove(cell);
                    }
                }
            }

            if (pickable)
            {
                ZNetView? nview = pickable.GetComponent<ZNetView>();
                if (nview != null)
                {
                    PickableByNView.Remove(nview);
                }
            }
        }

        public static string GetItemKey(Pickable pickable)
        {
            if (pickable.m_itemPrefab != null)
            {
                return pickable.m_itemPrefab.name;
            }

            return Utils.GetPrefabName(pickable.gameObject);
        }

        public static void QueryMatchingInRadius(Vector3 origin, float radius, string targetItemKey, List<Pickable> results)
        {
            results.Clear();
            if (radius <= 0f || string.IsNullOrEmpty(targetItemKey))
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
                    if (!SpatialGrid.TryGetValue(cell, out List<Pickable>? bucket))
                    {
                        continue;
                    }

                    for (int i = bucket.Count - 1; i >= 0; i--)
                    {
                        Pickable pickable = bucket[i];
                        if (pickable == null || !pickable)
                        {
                            bucket.RemoveAt(i);
                            if (!object.ReferenceEquals(pickable, null))
                            {
                                CellByPickable.Remove(pickable);
                            }
                            continue;
                        }

                        if ((pickable.transform.position - origin).sqrMagnitude > radiusSq)
                        {
                            continue;
                        }

                        if (!string.Equals(GetItemKey(pickable), targetItemKey, System.StringComparison.Ordinal))
                        {
                            continue;
                        }

                        if (!pickable.CanBePicked())
                        {
                            continue;
                        }

                        ZNetView? nview = pickable.GetComponent<ZNetView>();
                        if (nview == null || !nview.IsValid())
                        {
                            continue;
                        }

                        results.Add(pickable);
                    }
                }
            }
        }

        public static void ClearAll()
        {
            SpatialGrid.Clear();
            CellByPickable.Clear();
            PickableByNView.Clear();
            _seeded = false;
        }

        [HarmonyPatch(typeof(Pickable), "Awake")]
        internal static class PickableAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Pickable __instance)
            {
                Register(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetView), "OnDestroy")]
        internal static class ZNetViewOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ZNetView __instance)
            {
                if (__instance != null && PickableByNView.TryGetValue(__instance, out Pickable? pickable))
                {
                    PickableByNView.Remove(__instance);
                    Unregister(pickable);
                }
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
