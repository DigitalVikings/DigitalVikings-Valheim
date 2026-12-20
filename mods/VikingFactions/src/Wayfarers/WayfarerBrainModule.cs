using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using VikingAI.Core;
using VikingAI.Locomotion;
using VikingAI.NPC.Affordances;
using VikingAI.Profiles;
using VikingAI.Tactics;
using VikingFactions.Configuration;
using VikingFactions.Core;

namespace VikingFactions.Wayfarers
{
    /// <summary>
    /// Drives loaded Wayfarers. Controls movement while approaching/departing, meal and sleep schedules,
    /// and leisurely dwelling/warming near the host's hearth.
    /// Beds and chairs are reserved through AffordanceRegistry; bed ownership (ZDOVars.s_owner) is never touched.
    /// </summary>
    public sealed class WayfarerBrainModule : IAIBrainModule
    {
        public string Id => "VikingFactions.WayfarerHospitality";

        private const float MovingScore = 60f;
        private const float ServiceScore = 50f;
        private const float HearthDwellingScore = 25f;

        private static readonly string[] _happy =
        {
            "A warm fire and good company!", "May Odin bless this hall.",
            "Fine shelter from the wilds.", "Nothing beats a hot hearth after a long march."
        };
        private static readonly string[] _hungry =
        {
            "The larders in this hall are bare...", "My stomach rumbles. Is there no food to spare?",
            "A warm fire, yet an empty table."
        };
        private static readonly string[] _noBed =
        {
            "Not a spare bunk in the hall tonight...", "Sleeping on the floorboards again, it seems."
        };
        private static readonly string[] _depart =
        {
            "The hearth grows cold. Time to move on.", "Safe travels, friend. I must return to the road."
        };

        private static readonly AccessTools.FieldRef<MonsterAI, Character> _targetCreature =
            AccessTools.FieldRefAccess<MonsterAI, Character>("m_targetCreature");
        private static readonly AccessTools.FieldRef<BaseAI, Vector3> _spawnPoint =
            AccessTools.FieldRefAccess<BaseAI, Vector3>("m_spawnPoint");

        internal sealed class LocalState
        {
            public float NextChat = Time.time + Random.Range(15f, 35f);
            public float NextBedCheck;
            public float NextChairCheck;
            public float NextRoamTime;
            public Vector3 RoamOffset;
            public float Neglect;
            public Component? Bed;
            public Component? Chair;
            public float BedTargetTime;
            public Vector3 LastProgressPos;
            public float LastProgressTime;
            public readonly Dictionary<Bed, float> UnreachableBeds = new Dictionary<Bed, float>();
            public float ChairSitEndTime;
            public float ChairTargetTime;
            public Vector3 LastChairProgressPos;
            public float LastChairProgressTime;
            public readonly Dictionary<Chair, float> UnreachableChairs = new Dictionary<Chair, float>();

            // Doorway transit & navigation state
            public float StateStartTime;
            public int LastObservedState = -1;
            public Door? TransitDoor;
            public Vector3 TransitEntrance;
            public Vector3 TransitExit;
            public bool InDoorwayPhase;
            public float NextDoorScanTime;
            public float LastApproachProgressTime;
            public Vector3 LastApproachPos;
        }

        private static readonly ConditionalWeakTable<Character, LocalState> _states = new ConditionalWeakTable<Character, LocalState>();

        internal static LocalState GetState(Character c) => _states.GetValue(c, _ => new LocalState());

        internal static bool IsWayfarer(Character c, out ZDO zdo)
        {
            zdo = null!;
            ZNetView? nview = AgentProfileRegistry.GetNView(c);
            if (nview == null || !nview.IsValid()) return false;
            zdo = nview.GetZDO();
            return zdo != null && zdo.GetPrefab() == HospitalityScanner.WayfarerPrefabName.GetStableHashCode();
        }

        public float EvaluateUtility(BaseAI ai, Character character, AgentBehaviorProfile profile)
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.EnableWayfarers.Value) return 0f;
            if (!IsWayfarer(character, out ZDO zdo)) return 0f;

