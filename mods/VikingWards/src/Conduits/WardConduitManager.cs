using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingWards.Configuration;
using VikingWards.Effects;
using VikingWards.Integration;

namespace VikingWards.Conduits
{
    public static class WardConduitManager
    {
        public const string ZDO_GodKey = "VL_Ward_God";
        public const string ZDO_UnlocksKey = "VL_Ward_Unlocks";

        private static string ProgressKey(string riteId) => $"VL_Ward_Prog_{riteId}";
        private static string SpentFavorKey(DeityType deity) => $"VL_Ward_Spent_{deity}";

        private static readonly AccessTools.FieldRef<PrivateArea, ZNetView> s_nviewRef =
            AccessTools.FieldRefAccess<PrivateArea, ZNetView>("m_nview");

        private static readonly AccessTools.FieldRef<PrivateArea, Piece> s_pieceRef =
            AccessTools.FieldRefAccess<PrivateArea, Piece>("m_piece");

        private static readonly System.Reflection.FieldInfo s_allAreasField =
            AccessTools.Field(typeof(PrivateArea), "m_allAreas");

        private static readonly Func<PrivateArea, long, bool> s_isPermittedRef =
            AccessTools.MethodDelegate<Func<PrivateArea, long, bool>>(AccessTools.Method(typeof(PrivateArea), "IsPermitted"));

        public static ZNetView? GetNetView(PrivateArea ward)
        {
            if (ward == null) return null;
            return s_nviewRef(ward) ?? ward.GetComponent<ZNetView>();
        }

        public static Piece? GetPiece(PrivateArea ward)
        {
            if (ward == null) return null;
            return s_pieceRef(ward) ?? ward.GetComponent<Piece>();
        }

        public static List<PrivateArea> GetAllAreas()
        {
            return (List<PrivateArea>?)s_allAreasField?.GetValue(null) ?? new List<PrivateArea>();
        }

        public static bool IsAreaEnabled(PrivateArea ward)
        {
            if (ward == null) return false;
            var nv = GetNetView(ward);
            return nv != null && nv.IsValid() && nv.GetZDO().GetBool(ZDOVars.s_enabled, ward.m_enabledByDefault);
        }

        public static bool IsPlayerPermitted(PrivateArea ward, long playerId)
        {
            if (ward == null) return false;
            if (playerId != 0L)
            {
                var piece = GetPiece(ward);
                if (piece != null && piece.GetCreator() == playerId)
                {
                    return true;
                }
            }
            return s_isPermittedRef(ward, playerId);
        }

        public static DeityType GetActiveGod(PrivateArea ward)
        {
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid()) return DeityType.None;
            string godStr = nv.GetZDO().GetString(ZDO_GodKey, "");
            if (string.Equals(godStr, "Frey", StringComparison.OrdinalIgnoreCase))
            {
                return DeityType.Freya;
            }
            if (Enum.TryParse<DeityType>(godStr, true, out var deity))
            {
                return deity;
            }
            return DeityType.None;
        }

