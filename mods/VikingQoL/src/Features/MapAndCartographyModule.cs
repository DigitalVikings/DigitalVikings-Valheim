using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class MapAndCartographyModule
    {
        private static readonly AccessTools.FieldRef<Minimap, List<Minimap.PinData>>? MinimapPinsRef =
            CreateMinimapPinsRef();

        private static readonly Func<MapTable, Switch, Humanoid, ItemDrop.ItemData, bool>? MapTableOnWriteDelegate =
            CreateMapTableOnWriteDelegate();

        private static bool _isSyncingMapTable;

        private static AccessTools.FieldRef<Minimap, List<Minimap.PinData>>? CreateMinimapPinsRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Minimap), "m_pins");
            return f != null ? AccessTools.FieldRefAccess<Minimap, List<Minimap.PinData>>("m_pins") : null;
        }

        private static Func<MapTable, Switch, Humanoid, ItemDrop.ItemData, bool>? CreateMapTableOnWriteDelegate()
        {
            MethodInfo? m = AccessTools.Method(typeof(MapTable), "OnWrite",
                new[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData) });
            return m != null
                ? (Func<MapTable, Switch, Humanoid, ItemDrop.ItemData, bool>)Delegate.CreateDelegate(
                    typeof(Func<MapTable, Switch, Humanoid, ItemDrop.ItemData, bool>), m)
                : null;
        }

        public static void ResetState()
        {
            _isSyncingMapTable = false;
        }

        private static string LocalizeClean(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            string text = Localization.instance != null ? Localization.instance.Localize(raw) : raw;
            return text.Trim();
        }

        private static bool HasNearbyMatchingPin(Vector3 pos, Minimap.PinType type, string name, float radius)
        {
            if (Minimap.instance == null || MinimapPinsRef == null)
            {
                return false;
            }

            List<Minimap.PinData> pins = MinimapPinsRef(Minimap.instance);
            if (pins == null)
            {
                return false;
            }

            for (int i = 0; i < pins.Count; i++)
            {
                Minimap.PinData pin = pins[i];
                if (!pin.m_save)
                {
                    continue;
                }

                if (Utils.DistanceXZ(pos, pin.m_pos) > radius)
                {
                    continue;
                }

                if (pin.m_type == type)
                {
                    return true;
                }

                if (!string.IsNullOrEmpty(name) && string.Equals(pin.m_name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryAddSmartPin(Player player, Vector3 pos, Minimap.PinType type, string name, bool notifyOnDuplicate)
        {
            if (Minimap.instance == null)
            {
                return false;
            }

            float dedupRadius = Mathf.Clamp(ModConfig.PinDeduplicationRadius.Value, 4f, 50f);
            if (HasNearbyMatchingPin(pos, type, name, dedupRadius))
            {
                if (notifyOnDuplicate)
                {
                    player.Message(MessageHud.MessageType.TopLeft, $"Pin '{name}' already exists nearby.");
                }
                return false;
            }

            Minimap.instance.AddPin(pos, type, name, save: true, isChecked: false);
            player.Message(MessageHud.MessageType.TopLeft, $"Pinned '{name}' on map.");
            return true;
        }

        private static bool TryResolveInteractPin(
            GameObject target,
            bool isAutoInteract,
            out Vector3 pinPos,
            out Minimap.PinType pinType,
            out string pinName)
        {
            pinPos = target.transform.position;
            pinType = Minimap.PinType.Icon3;
            pinName = string.Empty;

            Teleport? dungeonTeleport = target.GetComponentInParent<Teleport>();
            if (dungeonTeleport != null)
            {
                pinPos = dungeonTeleport.transform.position;
                pinType = Minimap.PinType.Icon4;
                string label = LocalizeClean(dungeonTeleport.m_enterText);
                pinName = string.IsNullOrEmpty(label) ? "Crypt" : label;
                return true;
            }

            TeleportWorld? portal = target.GetComponentInParent<TeleportWorld>();
            if (portal != null)
            {
                pinPos = portal.transform.position;
                pinType = Minimap.PinType.Icon3;
                string tag = portal.GetText().Trim();
                pinName = string.IsNullOrEmpty(tag) ? "Portal" : tag;
                return true;
            }

            CraftingStation? station = target.GetComponentInParent<CraftingStation>();
            if (station != null)
            {
                pinPos = station.transform.position;
                pinType = Minimap.PinType.Icon2;
                pinName = LocalizeClean(station.m_name);
                if (string.IsNullOrEmpty(pinName))
                {
                    pinName = "Station";
                }
                return true;
            }

            Pickable? pickable = target.GetComponentInParent<Pickable>();
            if (pickable != null)
            {
                if (isAutoInteract && pickable.m_respawnTimeMinutes <= 0f)
                {
                    return false;
                }

                pinPos = pickable.transform.position;
                pinType = Minimap.PinType.Icon3;
                pinName = LocalizeClean(pickable.GetHoverName());
                if (string.IsNullOrEmpty(pinName))
                {
                    pinName = "Resource";
                }
                return true;
            }

            if (isAutoInteract)
            {
                return false;
            }

            MineRock5? mineRock5 = target.GetComponentInParent<MineRock5>();
            if (mineRock5 != null)
            {
                pinPos = mineRock5.transform.position;
                pinType = Minimap.PinType.Icon3;
                pinName = LocalizeClean(mineRock5.m_name);
                if (string.IsNullOrEmpty(pinName))
                {
                    pinName = "Ore";
                }
                return true;
            }

            MineRock? mineRock = target.GetComponentInParent<MineRock>();
            if (mineRock != null)
            {
                pinPos = mineRock.transform.position;
                pinType = Minimap.PinType.Icon3;
                pinName = LocalizeClean(mineRock.m_name);
                if (string.IsNullOrEmpty(pinName))
                {
                    pinName = "Ore";
                }
                return true;
            }

            Bed? bed = target.GetComponentInParent<Bed>();
            if (bed != null)
            {
                pinPos = bed.transform.position;
                pinType = Minimap.PinType.Icon1;
                pinName = "Bed";
                return true;
            }

            return false;
        }

        private static bool IsTextInputOrMenuBlocking()
        {
            return (Chat.instance != null && Chat.instance.HasFocus())
                || Console.IsVisible()
                || TextInput.IsVisible()
                || Menu.IsVisible()
                || InventoryGui.IsVisible()
                || Minimap.InTextInput();
        }

        [HarmonyPatch(typeof(MapTable), "OnRead", new[] { typeof(Switch), typeof(Humanoid), typeof(ItemDrop.ItemData), typeof(bool) })]
        internal static class MapTableOnReadPatch
        {
            [HarmonyPostfix]
            private static void Postfix(MapTable __instance, Switch caller, Humanoid user, ItemDrop.ItemData item, bool showMessage)
            {
                if (_isSyncingMapTable || !showMessage || item != null || __instance == null || !__instance)
                {
                    return;
                }

                if (!ModConfig.CartographyAutoReadAndWrite.Value || MapTableOnWriteDelegate == null)
                {
                    return;
                }

                if (user is not Player player || player != Player.m_localPlayer)
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.MapAndCartography, player, __instance.transform.position).Allowed)
                {
                    return;
                }

                if (!PrivateArea.CheckAccess(__instance.transform.position, 0f, false))
                {
                    return;
                }

                _isSyncingMapTable = true;
                try
                {
                    MapTableOnWriteDelegate(__instance, caller, user, null!);
                }
                finally
                {
                    _isSyncingMapTable = false;
                }
            }
        }

        [HarmonyPatch(typeof(Player), "Interact")]
        internal static class PlayerInteractPinPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance, GameObject go, bool hold)
            {
                if (hold || __instance == null || __instance != Player.m_localPlayer || go == null)
                {
                    return;
                }

                if (!ModConfig.AutoPinOnInteract.Value || __instance.InInterior())
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.MapAndCartography, __instance, go.transform.position).Allowed)
                {
                    return;
                }

                if (TryResolveInteractPin(go, isAutoInteract: true, out Vector3 pinPos, out Minimap.PinType pinType, out string pinName))
                {
                    TryAddSmartPin(__instance, pinPos, pinType, pinName, notifyOnDuplicate: false);
                }
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdateQuickPinPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (__instance == null || __instance != Player.m_localPlayer || __instance.IsDead())
                {
                    return;
                }

                KeyboardShortcut shortcut = ModConfig.QuickPinHotkey.Value;
                if (shortcut.MainKey == KeyCode.None || !shortcut.IsDown() || IsTextInputOrMenuBlocking())
                {
                    return;
                }

                if (!FeatureGate.Evaluate(QoLFeature.MapAndCartography, __instance, __instance.transform.position).Allowed)
                {
                    return;
                }

                GameObject? hoverObj = __instance.GetHoverObject();
                if (hoverObj != null && TryResolveInteractPin(hoverObj, isAutoInteract: false, out Vector3 pinPos, out Minimap.PinType pinType, out string pinName))
                {
                    TryAddSmartPin(__instance, pinPos, pinType, pinName, notifyOnDuplicate: true);
                    return;
                }

                if (__instance.InInterior())
                {
                    return;
                }

                TryAddSmartPin(__instance, __instance.transform.position, Minimap.PinType.Icon3, "POI", notifyOnDuplicate: true);
            }
        }
    }
}
