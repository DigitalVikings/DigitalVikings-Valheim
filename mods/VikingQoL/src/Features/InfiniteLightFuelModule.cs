using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class InfiniteLightFuelModule
    {
        private static readonly Dictionary<Fireplace, bool> OriginalInfiniteFuel =
            new Dictionary<Fireplace, bool>();

        private static readonly string[] LightTokens =
        {
            "torch",
            "brazier",
            "sconce",
            "lantern",
            "jackoturnip",
            "candelabra",
            "lamp"
        };

        private static readonly string[] CookingFireExclusions =
        {
            "campfire",
            "hearth",
            "fire_pit",
            "bonfire",
            "oven",
            "bath"
        };

        private static bool IsLightSource(Fireplace fireplace)
        {
            string prefabName = Utils.GetPrefabName(fireplace.gameObject.name);
            if (string.IsNullOrEmpty(prefabName))
            {
                return false;
            }

            for (int i = 0; i < CookingFireExclusions.Length; i++)
            {
                if (prefabName.IndexOf(CookingFireExclusions[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }

            for (int i = 0; i < LightTokens.Length; i++)
            {
                if (prefabName.IndexOf(LightTokens[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ShouldBeInfinite(Fireplace fireplace, bool originalValue)
        {
            if (originalValue)
            {
                return true;
            }

            if (!FeatureGate.IsFeaturePatchActive(QoLFeature.InfiniteLightFuel) || !ModConfig.ModEnabled.Value)
            {
                return false;
            }

            Player? player = Player.m_localPlayer;
            if (player != null)
            {
                if (!FeatureGate.Evaluate(QoLFeature.InfiniteLightFuel, player, fireplace.transform.position).Allowed)
                {
                    return false;
                }
            }
            else if (ModConfig.InfiniteLightFuelMode.Value == QoLFeatureMode.Disabled)
            {
                return false;
            }

            return IsLightSource(fireplace)
                ? ModConfig.InfiniteLightSources.Value
                : ModConfig.InfiniteCookingFires.Value;
        }

        private static void RegisterAndApply(Fireplace? fireplace)
        {
            if (fireplace == null || !fireplace || Player.IsPlacementGhost(fireplace.gameObject))
            {
                return;
            }

            if (!OriginalInfiniteFuel.TryGetValue(fireplace, out bool original))
            {
                original = fireplace.m_infiniteFuel;
                OriginalInfiniteFuel[fireplace] = original;
            }

            fireplace.m_infiniteFuel = ShouldBeInfinite(fireplace, original);
        }

        public static void EnsureSeeded()
        {
            Fireplace[] loaded = UnityEngine.Object.FindObjectsOfType<Fireplace>();
            for (int i = 0; i < loaded.Length; i++)
            {
                RegisterAndApply(loaded[i]);
            }
        }

        private static bool IsActiveInfinite(Fireplace? fireplace)
        {
            if (fireplace == null || !fireplace)
            {
                return false;
            }

            RegisterAndApply(fireplace);
            return fireplace.m_infiniteFuel;
        }

        public static void RefreshAll()
        {
            if (OriginalInfiniteFuel.Count == 0)
            {
                return;
            }

            List<Fireplace>? dead = null;
            foreach (KeyValuePair<Fireplace, bool> kvp in OriginalInfiniteFuel)
            {
                Fireplace fp = kvp.Key;
                if (fp == null || !fp)
                {
                    dead ??= new List<Fireplace>();
                    dead.Add(fp);
                    continue;
                }

                fp.m_infiniteFuel = ShouldBeInfinite(fp, kvp.Value);
            }

            if (dead != null)
            {
                for (int i = 0; i < dead.Count; i++)
                {
                    OriginalInfiniteFuel.Remove(dead[i]);
                }
            }
        }

        public static void RestoreAll()
        {
            foreach (KeyValuePair<Fireplace, bool> kvp in OriginalInfiniteFuel)
            {
                Fireplace fp = kvp.Key;
                if (fp != null && fp)
                {
                    fp.m_infiniteFuel = kvp.Value;
                }
            }

            OriginalInfiniteFuel.Clear();
        }

        [HarmonyPatch(typeof(Fireplace), "Awake")]
        internal static class FireplaceAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(Fireplace __instance)
            {
                RegisterAndApply(__instance);
            }
        }

        [HarmonyPatch(typeof(ZNetView), "OnDestroy")]
        internal static class ZNetViewOnDestroyPatch
        {
            [HarmonyPrefix]
            private static void Prefix(ZNetView __instance)
            {
                if (__instance == null)
                {
                    return;
                }

                Fireplace? fp = __instance.GetComponent<Fireplace>();
                if (fp == null)
                {
                    return;
                }

                if (OriginalInfiniteFuel.TryGetValue(fp, out bool original))
                {
                    fp.m_infiniteFuel = original;
                    OriginalInfiniteFuel.Remove(fp);
                }
            }
        }

        [HarmonyPatch(typeof(Fireplace), "GetHoverText")]
        internal static class FireplaceGetHoverTextPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Fireplace __instance, ref string __result)
            {
                if (IsActiveInfinite(__instance))
                {
                    __result = string.Empty;
                }
            }
        }

        [HarmonyPatch(typeof(Fireplace), "Interact")]
        internal static class FireplaceInteractPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Fireplace __instance, bool __runOriginal, ref bool __result)
            {
                if (!__runOriginal || !IsActiveInfinite(__instance))
                {
                    return true;
                }

                // Infinite-fuel sources cannot be refueled or interacted with for fuel.
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(Fireplace), "UseItem")]
        internal static class FireplaceUseItemPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Fireplace __instance, bool __runOriginal, ItemDrop.ItemData item, ref bool __result)
            {
                if (!__runOriginal || item == null || !IsActiveInfinite(__instance))
                {
                    return true;
                }

                if (__instance.m_fuelItem?.m_itemData?.m_shared != null
                    && item.m_shared?.m_name == __instance.m_fuelItem.m_itemData.m_shared.m_name)
                {
                    __result = false;
                    return false;
                }

                return true;
            }
        }

        [HarmonyPatch(typeof(ZNetScene), "Shutdown")]
        internal static class ZNetSceneShutdownPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                OriginalInfiniteFuel.Clear();
            }
        }
    }
}
