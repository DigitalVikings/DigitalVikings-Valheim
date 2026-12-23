using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using VikingQoL.API;
using VikingQoL.Configuration;

namespace VikingQoL.Features
{
    public static class DeconstructVehiclesModule
    {
        private static readonly AccessTools.FieldRef<Player, int> RemoveRayMaskRef =
            AccessTools.FieldRefAccess<Player, int>("m_removeRayMask");

        private static readonly AccessTools.FieldRef<Player, Transform> EyeRef =
            AccessTools.FieldRefAccess<Player, Transform>("m_eye");

        private static readonly AccessTools.FieldRef<Player, float> MaxPlaceDistanceRef =
            AccessTools.FieldRefAccess<Player, float>("m_maxPlaceDistance");

        private static readonly AccessTools.FieldRef<Player, EffectList> RemoveEffectsRef =
            AccessTools.FieldRefAccess<Player, EffectList>("m_removeEffects");

        private static readonly AccessTools.FieldRef<Player, ZSyncAnimation> ZAnimRef =
            AccessTools.FieldRefAccess<Player, ZSyncAnimation>("m_zanim");

        private static readonly MethodInfo? FaceLookDirectionMethod =
            AccessTools.Method(typeof(Character), "FaceLookDirection");

        private static readonly MethodInfo? GetRightItemMethod =
            AccessTools.Method(typeof(Humanoid), "GetRightItem");

        private static void RefundResourcesToPlayer(Player player, Piece piece, ZNetView nview)
        {
            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey()))
            {
                return;
            }

            if (piece.m_resources == null || piece.m_resources.Length == 0)
            {
                return;
            }

            Inventory? inventory = player.GetInventory();
            bool isPlacedByPlayer = piece.IsPlacedByPlayer();
            bool isCheated = !PlayerProfile.s_bypassCheatChecks && nview.GetZDO().GetBool("cheated", false);
            Vector3 dropPos = player.transform.position + Vector3.up * 0.5f;