            ZNetView? nview = AgentProfileRegistry.GetNView(character);
            if (nview == null || !nview.IsOwner()) return 0f;

            if (ai is MonsterAI mai && mai.GetTargetCreature() != null)
            {
                Character target = mai.GetTargetCreature();
                if (target == null || target.IsDead() || Vector3.Distance(character.transform.position, target.transform.position) > 18f)
                {
                    _targetCreature(mai) = null!;
                    AiHelpers.SetAlerted(ai, false);
                }
                else
                {
                    return 0f; // self-defence within 18m
                }
            }

            int state = zdo.GetInt(FactionKeys.WfState, 0);
            if (state != 1) return MovingScore;

            LocalState local = GetState(character);
            double now = ZNet.instance.GetTimeSeconds();
            bool needsMeal = now - zdo.GetFloat(FactionKeys.WfLastMeal, (float)now) >= ModConfig.WayfarerMealIntervalSeconds.Value;
            if (needsMeal || EnvMan.IsNight() || local.Neglect >= 120f)
            {
                return ServiceScore;
            }

            CheckHearthUpkeep(character, local, Time.deltaTime);
            AmbientChatter(character, zdo, local);
            return HearthDwellingScore;
        }

        public bool Tick(BaseAI ai, Character character, AgentBehaviorProfile profile, float dt)
        {
            if (!IsWayfarer(character, out ZDO zdo)) return false;
            LocalState local = GetState(character);
            int state = zdo.GetInt(FactionKeys.WfState, 0);
            Vector3 pos = character.transform.position;

            // Track state transitions to initialize timers and clear door-transit waypoints
            if (state != local.LastObservedState)
            {
                local.LastObservedState = state;
                local.StateStartTime = Time.time;
                local.TransitDoor = null;
                local.InDoorwayPhase = false;
                local.NextDoorScanTime = 0f;
                local.LastApproachProgressTime = Time.time;
                local.LastApproachPos = pos;
            }

            if (state == 0)
            {
                Vector3 target = zdo.GetVec3(FactionKeys.WfTargetPos, pos);
                if (Utils.DistanceXZ(pos, target) <= 8f)
                {
                    local.TransitDoor = null;
                    local.InDoorwayPhase = false;
                    zdo.Set(FactionKeys.WfState, 1);
                    zdo.Set(FactionKeys.WfSince, (float)ZNet.instance.GetTimeSeconds());
                    _spawnPoint(ai) = target;
                    zdo.Set(ZDOVars.s_spawnPoint, target);
                    ai.StopMoving();
                    AiHelpers.Say(character, "Hail! May a weary traveler share your hearth?");
                    return true;
                }

                // Ingress stuck / sealed base detection
                if (Vector3.Distance(pos, local.LastApproachPos) > 1.2f)
                {
                    local.LastApproachPos = pos;
                    local.LastApproachProgressTime = Time.time;
                }
                else if (Time.time - local.LastApproachProgressTime >= 25f || (Time.time - local.StateStartTime) >= 50f)
                {
                    // Sealed base fallback: abandon approach, speak rejection, turn around and depart
                    local.TransitDoor = null;
                    local.InDoorwayPhase = false;
                    AiHelpers.Say(character, "A stout fortress, but barred to wanderers. Safe journeys!");
                    zdo.Set(FactionKeys.WfState, 2);
                    return true;
                }

                NavigateWithDoors(ai, character, profile, pos, target, local, dt);
                return true;
            }

            if (state == 2)
            {
                ReleaseBed(character, local);
                ReleaseChair(character, local);
                Vector3 origin = zdo.GetVec3(FactionKeys.WfOriginPos, pos);
                Vector3 targetHearth = zdo.GetVec3(FactionKeys.WfTargetPos, pos);

                // Reached wilderness departure origin
                if (Utils.DistanceXZ(pos, origin) <= 12f)
                {
                    CleanDespawn(character, zdo);
                    return true;
                }

                // Exterior clearing check: safely beyond hearth shelter
                float distFromHearth = Utils.DistanceXZ(pos, targetHearth);
                if (distFromHearth >= 35f)
                {
                    Cover.GetCoverForPoint(pos + Vector3.up, out _, out bool underRoof);
                    if (!underRoof)
                    {
                        CleanDespawn(character, zdo);
                        return true;
                    }
                }

                // Sealed base egress fallback: if trapped inside an enclosed structure unable to leave for >45s
                if (Time.time - local.StateStartTime >= 45f)
                {
                    AiHelpers.Say(character, "Farewell, friends. The road calls!");
                    CleanDespawn(character, zdo);
                    return true;
                }

                NavigateWithDoors(ai, character, profile, pos, origin, local, dt);
                return true;
            }

            // Visiting (State == 1)
            Vector3 hearthPos = zdo.GetVec3(FactionKeys.WfTargetPos, pos);
            if (Vector3.Distance(_spawnPoint(ai), hearthPos) > 10f)
            {
                _spawnPoint(ai) = hearthPos;
                zdo.Set(ZDOVars.s_spawnPoint, hearthPos);
            }

            CheckHearthUpkeep(character, local, dt);
            if (local.Neglect >= 120f)
            {
                ReleaseBed(character, local);
                ReleaseChair(character, local);
                AiHelpers.Say(character, _depart[Random.Range(0, _depart.Length)]);
                zdo.Set(FactionKeys.WfState, 2);
                return true;
            }

            double now = ZNet.instance.GetTimeSeconds();
            if (now - zdo.GetFloat(FactionKeys.WfLastMeal, (float)now) >= ModConfig.WayfarerMealIntervalSeconds.Value)
            {
                ReleaseChair(character, local);
                if (TryMeal(ai, character, zdo, local, now, dt)) return true;
            }

            if (EnvMan.IsNight())
            {
                ReleaseChair(character, local);
                if (TrySleep(ai, character, profile, local, hearthPos, dt)) return true;

                // Fallback if no bed was found: return to the warm hearth rather than freezing in place
                if (TryRestOrWarm(ai, character, profile, zdo, local, hearthPos, dt)) return true;
            }
            else
            {
                ReleaseBed(character, local);
                if (TryRestOrWarm(ai, character, profile, zdo, local, hearthPos, dt)) return true;
            }

            AmbientChatter(character, zdo, local);
            return true;
        }

        private static bool TryRestOrWarm(BaseAI ai, Character character, AgentBehaviorProfile profile, ZDO zdo, LocalState local, Vector3 hearthPos, float dt)
        {
            Vector3 pos = character.transform.position;

            // 1. Prioritize finding and sitting on a chair/bench anywhere in the hall/settlement (up to 25m)
            if (local.Chair == null && Time.time >= local.NextChairCheck)
            {
                local.NextChairCheck = Time.time + 4f;
                Chair? chosen = null;
                float bestSq = 25f * 25f;
                foreach (Chair c in PieceRegistry.Chairs)
                {
                    if (c == null || AffordanceRegistry.IsReservedByOther(c, character)) continue;
                    if (local.UnreachableChairs.TryGetValue(c, out float expire) && Time.time < expire) continue;

                    // Prefer same-floor chairs (within 1.8m elevation delta) to prevent stair-stuck loops
                    float deltaY = Mathf.Abs(c.transform.position.y - pos.y);
                    if (deltaY > 1.8f) continue;

                    float dHearthSq = (c.transform.position - hearthPos).sqrMagnitude;
                    float dCharSq = (c.transform.position - pos).sqrMagnitude;
                    if (dHearthSq > 25f * 25f && dCharSq > 25f * 25f) continue;

                    float distSq = Mathf.Min(dHearthSq, dCharSq);
                    if (distSq < bestSq)
                    {
                        bestSq = distSq;
                        chosen = c;
                    }
                }

                if (chosen != null && AffordanceRegistry.TryReserve(chosen, character, 90f))
                {
                    local.Chair = chosen;
                    local.ChairTargetTime = Time.time;
                    local.LastChairProgressPos = pos;
                    local.LastChairProgressTime = Time.time;
                }
            }

            if (local.Chair != null)
            {
                AffordanceRegistry.TryReserve(local.Chair, character, 30f);
                Chair chairComp = (Chair)local.Chair;
                Transform attachPoint = chairComp.m_attachPoint != null ? chairComp.m_attachPoint : chairComp.transform;
                Vector3 chairPos = attachPoint.position;

                // A: Already seated on chair
                if (NpcAttachmentController.IsCharacterAttached(character))
                {
                    if (Time.time >= local.ChairSitEndTime)
                    {
                        // Finished resting duration on chair (45-90s)
                        ReleaseChair(character, local);
                        local.NextChairCheck = Time.time + Random.Range(30f, 60f);
                        local.NextRoamTime = Time.time + Random.Range(15f, 30f);
                    }
                    return true;
                }

                // B: Traveling to chair - check arrival
                float distXZ = Utils.DistanceXZ(pos, chairPos);
                float distY = Mathf.Abs(pos.y - chairPos.y);

                // Arrival requires close horizontal proximity, matching floor elevation, and clear LOS
                if (distXZ <= 1.25f && distY <= 0.85f && CanReachAffordance(pos, chairPos, chairComp))
                {
                    ai.StopMoving();
                    NpcAttachmentController.AttachToChair(character, chairComp);
                    local.ChairSitEndTime = Time.time + Random.Range(45f, 90f);
                    return true;
                }

                // Path progress / stuck check
                if (Vector3.Distance(pos, local.LastChairProgressPos) > 0.4f)
                {
                    local.LastChairProgressPos = pos;
                    local.LastChairProgressTime = Time.time;
                }
                else if (Time.time - local.LastChairProgressTime > 6.0f || Time.time - local.ChairTargetTime > 18.0f)
                {
                    // Stuck trying to reach this chair (e.g. upstairs or blocked by furniture)
                    local.UnreachableChairs[chairComp] = Time.time + 45f;
                    ReleaseChair(character, local);
                    return false;
                }

                NavigateWithDoors(ai, character, profile, pos, chairPos, local, dt, 1.1f);
                return true;
            }

            // 2. Stand comfortably near the hearth (fallback only when no chairs/benches exist)
            Vector3 hearthFront = hearthPos;
            foreach (Fireplace fp in PieceRegistry.Fireplaces)
            {
                if (fp != null && (fp.transform.position - hearthPos).sqrMagnitude < 4.0f)
                {
                    hearthFront = fp.transform.position + fp.transform.forward * 2.2f;
                    break;
                }
            }

            float distToHearth = Utils.DistanceXZ(pos, hearthFront);
            if (distToHearth > 4.5f)
            {
                NavigateWithDoors(ai, character, profile, pos, hearthFront, local, dt, 1.8f);
                return true;
            }

            // Shift position every 40-80s within 0.8m - 2.0m around the hearth front
            if (Time.time >= local.NextRoamTime)
            {
                local.NextRoamTime = Time.time + Random.Range(40f, 80f);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(0.8f, 2.0f);
                local.RoamOffset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            }

            Vector3 roamDest = hearthFront + local.RoamOffset;
            if (Utils.DistanceXZ(pos, roamDest) > 1.2f)
            {
                NavigateWithDoors(ai, character, profile, pos, roamDest, local, dt, 1.0f);
                return true;
            }

            ai.StopMoving();
            AiHelpers.LookAt(ai, hearthPos);
            return true;
        }

        private static void ReleaseChair(Character character, LocalState local)
        {
            if (local.Chair == null) return;
            AffordanceRegistry.ReleaseReservation(local.Chair, character);
            local.Chair = null;
            local.ChairSitEndTime = 0f;
            NpcAttachmentController.Detach(character);
        }

        private static bool TryMeal(BaseAI ai, Character character, ZDO zdo, LocalState local, double now, float dt)
        {
            Container? chest = null;
            ItemDrop.ItemData? food = null;
            float bestSq = float.MaxValue;
            Vector3 pos = character.transform.position;

            foreach (Container c in PieceRegistry.Containers)
            {
                if (c == null) continue;
                float dSq = (c.transform.position - pos).sqrMagnitude;
                if (dSq > 22f * 22f || dSq >= bestSq || c.IsInUse()) continue;

                Inventory? inv = c.GetInventory();
                if (inv == null) continue;
                List<ItemDrop.ItemData> items = inv.GetAllItems();
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDrop.ItemData it = items[i];
                    if (it?.m_shared != null && it.m_shared.m_food > 0f)
                    {
                        bestSq = dSq;
                        chest = c;
                        food = it;
                        break;
                    }
                }
            }

            if (chest == null || food == null)
            {
                zdo.Set(FactionKeys.WfMood, -1);
                local.Neglect += dt * 1.5f;
                if (Time.time >= local.NextChat)
                {
                    local.NextChat = Time.time + Random.Range(35f, 60f);
                    AiHelpers.Say(character, _hungry[Random.Range(0, _hungry.Length)]);
                }
                return false;
            }

            if (Vector3.Distance(pos, chest.transform.position) > 2.2f)
            {
                AiHelpers.MoveTo(ai, dt, chest.transform.position, 1.8f, false);
                return true;
            }

            ai.StopMoving();
            AiHelpers.LookAt(ai, chest.transform.position);

            ZNetView? cview = chest.GetComponent<ZNetView>();
            if (cview != null && cview.IsValid()) cview.ClaimOwnership();

            string foodName = food.m_shared.m_name;
            chest.GetInventory().RemoveOneItem(food);

            zdo.Set(FactionKeys.WfLastMeal, (float)now);
            zdo.Set(FactionKeys.WfMood, 1);
            local.Neglect = Mathf.Max(0f, local.Neglect - 45f);
            character.Heal(25f, true);
            AiHelpers.Say(character, $"Grateful for the {Localization.instance.Localize(foodName)}!");
            local.NextChat = Time.time + Random.Range(45f, 90f);
            return true;
        }

        private static bool TrySleep(BaseAI ai, Character character, AgentBehaviorProfile profile, LocalState local, Vector3 hearthPos, float dt)
        {
            Vector3 pos = character.transform.position;

            if (local.Bed == null)
            {
                if (Time.time < local.NextBedCheck) return false;
                local.NextBedCheck = Time.time + 3f;

                Bed? chosen = null;
                float bestSq = 50f * 50f;
                foreach (Bed b in PieceRegistry.Beds)
                {
                    if (b == null || AffordanceRegistry.IsReservedByOther(b, character) || PlayerInBed(b)) continue;

                    // Skip temporarily unreachable beds
                    if (local.UnreachableBeds.TryGetValue(b, out float expire) && Time.time < expire) continue;

                    float dAgentSq = (b.transform.position - pos).sqrMagnitude;
                    float dHearthSq = (b.transform.position - hearthPos).sqrMagnitude;
                    if (dAgentSq > 50f * 50f && dHearthSq > 50f * 50f) continue;

                    if (dAgentSq < bestSq)
                    {
                        bestSq = dAgentSq;
                        chosen = b;
                    }
                }

                if (chosen != null && AffordanceRegistry.TryReserve(chosen, character, 60f))
                {
                    local.Bed = chosen;
                    local.BedTargetTime = Time.time;
                    local.LastProgressPos = pos;
                    local.LastProgressTime = Time.time;
                }
                else
                {
                    if (Time.time >= local.NextChat)
                    {
                        local.NextChat = Time.time + Random.Range(35f, 60f);
                        AiHelpers.Say(character, _noBed[Random.Range(0, _noBed.Length)]);
                    }
                    return false;
                }
            }

            AffordanceRegistry.TryReserve(local.Bed!, character, 30f);
            Bed bed = (Bed)local.Bed!;

            // A: Already sleeping in bed
            if (NpcAttachmentController.IsCharacterAttached(character))
            {
                return true;
            }

            Vector3 bedTargetPos = bed.transform.position;
            float distXZ = Utils.DistanceXZ(pos, bedTargetPos);
            float distY = Mathf.Abs(pos.y - bedTargetPos.y);

            // B: Arrival check: within 1.4m horizontally, 0.85m vertically, and clear LOS
            if (distXZ <= 1.4f && distY <= 0.85f && CanReachAffordance(pos, bedTargetPos, bed))
            {
                ai.StopMoving();
                NpcAttachmentController.AttachToBed(character, bed);
                if (IsWayfarer(character, out ZDO zdo))
                {
                    zdo.Set(ZDOVars.s_inBed, true);
                }
                return true;
            }

            // Path progress / stuck check
            if (Vector3.Distance(pos, local.LastProgressPos) > 0.4f)
            {
                local.LastProgressPos = pos;
                local.LastProgressTime = Time.time;
            }
            else if (Time.time - local.LastProgressTime > 6.0f || Time.time - local.BedTargetTime > 18.0f)
            {
                // Stuck trying to reach this bed (e.g. upstairs with blocked stairs or tight furniture)
                if (local.Bed is Bed stuckBed)
                {
                    local.UnreachableBeds[stuckBed] = Time.time + 45f;
                }
                ReleaseBed(character, local);
                return false;
            }

            NavigateWithDoors(ai, character, profile, pos, bedTargetPos, local, dt, 1.2f);
            return true;
        }

        private static void ReleaseBed(Character character, LocalState local)
        {
            if (local.Bed == null) return;
            AffordanceRegistry.ReleaseReservation(local.Bed, character);
            local.Bed = null;
            NpcAttachmentController.Detach(character);
            if (IsWayfarer(character, out ZDO zdo))
            {
                zdo.Set(ZDOVars.s_inBed, false);
            }
        }

        private static bool PlayerInBed(Bed bed)
        {
            List<Player> players = Player.GetAllPlayers();
            for (int i = 0; i < players.Count; i++)
            {
                Player p = players[i];
                if (p != null && p.InBed() && Vector3.Distance(p.transform.position, bed.transform.position) < 2.5f) return true;
            }
            return false;
        }

        private static void CheckHearthUpkeep(Character character, LocalState local, float dt)
        {
            bool lit = false;
            float rSq = 22f * 22f;
            Vector3 pos = character.transform.position;
            foreach (Fireplace f in PieceRegistry.Fireplaces)
            {
                if (f != null && f.IsBurning() && (f.transform.position - pos).sqrMagnitude <= rSq)
                {
                    lit = true;
                    break;
                }
            }
            local.Neglect = lit ? Mathf.Max(0f, local.Neglect - dt * 0.5f) : local.Neglect + dt;
        }

        private static void AmbientChatter(Character character, ZDO zdo, LocalState local)
        {
            if (Time.time < local.NextChat) return;
            local.NextChat = Time.time + Random.Range(45f, 95f);
            if (!AiHelpers.PlayerNear(character.transform.position, 12f)) return;

            string[] pool = zdo.GetInt(FactionKeys.WfMood, 0) >= 0 ? _happy : _hungry;
            AiHelpers.Say(character, pool[Random.Range(0, pool.Length)]);
        }

        private static bool CanReachAffordance(Vector3 agentPos, Vector3 targetPos, Component targetComponent)
        {
            Vector3 eyePos = agentPos + Vector3.up * 1.0f;
            Vector3 targetCenter = targetPos + Vector3.up * 0.2f;
            Vector3 dir = targetCenter - eyePos;
            float dist = dir.magnitude;
            if (dist <= 0.25f) return true;

            int mask = LayerMask.GetMask("piece", "Default", "static_solid");
            if (Physics.Raycast(eyePos, dir.normalized, out RaycastHit hit, dist, mask))
            {
                if (targetComponent != null)
                {
                    if (hit.collider.transform.IsChildOf(targetComponent.transform) ||
                        targetComponent.transform.IsChildOf(hit.collider.transform))
                    {
                        return true;
                    }

                    Piece targetPiece = targetComponent.GetComponentInParent<Piece>();
                    if (targetPiece != null)
                    {
                        Piece hitPiece = hit.collider.GetComponentInParent<Piece>();
                        if (hitPiece == targetPiece)
                        {
                            return true;
                        }
                    }
                }
                return false;
            }

            return true;
        }

        private static void NavigateWithDoors(BaseAI ai, Character character, AgentBehaviorProfile profile, Vector3 currentPos, Vector3 finalTarget, LocalState local, float dt, float arriveDist = 2.0f)
        {
            // 1. Process active doorway transit staging
            if (local.TransitDoor != null)
            {
                if (local.TransitDoor.gameObject == null)
                {
                    local.TransitDoor = null;
                    local.InDoorwayPhase = false;
                }
                else
                {
                    Vector3 doorPos = local.TransitDoor.transform.position;
                    float distToEntrance = Utils.DistanceXZ(currentPos, local.TransitEntrance);
                    float distToDoor = Utils.DistanceXZ(currentPos, doorPos);
                    float distToExit = Utils.DistanceXZ(currentPos, local.TransitExit);

                    // If approaching entrance
                    if (!local.InDoorwayPhase)
                    {
                        if (distToEntrance <= 1.4f || distToDoor <= 3.2f)
                        {
                            // Close enough to open and pass through
                            DoorTraversalController.OpenDoor(local.TransitDoor, character, profile);
                            local.InDoorwayPhase = true;
                        }
                        else
                        {
                            AiHelpers.MoveTo(ai, dt, local.TransitEntrance, 1.2f, false);
                            return;
                        }
                    }

                    // Stepping through to exit waypoint
                    if (local.InDoorwayPhase)
                    {
                        if (distToExit <= 1.5f || (distToDoor <= 2.2f && !DoorTraversalController.IsPathBlockedByStructure(currentPos, finalTarget, out _)))
                        {
                            // Successfully cleared door threshold
                            local.TransitDoor = null;
                            local.InDoorwayPhase = false;
                        }
                        else
                        {
                            // Ensure door is open and step toward exit waypoint
                            DoorTraversalController.OpenDoor(local.TransitDoor, character, profile);
                            AiHelpers.MoveTo(ai, dt, local.TransitExit, 1.2f, false);
                            return;
                        }
                    }
                }
            }

            // 2. Periodic raycast check to detect structural obstruction (walls, palisades, closed doors)
            if (Time.time >= local.NextDoorScanTime)
            {
                local.NextDoorScanTime = Time.time + 1.2f;

                if (DoorTraversalController.IsPathBlockedByStructure(currentPos, finalTarget, out _))
                {
                    if (DoorTraversalController.TryFindTransitDoor(currentPos, finalTarget, 35f, out Door bestDoor, out Vector3 bestEntrance, out Vector3 bestExit))
                    {
                        local.TransitDoor = bestDoor;
                        local.TransitEntrance = bestEntrance;
                        local.TransitExit = bestExit;
                        local.InDoorwayPhase = false;

                        AiHelpers.MoveTo(ai, dt, local.TransitEntrance, 1.2f, false);
                        return;
                    }
                }
            }

            // 3. Path is clear or no doorway found; move directly toward destination
            AiHelpers.MoveTo(ai, dt, finalTarget, arriveDist, false);
        }

        private static void CleanDespawn(Character character, ZDO zdo)
        {
            if (ZDOMan.instance != null && zdo != null && zdo.IsValid())
            {
                ZDOMan.instance.DestroyZDO(zdo);
            }
            if (character != null && character.gameObject != null)
            {
                UnityEngine.Object.Destroy(character.gameObject);
            }
        }
    }
}
