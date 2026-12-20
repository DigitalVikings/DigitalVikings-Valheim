using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingAI.Configuration;
using VikingAI.Core;
using VikingAI.Profiles;

namespace VikingAI.Locomotion
{
    /// <summary>
    /// Handles automatic non-destructive Door opening (via RPC "UseDoor") and delayed auto-closing
    /// for agents whose AgentBehaviorProfile has CanOpenDoors / AutoCloseDoors enabled.
    /// </summary>
    public static class DoorTraversalController
    {
        private struct PendingDoorClose
        {
            public Door Door;
            public Character Opener;
            public float OpenedAtTime;
        }

        private static readonly AccessTools.FieldRef<Door, ZNetView> _doorNView =
            AccessTools.FieldRefAccess<Door, ZNetView>("m_nview");

        private static readonly List<Door> _nearbyDoors = new List<Door>(8);
        private static readonly List<PendingDoorClose> _pendingCloses = new List<PendingDoorClose>(16);
        private static readonly Dictionary<Door, float> _lastToggleTime = new Dictionary<Door, float>(16);
        private static readonly List<Character> _doorwayOccupants = new List<Character>(4);
        private static readonly List<Door> _cleanupKeys = new List<Door>(8);

        public static void CheckAndActuateDoors(Character agent, AgentBehaviorProfile profile, Vector3 moveDir)
        {
            if (!ModConfig.ModEnabled.Value || !profile.CanOpenDoors) return;

            float now = Time.time;
            Vector3 agentPos = agent.transform.position;

            _nearbyDoors.Clear();
            PieceRegistry.QueryDoorsInRadius(agentPos, 3.8f, _nearbyDoors);

            for (int i = 0; i < _nearbyDoors.Count; i++)
            {
                Door door = _nearbyDoors[i];
                if (door == null || door.m_keyItem != null) continue;

                ZNetView nview = _doorNView(door);
                if (nview == null || !nview.IsValid()) continue;

                ZDO zdo = nview.GetZDO();
                if (zdo == null) continue;

                int state = zdo.GetInt(ZDOVars.s_state);
                if (state != 0) continue; // Already open

                // Calculate distance to closest collider surface to support wide gates where transform pivot is at the hinge post
                Vector3 doorPoint = door.transform.position;
                Collider col = door.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    doorPoint = col.ClosestPoint(agentPos);
                }

                Vector3 toDoor = doorPoint - agentPos;
                toDoor.y = 0f;
                if (toDoor.sqrMagnitude > 6.25f) continue; // Within 2.5m

                if (moveDir.sqrMagnitude > 0.01f && Vector3.Dot(moveDir.normalized, toDoor.normalized) < 0.1f)
                {
                    continue;
                }

                if (_lastToggleTime.TryGetValue(door, out float lastTime) && now - lastTime < 1.5f)
                {
                    continue;
                }

                OpenDoor(door, agent, profile);
            }

            // Prune dictionary periodically if it accumulates keys
            if (_lastToggleTime.Count > 32)
            {
                _cleanupKeys.Clear();
                foreach (var kvp in _lastToggleTime)
                {
                    if (kvp.Key == null || now - kvp.Value > 60f)
                    {
                        if (kvp.Key != null) _cleanupKeys.Add(kvp.Key);
                    }
                }
                for (int i = 0; i < _cleanupKeys.Count; i++)
                {
                    _lastToggleTime.Remove(_cleanupKeys[i]);
                }
                _lastToggleTime.Remove(null!);
            }
        }

        public static void UpdatePendingAutoCloses()
        {
            if (_pendingCloses.Count == 0) return;

            float now = Time.time;
            float delay = ModConfig.DoorAutoCloseDelay.Value;

            for (int i = _pendingCloses.Count - 1; i >= 0; i--)
            {
                PendingDoorClose item = _pendingCloses[i];
                if (item.Door == null)
                {
                    _pendingCloses.RemoveAt(i);
                    continue;
                }

                if (now - item.OpenedAtTime < delay) continue;

                // Wait until the opener has stepped at least 2.2m clear of the doorway
                if (item.Opener != null && !item.Opener.IsDead())
                {
                    Vector3 openerOffset = item.Opener.transform.position - item.Door.transform.position;
                    openerOffset.y = 0f;
                    if (openerOffset.sqrMagnitude < 5.0f && now - item.OpenedAtTime < delay + 4.0f)
                    {
                        continue;
                    }
                }

                // Check if any character is currently standing in the doorway opening before closing
                _doorwayOccupants.Clear();
                SpatialCharacterGrid.QueryRadius(item.Door.transform.position, 1.8f, _doorwayOccupants);
                if (_doorwayOccupants.Count > 0 && now - item.OpenedAtTime < delay + 5.0f)
                {
                    continue; // Wait until occupants clear the doorway
                }

                ZNetView nview = _doorNView(item.Door);
                if (nview != null && nview.IsValid())
                {
                    ZDO zdo = nview.GetZDO();
                    if (zdo != null && zdo.GetInt(ZDOVars.s_state) != 0)
                    {
                        nview.InvokeRPC("UseDoor", false);
                        _lastToggleTime[item.Door] = now;
                    }
                }

                _pendingCloses.RemoveAt(i);
            }
        }

