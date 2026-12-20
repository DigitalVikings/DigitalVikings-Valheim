using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using VikingQoL.API;
using VikingQoL.Configuration;
using VikingQoL.Core;

namespace VikingQoL.Features
{
    public static class VehicleUnloadModule
    {
        private static readonly Func<Player, bool>? TakeInputDelegate = CreateTakeInputDelegate();
        private static readonly List<Container> DestBuffer = new List<Container>(32);
        private static readonly List<Container> NearbyVehicleBuffer = new List<Container>(8);

        private static Button? _unloadButton;

        private static Func<Player, bool>? CreateTakeInputDelegate()
        {
            MethodInfo? method = AccessTools.Method(typeof(Player), "TakeInput");
            return method != null
                ? (Func<Player, bool>)Delegate.CreateDelegate(typeof(Func<Player, bool>), method)
                : null;
        }

        public static void EnsureButtonsCreated(InventoryGui gui)
        {
            if (gui == null || !gui || _unloadButton != null || gui.m_container == null)
            {
                return;
            }

            _unloadButton = InventoryUiHelper.CreateActionButton(
                gui,
                gui.m_container,
                "VQoL_UnloadVehicleButton",
                "Unload Vehicle",
                new Vector2(196f, -32f),
                118f,
                () => TryUnloadVehicle(Player.m_localPlayer));
        }

        public static void RefreshButtons()
        {
            Player? player = Player.m_localPlayer;
            Container? open = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            bool isVehicleOpen = open != null && ContainerRegistry.IsVehicleContainer(open);
            bool allowed = player != null
                && ModConfig.ShowInventoryButtons.Value
                && isVehicleOpen
                && FeatureGate.Evaluate(QoLFeature.VehicleUnload, player, player.transform.position).Allowed;

            if (allowed && InventoryGui.instance != null)
            {
                EnsureButtonsCreated(InventoryGui.instance);
            }

            if (_unloadButton != null)
            {
                _unloadButton.gameObject.SetActive(allowed);
            }
        }

        public static void DestroyButtons()
        {
            if (_unloadButton != null)
            {
                UnityEngine.Object.Destroy(_unloadButton.gameObject);
                _unloadButton = null;
            }
        }

        private static Container? FindTargetVehicleContainer(Player player)
        {
            Container? open = InventoryUiHelper.GetOpenContainer(InventoryGui.instance);
            if (open != null && ContainerRegistry.IsVehicleContainer(open))
            {
                return open;
            }

            GameObject? hover = player.GetHoverObject();
            if (hover != null)
            {
                Container? hovered = hover.GetComponentInParent<Container>();
                if (hovered != null
                    && ContainerRegistry.IsVehicleContainer(hovered)
                    && ContainerRegistry.IsValidStorageContainer(hovered, allowVehicles: true)
                    && ContainerRegistry.CheckContainerAccess(hovered, player.GetPlayerID()))
                {
                    return hovered;
                }
            }

            ContainerRegistry.QueryAccessibleContainers(
                player,
                player.transform.position,
                4.5f,
                allowVehicles: true,
                NearbyVehicleBuffer,
                respectIgnoreTags: false);

            for (int i = 0; i < NearbyVehicleBuffer.Count; i++)
            {
                Container c = NearbyVehicleBuffer[i];
                if (ContainerRegistry.IsVehicleContainer(c))
                {
                    return c;
                }
            }

            return null;
        }

        public static void TryUnloadVehicle(Player? player)
        {
            if (player == null || !player)
            {
                return;
            }

            FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.VehicleUnload, player, player.transform.position);
            if (!allowance.Allowed)
            {
                return;
            }

            Container? vehicle = FindTargetVehicleContainer(player);
            if (vehicle == null)
            {
                player.Message(MessageHud.MessageType.TopLeft, "No cart or ship container nearby.");
                return;
            }

            if (!ContainerRegistry.CheckContainerAccess(vehicle, player.GetPlayerID()))
            {
                player.Message(MessageHud.MessageType.TopLeft, "You do not have access to this vehicle.");
                return;
            }

            ContainerRegistry.QueryAccessibleContainers(
                player,
                player.transform.position,
                allowance.Range,
                allowVehicles: false,
                DestBuffer,
                respectIgnoreTags: true);

            if (DestBuffer.Count == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, "No nearby storage chests in range.");
                return;
            }

            int result = ContainerTransactionService.UnloadVehicleToContainers(
                player,
                vehicle,
                DestBuffer,
                allowance.Range,
                onAsyncCompleted: remoteMoved =>
                {
                    if (player == null || !player)
                    {
                        return;
                    }

                    if (remoteMoved > 0)
                    {
                        player.Message(MessageHud.MessageType.TopLeft, $"Unloaded {remoteMoved} item(s) into nearby chests.");
                        if (InventoryGui.instance != null)
                        {
                            InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
                        }
                    }
                    else
                    {
                        player.Message(MessageHud.MessageType.TopLeft, "No matching items to unload.");
                    }
                });

            if (result > 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, $"Unloaded {result} item(s) into nearby chests.");
                if (InventoryGui.instance != null)
                {
                    InventoryGui.instance.m_moveItemEffects.Create(player.transform.position, Quaternion.identity);
                }
            }
            else if (result == 0)
            {
                player.Message(MessageHud.MessageType.TopLeft, "No matching items to unload.");
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Awake")]
        internal static class InventoryGuiAwakePatch
        {
            [HarmonyPostfix]
            private static void Postfix(InventoryGui __instance)
            {
                DestroyButtons();
                EnsureButtonsCreated(__instance);
                RefreshButtons();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show))]
        internal static class InventoryGuiShowPatch
        {
            [HarmonyPostfix]
            private static void Postfix()
            {
                RefreshButtons();
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdateHotkeyPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (__instance != Player.m_localPlayer)
                {
                    return;
                }

                KeyboardShortcut unloadKey = ModConfig.UnloadVehicleHotkey.Value;
                if (unloadKey.MainKey == KeyCode.None || !unloadKey.IsDown())
                {
                    return;
                }

                if ((Chat.instance != null && Chat.instance.HasFocus()) || RecipeSearchModule.IsSearchFocused())
                {
                    return;
                }

                if (Console.IsVisible() || TextInput.IsVisible() || Menu.IsVisible())
                {
                    return;
                }

                bool canTrigger = InventoryGui.IsVisible()
                    || (TakeInputDelegate != null && TakeInputDelegate(__instance));
                if (!canTrigger)
                {
                    return;
                }

                TryUnloadVehicle(__instance);
            }
        }
    }
}
