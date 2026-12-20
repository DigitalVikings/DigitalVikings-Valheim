using HarmonyLib;
using UnityEngine;
using VikingAI.NPC.Affordances;
using VikingAI.Profiles;

namespace VikingAI.Patches
{
    /// <summary>
    /// Hooks Character level, attachment, and damage methods to:
    /// 1. Hard-lock NPCs with LockLevel1 to Level 1 across Awake, SetLevel, and GetLevel queries.
    /// 2. Route Character.IsAttached queries to NpcAttachmentController for bed/chair resting NPCs.
    /// 3. Safely awaken/detach sitting or sleeping NPCs when taking damage.
    /// </summary>
    [HarmonyPatch]
    public static class CharacterPatches
    {
        private static readonly AccessTools.FieldRef<Character, int> _charLevel =
            AccessTools.FieldRefAccess<Character, int>("m_level");

        [HarmonyPatch(typeof(Character), nameof(Character.SetLevel))]
        [HarmonyPrefix]
        private static void Character_SetLevel_Prefix(Character __instance, ref int level)
        {
            if (__instance == null || __instance.IsPlayer()) return;
            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(__instance);
            if (profile != null && profile.LockLevel1)
            {
                level = 1;
            }
        }

        [HarmonyPatch(typeof(Character), "Awake")]
        [HarmonyPostfix]
        private static void Character_Awake_Postfix(Character __instance)
        {
            if (__instance == null || __instance.IsPlayer()) return;
            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(__instance);
            if (profile != null && profile.LockLevel1)
            {
                _charLevel(__instance) = 1;
                ZNetView? nview = AgentProfileRegistry.GetNView(__instance);
                if (nview != null && nview.IsValid() && nview.IsOwner())
                {
                    nview.GetZDO()?.Set(ZDOVars.s_level, 1);
                }
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.GetLevel))]
        [HarmonyPostfix]
        private static void Character_GetLevel_Postfix(Character __instance, ref int __result)
        {
            if (__instance == null || __instance.IsPlayer()) return;
            AgentBehaviorProfile profile = AgentProfileRegistry.GetProfile(__instance);
            if (profile != null && profile.LockLevel1)
            {
                __result = 1;
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.IsAttached))]
        [HarmonyPostfix]
        private static void Character_IsAttached_Postfix(Character __instance, ref bool __result)
        {
            if (__result || __instance == null) return;
            if (NpcAttachmentController.IsCharacterAttached(__instance))
            {
                __result = true;
            }
        }

        [HarmonyPatch(typeof(Character), nameof(Character.CanMove))]
        [HarmonyPostfix]
        private static void Character_CanMove_Postfix(Character __instance, ref bool __result)
        {
            if (!__result || __instance == null) return;
            if (NpcAttachmentController.IsCharacterAttached(__instance))
            {
                __result = false;
            }
        }

        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        [HarmonyPostfix]
        private static void Character_RPC_Damage_Postfix(Character __instance, HitData hit)
        {
            if (__instance == null || hit == null) return;
            if (hit.GetTotalDamage() > 0.1f && NpcAttachmentController.IsCharacterAttached(__instance))
            {
                NpcAttachmentController.Detach(__instance);
            }
        }
    }
}