        private static void QueueAutoClose(Door door, Character opener, float now)
        {
            for (int i = 0; i < _pendingCloses.Count; i++)
            {
                if (_pendingCloses[i].Door == door)
                {
                    _pendingCloses[i] = new PendingDoorClose { Door = door, Opener = opener, OpenedAtTime = now };
                    return;
                }
            }
            _pendingCloses.Add(new PendingDoorClose { Door = door, Opener = opener, OpenedAtTime = now });
        }

        public static bool OpenDoor(Door door, Character opener, AgentBehaviorProfile? profile = null)
        {
            if (door == null || door.m_keyItem != null) return false;
            ZNetView nview = _doorNView(door);
            if (nview == null || !nview.IsValid()) return false;
            ZDO zdo = nview.GetZDO();
            if (zdo == null) return false;

            int state = zdo.GetInt(ZDOVars.s_state);
            if (state == 0) // Closed
            {
                float now = Time.time;
                _lastToggleTime[door] = now;
                Vector3 userDir = (opener.transform.position - door.transform.position).normalized;
                bool forward = Vector3.Dot(door.transform.forward, userDir) < 0f;
                nview.InvokeRPC("UseDoor", forward);

                if (profile != null && profile.AutoCloseDoors && !door.m_canNotBeClosed)
                {
                    QueueAutoClose(door, opener, now);
                }
            }
            return true;
        }

        public static bool IsPathBlockedByStructure(Vector3 fromPos, Vector3 targetPos, out RaycastHit hit)
        {
            Vector3 diff = targetPos - fromPos;
            float dist = diff.magnitude;
            if (dist < 0.6f)
            {
                hit = default;
                return false;
            }

            Vector3 dir = diff / dist;
            Vector3 origin = fromPos + Vector3.up * 1.0f;
            int mask = LayerMask.GetMask("piece", "Default", "static_solid");

            if (Physics.Raycast(origin, dir, out hit, dist, mask))
            {
                if (hit.collider != null)
                {
                    Door door = hit.collider.GetComponentInParent<Door>();
                    if (door != null)
                    {
                        ZNetView nview = _doorNView(door);
                        if (nview != null && nview.IsValid() && nview.GetZDO()?.GetInt(ZDOVars.s_state) != 0)
                        {
                            return false; // Open doorway allows passage
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        public static bool TryFindTransitDoor(
            Vector3 fromPos,
            Vector3 targetPos,
            float searchRadius,
            out Door bestDoor,
            out Vector3 bestEntrance,
            out Vector3 bestExit)
        {
            bestDoor = null!;
            bestEntrance = Vector3.zero;
            bestExit = Vector3.zero;

            float rSq = searchRadius * searchRadius;
            float bestScore = float.MaxValue;

            foreach (Door door in PieceRegistry.Doors)
            {
                if (door == null || door.m_keyItem != null) continue;

                Vector3 doorPos = door.transform.position;
                float dAgentSq = (doorPos - fromPos).sqrMagnitude;
                if (dAgentSq > rSq) continue;

                Vector3 fwd = door.transform.forward;
                Vector3 p1 = doorPos + fwd * 1.5f;
                Vector3 p2 = doorPos - fwd * 1.5f;

                float d1From = (p1 - fromPos).sqrMagnitude;
                float d2From = (p2 - fromPos).sqrMagnitude;
                Vector3 entrance = d1From <= d2From ? p1 : p2;
                Vector3 exit = d1From <= d2From ? p2 : p1;

                float distToEntrance = Mathf.Sqrt(Mathf.Min(d1From, d2From));
                float distExitToTarget = Utils.DistanceXZ(exit, targetPos);
                float score = distToEntrance + distExitToTarget;

                // Prefer doors where the entrance is directly visible from current position
                if (!IsPathBlockedByStructure(fromPos, entrance, out _))
                {
                    score *= 0.6f;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestDoor = door;
                    bestEntrance = entrance;
                    bestExit = exit;
                }
            }

            return bestDoor != null;
        }
    }
}
