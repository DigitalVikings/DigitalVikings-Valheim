using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class StationQuickFillModule
    {
        private static readonly AccessTools.FieldRef<Player, float>? LastHoverInteractTimeRef =
            CreateLastHoverInteractTimeRef();

        private static readonly Action<Player, GameObject>? DoInteractAnimationDelegate =
            CreateDoInteractAnimationDelegate();

        private static readonly Func<CookingStation, bool>? CookingIsFireLitDelegate =
            CreateCookingIsFireLitDelegate();

        private static readonly Func<CookingStation, bool>? CookingHaveDoneItemDelegate =
            CreateCookingHaveDoneItemDelegate();

        private static readonly Func<CookingStation, int>? CookingGetFreeSlotDelegate =
            CreateCookingGetFreeSlotDelegate();

        private static readonly Action<Fermenter, float, bool>? FermenterUpdateCoverDelegate =
            CreateFermenterUpdateCoverDelegate();

        private static readonly AccessTools.FieldRef<Fermenter, bool>? FermenterHasRoofRef =
            CreateFermenterBoolRef("m_hasRoof");

        private static readonly AccessTools.FieldRef<Fermenter, bool>? FermenterExposedRef =
            CreateFermenterBoolRef("m_exposed");

        private static readonly List<Container> ContainerBuffer = new List<Container>(32);

        private static float _lastRapidLoadTime;

        private static AccessTools.FieldRef<Player, float>? CreateLastHoverInteractTimeRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Player), "m_lastHoverInteractTime");
            return f != null ? AccessTools.FieldRefAccess<Player, float>("m_lastHoverInteractTime") : null;
        }

        private static Action<Player, GameObject>? CreateDoInteractAnimationDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Player), "DoInteractAnimation", new[] { typeof(GameObject) });
            return m != null ? (Action<Player, GameObject>)Delegate.CreateDelegate(typeof(Action<Player, GameObject>), m) : null;
        }

        private static Func<CookingStation, bool>? CreateCookingIsFireLitDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(CookingStation), "IsFireLit");
            return m != null ? (Func<CookingStation, bool>)Delegate.CreateDelegate(typeof(Func<CookingStation, bool>), m) : null;
        }

        private static Func<CookingStation, bool>? CreateCookingHaveDoneItemDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(CookingStation), "HaveDoneItem");
            return m != null ? (Func<CookingStation, bool>)Delegate.CreateDelegate(typeof(Func<CookingStation, bool>), m) : null;
        }

        private static Func<CookingStation, int>? CreateCookingGetFreeSlotDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(CookingStation), "GetFreeSlot");
            return m != null ? (Func<CookingStation, int>)Delegate.CreateDelegate(typeof(Func<CookingStation, int>), m) : null;
        }

        private static Action<Fermenter, float, bool>? CreateFermenterUpdateCoverDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(Fermenter), "UpdateCover", new[] { typeof(float), typeof(bool) });
            return m != null ? (Action<Fermenter, float, bool>)Delegate.CreateDelegate(typeof(Action<Fermenter, float, bool>), m) : null;
        }

        private static AccessTools.FieldRef<Fermenter, bool>? CreateFermenterBoolRef(string fieldName)
        {
            FieldInfo? f = AccessTools.Field(typeof(Fermenter), fieldName);
            return f != null ? AccessTools.FieldRefAccess<Fermenter, bool>(fieldName) : null;
        }

        private static bool IsChestFillModifierHeld()
        {
            return ModConfig.IsShortcutHeld(ModConfig.StationChestFillShortcut.Value, ModConfig.StationChestFillRequireModifier.Value);
        }

        private static ZNetView? GetNetView(Component component)
        {
            return component.GetComponent<ZNetView>() ?? component.GetComponentInParent<ZNetView>();
        }

        private static string LocalizeName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName))
            {
                return string.Empty;
            }

            return Localization.instance != null ? Localization.instance.Localize(rawName) : rawName;
        }

        private static bool HandleRapidLoad(Player player, GameObject targetGo)
        {
            float interval = Mathf.Clamp(ModConfig.StationRapidHoldInterval.Value, 0.05f, 0.5f);

            Switch? sw = targetGo.GetComponentInParent<Switch>();
            if (sw != null)
            {
                Smelter? smelter = sw.GetComponentInParent<Smelter>();
                if (smelter != null && (sw == smelter.m_addOreSwitch || sw == smelter.m_addWoodSwitch))
                {
                    if (Time.time - _lastRapidLoadTime < interval)
                    {
                        return true;
                    }

                    _lastRapidLoadTime = Time.time;
                    if (LastHoverInteractTimeRef != null)
                    {
                        LastHoverInteractTimeRef(player) = Time.time;
                    }

                    if (sw.m_onUse != null && sw.m_onUse(sw, player, null))
                    {
                        DoInteractAnimationDelegate?.Invoke(player, sw.gameObject);
                    }
                    return true;
                }

                CookingStation? switchCooking = sw.GetComponentInParent<CookingStation>();
                if (switchCooking != null && (sw == switchCooking.m_addFoodSwitch || sw == switchCooking.m_addFuelSwitch))
                {
                    if (Time.time - _lastRapidLoadTime < interval)
                    {
                        return true;
                    }

                    // On food switch, never harvest cooked food during hold-E rapid loading.
                    if (sw == switchCooking.m_addFoodSwitch && CookingHaveDoneItemDelegate != null && CookingHaveDoneItemDelegate(switchCooking))
                    {
                        return true;
                    }

                    _lastRapidLoadTime = Time.time;
                    if (LastHoverInteractTimeRef != null)
                    {
                        LastHoverInteractTimeRef(player) = Time.time;
                    }

                    if (sw.m_onUse != null && sw.m_onUse(sw, player, null))
                    {
                        DoInteractAnimationDelegate?.Invoke(player, sw.gameObject);
                    }
                    return true;
                }

                return false;
            }

            Fireplace? fireplace = targetGo.GetComponentInParent<Fireplace>();
            if (fireplace != null && fireplace.m_canRefill && !fireplace.m_infiniteFuel)
            {
                if (Time.time - _lastRapidLoadTime < interval)
                {
                    return true;
                }

                _lastRapidLoadTime = Time.time;
                if (LastHoverInteractTimeRef != null)
                {
                    LastHoverInteractTimeRef(player) = Time.time;
                }

                if (fireplace.Interact(player, hold: false, alt: true))
                {
                    DoInteractAnimationDelegate?.Invoke(player, fireplace.gameObject);
                }
                return true;
            }

            CookingStation? cooking = targetGo.GetComponentInParent<CookingStation>();
            if (cooking != null && cooking.m_addFoodSwitch == null)
            {
                if (Time.time - _lastRapidLoadTime < interval)
                {
                    return true;
                }

                if (CookingHaveDoneItemDelegate != null && CookingHaveDoneItemDelegate(cooking))
                {
                    return true;
                }

                _lastRapidLoadTime = Time.time;
                if (LastHoverInteractTimeRef != null)
                {
                    LastHoverInteractTimeRef(player) = Time.time;
                }

                if (cooking.Interact(player, hold: false, alt: false))
                {
                    DoInteractAnimationDelegate?.Invoke(player, cooking.gameObject);
                }
                return true;
            }

            return false;
        }

        private static bool HandleChestFill(Player player, GameObject targetGo, FeatureAllowance allowance)
        {
            Switch? sw = targetGo.GetComponentInParent<Switch>();
            if (sw != null)
            {
                Smelter? smelter = sw.GetComponentInParent<Smelter>();
                if (smelter != null)
                {
                    if (sw == smelter.m_emptyOreSwitch)
                    {
                        return false;
                    }

                    if (sw == smelter.m_addWoodSwitch)
                    {
                        FillSmelterFuelFromChests(player, smelter, allowance);
                        return true;
                    }

                    if (sw == smelter.m_addOreSwitch)
                    {
                        FillSmelterOreFromChests(player, smelter, allowance);
                        return true;
                    }
                }

                CookingStation? switchCooking = sw.GetComponentInParent<CookingStation>();
                if (switchCooking != null)
                {
                    if (sw == switchCooking.m_addFuelSwitch)
                    {
                        FillCookingFuelFromChests(player, switchCooking, allowance);
                        return true;
                    }

                    if (sw == switchCooking.m_addFoodSwitch)
                    {
                        FillCookingFoodFromChests(player, switchCooking, allowance);
                        return true;
                    }
                }

                return false;
            }

            Fireplace? fireplace = targetGo.GetComponentInParent<Fireplace>();
            if (fireplace != null)
            {
                FillFireplaceFromChests(player, fireplace, allowance);
                return true;
            }

            CookingStation? cooking = targetGo.GetComponentInParent<CookingStation>();
            if (cooking != null && cooking.m_addFoodSwitch == null)
            {
                FillCookingFoodFromChests(player, cooking, allowance);
                return true;
            }

            Fermenter? fermenter = targetGo.GetComponentInParent<Fermenter>();
            if (fermenter != null)
            {
                FillFermenterFromChests(player, fermenter, allowance);
                return true;
            }

            return false;
        }

        private static void FillSmelterFuelFromChests(Player player, Smelter smelter, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(smelter);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(smelter.transform.position))
            {
                return;
            }

            if (smelter.m_maxFuel <= 0 || smelter.m_fuelItem == null)
            {
                return;
            }

            float currentFuel = zdo.GetFloat(ZDOVars.s_fuel);
            int missing = Mathf.Max(0, smelter.m_maxFuel - Mathf.CeilToInt(currentFuel));
            if (missing <= 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_itsfull");
                return;
            }

            string fuelSharedName = smelter.m_fuelItem.m_itemData.m_shared.m_name;
            int dispatched = DispatchSingleItemFill(
                player,
                smelter.transform.position,
                allowance,
                fuelSharedName,
                missing,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    int delivered = 0;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        int remainingFuelRoom = liveZdo != null
                            ? Mathf.Max(0, smelter.m_maxFuel - Mathf.CeilToInt(liveZdo.GetFloat(ZDOVars.s_fuel)) - delivered)
                            : 0;
                        int accept = Mathf.Min(spec.Amount, remainingFuelRoom);
                        for (int k = 0; k < accept; k++)
                        {
                            nview.InvokeRPC("RPC_AddFuel");
                        }
                        delivered += accept;

                        int leftover = spec.Amount - accept;
                        if (leftover > 0)
                        {
                            overflow.Add(spec.WithAmount(leftover));
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (delivered > 0)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, smelter.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Added {delivered} {LocalizeName(fuelSharedName)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_donthaveany " + fuelSharedName);
            }
        }

        private static void FillSmelterOreFromChests(Player player, Smelter smelter, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(smelter);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(smelter.transform.position))
            {
                return;
            }

            if (smelter.m_maxOre <= 0 || smelter.m_conversion.Count == 0)
            {
                return;
            }

            int queued = zdo.GetInt(ZDOVars.s_queued);
            int missing = Mathf.Max(0, smelter.m_maxOre - queued);
            if (missing <= 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_itsfull");
                return;
            }

            var validSharedToPrefab = new Dictionary<string, string>(smelter.m_conversion.Count, StringComparer.Ordinal);
            var orderedSharedNames = new List<string>(smelter.m_conversion.Count);
            for (int i = 0; i < smelter.m_conversion.Count; i++)
            {
                Smelter.ItemConversion conv = smelter.m_conversion[i];
                if (conv?.m_from == null)
                {
                    continue;
                }

                string shared = conv.m_from.m_itemData.m_shared.m_name;
                if (!validSharedToPrefab.ContainsKey(shared))
                {
                    validSharedToPrefab[shared] = conv.m_from.gameObject.name;
                    orderedSharedNames.Add(shared);
                }
            }

            if (orderedSharedNames.Count == 0)
            {
                return;
            }

            int dispatched = DispatchMultiItemFill(
                player,
                smelter.transform.position,
                allowance,
                orderedSharedNames,
                missing,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    int delivered = 0;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        string prefabName = !string.IsNullOrEmpty(spec.PrefabName)
                            ? spec.PrefabName
                            : (validSharedToPrefab.TryGetValue(spec.SharedName, out string? mapped) ? mapped : string.Empty);

                        if (string.IsNullOrEmpty(prefabName))
                        {
                            overflow.Add(spec);
                            continue;
                        }

                        int currentQueued = liveZdo != null ? liveZdo.GetInt(ZDOVars.s_queued) : smelter.m_maxOre;
                        int room = Mathf.Max(0, smelter.m_maxOre - currentQueued - delivered);
                        int accept = Mathf.Min(spec.Amount, room);

                        for (int k = 0; k < accept; k++)
                        {
                            nview.InvokeRPC("RPC_AddOre", prefabName, spec.Cheated);
                        }
                        delivered += accept;

                        int leftover = spec.Amount - accept;
                        if (leftover > 0)
                        {
                            overflow.Add(spec.WithAmount(leftover));
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (delivered > 0)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, smelter.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Loaded {delivered} item(s) into {LocalizeName(smelter.m_name)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_noprocessableitems");
            }
        }

        private static void FillFireplaceFromChests(Player player, Fireplace fireplace, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(fireplace);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(fireplace.transform.position))
            {
                return;
            }

            if (!fireplace.m_canRefill || fireplace.m_infiniteFuel || fireplace.m_fuelItem == null)
            {
                return;
            }

            float currentFuel = zdo.GetFloat(ZDOVars.s_fuel);
            int missing = Mathf.Max(0, (int)fireplace.m_maxFuel - Mathf.CeilToInt(currentFuel));
            if (missing <= 0)
            {
                player.Message(MessageHud.MessageType.Center, Localization.instance.Localize("$msg_cantaddmore", fireplace.m_fuelItem.m_itemData.m_shared.m_name));
                return;
            }

            string fuelSharedName = fireplace.m_fuelItem.m_itemData.m_shared.m_name;
            int dispatched = DispatchSingleItemFill(
                player,
                fireplace.transform.position,
                allowance,
                fuelSharedName,
                missing,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    int delivered = 0;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        int room = liveZdo != null
                            ? Mathf.Max(0, (int)fireplace.m_maxFuel - Mathf.CeilToInt(liveZdo.GetFloat(ZDOVars.s_fuel)) - delivered)
                            : 0;
                        int accept = Mathf.Min(spec.Amount, room);

                        for (int k = 0; k < accept; k++)
                        {
                            nview.InvokeRPC("RPC_AddFuel");
                        }
                        delivered += accept;

                        int leftover = spec.Amount - accept;
                        if (leftover > 0)
                        {
                            overflow.Add(spec.WithAmount(leftover));
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (delivered > 0)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, fireplace.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Added {delivered} {LocalizeName(fuelSharedName)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_outof " + fuelSharedName);
            }
        }

        private static void FillCookingFuelFromChests(Player player, CookingStation cooking, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(cooking);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(cooking.transform.position))
            {
                return;
            }

            if (!cooking.m_useFuel || cooking.m_fuelItem == null || cooking.m_maxFuel <= 0)
            {
                return;
            }

            float currentFuel = zdo.GetFloat(ZDOVars.s_fuel);
            int missing = Mathf.Max(0, cooking.m_maxFuel - Mathf.CeilToInt(currentFuel));
            if (missing <= 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_itsfull");
                return;
            }

            string fuelSharedName = cooking.m_fuelItem.m_itemData.m_shared.m_name;
            int dispatched = DispatchSingleItemFill(
                player,
                cooking.transform.position,
                allowance,
                fuelSharedName,
                missing,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    int delivered = 0;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        int room = liveZdo != null
                            ? Mathf.Max(0, cooking.m_maxFuel - Mathf.CeilToInt(liveZdo.GetFloat(ZDOVars.s_fuel)) - delivered)
                            : 0;
                        int accept = Mathf.Min(spec.Amount, room);

                        for (int k = 0; k < accept; k++)
                        {
                            nview.InvokeRPC("RPC_AddFuel");
                        }
                        delivered += accept;

                        int leftover = spec.Amount - accept;
                        if (leftover > 0)
                        {
                            overflow.Add(spec.WithAmount(leftover));
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (delivered > 0)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, cooking.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Added {delivered} {LocalizeName(fuelSharedName)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_donthaveany " + fuelSharedName);
            }
        }

        private static int CountFreeCookingSlots(ZDO zdo, int totalSlots)
        {
            int free = 0;
            for (int i = 0; i < totalSlots; i++)
            {
                if (string.IsNullOrEmpty(zdo.GetString("slot" + i)))
                {
                    free++;
                }
            }
            return free;
        }

        private static void FillCookingFoodFromChests(Player player, CookingStation cooking, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(cooking);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(cooking.transform.position))
            {
                return;
            }

            if (cooking.m_requireFire && CookingIsFireLitDelegate != null && !CookingIsFireLitDelegate(cooking))
            {
                player.Message(MessageHud.MessageType.Center, "$msg_needfire");
                return;
            }

            int totalSlots = cooking.m_slots != null ? cooking.m_slots.Length : 0;
            int freeSlots = CountFreeCookingSlots(zdo, totalSlots);
            if (freeSlots <= 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_nocookroom");
                return;
            }

            var validSharedToPrefab = new Dictionary<string, string>(cooking.m_conversion.Count, StringComparer.Ordinal);
            var orderedSharedNames = new List<string>(cooking.m_conversion.Count);
            for (int i = 0; i < cooking.m_conversion.Count; i++)
            {
                CookingStation.ItemConversion conv = cooking.m_conversion[i];
                if (conv?.m_from == null)
                {
                    continue;
                }

                string shared = conv.m_from.m_itemData.m_shared.m_name;
                if (!validSharedToPrefab.ContainsKey(shared))
                {
                    validSharedToPrefab[shared] = conv.m_from.gameObject.name;
                    orderedSharedNames.Add(shared);
                }
            }

            if (orderedSharedNames.Count == 0)
            {
                return;
            }

            int dispatched = DispatchMultiItemFill(
                player,
                cooking.transform.position,
                allowance,
                orderedSharedNames,
                freeSlots,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    int delivered = 0;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        string prefabName = !string.IsNullOrEmpty(spec.PrefabName)
                            ? spec.PrefabName
                            : (validSharedToPrefab.TryGetValue(spec.SharedName, out string? mapped) ? mapped : string.Empty);

                        if (string.IsNullOrEmpty(prefabName))
                        {
                            overflow.Add(spec);
                            continue;
                        }

                        int currentFree = liveZdo != null ? CountFreeCookingSlots(liveZdo, totalSlots) : 0;
                        int room = Mathf.Max(0, currentFree - delivered);
                        int accept = Mathf.Min(spec.Amount, room);

                        for (int k = 0; k < accept; k++)
                        {
                            nview.InvokeRPC("RPC_AddItem", prefabName, spec.Cheated);
                        }
                        delivered += accept;

                        int leftover = spec.Amount - accept;
                        if (leftover > 0)
                        {
                            overflow.Add(spec.WithAmount(leftover));
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (delivered > 0)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, cooking.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Added {delivered} item(s) to {LocalizeName(cooking.m_name)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, cooking.m_noCookableItemsMessage);
            }
        }

        private static void FillFermenterFromChests(Player player, Fermenter fermenter, FeatureAllowance allowance)
        {
            ZNetView? nview = GetNetView(fermenter);
            ZDO? zdo = nview?.GetZDO();
            if (nview == null || !nview.IsValid() || zdo == null || !PrivateArea.CheckAccess(fermenter.transform.position))
            {
                return;
            }

            FermenterUpdateCoverDelegate?.Invoke(fermenter, 0f, true);

            if (zdo.GetInt(ZDOVars.s_content) != 0)
            {
                return;
            }

            if (FermenterHasRoofRef != null && !FermenterHasRoofRef(fermenter))
            {
                player.Message(MessageHud.MessageType.Center, "$piece_fermenter_needroof");
                return;
            }

            if (FermenterExposedRef != null && FermenterExposedRef(fermenter))
            {
                player.Message(MessageHud.MessageType.Center, "$piece_fermenter_exposed");
                return;
            }

            var validSharedToPrefab = new Dictionary<string, string>(fermenter.m_conversion.Count, StringComparer.Ordinal);
            var orderedSharedNames = new List<string>(fermenter.m_conversion.Count);
            for (int i = 0; i < fermenter.m_conversion.Count; i++)
            {
                Fermenter.ItemConversion conv = fermenter.m_conversion[i];
                if (conv?.m_from == null)
                {
                    continue;
                }

                string shared = conv.m_from.m_itemData.m_shared.m_name;
                if (!validSharedToPrefab.ContainsKey(shared))
                {
                    validSharedToPrefab[shared] = conv.m_from.gameObject.name;
                    orderedSharedNames.Add(shared);
                }
            }

            if (orderedSharedNames.Count == 0)
            {
                return;
            }

            int dispatched = DispatchMultiItemFill(
                player,
                fermenter.transform.position,
                allowance,
                orderedSharedNames,
                1,
                payloads =>
                {
                    if (nview == null || !nview || !nview.IsValid())
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, payloads);
                        return;
                    }

                    ZDO? liveZdo = nview.GetZDO();
                    bool added = false;
                    var overflow = new List<TxItemSpec>();

                    for (int i = 0; i < payloads.Count; i++)
                    {
                        TxItemSpec spec = payloads[i];
                        string prefabName = !string.IsNullOrEmpty(spec.PrefabName)
                            ? spec.PrefabName
                            : (validSharedToPrefab.TryGetValue(spec.SharedName, out string? mapped) ? mapped : string.Empty);

                        if (!added && !string.IsNullOrEmpty(prefabName) && liveZdo != null && liveZdo.GetInt(ZDOVars.s_content) == 0)
                        {
                            nview.InvokeRPC("RPC_AddItem", prefabName.GetStableHashCode(), spec.Cheated);
                            added = true;

                            if (spec.Amount > 1)
                            {
                                overflow.Add(spec.WithAmount(spec.Amount - 1));
                            }
                        }
                        else
                        {
                            overflow.Add(spec);
                        }
                    }

                    if (overflow.Count > 0)
                    {
                        ContainerTransactionService.GiveItemsToPlayer(player, overflow);
                    }

                    if (added)
                    {
                        DoInteractAnimationDelegate?.Invoke(player, fermenter.gameObject);
                        player.Message(MessageHud.MessageType.Center, $"Added item to {LocalizeName(fermenter.m_name)}");
                    }
                });

            if (dispatched == 0)
            {
                player.Message(MessageHud.MessageType.Center, "$msg_noprocessableitems");
            }
        }

        internal static int DispatchSingleItemFill(
            Player player,
            Vector3 stationPos,
            FeatureAllowance allowance,
            string sharedName,
            int needed,
            Action<List<TxItemSpec>> onWithdrawn)
        {
            return DispatchMultiItemFill(player, stationPos, allowance, new[] { sharedName }, needed, onWithdrawn);
        }

        private static int DispatchMultiItemFill(
            Player player,
            Vector3 stationPos,
            FeatureAllowance allowance,
            IReadOnlyList<string> allowedSharedNames,
            int needed,
            Action<List<TxItemSpec>> onWithdrawn)
        {
            if (needed <= 0 || allowedSharedNames.Count == 0)
            {
                return 0;
            }

            ContainerRegistry.QueryAccessibleContainers(player, stationPos, allowance.Range, allowance.AllowVehicles, ContainerBuffer);
            if (ContainerBuffer.Count == 0)
            {
                return 0;
            }

            int remaining = needed;
            int totalDispatched = 0;

            for (int c = 0; c < ContainerBuffer.Count && remaining > 0; c++)
            {
                Container chest = ContainerBuffer[c];
                var specsForChest = new List<TxItemSpec>();

                for (int s = 0; s < allowedSharedNames.Count && remaining > 0; s++)
                {
                    string sharedName = allowedSharedNames[s];
                    int avail = ContainerTransactionService.GetAvailableCount(chest, sharedName, quality: -1, allowance.LeaveOneInChest);
                    if (avail <= 0)
                    {
                        continue;
                    }

                    int take = Mathf.Min(remaining, avail);
                    remaining -= take;
                    totalDispatched += take;

                    specsForChest.Add(new TxItemSpec
                    {
                        PrefabName = string.Empty,
                        SharedName = sharedName,
                        Amount = take,
                        Quality = -1,
                        CrafterName = string.Empty
                    });
                }

                if (specsForChest.Count > 0)
                {
                    ContainerTransactionService.WithdrawForCallback(
                        player,
                        chest,
                        specsForChest,
                        allowance.Range,
                        allowance.AllowVehicles,
                        allowance.LeaveOneInChest,
                        onWithdrawn);
                }
            }

            ContainerBuffer.Clear();
            return totalDispatched;
        }

        [HarmonyPatch(typeof(Player), "Interact")]
        internal static class PlayerInteractPatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Player __instance, GameObject go, bool hold, bool __runOriginal)
            {
                if (!__runOriginal)
                {
                    return false;
                }

                if (__instance == null || __instance != Player.m_localPlayer || go == null)
                {
                    return true;
                }

                if (__instance.InAttack() || __instance.InDodge())
                {
                    return true;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.StationQuickFill, __instance, go.transform.position);
                if (!allowance.Allowed)
                {
                    return true;
                }

                if (!hold && IsChestFillModifierHeld())
                {
                    if (HandleChestFill(__instance, go, allowance))
                    {
                        return false;
                    }
                    return true;
                }

                if (hold && !IsChestFillModifierHeld())
                {
                    if (HandleRapidLoad(__instance, go))
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