        public static void SetActiveGod(PrivateArea ward, DeityType deity)
        {
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid()) return;
            if (!nv.IsOwner())
            {
                nv.ClaimOwnership();
            }
            nv.GetZDO().Set(ZDO_GodKey, deity.ToString());
            ApplyVisualAndRadius(ward);
            if (Player.m_localPlayer != null)
            {
                WardStatSyncService.UpdatePlayerStats(Player.m_localPlayer);
            }
        }

        public static HashSet<string> GetUnlockedRites(PrivateArea ward)
        {
            var set = new HashSet<string>();
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid()) return set;
            string raw = nv.GetZDO().GetString(ZDO_UnlocksKey, "");
            if (string.IsNullOrEmpty(raw)) return set;

            string[] tokens = raw.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var t in tokens)
            {
                set.Add(t.Trim());
            }
            return set;
        }

        public static bool IsRiteUnlocked(PrivateArea ward, string riteId)
        {
            return GetUnlockedRites(ward).Contains(riteId);
        }

        public static float GetRiteProgress(PrivateArea ward, WardRiteDefinition rite)
        {
            if (IsRiteUnlocked(ward, rite.Id)) return rite.FavorCost;
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid()) return 0f;
            return Mathf.Max(0f, nv.GetZDO().GetFloat(ProgressKey(rite.Id), 0f));
        }

        public static bool IsBossRequirementMet(Player? player, WardRiteDefinition rite)
        {
            if (!(ModConfig.RequireBossMilestones?.Value ?? true)) return true;
            if (string.IsNullOrEmpty(rite.RequiredBossKey)) return true;
            return VikingHomageBridge.HasDefeatedBoss(player, rite.RequiredBossKey);
        }

        public static bool IsPreviousTierUnlocked(PrivateArea ward, WardRiteDefinition rite)
        {
            if (rite.Tier <= 1) return true;
            var rites = WardRiteRegistry.GetForDeity(rite.Deity);
            for (int i = 0; i < rites.Count; i++)
            {
                if (rites[i].Tier == rite.Tier - 1)
                {
                    return IsRiteUnlocked(ward, rites[i].Id);
                }
            }
            return true;
        }

        public static float ChannelFavor(PrivateArea ward, Player player, WardRiteDefinition rite, float requestedAmount)
        {
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid() || player == null || requestedAmount <= 0f) return 0f;
            if (!nv.IsOwner())
            {
                nv.ClaimOwnership();
            }

            if (IsRiteUnlocked(ward, rite.Id)) return 0f;

            if (!IsPreviousTierUnlocked(ward, rite))
            {
                player.Message(MessageHud.MessageType.Center, $"Consecrate Tier {rite.Tier - 1} first.");
                return 0f;
            }

            if (!IsBossRequirementMet(player, rite))
            {
                string bossName = VikingHomageBridge.GetBossDisplayName(rite.RequiredBossKey);
                player.Message(MessageHud.MessageType.Center, $"Defeat {bossName} to unlock Tier {rite.Tier}.");
                return 0f;
            }

            float cost = rite.FavorCost;
            float progress = GetRiteProgress(ward, rite);
            float remaining = Mathf.Max(0f, cost - progress);
            if (remaining <= 0.01f) return 0f;

            float available = VikingHomageBridge.GetFavor(player, rite.Deity);
            float amount = Mathf.Min(requestedAmount, Mathf.Min(available, remaining));
            if (amount <= 0.01f)
            {
                player.Message(MessageHud.MessageType.Center, $"Insufficient {rite.Deity} Favor.");
                return 0f;
            }

            if (!VikingHomageBridge.TrySpendFavor(player, rite.Deity, amount))
            {
                return 0f;
            }

            ZDO zdo = nv.GetZDO();
            float newProgress = progress + amount;
            zdo.Set(ProgressKey(rite.Id), newProgress);

            float prevSpent = zdo.GetFloat(SpentFavorKey(rite.Deity), 0f);
            zdo.Set(SpentFavorKey(rite.Deity), prevSpent + amount);

            if (newProgress >= cost - 0.01f)
            {
                var unlocks = GetUnlockedRites(ward);
                unlocks.Add(rite.Id);
                zdo.Set(ZDO_UnlocksKey, string.Join(",", unlocks));
                zdo.Set(ProgressKey(rite.Id), cost);

                ApplyVisualAndRadius(ward);
                WardStatSyncService.UpdatePlayerStats(player);

                ward.m_addPermittedEffect?.Create(ward.transform.position, Quaternion.identity);
                player.Message(MessageHud.MessageType.Center, $"Consecrated: {rite.Name} ({rite.RuneGlyph})");
            }
            else
            {
                player.Message(MessageHud.MessageType.TopLeft, $"Channeled {amount:F0} {rite.Deity} Favor ({newProgress:F0}/{cost:F0}).");
            }

            return amount;
        }

        public static void RefundWardFavor(PrivateArea ward, Player player)
        {
            if (ward == null || player == null) return;
            var nv = GetNetView(ward);
            if (nv == null || !nv.IsValid()) return;
            ZDO zdo = nv.GetZDO();
            if (zdo == null) return;

            float refundFraction = Mathf.Clamp01((ModConfig.DeconstructionFavorRefundPercent?.Value ?? 100f) / 100f);
            float graceSec = Mathf.Clamp(ModConfig.RefundOverflowGraceSeconds?.Value ?? 180f, 30f, 600f);

            DeityType[] allDeities = { DeityType.Odin, DeityType.Thor, DeityType.Freya, DeityType.Heimdall, DeityType.Tyr };
            bool anyRefunded = false;

            for (int i = 0; i < allDeities.Length; i++)
            {
                DeityType d = allDeities[i];
                string key = SpentFavorKey(d);
                float spent = zdo.GetFloat(key, 0f);
                if (spent <= 0.01f) continue;

                zdo.Set(key, 0f);
                float refund = spent * refundFraction;
                if (refund > 0.01f)
                {
                    VikingHomageBridge.GrantRefundFavor(player, d, refund, graceSec);
                    int mins = Mathf.RoundToInt(graceSec / 60f);
                    player.Message(MessageHud.MessageType.TopLeft, $"Recovered {refund:F0} {d} Favor ({mins}m overflow grace).");
                    anyRefunded = true;
                }
            }

            if (anyRefunded)
            {
                zdo.Set(ZDO_UnlocksKey, "");
            }
        }

        public static int GetUnlockedCountForDeity(PrivateArea ward, DeityType deity)
        {
            var unlocks = GetUnlockedRites(ward);
            int count = 0;
            foreach (var rite in WardRiteRegistry.GetForDeity(deity))
            {
                if (unlocks.Contains(rite.Id)) count++;
            }
            return count;
        }

        public static int GetHighestActiveTier(Player? player, DeityType deity)
        {
            if (player == null || deity == DeityType.None) return -1;
            Vector3 pos = player.transform.position;
            long playerId = player.GetPlayerID();
            int best = -1;

            foreach (var area in GetAllAreas())
            {
                if (area == null || !IsAreaEnabled(area)) continue;
                if (GetActiveGod(area) != deity) continue;
                if (Vector3.Distance(pos, area.transform.position) > CalculateRadius(area)) continue;
                if (!IsPlayerPermitted(area, playerId)) continue;

                int tier = GetUnlockedCountForDeity(area, deity);
                if (tier > best) best = tier;
            }

            return best;
        }

        public static int GetHighestActiveTierAtPosition(Vector3 pos, DeityType deity)
        {
            if (deity == DeityType.None) return -1;
            int best = -1;

            foreach (var area in GetAllAreas())
            {
                if (area == null || !IsAreaEnabled(area)) continue;
                if (GetActiveGod(area) != deity) continue;
                if (Vector3.Distance(pos, area.transform.position) > CalculateRadius(area)) continue;

                int tier = GetUnlockedCountForDeity(area, deity);
                if (tier > best) best = tier;
            }

            return best;
        }

        public static float CalculateRadius(PrivateArea ward)
        {
            if (ward == null) return ModConfig.GetWardRadius(0);
            var activeGod = GetActiveGod(ward);
            if (activeGod == DeityType.None) return ModConfig.BaseRadius;
            return ModConfig.GetWardRadius(GetUnlockedCountForDeity(ward, activeGod));
        }

        public static void ApplyVisualAndRadius(PrivateArea ward)
        {
            if (ward == null) return;
            float targetRadius = CalculateRadius(ward);
            ward.m_radius = targetRadius;

            if (ward.m_areaMarker != null)
            {
                ward.m_areaMarker.m_radius = targetRadius;
            }

            var activeGod = GetActiveGod(ward);
            Color godColor = (activeGod != DeityType.None) ? ModConfig.GetDeityColor(activeGod) : new Color(0f, 0.65f, 1f);

            if (ward.m_model != null)
            {
                var mats = ward.m_model.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (m.name.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (activeGod != DeityType.None)
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", godColor * 2.0f);
                            m.SetColor("_Color", godColor);
                        }
                        else
                        {
                            m.EnableKeyword("_EMISSION");
                            m.SetColor("_EmissionColor", new Color(1.934f, 1.017f, 0.185f, 1f));
                            m.SetColor("_Color", Color.white);
                        }
                    }
                }
                ward.m_model.materials = mats;
            }

            var lights = ward.GetComponentsInChildren<Light>(true);
            foreach (var l in lights)
            {
                if (l != null)
                {
                    l.color = new Color(1.0f, 0.75f, 0.35f, 1f);
                    l.intensity = 2.5f;
                    l.range = 3.0f;
                }
            }

            var particleSystems = ward.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var ps in particleSystems)
            {
                if (ps == null) continue;
                string psName = ps.gameObject.name.ToLowerInvariant();
                if (psName.Contains("glow") || psName.Contains("pulse") || psName.Contains("flare"))
                {
                    var em = ps.emission;
                    em.enabled = false;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.gameObject.SetActive(false);
                }
                else
                {
                    var main = ps.main;
                    main.startColor = new Color(1.0f, 0.5f, 0.1f, 1.0f);
                }
            }

            if (ward.m_areaMarker != null)
            {
                var rend = ward.m_areaMarker.GetComponent<LineRenderer>();
                if (rend != null)
                {
                    Color markerColor = (activeGod != DeityType.None) ? godColor : Color.white;
                    rend.startColor = markerColor;
                    rend.endColor = markerColor;
                }
            }
        }

        public static bool CheckOverlapWithOtherActiveWards(PrivateArea candidateWard)
        {
            if (candidateWard == null) return false;
            float candidateRadius = CalculateRadius(candidateWard);
            Vector3 pos = candidateWard.transform.position;

            foreach (var area in GetAllAreas())
            {
                if (area == null || area == candidateWard) continue;
                if (!IsAreaEnabled(area)) continue;

                float otherRadius = CalculateRadius(area);
                if (Vector3.Distance(pos, area.transform.position) < (candidateRadius + otherRadius))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetQoLAllowance(Player player, Vector3 origin, string featureId, out float bestRange)
        {
            bestRange = 0f;
            if (player == null || string.IsNullOrEmpty(featureId))
            {
                return false;
            }

            long playerId = player.GetPlayerID();
            bool allowed = false;

            foreach (var area in GetAllAreas())
            {
                if (area == null || !IsAreaEnabled(area)) continue;

                DeityType activeGod = GetActiveGod(area);
                if (activeGod == DeityType.None) continue;

                float radius = CalculateRadius(area);
                if (Vector3.Distance(origin, area.transform.position) > radius) continue;
                if (!IsPlayerPermitted(area, playerId)) continue;

                bool grantsFeature = false;
                var baseline = WardRiteRegistry.GetBaselineQoLFeatures(activeGod);
                for (int i = 0; i < baseline.Count; i++)
                {
                    if (string.Equals(baseline[i], featureId, StringComparison.Ordinal))
                    {
                        grantsFeature = true;
                        break;
                    }
                }

                if (!grantsFeature)
                {
                    var unlocks = GetUnlockedRites(area);
                    foreach (var rite in WardRiteRegistry.GetForDeity(activeGod))
                    {
                        if (!unlocks.Contains(rite.Id)) continue;
                        for (int i = 0; i < rite.QoLFeatures.Count; i++)
                        {
                            if (string.Equals(rite.QoLFeatures[i], featureId, StringComparison.Ordinal))
                            {
                                grantsFeature = true;
                                break;
                            }
                        }
                        if (grantsFeature) break;
                    }
                }

                if (grantsFeature)
                {
                    allowed = true;
                    if (radius > bestRange)
                    {
                        bestRange = radius;
                    }
                }
            }

            return allowed;
        }
    }
}
