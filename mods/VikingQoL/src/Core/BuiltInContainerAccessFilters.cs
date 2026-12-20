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
    /// Built-in zero-hard-dependency <see cref="IContainerAccessFilter"/> guards protecting
    /// VikingHusbandry feeding troughs and ward/sanctuary-protected containers.
    /// </summary>
    public static class BuiltInContainerAccessFilters
    {
        public const string FeedingTroughFilterId = "com.digitalvikings.vikingqol.feeding_trough";
        public const string WardProtectionFilterId = "com.digitalvikings.vikingqol.ward_protection";

        public const string FeedingTroughZdoKey = "VH_IsTrough";
        public const string WardGodZdoKey = "VL_Ward_God";

        private static readonly int FeedingTroughZdoHash = FeedingTroughZdoKey.GetStableHashCode();
        private static readonly int WardGodZdoHash = WardGodZdoKey.GetStableHashCode();

        private static readonly AccessTools.FieldRef<List<PrivateArea>>? AllPrivateAreasRef = CreateAllPrivateAreasRef();
        private static readonly AccessTools.FieldRef<PrivateArea, Piece>? PrivateAreaPieceRef = CreatePrivateAreaPieceRef();
        private static readonly AccessTools.FieldRef<PrivateArea, ZNetView>? PrivateAreaNetViewRef = CreatePrivateAreaNetViewRef();
        private static readonly Func<PrivateArea, bool>? PrivateAreaIsEnabled = CreatePrivateAreaIsEnabled();
        private static readonly Func<PrivateArea, Vector3, float, bool>? PrivateAreaIsInside = CreatePrivateAreaIsInside();
        private static readonly Func<PrivateArea, long, bool>? PrivateAreaIsPermitted = CreatePrivateAreaIsPermitted();

        private static readonly IContainerAccessFilter TroughFilter = new FeedingTroughAccessFilter();
        private static readonly IContainerAccessFilter WardFilter = new WardProtectionAccessFilter();

        private static AccessTools.FieldRef<List<PrivateArea>>? CreateAllPrivateAreasRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(PrivateArea), "m_allAreas");
            return f != null ? AccessTools.StaticFieldRefAccess<List<PrivateArea>>(f) : null;
        }

        private static AccessTools.FieldRef<PrivateArea, Piece>? CreatePrivateAreaPieceRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(PrivateArea), "m_piece");
            return f != null ? AccessTools.FieldRefAccess<PrivateArea, Piece>("m_piece") : null;
        }

        private static AccessTools.FieldRef<PrivateArea, ZNetView>? CreatePrivateAreaNetViewRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(PrivateArea), "m_nview");
            return f != null ? AccessTools.FieldRefAccess<PrivateArea, ZNetView>("m_nview") : null;
        }

        private static Func<PrivateArea, bool>? CreatePrivateAreaIsEnabled()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsEnabled");
            return m != null ? (Func<PrivateArea, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, bool>), m) : null;
        }

        private static Func<PrivateArea, Vector3, float, bool>? CreatePrivateAreaIsInside()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsInside", new[] { typeof(Vector3), typeof(float) });
            return m != null ? (Func<PrivateArea, Vector3, float, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, Vector3, float, bool>), m) : null;
        }

        private static Func<PrivateArea, long, bool>? CreatePrivateAreaIsPermitted()
        {
            MethodInfo? m = AccessTools.Method(typeof(PrivateArea), "IsPermitted", new[] { typeof(long) });
            return m != null ? (Func<PrivateArea, long, bool>)Delegate.CreateDelegate(typeof(Func<PrivateArea, long, bool>), m) : null;
        }

        public static void RegisterAll()
        {
            FeatureGate.RegisterAccessFilter(FeedingTroughFilterId, TroughFilter);
            FeatureGate.RegisterAccessFilter(WardProtectionFilterId, WardFilter);
        }

        public static bool IsFeedingTrough(Container? container)
        {
            if (container == null || !container)
            {
                return false;
            }

            ZNetView? nview = ContainerLoadGuard.GetNetView(container);
            ZDO? zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            return zdo != null && zdo.GetInt(FeedingTroughZdoHash, 0) == 1;
        }

        public static bool HasWardAccess(Player? player, Container? container)
        {
            if (player == null || !player || container == null || !container)
            {
                return false;
            }

            Vector3 pos = container.transform.position;

            // Invoke native PrivateArea.CheckAccess for the local player so vanilla ward checks
            // and Harmony postfixes (such as VikingWards' Odin Sanctuary protection) are respected.
            if (player == Player.m_localPlayer && !PrivateArea.CheckAccess(pos, 0f, false, true))
            {
                return false;
            }

            return CheckWardAccessForPlayer(pos, player.GetPlayerID());
        }

        private static bool CheckWardAccessForPlayer(Vector3 pos, long playerId)
        {
            if (AllPrivateAreasRef == null || PrivateAreaIsEnabled == null || PrivateAreaIsPermitted == null)
            {
                return true;
            }

            List<PrivateArea>? areas = AllPrivateAreasRef();
            if (areas == null || areas.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < areas.Count; i++)
            {
                PrivateArea area = areas[i];
                if (area == null || !area || !PrivateAreaIsEnabled(area))
                {
                    continue;
                }

                bool isInside = PrivateAreaIsInside != null && PrivateAreaIsInside(area, pos, 0f);
                if (!isInside)
                {
                    // Also check effective marker/sanctuary radius for consecrated VikingWards wards (e.g. Odin Sanctuary).
                    float effectiveRadius = area.m_radius;
                    if (area.m_areaMarker != null && area.m_areaMarker.m_radius > effectiveRadius)
                    {
                        effectiveRadius = area.m_areaMarker.m_radius;
                    }

                    if (effectiveRadius > 0f && Utils.DistanceXZ(area.transform.position, pos) <= effectiveRadius)
                    {
                        isInside = true;
                    }
                    else if (IsOdinSanctuaryWard(area) && effectiveRadius > 0f && Vector3.Distance(area.transform.position, pos) <= effectiveRadius)
                    {
                        isInside = true;
                    }
                }

                if (!isInside)
                {
                    continue;
                }

                Piece? piece = PrivateAreaPieceRef != null ? PrivateAreaPieceRef(area) : null;
                bool isCreator = piece != null && piece.GetCreator() == playerId;
                if (!isCreator && !PrivateAreaIsPermitted(area, playerId))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsOdinSanctuaryWard(PrivateArea area)
        {
            ZNetView? nview = PrivateAreaNetViewRef != null ? PrivateAreaNetViewRef(area) : null;
            ZDO? zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
            if (zdo == null)
            {
                return false;
            }

            string deity = zdo.GetString(WardGodZdoHash, string.Empty);
            return string.Equals(deity, "Odin", StringComparison.OrdinalIgnoreCase);
        }

        private sealed class FeedingTroughAccessFilter : IContainerAccessFilter
        {
            public bool CanAccess(Player player, Container container, Vector3 origin)
            {
                if (ModConfig.ExcludeFeedingTroughs != null && !ModConfig.ExcludeFeedingTroughs.Value)
                {
                    return true;
                }

                return !IsFeedingTrough(container);
            }
        }

        private sealed class WardProtectionAccessFilter : IContainerAccessFilter
        {
            public bool CanAccess(Player player, Container container, Vector3 origin)
            {
                return HasWardAccess(player, container);
            }
        }
    }
}
