using System;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class ProductionHoverTimersModule
    {
        private static readonly Func<Plant, float>? PlantGetGrowTimeDelegate = CreatePlantGetGrowTimeDelegate();
        private static readonly Func<Tameable, bool>? TameableIsTamedDelegate = CreateTameableIsTamedDelegate();
        private static readonly Func<Tameable, bool>? TameableIsHungryDelegate = CreateTameableIsHungryDelegate();

        private static readonly AccessTools.FieldRef<EggGrow, ItemDrop>? EggGrowItemRef = CreateEggGrowItemRef();
        private static readonly AccessTools.FieldRef<EggGrow, ZNetView>? EggGrowNViewRef = CreateEggGrowNViewRef();
        private static readonly AccessTools.FieldRef<Fermenter, bool>? FermenterHasRoofRef = CreateFermenterBoolRef("m_hasRoof");
        private static readonly AccessTools.FieldRef<Fermenter, bool>? FermenterExposedRef = CreateFermenterBoolRef("m_exposed");

        private static Func<Plant, float>? CreatePlantGetGrowTimeDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Plant), "GetGrowTime");
            return m != null ? (Func<Plant, float>)Delegate.CreateDelegate(typeof(Func<Plant, float>), m) : null;
        }

        private static Func<Tameable, bool>? CreateTameableIsTamedDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Tameable), "IsTamed");
            return m != null ? (Func<Tameable, bool>)Delegate.CreateDelegate(typeof(Func<Tameable, bool>), m) : null;
        }

        private static Func<Tameable, bool>? CreateTameableIsHungryDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Tameable), "IsHungry");
            return m != null ? (Func<Tameable, bool>)Delegate.CreateDelegate(typeof(Func<Tameable, bool>), m) : null;
        }

        private static AccessTools.FieldRef<EggGrow, ItemDrop>? CreateEggGrowItemRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(EggGrow), "m_item");
            return f != null ? AccessTools.FieldRefAccess<EggGrow, ItemDrop>("m_item") : null;
        }

        private static AccessTools.FieldRef<EggGrow, ZNetView>? CreateEggGrowNViewRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(EggGrow), "m_nview");
            return f != null ? AccessTools.FieldRefAccess<EggGrow, ZNetView>("m_nview") : null;
        }

        private static AccessTools.FieldRef<Fermenter, bool>? CreateFermenterBoolRef(string fieldName)
        {
            FieldInfo? f = AccessTools.Field(typeof(Fermenter), fieldName);
            return f != null ? AccessTools.FieldRefAccess<Fermenter, bool>(fieldName) : null;
        }

        private static bool IsEnabledAt(Vector3 pos)
        {
            Player? player = Player.m_localPlayer;
            return player != null && FeatureGate.Evaluate(QoLFeature.ProductionHoverTimers, player, pos).Allowed;
        }

        private static ZDO? GetValidZdo(Component comp)
        {
            ZNetView? nview = comp.GetComponent<ZNetView>() ?? comp.GetComponentInParent<ZNetView>();
            return nview != null && nview.IsValid() ? nview.GetZDO() : null;
        }

        private static string FormatDuration(double seconds)
        {
            if (seconds < 0.0)
            {
                seconds = 0.0;
            }

            int total = Mathf.CeilToInt((float)seconds);
            if (total < 60)
            {
                return $"{total}s";
            }

            int mins = total / 60;
            int secs = total % 60;
            if (mins < 60)
            {
                return secs > 0 ? $"{mins}m {secs}s" : $"{mins}m";
            }

            int hours = mins / 60;
            mins %= 60;
            return mins > 0 ? $"{hours}h {mins}m" : $"{hours}h";
        }

        [HarmonyPatch(typeof(Smelter), "OnHoverAddOre")]
        internal static class SmelterHoverOrePatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Smelter __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || __instance.m_secPerProduct <= 0f)
                {
                    return;
                }

                int queued = zdo.GetInt(ZDOVars.s_queued);
                if (queued <= 0)
                {
                    return;
                }

                float bakeTimer = zdo.GetFloat(ZDOVars.s_bakeTimer);
                float speed = __instance.m_windmill != null ? __instance.m_windmill.GetPowerOutput() : 1f;
                int pct = Mathf.Clamp(Mathf.RoundToInt((bakeTimer / __instance.m_secPerProduct) * 100f), 0, 100);

                if (__instance.m_windmill != null && speed <= 0.001f)
                {
                    __result += $"\n<color=#FFAA44>Progress: {pct}% (No wind)</color>";
                    return;
                }

                float fuel = zdo.GetFloat(ZDOVars.s_fuel);
                if (__instance.m_maxFuel > 0 && fuel <= 0f)
                {
                    __result += $"\n<color=#FFAA44>Progress: {pct}% (Out of fuel)</color>";
                    return;
                }

                if (ModConfig.ShowExactTimeRemaining.Value)
                {
                    float secPerItem = __instance.m_secPerProduct / Mathf.Max(0.01f, speed);
                    float nextRem = Mathf.Max(0f, (__instance.m_secPerProduct - bakeTimer) / Mathf.Max(0.01f, speed));
                    float totalRem = nextRem + Mathf.Max(0, queued - 1) * secPerItem;
                    __result += $"\n<color=#FFD766>Progress: {pct}% (Next: {FormatDuration(nextRem)}, Queue: {FormatDuration(totalRem)})</color>";
                }
                else
                {
                    __result += $"\n<color=#FFD766>Progress: {pct}%</color>";
                }
            }
        }

        [HarmonyPatch(typeof(Smelter), "OnHoverAddFuel")]
        internal static class SmelterHoverFuelPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Smelter __instance, ref string __result)
            {
                if (__instance == null || !ModConfig.ShowExactTimeRemaining.Value || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || __instance.m_maxFuel <= 0 || __instance.m_secPerProduct <= 0f || __instance.m_fuelPerProduct <= 0)
                {
                    return;
                }

                float fuel = zdo.GetFloat(ZDOVars.s_fuel);
                if (fuel <= 0f)
                {
                    return;
                }

                float speed = __instance.m_windmill != null ? Mathf.Max(0.01f, __instance.m_windmill.GetPowerOutput()) : 1f;
                float secPerFuel = __instance.m_secPerProduct / __instance.m_fuelPerProduct;
                float remSeconds = (fuel * secPerFuel) / speed;
                __result += $"\n<color=#CCCCCC>Fuel burn: {FormatDuration(remSeconds)}</color>";
            }
        }

        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.GetHoverText))]
        internal static class FermenterHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Fermenter __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                if (!PrivateArea.CheckAccess(__instance.transform.position, 0f, false))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || ZNet.instance == null)
                {
                    return;
                }

                int content = zdo.GetInt(ZDOVars.s_content);
                long startTicks = zdo.GetLong(ZDOVars.s_startTime, 0L);
                if (content == 0 || startTicks <= 0L || __instance.m_fermentationDuration <= 0f)
                {
                    return;
                }

                if ((FermenterHasRoofRef != null && !FermenterHasRoofRef(__instance))
                    || (FermenterExposedRef != null && FermenterExposedRef(__instance)))
                {
                    return;
                }

                double elapsed = (ZNet.instance.GetTime() - new DateTime(startTicks)).TotalSeconds;
                if (elapsed < 0.0 || elapsed > __instance.m_fermentationDuration)
                {
                    return;
                }

                int pct = Mathf.Clamp(Mathf.RoundToInt((float)(elapsed / __instance.m_fermentationDuration) * 100f), 0, 100);
                if (ModConfig.ShowExactTimeRemaining.Value)
                {
                    double rem = Math.Max(0.0, __instance.m_fermentationDuration - elapsed);
                    __result += $"\n<color=#FFD766>Fermenting: {pct}% ({FormatDuration(rem)} left)</color>";
                }
                else
                {
                    __result += $"\n<color=#FFD766>Fermenting: {pct}%</color>";
                }
            }
        }

        [HarmonyPatch(typeof(CookingStation), "HoverText")]
        internal static class CookingStationHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(CookingStation __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || __instance.m_slots == null || __instance.m_slots.Length == 0)
                {
                    return;
                }

                StringBuilder? sb = null;
                for (int i = 0; i < __instance.m_slots.Length; i++)
                {
                    string itemName = zdo.GetString("slot" + i);
                    if (string.IsNullOrEmpty(itemName))
                    {
                        continue;
                    }

                    float cookedTime = zdo.GetFloat("slot" + i);
                    int status = zdo.GetInt("slotstatus" + i);

                    CookingStation.ItemConversion? conv = null;
                    for (int c = 0; c < __instance.m_conversion.Count; c++)
                    {
                        CookingStation.ItemConversion candidate = __instance.m_conversion[c];
                        if (candidate?.m_from != null && candidate.m_from.gameObject.name == itemName
                            || candidate?.m_to != null && candidate.m_to.gameObject.name == itemName)
                        {
                            conv = candidate;
                            break;
                        }
                    }

                    sb ??= new StringBuilder(64);
                    if (status == 2)
                    {
                        sb.Append("\n<color=#FF6666>Slot ").Append(i + 1).Append(": Burnt</color>");
                    }
                    else if (status == 1)
                    {
                        if (__instance.m_canOvercookItems && conv != null && conv.m_cookTime > 0f && ModConfig.ShowExactTimeRemaining.Value)
                        {
                            float burnRem = Mathf.Max(0f, conv.m_cookTime * 2f - cookedTime);
                            sb.Append("\n<color=#88FF88>Slot ").Append(i + 1).Append(": Ready (Burns in ")
                              .Append(FormatDuration(burnRem)).Append(")</color>");
                        }
                        else
                        {
                            sb.Append("\n<color=#88FF88>Slot ").Append(i + 1).Append(": Ready</color>");
                        }
                    }
                    else if (conv != null && conv.m_cookTime > 0f)
                    {
                        int pct = Mathf.Clamp(Mathf.RoundToInt((cookedTime / conv.m_cookTime) * 100f), 0, 100);
                        if (ModConfig.ShowExactTimeRemaining.Value)
                        {
                            float rem = Mathf.Max(0f, conv.m_cookTime - cookedTime);
                            sb.Append("\n<color=#FFD766>Slot ").Append(i + 1).Append(": ").Append(pct)
                              .Append("% (").Append(FormatDuration(rem)).Append(" left)</color>");
                        }
                        else
                        {
                            sb.Append("\n<color=#FFD766>Slot ").Append(i + 1).Append(": ").Append(pct).Append("%</color>");
                        }
                    }
                }

                if (sb != null && sb.Length > 0)
                {
                    __result += sb.ToString();
                }
            }
        }

        [HarmonyPatch(typeof(CookingStation), "OnHoverFuelSwitch")]
        internal static class CookingStationHoverFuelPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(CookingStation __instance, ref string __result)
            {
                if (__instance == null || !ModConfig.ShowExactTimeRemaining.Value || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || !__instance.m_useFuel || __instance.m_secPerFuel <= 0)
                {
                    return;
                }

                float fuel = zdo.GetFloat(ZDOVars.s_fuel);
                if (fuel > 0f)
                {
                    __result += $"\n<color=#CCCCCC>Fuel burn: {FormatDuration(fuel * __instance.m_secPerFuel)}</color>";
                }
            }
        }

        [HarmonyPatch(typeof(Beehive), nameof(Beehive.GetHoverText))]
        internal static class BeehiveHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Beehive __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                if (!PrivateArea.CheckAccess(__instance.transform.position, 0f, false))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || __instance.m_secPerUnit <= 0f)
                {
                    return;
                }

                int level = zdo.GetInt(ZDOVars.s_level);
                if (level >= __instance.m_maxHoney)
                {
                    __result += "\n<color=#88FF88>Hive full</color>";
                    return;
                }

                float product = zdo.GetFloat(ZDOVars.s_product);
                int pct = Mathf.Clamp(Mathf.RoundToInt((product / __instance.m_secPerUnit) * 100f), 0, 100);
                if (ModConfig.ShowExactTimeRemaining.Value)
                {
                    float nextRem = Mathf.Max(0f, __instance.m_secPerUnit - product);
                    float fullRem = nextRem + Mathf.Max(0, __instance.m_maxHoney - level - 1) * __instance.m_secPerUnit;
                    __result += $"\n<color=#FFD766>Next honey: {pct}% ({FormatDuration(nextRem)}, Full: {FormatDuration(fullRem)})</color>";
                }
                else
                {
                    __result += $"\n<color=#FFD766>Next honey: {pct}%</color>";
                }
            }
        }

        [HarmonyPatch(typeof(Plant), nameof(Plant.GetHoverText))]
        internal static class PlantHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Plant __instance, ref string __result)
            {
                if (__instance == null || PlantGetGrowTimeDelegate == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || ZNet.instance == null)
                {
                    return;
                }

                long plantTicks = zdo.GetLong(ZDOVars.s_plantTime, 0L);
                if (plantTicks <= 0L)
                {
                    return;
                }

                float growTime = PlantGetGrowTimeDelegate(__instance);
                if (growTime <= 0f)
                {
                    return;
                }

                double elapsed = Math.Max(0.0, (ZNet.instance.GetTime() - new DateTime(plantTicks)).TotalSeconds);
                int pct = Mathf.Clamp(Mathf.RoundToInt((float)(elapsed / growTime) * 100f), 0, 100);

                if (ModConfig.ShowExactTimeRemaining.Value)
                {
                    double rem = Math.Max(0.0, growTime - elapsed);
                    __result += $"\n<color=#FFD766>Growth: {pct}% ({FormatDuration(rem)} left)</color>";
                }
                else
                {
                    __result += $"\n<color=#FFD766>Growth: {pct}%</color>";
                }
            }
        }

        [HarmonyPatch(typeof(Tameable), nameof(Tameable.GetHoverText))]
        internal static class TameableHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Tameable __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ZDO? zdo = GetValidZdo(__instance);
                if (zdo == null || ZNet.instance == null)
                {
                    return;
                }

                bool isTamed = TameableIsTamedDelegate != null && TameableIsTamedDelegate(__instance);
                bool isHungry = TameableIsHungryDelegate != null && TameableIsHungryDelegate(__instance);

                string fedSuffix = string.Empty;
                if (!isHungry && __instance.m_fedDuration > 0f && ModConfig.ShowExactTimeRemaining.Value)
                {
                    long lastFeedTicks = zdo.GetLong(ZDOVars.s_tameLastFeeding, 0L);
                    if (lastFeedTicks > 0L)
                    {
                        double sinceFeed = (ZNet.instance.GetTime() - new DateTime(lastFeedTicks)).TotalSeconds;
                        double fedRem = Math.Max(0.0, __instance.m_fedDuration - sinceFeed);
                        if (fedRem > 0.0)
                        {
                            fedSuffix = $" | Fed: {FormatDuration(fedRem)}";
                        }
                    }
                }

                if (!isTamed && __instance.m_tamingTime > 0f)
                {
                    float remaining = zdo.GetFloat(ZDOVars.s_tameTimeLeft, __instance.m_tamingTime);
                    int pct = Mathf.Clamp(Mathf.RoundToInt((1f - Mathf.Clamp01(remaining / __instance.m_tamingTime)) * 100f), 0, 100);
                    if (ModConfig.ShowExactTimeRemaining.Value)
                    {
                        __result += $"\n<color=#FFD766>Taming: {pct}% ({FormatDuration(remaining)} left){fedSuffix}</color>";
                    }
                    else
                    {
                        __result += $"\n<color=#FFD766>Taming: {pct}%</color>";
                    }
                }
                else if (isTamed && !string.IsNullOrEmpty(fedSuffix))
                {
                    __result += $"\n<color=#CCCCCC>{fedSuffix.TrimStart(' ', '|')}</color>";
                }
            }
        }

        [HarmonyPatch(typeof(EggGrow), nameof(EggGrow.GetHoverText))]
        internal static class EggGrowHoverPatch
        {
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(EggGrow __instance, ref string __result)
            {
                if (__instance == null || !IsEnabledAt(__instance.transform.position))
                {
                    return;
                }

                ItemDrop? item = EggGrowItemRef != null ? EggGrowItemRef(__instance) : __instance.GetComponent<ItemDrop>();
                ZNetView? nview = EggGrowNViewRef != null ? EggGrowNViewRef(__instance) : __instance.GetComponent<ZNetView>();
                ZDO? zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;

                if (item == null || zdo == null || ZNet.instance == null || item.m_itemData.m_stack > 1 || __instance.m_growTime <= 0f)
                {
                    return;
                }

                float growStart = zdo.GetFloat(ZDOVars.s_growStart);
                if (growStart <= 0f)
                {
                    return;
                }

                double elapsed = Math.Max(0.0, ZNet.instance.GetTimeSeconds() - growStart);
                int pct = Mathf.Clamp(Mathf.RoundToInt((float)(elapsed / __instance.m_growTime) * 100f), 0, 100);

                if (ModConfig.ShowExactTimeRemaining.Value)
                {
                    double rem = Math.Max(0.0, __instance.m_growTime - elapsed);
                    __result += $"\n<color=#FFD766>Hatching: {pct}% ({FormatDuration(rem)} left)</color>";
                }
                else
                {
                    __result += $"\n<color=#FFD766>Hatching: {pct}%</color>";
                }
            }
        }
    }
}
