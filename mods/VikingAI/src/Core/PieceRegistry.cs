using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace VikingAI.Core
{
    /// <summary>
    /// Tracks active interactive pieces and world affordances via Awake/OnDestroy registration hooks
    /// and fallback synchronization with Valheim's static Piece.s_allPieces registry.
    /// Strictly adheres to the Per-Frame Allocation &amp; Scene Search Invariant (zero FindObjectsOfType calls).
    /// </summary>
    [HarmonyPatch]
    public static class PieceRegistry
    {
        private static readonly HashSet<Door> _doors = new HashSet<Door>();
        private static readonly HashSet<WearNTear> _wearNTears = new HashSet<WearNTear>();
        private static readonly HashSet<Smelter> _smelters = new HashSet<Smelter>();
        private static readonly HashSet<Container> _containers = new HashSet<Container>();
        private static readonly HashSet<Fireplace> _fireplaces = new HashSet<Fireplace>();
        private static readonly HashSet<Plant> _plants = new HashSet<Plant>();
        private static readonly HashSet<Pickable> _pickables = new HashSet<Pickable>();
        private static readonly HashSet<Bed> _beds = new HashSet<Bed>();
        private static readonly HashSet<Chair> _chairs = new HashSet<Chair>();

        private static readonly AccessTools.FieldRef<List<Piece>>? _allPieces =
            AccessTools.Field(typeof(Piece), "s_allPieces") != null
                ? AccessTools.StaticFieldRefAccess<List<Piece>>(AccessTools.Field(typeof(Piece), "s_allPieces"))
                : null;

        public static IReadOnlyCollection<Door> Doors => _doors;
        public static IReadOnlyCollection<WearNTear> WearNTears => _wearNTears;
        public static IReadOnlyCollection<Smelter> Smelters => _smelters;
        public static IReadOnlyCollection<Plant> Plants => _plants;
        public static IReadOnlyCollection<Pickable> Pickables => _pickables;
        public static IReadOnlyCollection<Container> Containers
        {
            get
            {
                _containers.RemoveWhere(x => x == null);
                if (_containers.Count == 0) EnsurePiecesRegistered();
                return _containers;
            }
        }
        public static IReadOnlyCollection<Fireplace> Fireplaces
        {
            get
            {
                _fireplaces.RemoveWhere(x => x == null);
                if (_fireplaces.Count == 0) EnsurePiecesRegistered();
                return _fireplaces;
            }
        }
        public static IReadOnlyCollection<Bed> Beds
        {
            get
            {
                _beds.RemoveWhere(x => x == null);
                if (_beds.Count == 0) EnsurePiecesRegistered();
                return _beds;
            }
        }
        public static IReadOnlyCollection<Chair> Chairs
        {
            get
            {
                _chairs.RemoveWhere(x => x == null);
                if (_chairs.Count == 0) EnsurePiecesRegistered();
                return _chairs;
            }
        }

        public static void QueryDoorsInRadius(Vector3 center, float radius, List<Door> results)
        {
            QuerySetInRadius(_doors, center, radius, results);
        }

        public static void QueryWearNTearInRadius(Vector3 center, float radius, List<WearNTear> results)
        {
            QuerySetInRadius(_wearNTears, center, radius, results);
        }

        public static void QueryFireplacesInRadius(Vector3 center, float radius, List<Fireplace> results)
        {
            QuerySetInRadius(_fireplaces, center, radius, results);
        }

        public static void QueryContainersInRadius(Vector3 center, float radius, List<Container> results)
        {
            QuerySetInRadius(_containers, center, radius, results);
        }

        public static void QuerySmeltersInRadius(Vector3 center, float radius, List<Smelter> results)
        {
            QuerySetInRadius(_smelters, center, radius, results);
        }

        public static void QueryBedsInRadius(Vector3 center, float radius, List<Bed> results)
        {
            QuerySetInRadius(_beds, center, radius, results);
        }

        public static void QueryChairsInRadius(Vector3 center, float radius, List<Chair> results)
        {
            QuerySetInRadius(_chairs, center, radius, results);
        }

        public static void QueryPlantsInRadius(Vector3 center, float radius, List<Plant> results)
        {
            QuerySetInRadius(_plants, center, radius, results);
        }

        public static void QueryPickablesInRadius(Vector3 center, float radius, List<Pickable> results)
        {
            QuerySetInRadius(_pickables, center, radius, results);
        }

        public static void QuerySetInRadius<T>(HashSet<T> set, Vector3 center, float radius, List<T> results) where T : Component
        {
            float rSq = radius * radius;
            bool hasNulls = false;

            foreach (T item in set)
            {
                if (item == null)
                {
                    hasNulls = true;
                    continue;
                }

                if ((item.transform.position - center).sqrMagnitude <= rSq)
                {
                    results.Add(item);
                }
            }

            if (hasNulls)
            {
                set.RemoveWhere(x => x == null);
            }
        }

        private static int _ghostLayer = -1;
        private static bool IsGhost(GameObject go)
        {
            if (_ghostLayer < 0) _ghostLayer = LayerMask.NameToLayer("ghost");
            return go.layer == _ghostLayer;
        }

        public static void EnsurePiecesRegistered()
        {
            if (_allPieces == null) return;
            List<Piece> all = _allPieces();
            if (all == null) return;

            for (int i = 0; i < all.Count; i++)
            {
                Piece p = all[i];
                if (p != null && !IsGhost(p.gameObject))
                {
                    RegisterPieceComponents(p);
                }
            }
        }

        private static void RegisterPieceComponents(Piece piece)
        {
            if (piece == null || IsGhost(piece.gameObject)) return;
            GameObject go = piece.gameObject;

            if (go.TryGetComponent<Door>(out var door)) _doors.Add(door);
            if (go.TryGetComponent<WearNTear>(out var wnt)) _wearNTears.Add(wnt);
            if (go.TryGetComponent<Smelter>(out var smelter)) _smelters.Add(smelter);
            if (go.TryGetComponent<Container>(out var container)) _containers.Add(container);
            if (go.TryGetComponent<Fireplace>(out var fireplace)) _fireplaces.Add(fireplace);
            if (go.TryGetComponent<Plant>(out var plant)) _plants.Add(plant);
            if (go.TryGetComponent<Bed>(out var bed)) _beds.Add(bed);

            Chair chair = go.GetComponentInChildren<Chair>();
            if (chair != null) _chairs.Add(chair);
        }

        private static void UnregisterPieceComponents(Piece piece)
        {
            if (piece == null) return;
            GameObject go = piece.gameObject;

            if (go.TryGetComponent<Door>(out var door)) _doors.Remove(door);
            if (go.TryGetComponent<WearNTear>(out var wnt)) _wearNTears.Remove(wnt);
            if (go.TryGetComponent<Smelter>(out var smelter)) _smelters.Remove(smelter);
            if (go.TryGetComponent<Container>(out var container)) _containers.Remove(container);
            if (go.TryGetComponent<Fireplace>(out var fireplace)) _fireplaces.Remove(fireplace);
            if (go.TryGetComponent<Plant>(out var plant)) _plants.Remove(plant);
            if (go.TryGetComponent<Bed>(out var bed)) _beds.Remove(bed);

            Chair chair = go.GetComponentInChildren<Chair>();
            if (chair != null) _chairs.Remove(chair);
        }

        private static readonly AccessTools.FieldRef<Door, ZNetView> _doorNView =
            AccessTools.FieldRefAccess<Door, ZNetView>("m_nview");
        private static readonly AccessTools.FieldRef<Pickable, ZNetView> _pickableNView =
            AccessTools.FieldRefAccess<Pickable, ZNetView>("m_nview");

        [HarmonyPatch(typeof(Piece), "Awake")]
        [HarmonyPostfix]
        private static void Piece_Awake_Postfix(Piece __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            RegisterPieceComponents(__instance);
        }

        [HarmonyPatch(typeof(Piece), nameof(Piece.OnPlaced))]
        [HarmonyPostfix]
        private static void Piece_OnPlaced_Postfix(Piece __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            RegisterPieceComponents(__instance);
        }

        [HarmonyPatch(typeof(Piece), "OnDestroy")]
        [HarmonyPostfix]
        private static void Piece_OnDestroy_Postfix(Piece __instance)
        {
            UnregisterPieceComponents(__instance);
        }

        [HarmonyPatch(typeof(Bed), "Awake")]
        [HarmonyPostfix]
        private static void Bed_Awake_Postfix(Bed __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            _beds.Add(__instance);
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        [HarmonyPostfix]
        private static void Container_Awake_Postfix(Container __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            if (__instance.GetComponentInParent<Piece>() == null ||
                __instance.GetComponentInParent<Character>() != null ||
                __instance.GetComponent<Incinerator>() != null)
            {
                return;
            }
            _containers.Add(__instance);
        }

        [HarmonyPatch(typeof(Fireplace), "Awake")]
        [HarmonyPostfix]
        private static void Fireplace_Awake_Postfix(Fireplace __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            _fireplaces.Add(__instance);
        }

        [HarmonyPatch(typeof(Door), "Awake")]
        [HarmonyPostfix]
        private static void Door_Awake_Postfix(Door __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            _doors.Add(__instance);
        }

        [HarmonyPatch(typeof(Pickable), "Awake")]
        [HarmonyPostfix]
        private static void Pickable_Awake_Postfix(Pickable __instance)
        {
            if (__instance == null || IsGhost(__instance.gameObject)) return;
            _pickables.Add(__instance);
        }
    }
}