            for (int i = 0; i < piece.m_resources.Length; i++)
            {
                Piece.Requirement requirement = piece.m_resources[i];
                if (requirement.m_resItem == null || !requirement.m_recover)
                {
                    continue;
                }

                string prefabName = Utils.GetPrefabName(requirement.m_resItem.name);
                GameObject? itemPrefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
                if (itemPrefab == null)
                {
                    continue;
                }

                int remaining = requirement.m_amount;
                if (!isPlacedByPlayer)
                {
                    remaining = Mathf.Max(1, remaining / 3);
                }

                if (remaining <= 0)
                {
                    continue;
                }

                ItemDrop? prefabDrop = itemPrefab.GetComponent<ItemDrop>();
                if (prefabDrop?.m_itemData == null)
                {
                    continue;
                }

                int maxStack = Mathf.Max(1, prefabDrop.m_itemData.m_shared.m_maxStackSize);
                while (remaining > 0)
                {
                    int stack = Mathf.Min(remaining, maxStack);
                    remaining -= stack;

                    ItemDrop.ItemData itemData = prefabDrop.m_itemData.Clone();
                    itemData.m_dropPrefab = itemPrefab;
                    itemData.m_stack = stack;
                    if (isCheated)
                    {
                        itemData.m_cheated = true;
                    }

                    if (inventory != null && inventory.AddItem(itemData))
                    {
                        continue;
                    }

                    ItemDrop dropped = UnityEngine.Object.Instantiate(itemPrefab, dropPos, Quaternion.identity).GetComponent<ItemDrop>();
                    dropped.SetStack(stack);
                    ItemDrop.OnCreateNew(dropped);
                    if (isCheated)
                    {
                        dropped.m_itemData.m_cheated = true;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(Player), "RemovePiece")]
        internal static class PlayerRemovePiecePatch
        {
            [HarmonyPrefix]
            private static bool Prefix(Player __instance, bool __runOriginal, ref bool __result)
            {
                if (!__runOriginal || __instance == null || __instance != Player.m_localPlayer)
                {
                    return true;
                }

                if (!FeatureGate.Evaluate(QoLFeature.DeconstructVehicles, __instance, __instance.transform.position).Allowed)
                {
                    return true;
                }

                if (GameCamera.instance == null)
                {
                    return true;
                }

                Transform eye = EyeRef(__instance);
                if (eye == null)
                {
                    return true;
                }

                if (!Physics.Raycast(
                        GameCamera.instance.transform.position,
                        GameCamera.instance.transform.forward,
                        out RaycastHit hitInfo,
                        50f,
                        RemoveRayMaskRef(__instance))
                    || Vector3.Distance(hitInfo.point, eye.position) >= MaxPlaceDistanceRef(__instance))
                {
                    return true;
                }

                Piece? piece = hitInfo.collider.GetComponentInParent<Piece>();
                if (piece == null)
                {
                    return true;
                }

                // Only intercept ships and carts that vanilla blocks from hammer removal.
                if (piece.m_canBeRemoved)
                {
                    return true;
                }

                bool isVehicle = piece.GetComponent<Ship>() != null || piece.GetComponent<Vagon>() != null;
                if (!isVehicle)
                {
                    return true;
                }

                if (Location.IsInsideNoBuildLocation(piece.transform.position))
                {
                    __instance.Message(MessageHud.MessageType.Center, "$msg_nobuildzone");
                    __result = false;
                    return false;
                }

                if (!PrivateArea.CheckAccess(piece.transform.position))
                {
                    __instance.Message(MessageHud.MessageType.Center, "$msg_privatezone");
                    __result = false;
                    return false;
                }

                ZNetView? nview = piece.GetComponent<ZNetView>();
                if (nview == null || !nview.IsValid())
                {
                    __result = false;
                    return false;
                }

                if (!piece.CanBeRemoved())
                {
                    __instance.Message(MessageHud.MessageType.Center, "$msg_cantremovenow");
                    __result = false;
                    return false;
                }

                // Container.CanBeRemoved() only blocks PrivacySetting.Private containers in vanilla,
                // so public ship and cart containers must be checked explicitly to avoid destroying cargo.
                Container[] containers = piece.GetComponentsInChildren<Container>(true);
                for (int i = 0; i < containers.Length; i++)
                {
                    Container container = containers[i];
                    if (container == null)
                    {
                        continue;
                    }

                    Inventory? containerInv = container.GetInventory();
                    if (containerInv != null && containerInv.NrOfItems() > 0)
                    {
                        __instance.Message(MessageHud.MessageType.Center, "Empty the cargo before deconstructing!");
                        __result = false;
                        return false;
                    }

                    if (container.IsInUse())
                    {
                        __instance.Message(MessageHud.MessageType.Center, "$msg_cantremovenow");
                        __result = false;
                        return false;
                    }
                }

                Vagon? vagon = piece.GetComponent<Vagon>();
                if (vagon != null && vagon.IsAttached())
                {
                    __instance.Message(MessageHud.MessageType.Center, "$msg_cantremovenow");
                    __result = false;
                    return false;
                }

                Ship? ship = piece.GetComponent<Ship>();
                if (ship != null && !ship.CanBeRemoved())
                {
                    __instance.Message(MessageHud.MessageType.Center, "$msg_cantremovenow");
                    __result = false;
                    return false;
                }

                piece.GetComponent<IRemoved>()?.OnRemoved();
                nview.ClaimOwnership();
                RefundResourcesToPlayer(__instance, piece, nview);

                ZDOID playerZdoid = __instance.GetZDOID();
                piece.m_placeEffect?.Create(piece.transform.position, piece.transform.rotation, piece.gameObject.transform, 1f, -1, playerZdoid);
                RemoveEffectsRef(__instance)?.Create(piece.transform.position, Quaternion.identity, null, 1f, -1, playerZdoid);

                ZNetScene.instance.Destroy(piece.gameObject);

                ItemDrop.ItemData? rightItem = GetRightItemMethod?.Invoke(__instance, Array.Empty<object>()) as ItemDrop.ItemData;
                if (rightItem != null)
                {
                    FaceLookDirectionMethod?.Invoke(__instance, Array.Empty<object>());
                    ZSyncAnimation zanim = ZAnimRef(__instance);
                    if (zanim != null && rightItem.m_shared?.m_attack != null)
                    {
                        zanim.SetTrigger(rightItem.m_shared.m_attack.m_attackAnimation);
                    }
                }

                __result = true;
                return false;
            }
        }
    }
}
