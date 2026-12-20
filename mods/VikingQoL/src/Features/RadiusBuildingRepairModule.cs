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
    public static class RadiusBuildingRepairModule
    {
        private struct RepairedHighlight
        {
            public WearNTear Target;
            public float ExpiresAt;
        }

        private const int MaxPlaceEffectsPerSweep = 4;
        private const float RepairHighlightDuration = 0.85f;
        private static readonly List<WearNTear> DamagedBuffer = new List<WearNTear>(64);
        private static readonly List<RepairedHighlight> ActiveHighlights = new List<RepairedHighlight>(32);

        private static readonly AccessTools.FieldRef<Player, ZSyncAnimation>? ZAnimRef = CreateZAnimRef();

        private static AccessTools.FieldRef<Player, ZSyncAnimation>? CreateZAnimRef()
        {
            FieldInfo? f = AccessTools.Field(typeof(Player), "m_zanim");
            return f != null ? AccessTools.FieldRefAccess<Player, ZSyncAnimation>("m_zanim") : null;
        }

        private static bool HasCraftingStationForPiece(Player player, Piece? piece)
        {
            if (piece is null || !piece || player.NoCostCheat())
            {
                return true;
            }

            CraftingStation? station = piece.m_craftingStation;
            if (station is null || !station)
            {
                return true;
            }

            if (ZoneSystem.instance != null && ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoWorkbench))
            {
                return true;
            }

            return CraftingStation.HaveBuildStationInRange(station.m_name, player.transform.position);
        }

        public static void ClearAllHighlights()
        {
            if (MaterialMan.instance != null)
            {
                for (int i = 0; i < ActiveHighlights.Count; i++)
                {
                    WearNTear wnt = ActiveHighlights[i].Target;
                    if (wnt != null && wnt)
                    {
                        MaterialMan.instance.ResetValue(wnt.gameObject, ShaderProps._EmissionColor);
                        MaterialMan.instance.ResetValue(wnt.gameObject, ShaderProps._Color);
                    }
                }
            }

            ActiveHighlights.Clear();
        }

        private static void AddRepairHighlight(WearNTear wnt)
        {
            if (wnt == null || !wnt || MaterialMan.instance == null)
            {
                return;
            }

            float expiresAt = Time.realtimeSinceStartup + RepairHighlightDuration;
            for (int i = 0; i < ActiveHighlights.Count; i++)
            {
                if (ActiveHighlights[i].Target == wnt)
                {
                    RepairedHighlight updated = ActiveHighlights[i];
                    updated.ExpiresAt = expiresAt;
                    ActiveHighlights[i] = updated;
                    return;
                }
            }

            ActiveHighlights.Add(new RepairedHighlight
            {
                Target = wnt,
                ExpiresAt = expiresAt
            });

            Color glow = new Color(0.25f, 1.0f, 0.45f);
            MaterialMan.instance.SetValue(wnt.gameObject, ShaderProps._EmissionColor, glow * 0.55f);
            MaterialMan.instance.SetValue(wnt.gameObject, ShaderProps._Color, Color.Lerp(Color.white, glow, 0.35f));
        }

        [HarmonyPatch(typeof(Player), "Repair")]
        internal static class PlayerRepairPatch
        {
            [HarmonyPrefix]
            private static void Prefix(Player __instance, out WearNTear? __state)
            {
                __state = null;
                if (__instance == null || __instance != Player.m_localPlayer || !__instance.InPlaceMode())
                {
                    return;
                }

                Piece? hoveringPiece = __instance.GetHoveringPiece();
                if (hoveringPiece != null && hoveringPiece)
                {
                    WearNTear? wnt = hoveringPiece.GetComponent<WearNTear>();
                    if (wnt != null && wnt && wnt.GetHealthPercentage() < 0.999f)
                    {
                        __state = wnt;
                    }
                }
            }

            [HarmonyPostfix]
            private static void Postfix(Player __instance, ItemDrop.ItemData toolItem, WearNTear? __state)
            {
                if (__instance == null || __instance != Player.m_localPlayer || toolItem == null || !__instance.InPlaceMode())
                {
                    return;
                }

                if (__state != null && __state && __state.GetHealthPercentage() >= 0.999f)
                {
                    AddRepairHighlight(__state);
                }

                if (!ModConfig.IsShortcutHeld(ModConfig.RadiusRepairShortcut.Value, ModConfig.RadiusRepairRequireModifier.Value))
                {
                    return;
                }

                Piece? hoveringPiece = __instance.GetHoveringPiece();
                if (hoveringPiece == null || !hoveringPiece)
                {
                    return;
                }

                if (!PrivateArea.CheckAccess(hoveringPiece.transform.position, 0f, false))
                {
                    return;
                }

                if (!HasCraftingStationForPiece(__instance, hoveringPiece))
                {
                    return;
                }

                FeatureAllowance allowance = FeatureGate.Evaluate(QoLFeature.RadiusBuildingRepair, __instance, hoveringPiece.transform.position);
                if (!allowance.Allowed)
                {
                    return;
                }

                float radius = Mathf.Clamp(allowance.Range, 2f, 30f);
                Vector3 origin = hoveringPiece.transform.position;

                PieceRepairRegistry.QueryDamagedInRadius(origin, radius, DamagedBuffer);
                if (DamagedBuffer.Count == 0)
                {
                    return;
                }

                DamagedBuffer.Sort((a, b) =>
                {
                    float da = (a.transform.position - origin).sqrMagnitude;
                    float db = (b.transform.position - origin).sqrMagnitude;
                    return da.CompareTo(db);
                });

                bool usesDurability = toolItem.m_shared.m_useDurability;
                float drainPerPiece = usesDurability ? toolItem.m_shared.m_useDurabilityDrain * Game.m_durabilityRate : 0f;

                int repairedCount = 0;
                int effectCount = 0;

                for (int i = 0; i < DamagedBuffer.Count; i++)
                {
                    if (drainPerPiece > 0f && toolItem.m_durability <= 0f)
                    {
                        break;
                    }

                    WearNTear wnt = DamagedBuffer[i];
                    if (wnt == null || !wnt || wnt.gameObject == hoveringPiece.gameObject)
                    {
                        continue;
                    }

                    Vector3 piecePos = wnt.transform.position;
                    if (!PrivateArea.CheckAccess(piecePos, 0f, false))
                    {
                        continue;
                    }

                    Piece? piece = wnt.GetComponent<Piece>();
                    if (!HasCraftingStationForPiece(__instance, piece))
                    {
                        continue;
                    }

                    if (!wnt.Repair())
                    {
                        continue;
                    }

                    repairedCount++;
                    AddRepairHighlight(wnt);

                    if (drainPerPiece > 0f)
                    {
                        toolItem.m_durability = Mathf.Max(0f, toolItem.m_durability - drainPerPiece);
                    }

                    if (piece != null && effectCount < MaxPlaceEffectsPerSweep)
                    {
                        piece.m_placeEffect.Create(piecePos, wnt.transform.rotation, null, 1f, -1, __instance.GetZDOID());
                        effectCount++;
                    }
                }

                DamagedBuffer.Clear();

                if (repairedCount > 0)
                {
                    if (ZAnimRef != null && !string.IsNullOrEmpty(toolItem.m_shared.m_attack.m_attackAnimation))
                    {
                        ZSyncAnimation zanim = ZAnimRef(__instance);
                        zanim?.SetTrigger(toolItem.m_shared.m_attack.m_attackAnimation);
                    }

                    __instance.Message(MessageHud.MessageType.TopLeft, $"Repaired {repairedCount} nearby piece(s).");
                }
            }
        }

        [HarmonyPatch(typeof(Player), "Update")]
        internal static class PlayerUpdateHighlightPatch
        {
            [HarmonyPostfix]
            private static void Postfix(Player __instance)
            {
                if (ActiveHighlights.Count == 0 || __instance == null || __instance != Player.m_localPlayer)
                {
                    return;
                }

                MaterialMan? matMan = MaterialMan.instance;
                if (matMan == null)
                {
                    return;
                }

                float now = Time.realtimeSinceStartup;
                Color glow = new Color(0.25f, 1.0f, 0.45f);

                for (int i = ActiveHighlights.Count - 1; i >= 0; i--)
                {
                    RepairedHighlight entry = ActiveHighlights[i];
                    WearNTear wnt = entry.Target;
                    if (wnt == null || !wnt)
                    {
                        ActiveHighlights.RemoveAt(i);
                        continue;
                    }

                    float remaining = entry.ExpiresAt - now;
                    if (remaining <= 0f)
                    {
                        matMan.ResetValue(wnt.gameObject, ShaderProps._EmissionColor);
                        matMan.ResetValue(wnt.gameObject, ShaderProps._Color);
                        ActiveHighlights.RemoveAt(i);
                        continue;
                    }

                    float t = Mathf.Clamp01(remaining / RepairHighlightDuration);
                    matMan.SetValue(wnt.gameObject, ShaderProps._EmissionColor, glow * (0.55f * t));
                    matMan.SetValue(wnt.gameObject, ShaderProps._Color, Color.Lerp(Color.white, glow, 0.35f * t));
                }
            }
        }

        [HarmonyPatch(typeof(ZNetScene), nameof(ZNetScene.Shutdown))]
        internal static class ZNetSceneShutdownPatch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                ClearAllHighlights();
            }
        }
    }
}
