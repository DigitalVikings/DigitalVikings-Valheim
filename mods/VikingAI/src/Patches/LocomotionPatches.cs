using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using VikingAI.Configuration;
using VikingAI.Core;
using VikingAI.Locomotion;
using VikingAI.Profiles;

namespace VikingAI.Patches
{
    /// <summary>
    /// Hooks BaseAI.MoveTowards, BaseAI.MoveTo, and BaseAI.Follow to provide:
    /// 1. 16-ray Context Steering with crowd separation and obstacle whiskers.
    /// 2. Decoupled SetLookDir / SetMoveDir for 360-degree humanoid combat strafing and backstepping.
    /// 3. Automatic door opening/closing and agile ledge jumping along paths.
    /// 4. Polar V-wedge follower formations and automatic lateral yielding when a player approaches.
    /// </summary>
    [HarmonyPatch]
    public static class LocomotionPatches
    {
        private static readonly AccessTools.FieldRef<BaseAI, Character> _aiCharacter =
            AccessTools.FieldRefAccess<BaseAI, Character>("m_character");
        private static readonly AccessTools.FieldRef<BaseAI, List<Vector3>> _aiPath =
            AccessTools.FieldRefAccess<BaseAI, List<Vector3>>("m_path");
        private static readonly AccessTools.FieldRef<BaseAI, float> _aiJumpTimer =
            AccessTools.FieldRefAccess<BaseAI, float>("m_jumpTimer");

        private sealed class LocomotionTracker
        {
            public Vector3 LastPos;
            public float LastCheckTime;
            public float StuckDuration;
            public float UnstickDuration;
            public Vector3 UnstickDir;
        }

        private static readonly ConditionalWeakTable<Character, LocomotionTracker> _trackers =
            new ConditionalWeakTable<Character, LocomotionTracker>();

        /// <summary>
        /// Optional per-frame combat look target override set by tactical brain modules (e.g. flanking strafe).
        /// </summary>
        public static Vector3? ActiveLookDirOverride { get; set; }

        [HarmonyPatch(typeof(BaseAI), nameof(BaseAI.MoveTowards))]
        [HarmonyPrefix]
        private static bool BaseAI_MoveTowards_Prefix(
            BaseAI __instance,
            ref Vector3 dir,
            ref bool run,
            bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.ModEnabled.Value) return true;

            Character character = _aiCharacter(__instance);
            if (character == null || character.IsFlying() || __instance.m_serpentMovement)
            {
                return true;
            }

            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(character);

            // Enforce calm walking pace indoors under shelter for custom humanoid NPCs
            if (profile.IsCustomNpc && profile.WalkIndoors)
            {
                bool inCombat = (__instance is MonsterAI combatAi && combatAi.GetTargetCreature() != null);
                bool isIndoors = !inCombat && (character.InInterior() || Cover.IsUnderRoof(character.transform.position + Vector3.up * 0.5f));
                if (isIndoors)
                {
                    run = false;
                    character.SetRun(false);
                    character.SetWalk(true);
                }
                else
                {
                    character.SetWalk(false);
                }
            }

            Vector3 desiredDir = dir.normalized;

            // Autonomous obstacle unsticking (strictly restricted to custom humanoid NPCs/companions navigating base clutter)
            if (profile.IsCustomNpc && character is Humanoid && character.m_jumpForce > 0f)
            {
                if (!_trackers.TryGetValue(character, out var tracker))
                {
                    tracker = new LocomotionTracker
                    {
                        LastPos = character.transform.position,
                        LastCheckTime = Time.time
                    };
                    _trackers.Add(character, tracker);
                }

                float now = Time.time;
                if (tracker.UnstickDuration > 0f)
                {
                    tracker.UnstickDuration -= Time.deltaTime;
                    desiredDir = tracker.UnstickDir;
                    run = false;
                }
                else if (now - tracker.LastCheckTime >= 0.4f)
                {
                    float dtCheck = now - tracker.LastCheckTime;
                    tracker.LastCheckTime = now;
                    float distMoved = Utils.DistanceXZ(character.transform.position, tracker.LastPos);
                    tracker.LastPos = character.transform.position;

                    if (dir.sqrMagnitude > 0.04f && distMoved < 0.08f)
                    {
                        tracker.StuckDuration += dtCheck;
                        if (tracker.StuckDuration >= 1.2f)
                        {
                            // Agent is blocked against an obstacle (e.g. stonecutter, hearth, wall piece). Determine clearest lateral escape vector
                            Vector3 myPos = character.transform.position + Vector3.up * 0.8f;
                            Vector3 rightDir = Quaternion.Euler(0f, 85f, 0f) * desiredDir;
                            Vector3 leftDir = Quaternion.Euler(0f, -85f, 0f) * desiredDir;
                            int solidMask = LayerMask.GetMask("piece", "Default", "static_solid", "terrain");

                            bool rHit = Physics.Raycast(myPos, rightDir, out RaycastHit rInfo, 1.8f, solidMask);
                            bool lHit = Physics.Raycast(myPos, leftDir, out RaycastHit lInfo, 1.8f, solidMask);

                            float rDist = rHit ? rInfo.distance : 2.0f;
                            float lDist = lHit ? lInfo.distance : 2.0f;

                            tracker.UnstickDir = (rDist >= lDist) ? rightDir : leftDir;
                            tracker.UnstickDuration = 1.4f;
                            tracker.StuckDuration = 0f;

                            // Clear path to force re-evaluation from new position
                            List<Vector3> path = _aiPath(__instance);
                            path?.Clear();

                            if (character.IsOnGround())
                            {
                                character.Jump();
                            }

                            desiredDir = tracker.UnstickDir;
                        }
                    }
                    else
                    {
                        tracker.StuckDuration = 0f;
                    }
                }
            }

