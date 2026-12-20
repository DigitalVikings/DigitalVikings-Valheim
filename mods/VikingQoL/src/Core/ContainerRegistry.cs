using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Core
{
    /// <summary>
    /// Zero-scan spatial 16m cell registry tracking live containers and signs via lifecycle hooks.
    /// Never calls FindObjectsOfType or Physics.OverlapSphere.
    /// </summary>
    public static class ContainerRegistry
    {
        public const string CustomLabelZdoKey = "VikingQoL_Label";
        private const float CellSize = 16f;
        private const float SignAttachRadiusSq = 2.5f * 2.5f;

        private static readonly Dictionary<Vector2Int, List<Container>> SpatialGrid = new Dictionary<Vector2Int, List<Container>>();
        private static readonly List<Container> MovingContainers = new List<Container>();
        private static readonly Dictionary<Container, Vector2Int> CellByContainer = new Dictionary<Container, Vector2Int>();
        private static readonly Dictionary<ZNetView, List<Container>> ContainersByNetView = new Dictionary<ZNetView, List<Container>>();

        private static readonly Dictionary<Vector2Int, List<Sign>> SignSpatialGrid = new Dictionary<Vector2Int, List<Sign>>();
        private static readonly Dictionary<Sign, Vector2Int> CellBySign = new Dictionary<Sign, Vector2Int>();

        private static string _cachedIgnoreRaw = string.Empty;
        private static string[] _cachedIgnoreTags = Array.Empty<string>();

        private static readonly Func<Container, long, bool>? CheckAccessDelegate = CreateCheckAccessDelegate();

        private static Func<Container, long, bool>? CreateCheckAccessDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Container), "CheckAccess", new[] { typeof(long) });
            return method != null
                ? (Func<Container, long, bool>)Delegate.CreateDelegate(typeof(Func<Container, long, bool>), method)
                : null;
        }

        private static Vector2Int WorldToCell(Vector3 pos)
        {
            return new Vector2Int(
                Mathf.FloorToInt(pos.x / CellSize),
                Mathf.FloorToInt(pos.z / CellSize));
        }

        public static bool IsVehicleContainer(Container container)
        {
            return container.m_wagon != null
                || container.GetComponentInParent<Vagon>() != null
                || container.GetComponentInParent<Ship>() != null;
        }

        public static string GetChestCustomLabel(Container? container)
        {
            if (container == null || !container)
            {
                return string.Empty;
            }

            ZDO? zdo = ContainerLoadGuard.GetNetView(container)?.GetZDO();
            return zdo != null ? zdo.GetString(CustomLabelZdoKey, string.Empty) : string.Empty;
        }

        private static string[] GetIgnoreTags()
        {
            string raw = ModConfig.ChestIgnoreTags != null ? ModConfig.ChestIgnoreTags.Value : string.Empty;
            if (string.Equals(raw, _cachedIgnoreRaw, StringComparison.Ordinal))
            {
                return _cachedIgnoreTags;
            }

            _cachedIgnoreRaw = raw ?? string.Empty;
            if (string.IsNullOrWhiteSpace(_cachedIgnoreRaw))
            {
                _cachedIgnoreTags = Array.Empty<string>();
                return _cachedIgnoreTags;
            }

            string[] parts = _cachedIgnoreRaw.Split(',');
            var valid = new List<string>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    valid.Add(trimmed);
                }
            }

            _cachedIgnoreTags = valid.ToArray();
            return _cachedIgnoreTags;
        }

        private static bool ContainsAnyTag(string? text, string[] tags)
        {
            if (string.IsNullOrEmpty(text) || tags.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < tags.Length; i++)
            {
                if (text!.IndexOf(tags[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsContainerIgnored(Container? container)
        {
            if (container == null || !container)
            {
                return false;
            }

            string[] tags = GetIgnoreTags();
            if (tags.Length == 0)
            {
                return false;
            }

            string label = GetChestCustomLabel(container);
            if (ContainsAnyTag(label, tags))
            {
                return true;
            }

            if (SignSpatialGrid.Count == 0)
            {
                return false;
            }

            Vector3 pos = container.transform.position;
            int minX = Mathf.FloorToInt((pos.x - 2.5f) / CellSize);
            int maxX = Mathf.FloorToInt((pos.x + 2.5f) / CellSize);
            int minZ = Mathf.FloorToInt((pos.z - 2.5f) / CellSize);
            int maxZ = Mathf.FloorToInt((pos.z + 2.5f) / CellSize);

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                    if (!SignSpatialGrid.TryGetValue(cell, out List<Sign>? bucket))
                    {
                        continue;
                    }

                    for (int i = bucket.Count - 1; i >= 0; i--)
                    {
                        Sign sign = bucket[i];
                        if (sign == null || !sign)
                        {
                            bucket.RemoveAt(i);
                            if (!object.ReferenceEquals(sign, null))
                            {
                                CellBySign.Remove(sign);
                            }
                            continue;
                        }

                        if ((sign.transform.position - pos).sqrMagnitude <= SignAttachRadiusSq)
                        {
                            string signText = sign.GetText();
                            if (ContainsAnyTag(signText, tags))
                            {
                                return true;
                            }
                        }
                    }
                }
            }

            return false;
        }

        public static void RegisterSign(Sign? sign)
        {
            if (sign == null || !sign || CellBySign.ContainsKey(sign))
            {
                return;
            }

            Vector2Int cell = WorldToCell(sign.transform.position);
            if (!SignSpatialGrid.TryGetValue(cell, out List<Sign>? bucket))
            {
                bucket = new List<Sign>(2);
                SignSpatialGrid[cell] = bucket;
            }

            bucket.Add(sign);
            CellBySign[sign] = cell;
        }

        public static void UnregisterSign(Sign? sign)
        {
            if (sign == null)
            {
                return;
            }

            if (CellBySign.TryGetValue(sign, out Vector2Int cell))
            {
                CellBySign.Remove(sign);
                if (SignSpatialGrid.TryGetValue(cell, out List<Sign>? bucket))
                {
                    bucket.Remove(sign);
                    if (bucket.Count == 0)
                    {
                        SignSpatialGrid.Remove(cell);
                    }
                }
            }
        }

        public static bool IsValidStorageContainer(Container? container, bool allowVehicles)
        {
            if (container == null || !container)
            {
                return false;
            }

            if (container.GetInventory() == null)
            {
                return false;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            if (nview == null || !nview.IsValid() || nview.GetZDO() == null)
            {
                return false;
            }

            string typeName = container.GetType().Name;
            if (typeName == "DrawerContainer")
            {
                return false;
            }

            if (typeName == "AB_BackpackProxy"
                || container.name.IndexOf("AB_BackpackProxy", StringComparison.OrdinalIgnoreCase) >= 0
                || container.GetComponent("AB_BackpackProxy") != null)
            {
                return false;
            }

            if (container.GetComponentInParent<Character>() != null)
            {
                return false;
            }

            if (container.GetComponentInParent<Incinerator>() != null)
            {
                return false;
            }

            if (container.GetComponentInParent<TombStone>() != null)
            {
                return false;
            }

            if (IsVehicleContainer(container))
            {
                return allowVehicles;
            }

            Piece? piece = container.GetComponent<Piece>() ?? container.GetComponentInParent<Piece>();
            return piece != null && piece.IsPlacedByPlayer();
        }

        public static bool CheckContainerAccess(Container container, long playerId)
        {
            if (CheckAccessDelegate != null)
            {
                return CheckAccessDelegate(container, playerId);
            }

            return container.m_privacy == Container.PrivacySetting.Public;
        }

        public static bool IsInUseByOtherPlayer(Container? container)
        {
            if (container == null || !container || !container.IsInUse())
            {
                return false;
            }

            Container? localOpen = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            return localOpen == null || localOpen != container;
        }

        public static void Register(Container? container)
        {
            if (container == null || !container)
            {
                return;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            if (nview == null || nview.GetZDO() == null)
            {
                return;
            }

            if (!ContainersByNetView.TryGetValue(nview, out List<Container>? viewList))
            {
                viewList = new List<Container>(1);
                ContainersByNetView[nview] = viewList;
            }

            if (!viewList.Contains(container))
            {
                viewList.Add(container);
            }

            if (IsVehicleContainer(container))
            {
                if (!MovingContainers.Contains(container))
                {
                    MovingContainers.Add(container);
                }
                return;
            }

            if (CellByContainer.ContainsKey(container))
            {
                return;
            }

            Vector2Int cell = WorldToCell(container.transform.position);
            if (!SpatialGrid.TryGetValue(cell, out List<Container>? bucket))
            {
                bucket = new List<Container>(4);
                SpatialGrid[cell] = bucket;
            }

            bucket.Add(container);
            CellByContainer[container] = cell;
        }

        public static void Unregister(Container? container)
        {
            if (container == null)
            {
                return;
            }

            MovingContainers.Remove(container);

            if (CellByContainer.TryGetValue(container, out Vector2Int cell))
            {
                CellByContainer.Remove(container);
                if (SpatialGrid.TryGetValue(cell, out List<Container>? bucket))
                {
                    bucket.Remove(container);
                    if (bucket.Count == 0)
                    {
                        SpatialGrid.Remove(cell);
                    }
                }
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            if (nview != null && ContainersByNetView.TryGetValue(nview, out List<Container>? viewList))
            {
                viewList.Remove(container);
                if (viewList.Count == 0)
                {
                    ContainersByNetView.Remove(nview);
                }
            }
        }

        public static Container? FindMatchingContainer(ZNetView rootView, Vector3 localPos)
        {
            if (rootView == null || !rootView)
            {
                return null;
            }

            if (ContainersByNetView.TryGetValue(rootView, out List<Container>? registered))
            {
                Container? best = null;
                float bestDistSq = float.MaxValue;

                for (int i = registered.Count - 1; i >= 0; i--)
                {
                    Container c = registered[i];
                    if (c == null || !c)
                    {
                        registered.RemoveAt(i);
                        continue;
                    }

                    if (registered.Count == 1)
                    {
                        return c;
                    }

                    Vector3 candidateLocal = rootView.transform.InverseTransformPoint(c.transform.position);
                    float dSq = (candidateLocal - localPos).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = c;
                    }
                }

                if (best != null && bestDistSq <= 0.25f)
                {
                    return best;
                }
            }

            Container[] children = rootView.GetComponentsInChildren<Container>(true);
            if (children.Length == 0)
            {
                return null;
            }

            if (children.Length == 1)
            {
                return children[0];
            }

            Container? fallbackBest = null;
            float fallbackDistSq = float.MaxValue;
            foreach (Container c in children)
            {
                Vector3 candidateLocal = rootView.transform.InverseTransformPoint(c.transform.position);
                float dSq = (candidateLocal - localPos).sqrMagnitude;
                if (dSq < fallbackDistSq)
                {
                    fallbackDistSq = dSq;
                    fallbackBest = c;
                }
            }

            return fallbackBest;
        }

        public static void QueryAccessibleContainers(
            Player player,
            Vector3 origin,
            float range,
            bool allowVehicles,
            List<Container> results)
        {
            QueryAccessibleContainers(player, origin, range, allowVehicles, results, respectIgnoreTags: true);
        }

        public static void QueryAccessibleContainers(
            Player player,
            Vector3 origin,
            float range,
            bool allowVehicles,
            List<Container> results,
            bool respectIgnoreTags)
        {
            results.Clear();
            if (player == null || !player || range <= 0f)
            {
                return;
            }

            float rangeSq = range * range;
            long playerId = player.GetPlayerID();
            bool hasLocalPlayer = Player.m_localPlayer != null;

            int minX = Mathf.FloorToInt((origin.x - range) / CellSize);
            int maxX = Mathf.FloorToInt((origin.x + range) / CellSize);
            int minZ = Mathf.FloorToInt((origin.z - range) / CellSize);
            int maxZ = Mathf.FloorToInt((origin.z + range) / CellSize);

            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector2Int cell = new Vector2Int(x, z);
                    if (!SpatialGrid.TryGetValue(cell, out List<Container>? bucket))
                    {
                        continue;
                    }

                    for (int i = bucket.Count - 1; i >= 0; i--)
                    {
                        Container container = bucket[i];
                        if (container == null || !container)
                        {
                            bucket.RemoveAt(i);
                            if (!object.ReferenceEquals(container, null))
                            {
                                CellByContainer.Remove(container);
                            }
                            continue;
                        }

                        TryCollectContainer(container, player, playerId, origin, rangeSq, allowVehicles, hasLocalPlayer, respectIgnoreTags, results);
                    }
                }
            }

            if (allowVehicles)
            {
                for (int i = MovingContainers.Count - 1; i >= 0; i--)
                {
                    Container container = MovingContainers[i];
                    if (container == null || !container)
                    {
                        MovingContainers.RemoveAt(i);
                        continue;
                    }

                    TryCollectContainer(container, player, playerId, origin, rangeSq, allowVehicles, hasLocalPlayer, respectIgnoreTags, results);
                }
            }

            if (results.Count > 1)
            {
                results.Sort((a, b) =>
                {
                    float da = (a.transform.position - origin).sqrMagnitude;
                    float db = (b.transform.position - origin).sqrMagnitude;
                    return da.CompareTo(db);
                });
            }
        }

        private static void TryCollectContainer(
            Container container,
            Player player,
            long playerId,
            Vector3 origin,
            float rangeSq,
            bool allowVehicles,
            bool hasLocalPlayer,
            bool respectIgnoreTags,
            List<Container> results)
        {
            Vector3 pos = container.transform.position;
            if ((pos - origin).sqrMagnitude > rangeSq)
            {
                return;
            }

            if (!IsValidStorageContainer(container, allowVehicles))
            {
                return;
            }

            if (!CheckContainerAccess(container, playerId))
            {
                return;
            }

            if (hasLocalPlayer && !PrivateArea.CheckAccess(pos, 0f, false, true))
            {
                return;
            }

            if (respectIgnoreTags && IsContainerIgnored(container))
            {
                return;
            }

            if (!FeatureGate.EvaluateAccessFilters(player, container, origin))
            {
                return;
            }

            results.Add(container);
        }

        public static void ClearAll()
        {
            SpatialGrid.Clear();
            MovingContainers.Clear();
            CellByContainer.Clear();
            ContainersByNetView.Clear();
            SignSpatialGrid.Clear();
            CellBySign.Clear();
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        internal static class ContainerAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Container __instance)
            {
                Register(__instance);
            }
        }

        [HarmonyPatch(typeof(Container), "OnDestroyed")]
        internal static class ContainerOnDestroyedPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Container __instance)
            {
                Unregister(__instance);
            }
        }

        [HarmonyPatch(typeof(Sign), "Awake")]
        internal static class SignAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Sign __instance)
            {
                RegisterSign(__instance);
            }
        }

        [HarmonyPatch(typeof(WearNTear), "OnDestroy")]
        internal static class WearNTearOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(WearNTear __instance)
            {
                Container[] containers = __instance.GetComponentsInChildren<Container>(true);
                for (int i = 0; i < containers.Length; i++)
                {
                    Unregister(containers[i]);
                }

                Sign[] signs = __instance.GetComponentsInChildren<Sign>(true);
                for (int i = 0; i < signs.Length; i++)
                {
                    UnregisterSign(signs[i]);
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
                ContainerTransactionService.ClearPendingState();
                VikingQoL.Features.ChestVisibilityModule.ClearAllHighlights();
            }
        }
    }
}
