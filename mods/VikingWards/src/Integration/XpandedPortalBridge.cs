using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingWards.Configuration;
using VikingWards.Conduits;

namespace VikingWards.Integration
{
    /// <summary>
    /// Zero-hard-dependency reflection bridge to XpandedPortal.Energy.EnergyManager
    /// with zero-scan lifecycle tracking for TeleportWorld instances.
    /// </summary>
    public static class XpandedPortalBridge
    {
        private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? ZNetInstancesRef =
            CreateZNetInstancesRef();

        private static readonly HashSet<TeleportWorld> TrackedPortals = new HashSet<TeleportWorld>();
        private static readonly Dictionary<ZNetView, TeleportWorld> PortalByNView = new Dictionary<ZNetView, TeleportWorld>();

        private static bool _seeded;
        private static FieldInfo? _modifierField;
        private static Func<TeleportWorld, float, float>? _ourModifier;

        private static AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? CreateZNetInstancesRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(ZNetScene), "m_instances");
            return f != null ? AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances") : null;
        }

        public static void Initialize()
        {
            EnsureSeeded();

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (!string.Equals(asm.GetName().Name, "XpandedPortal", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Type? mgrType = asm.GetType("XpandedPortal.Energy.EnergyManager", throwOnError: false);
                _modifierField = mgrType?.GetField("ExternalRechargeRateModifier", BindingFlags.Public | BindingFlags.Static);
                if (_modifierField != null)
                {
                    _ourModifier = ModifyRechargeRate;
                    _modifierField.SetValue(null, _ourModifier);
                }
                break;
            }
        }

        public static void Shutdown()
        {
            if (_modifierField != null && _ourModifier != null)
            {
                try
                {
                    if (ReferenceEquals(_modifierField.GetValue(null), _ourModifier))
                    {
                        _modifierField.SetValue(null, null);
                    }
                }
                catch
                {
                    // Ignore shutdown errors.
                }
            }

            ClearAll();
        }

        public static void ClearAll()
        {
            TrackedPortals.Clear();
            PortalByNView.Clear();
            _seeded = false;
        }

        private static void EnsureSeeded()
        {
            if (_seeded) return;
            _seeded = true;

            if (ZNetScene.instance == null || ZNetInstancesRef == null) return;
            Dictionary<ZDO, ZNetView> instances = ZNetInstancesRef(ZNetScene.instance);
            if (instances == null) return;

            foreach (ZNetView nview in instances.Values)
            {
                if (nview == null || !nview) continue;
                TeleportWorld? portal = nview.GetComponent<TeleportWorld>();
                if (portal != null)
                {
                    RegisterPortal(portal);
                }
            }
        }

        private static void RegisterPortal(TeleportWorld? portal)
        {
            if (portal == null || !portal || Player.IsPlacementGhost(portal.gameObject)) return;
            ZNetView? nview = portal.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid()) return;
            TrackedPortals.Add(portal);
            PortalByNView[nview] = portal;
        }

        private static void UnregisterPortal(TeleportWorld? portal)
        {
            if (portal == null) return;
            TrackedPortals.Remove(portal);
        }

        private static float ModifyRechargeRate(TeleportWorld portal, float baseRate)
        {
            if (portal == null || !portal || baseRate <= 0f) return baseRate;
            if (!(ModConfig.HeimdallRequireWardForPortalRecharge?.Value ?? true)) return baseRate;

            EnsureSeeded();
            Vector3 portalPos = portal.transform.position;
            int bestPortalCount = int.MaxValue;

            foreach (var area in WardConduitManager.GetAllAreas())
            {
                if (area == null || !WardConduitManager.IsAreaEnabled(area)) continue;
                if (WardConduitManager.GetActiveGod(area) != DeityType.Heimdall) continue;
                if (WardConduitManager.GetUnlockedCountForDeity(area, DeityType.Heimdall) < 2) continue;

                float radius = WardConduitManager.CalculateRadius(area);
                Vector3 wardPos = area.transform.position;
                if (Vector3.Distance(portalPos, wardPos) > radius) continue;

                int portalsInWard = 0;
                foreach (var tracked in TrackedPortals)
                {
                    if (tracked == null || !tracked) continue;
                    if (Vector3.Distance(tracked.transform.position, wardPos) <= radius)
                    {
                        portalsInWard++;
                    }
                }

                portalsInWard = Math.Max(1, portalsInWard);
                if (portalsInWard < bestPortalCount)
                {
                    bestPortalCount = portalsInWard;
                }
            }

            if (bestPortalCount == int.MaxValue)
            {
                return 0f;
            }

            return baseRate / bestPortalCount;
        }

        [HarmonyPatch(typeof(TeleportWorld), "Awake")]
        internal static class TeleportWorldAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(TeleportWorld __instance)
            {
                RegisterPortal(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetView), "OnDestroy")]
        internal static class ZNetViewOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ZNetView __instance)
            {
                if (__instance != null && PortalByNView.TryGetValue(__instance, out TeleportWorld? portal))
                {
                    PortalByNView.Remove(__instance);
                    UnregisterPortal(portal);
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