            // Actuate any closed doorway directly ahead if this profile can open doors
            if (profile.CanOpenDoors)
            {
                DoorTraversalController.CheckAndActuateDoors(character, profile, desiredDir);
            }

            // Apply 16-ray context steering
            if (ModConfig.EnableContextSteering.Value)
            {
                desiredDir = SteeringPipeline.Evaluate(character, profile, desiredDir);
            }

            // Determine whether to lock facing onto the combat target and strafe/backstep
            Vector3? lookOverride = ActiveLookDirOverride;
            if (!lookOverride.HasValue && profile.StrafeInCombat && __instance is MonsterAI mai)
            {
                Character target = mai.GetTargetCreature();
                if (target != null)
                {
                    Vector3 toTarget = target.transform.position - character.transform.position;
                    toTarget.y = 0f;
                    if (toTarget.sqrMagnitude > 0.04f && toTarget.sqrMagnitude <= 144.0f) // within 12m
                    {
                        lookOverride = toTarget.normalized;
                    }
                }
            }

            if (lookOverride.HasValue)
            {
                __instance.LookTowards(lookOverride.Value);
                character.SetMoveDir(desiredDir);
                character.SetRun(run);

                if (__instance.m_jumpInterval > 0f && character.m_jumpForce > 0f && _aiJumpTimer(__instance) >= __instance.m_jumpInterval)
                {
                    _aiJumpTimer(__instance) = 0f;
                    character.Jump();
                }

                return false;
            }

            dir = desiredDir;
            return true;
        }

        [HarmonyPatch(typeof(BaseAI), "MoveTo")]
        [HarmonyPostfix]
        private static void BaseAI_MoveTo_Postfix(BaseAI __instance)
        {
            if (!ModConfig.ModEnabled.Value) return;

            Character character = _aiCharacter(__instance);
            if (character == null || character.IsFlying() || !character.IsOnGround()) return;

            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(character);
            // Strictly restrict ledge jumping to custom humanoid NPCs/companions
            if (!profile.IsCustomNpc || !(character is Humanoid) || character.m_jumpForce <= 0f || profile.MaxJumpUpHeight <= 0.01f) return;

            List<Vector3> path = _aiPath(__instance);
            if (path == null || path.Count == 0) return;

            Vector3 nextCorner = path[0];
            Vector3 myPos = character.transform.position;
            float deltaY = nextCorner.y - myPos.y;
            float horizDist = Utils.DistanceXZ(nextCorner, myPos);

            if (deltaY > 0.55f && deltaY <= profile.MaxJumpUpHeight && horizDist < 1.9f)
            {
                character.Jump();
            }
        }

        [HarmonyPatch(typeof(BaseAI), "Follow")]
        [HarmonyPrefix]
        private static bool BaseAI_Follow_Prefix(
            BaseAI __instance,
            GameObject go,
            float dt,
            bool __runOriginal)
        {
            if (!__runOriginal) return false;
            if (!ModConfig.ModEnabled.Value || go == null) return true;

            Character character = _aiCharacter(__instance);
            if (character == null) return true;

            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(character);

            // 1. Check if the player is walking into us in a tight corridor/doorway -> step aside
            if (SteeringPipeline.TryGetPlayerYieldStep(character, profile, out Vector3 yieldDir))
            {
                __instance.MoveTowards(yieldDir, run: false);
                return false;
            }

            // 2. Use polar formation slot behind leader instead of converging onto leader's exact origin
            if (ModConfig.EnableFollowerFormations.Value && profile.UseFormationFollowing && AIMethodDelegates.MoveTo != null)
            {
                Vector3 slotPos = SteeringPipeline.ComputeFollowerSlotPosition(character, go);
                float distToSlot = Utils.DistanceXZ(slotPos, character.transform.position);
                float distToLeader = Vector3.Distance(go.transform.position, character.transform.position);
                bool run = distToLeader > 9.5f || distToSlot > 7.5f;

                if (distToSlot < 1.15f)
                {
                    __instance.StopMoving();
                }
                else
                {
                    AIMethodDelegates.MoveTo(__instance, dt, slotPos, 0.5f, run);
                }

                return false;
            }

            return true;
        }
    }
}
