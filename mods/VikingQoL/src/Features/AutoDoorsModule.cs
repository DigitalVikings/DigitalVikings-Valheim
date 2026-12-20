using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class AutoDoorsModule
    {
        private struct PendingDoor
        {
            public Door Door;
            public float CloseAt;
        }

        private const float PlayerClearanceRadius = 1.2f;
        private const float AutoOpenCheckInterval = 0.15f;
        private const float ManualCloseCooldownSeconds = 3.0f;

        private static readonly AccessTools.FieldRef<Door, ZNetView?>? DoorNViewRef =
            CreateDoorNViewRef();

        private static readonly AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? ZNetInstancesRef =
            CreateZNetInstancesRef();

        private static readonly Func<Door, bool>? DoorCanInteractDelegate =
            CreateDoorCanInteractDelegate();

        private static readonly List<PendingDoor> PendingDoors = new List<PendingDoor>(16);
        private static readonly HashSet<Door> TrackedDoors = new HashSet<Door>();
        private static readonly Dictionary<ZNetView, Door> DoorByNView = new Dictionary<ZNetView, Door>();
        private static readonly Dictionary<Door, float> ManualCloseCooldowns = new Dictionary<Door, float>();
        private static readonly List<Door> DoorIterationBuffer = new List<Door>(32);

        private static bool _seeded;
        private static float _nextAutoOpenCheckTime;

        private static AccessTools.FieldRef<Door, ZNetView?>? CreateDoorNViewRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Door), "m_nview");
            return f != null ? AccessTools.FieldRefAccess<Door, ZNetView?>("m_nview") : null;
        }

        private static AccessTools.FieldRef<ZNetScene, Dictionary<ZDO, ZNetView>>? CreateZNetInstancesRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(ZNetScene), "m_instances");
            return f != null ? AccessTools.FieldRefAccess<ZNetScene, Dictionary<ZDO, ZNetView>>("m_instances") : null;
        }

        private static Func<Door, bool>? CreateDoorCanInteractDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Door), "CanInteract");
            return m != null ? (Func<Door, bool>)Delegate.CreateDelegate(typeof(Func<Door, bool>), m) : null;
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

                Door? door = nview.GetComponent<Door>();
                if (door != null)
                {
                    RegisterDoor(door);
                }
            }
        }

        public static void ClearAll()
        {
            PendingDoors.Clear();
            TrackedDoors.Clear();
            DoorByNView.Clear();
            ManualCloseCooldowns.Clear();
            DoorIterationBuffer.Clear();
            _seeded = false;
            _nextAutoOpenCheckTime = 0f;
        }

        private static void RegisterDoor(Door? door)
        {
            if (door == null || !door || Player.IsPlacementGhost(door.gameObject))
            {
                return;
            }

            ZNetView? nview = GetDoorNView(door);
            if (nview == null || !nview.IsValid())
            {
                return;
            }

            TrackedDoors.Add(door);
            DoorByNView[nview] = door;
        }

        private static void UnregisterDoor(Door? door)
        {
            if (door == null)
            {
                return;
            }

            TrackedDoors.Remove(door);
            ManualCloseCooldowns.Remove(door);
            RemoveDoor(door);
        }

        private static ZNetView? GetDoorNView(Door door)
        {
            return DoorNViewRef != null ? DoorNViewRef(door) : door.GetComponent<ZNetView>();
        }

        private static void ScheduleDoor(Door door, float closeAt)
        {
            for (int i = 0; i < PendingDoors.Count; i++)
            {
                if (PendingDoors[i].Door == door)
                {
                    PendingDoor updated = PendingDoors[i];
                    updated.CloseAt = closeAt;
                    PendingDoors[i] = updated;
                    return;
                }
            }

            PendingDoors.Add(new PendingDoor
            {
                Door = door,
                CloseAt = closeAt
            });
        }

        private static void RemoveDoor(Door door)
        {
            for (int i = PendingDoors.Count - 1; i >= 0; i--)
            {
                if (PendingDoors[i].Door == door)
                {
                    PendingDoors.RemoveAt(i);
                }
            }
        }

        private static bool IsAnyPlayerNear(Vector3 doorPos, float radius)
        {
            float radiusSq = radius * radius;
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p == null || !p || p.IsDead())
                {
                    continue;
                }

                if ((p.transform.position - doorPos).sqrMagnitude <= radiusSq)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ProcessAutoOpen(Player player, float now)
        {
            if (!ModConfig.AutoDoorOpenEnabled.Value || now < _nextAutoOpenCheckTime)
            {
                return;
            }

            _nextAutoOpenCheckTime = now + AutoOpenCheckInterval;

            if (player.IsDead() || player.IsAttached() || player.IsTeleporting() || player.IsSitting())
            {
                return;
            }

            EnsureSeeded();
            if (TrackedDoors.Count == 0)
            {
                return;
            }

            float openDist = Mathf.Clamp(ModConfig.AutoDoorOpenDistance.Value, 1.0f, 4.0f);
            float openDistSq = openDist * openDist;
            Vector3 playerPos = player.transform.position;

            DoorIterationBuffer.Clear();
            foreach (Door door in TrackedDoors)
            {
                DoorIterationBuffer.Add(door);
            }

            for (int i = 0; i < DoorIterationBuffer.Count; i++)
            {
                Door door = DoorIterationBuffer[i];
                if (door == null || !door)
                {
                    if (!object.ReferenceEquals(door, null))
                    {
                        TrackedDoors.Remove(door);
                    }
                    continue;
                }

                if (door.m_canNotBeClosed || door.m_keyItem != null)
                {
                    continue;
                }

                if ((door.transform.position - playerPos).sqrMagnitude > openDistSq)
                {
                    continue;
                }

                if (ManualCloseCooldowns.TryGetValue(door, out float cooldownUntil))
                {
                    if (now < cooldownUntil)
                    {
                        continue;
                    }
                    ManualCloseCooldowns.Remove(door);
                }

                ZNetView? nview = GetDoorNView(door);
                ZDO? zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
                if (nview == null || zdo == null || zdo.GetInt(ZDOVars.s_state) != 0)
                {
                    continue;
                }

                if (DoorCanInteractDelegate != null && !DoorCanInteractDelegate(door))
                {
                    continue;
                }

                if (door.m_checkGuardStone && !PrivateArea.CheckAccess(door.transform.position, 0f, false))
                {
                    continue;
                }

                if (!FeatureGate.Evaluate(QoLFeature.AutoDoors, player, door.transform.position).Allowed)
                {
                    continue;
                }

                door.Interact(player, hold: false, alt: false);
            }

            DoorIterationBuffer.Clear();
        }

        [HarmonyPatch(typeof(Door), "Awake")]
        internal static class DoorAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Door __instance)
            {
                RegisterDoor(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetView), "OnDestroy")]
        internal static class ZNetViewOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ZNetView __instance)
            {
                if (__instance != null && DoorByNView.TryGetValue(__instance, out Door? door))
                {
                    DoorByNView.Remove(__instance);
                    UnregisterDoor(door);
                }
            }
        }

        [HarmonyPatch(typeof(Door), nameof(Door.Interact))]
        internal static class DoorInteractPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Door __instance, Humanoid character, bool hold, bool __runOriginal, out int __state)
            {
                __state = -999;

                if (!__runOriginal || hold || __instance == null || !__instance || character != Player.m_localPlayer)
                {
                    return;
                }

                if (__instance.m_canNotBeClosed || __instance.m_keyItem != null)
                {
                    return;
                }

                ZNetView? nview = GetDoorNView(__instance);
                if (nview == null || !nview.IsValid())
                {
                    return;
                }

                ZDO? zdo = nview.GetZDO();
                if (zdo != null)
                {
                    __state = zdo.GetInt(ZDOVars.s_state);
                }
            }

            [HarmonyPostfix]
            private static void Postfix(Door __instance, Humanoid character, bool __result, int __state)
            {
                if (!__result || __state == -999 || __instance == null || !__instance || character != Player.m_localPlayer)
                {
                    return;
                }

                if (__state != 0)
                {
                    RemoveDoor(__instance);
                    ManualCloseCooldowns[__instance] = Time.time + ManualCloseCooldownSeconds;
                    return;
                }

                if (!ModConfig.AutoDoorCloseEnabled.Value)
                {
                    return;
                }

                Player? player = Player.m_localPlayer;
                if (player == null || !FeatureGate.Evaluate(QoLFeature.AutoDoors, player, __instance.transform.position).Allowed)
                {
                    return;
                }

                float delay = Mathf.Clamp(ModConfig.AutoDoorCloseDelay.Value, 1f, 30f);
                ScheduleDoor(__instance, Time.time + delay);
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdatePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (__instance == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                float now = Time.time;

                ProcessAutoOpen(__instance, now);

                if (!ModConfig.AutoDoorCloseEnabled.Value)
                {
                    if (PendingDoors.Count > 0)
                    {
                        PendingDoors.Clear();
                    }
                    return;
                }

                if (PendingDoors.Count == 0)
                {
                    return;
                }

                for (int i = PendingDoors.Count - 1; i >= 0; i--)
                {
                    PendingDoor entry = PendingDoors[i];
                    Door door = entry.Door;

                    if (door == null || !door)
                    {
                        PendingDoors.RemoveAt(i);
                        continue;
                    }

                    ZNetView? nview = GetDoorNView(door);
                    ZDO? zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
                    if (nview == null || zdo == null || zdo.GetInt(ZDOVars.s_state) == 0)
                    {
                        PendingDoors.RemoveAt(i);
                        continue;
                    }

                    if (now < entry.CloseAt)
                    {
                        continue;
                    }

                    if (DoorCanInteractDelegate != null && !DoorCanInteractDelegate(door))
                    {
                        continue;
                    }

                    if (IsAnyPlayerNear(door.transform.position, PlayerClearanceRadius))
                    {
                        entry.CloseAt = now + 0.5f;
                        PendingDoors[i] = entry;
                        continue;
                    }

                    // Close cleanly via vanilla Door RPC (executes locally if IsOwner(), or requests owner).
                    nview.InvokeRPC("UseDoor", false);
                    PendingDoors.RemoveAt(i);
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
