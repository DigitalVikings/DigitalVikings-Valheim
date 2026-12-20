using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class FloatingWaterDropsModule
    {
        private static readonly AccessTools.FieldRef<ItemDrop, Floating?>? ItemDropFloatingRef =
            CreateItemDropFloatingRef();

        private static readonly AccessTools.FieldRef<List<ItemDrop>>? ItemDropInstancesRef =
            CreateItemDropInstancesRef();

        private static readonly Dictionary<ItemDrop, Floating> AddedFloatings =
            new Dictionary<ItemDrop, Floating>();

        private static AccessTools.FieldRef<ItemDrop, Floating?>? CreateItemDropFloatingRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(ItemDrop), "m_floating");
            return f != null ? AccessTools.FieldRefAccess<ItemDrop, Floating?>("m_floating") : null;
        }

        private static AccessTools.FieldRef<List<ItemDrop>>? CreateItemDropInstancesRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(ItemDrop), "s_instances");
            return f != null ? AccessTools.StaticFieldRefAccess<List<ItemDrop>>(f) : null;
        }

        private static bool IsFeatureAllowedAt(Vector3 pos)
        {
            Player? player = Player.m_localPlayer;
            if (player != null)
            {
                return FeatureGate.Evaluate(QoLFeature.FloatingWaterDrops, player, pos).Allowed;
            }

            return ModConfig.ModEnabled.Value
                && ModConfig.FloatingWaterDropsMode.Value != QoLFeatureMode.Disabled
                && FeatureGate.IsFeaturePatchActive(QoLFeature.FloatingWaterDrops);
        }

        private static void TryAttachFloating(ItemDrop? itemDrop)
        {
            if (itemDrop == null || !itemDrop || Player.IsPlacementGhost(itemDrop.gameObject) || itemDrop.IsPiece())
            {
                return;
            }

            if (itemDrop.GetComponent<Floating>() != null || itemDrop.GetComponent<Rigidbody>() == null)
            {
                return;
            }

            ZNetView? nview = itemDrop.GetComponent<ZNetView>();
            if (nview == null || !nview.IsValid())
            {
                return;
            }

            if (!IsFeatureAllowedAt(itemDrop.transform.position))
            {
                return;
            }

            Floating floating = itemDrop.gameObject.AddComponent<Floating>();
            floating.m_waterLevelOffset = 0.1f;

            if (ItemDropFloatingRef != null)
            {
                ItemDropFloatingRef(itemDrop) = floating;
            }

            AddedFloatings[itemDrop] = floating;
        }

        public static void EnsureSeeded()
        {
            if (ItemDropInstancesRef == null)
            {
                return;
            }

            List<ItemDrop> instances = ItemDropInstancesRef();
            if (instances == null)
            {
                return;
            }

            for (int i = 0; i < instances.Count; i++)
            {
                TryAttachFloating(instances[i]);
            }
        }

        public static void ClearAddedFloatings()
        {
            if (AddedFloatings.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<ItemDrop, Floating> kvp in AddedFloatings)
            {
                ItemDrop drop = kvp.Key;
                Floating floating = kvp.Value;

                if (drop != null && drop && ItemDropFloatingRef != null && ItemDropFloatingRef(drop) == floating)
                {
                    ItemDropFloatingRef(drop) = null;
                }

                if (floating != null && floating)
                {
                    UnityEngine.Object.Destroy(floating);
                }
            }

            AddedFloatings.Clear();
        }

        [HarmonyPatch(typeof(ItemDrop), "Awake")]
        internal static class ItemDropAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(ItemDrop __instance)
            {
                TryAttachFloating(__instance);
            }
        }
    }
}
