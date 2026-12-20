using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class InstantMonsterLootModule
    {
        private static readonly AccessTools.FieldRef<Ragdoll, ZNetView?>? RagdollNViewRef =
            CreateRagdollNViewRef();

        private static readonly Action<Ragdoll, Vector3>? RagdollSpawnLootDelegate =
            CreateRagdollSpawnLootDelegate();

        private static AccessTools.FieldRef<Ragdoll, ZNetView?>? CreateRagdollNViewRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Ragdoll), "m_nview");
            return f != null ? AccessTools.FieldRefAccess<Ragdoll, ZNetView?>("m_nview") : null;
        }

        private static Action<Ragdoll, Vector3>? CreateRagdollSpawnLootDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Ragdoll), "SpawnLoot", new[] { typeof(Vector3) });
            return m != null ? (Action<Ragdoll, Vector3>)Delegate.CreateDelegate(typeof(Action<Ragdoll, Vector3>), m) : null;
        }

        private static bool IsFeatureAllowedAt(Vector3 pos)
        {
            Player? player = Player.m_localPlayer;
            if (player != null)
            {
                return FeatureGate.Evaluate(QoLFeature.InstantMonsterLoot, player, pos).Allowed;
            }

            return ModConfig.ModEnabled.Value
                && ModConfig.InstantMonsterLootMode.Value != QoLFeatureMode.Disabled
                && FeatureGate.IsFeaturePatchActive(QoLFeature.InstantMonsterLoot);
        }

        [HarmonyPatch(typeof(Ragdoll), nameof(Ragdoll.Setup))]
        internal static class RagdollSetupPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Ragdoll __instance)
            {
                if (__instance == null || !__instance || !__instance.m_dropItems || RagdollSpawnLootDelegate == null)
                {
                    return;
                }

                ZNetView? nview = RagdollNViewRef != null
                    ? RagdollNViewRef(__instance)
                    : __instance.GetComponent<ZNetView>();

                if (nview == null || !nview.IsValid() || !nview.IsOwner())
                {
                    return;
                }

                ZDO? zdo = nview.GetZDO();
                if (zdo == null || zdo.GetInt(ZDOVars.s_drops) <= 0)
                {
                    return;
                }

                if (!IsFeatureAllowedAt(__instance.transform.position))
                {
                    return;
                }

                Vector3 spawnPos = __instance.m_lootSpawnJoint != null
                    ? __instance.m_lootSpawnJoint.transform.position
                    : __instance.GetAverageBodyPosition();

                RagdollSpawnLootDelegate(__instance, spawnPos);

                // Write explicit sentinel 0 so Ragdoll.DestroyNow (or zone reload) never spawns loot a second time.
                zdo.Set(ZDOVars.s_drops, 0);
            }
        }
    }
}
