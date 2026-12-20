using System;
using System.Collections.Generic;
using HarmonyLib;
using RestedRites.Configuration;
using RestedRites.Patches;
using RestedRites.Rites;
using UnityEngine;
using VikingLib.Stats;

namespace RestedRites.Services
{
    public struct ComfortTierData
    {
        public float OriginalDuration;
        public double ExpiresAt;
    }

    public static class RestedBuffManager
    {
        private static readonly AccessTools.FieldRef<StatusEffect, float> StatusEffectTimeRef =
            AccessTools.FieldRefAccess<StatusEffect, float>("m_time");

        private const string CustomDataKey = "RestedRites_ComfortTiers";
        private const string BreakdownCustomDataKey = "RestedRites_ComfortBreakdown";

        private static readonly Dictionary<Player, Dictionary<int, ComfortTierData>> s_playerComfortTiers = new();
        private static readonly Dictionary<Player, Dictionary<int, ComfortBreakdownSnapshot>> s_playerTierBreakdowns = new();
        private static readonly Dictionary<Player, int> s_playerActiveComfort = new();
        private static readonly Dictionary<Player, double> s_lastUpdateNow = new();

        public static double GetNow()
        {
            return ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.timeAsDouble;
        }

        public static int GetActiveComfort(Player? player)
        {
            if (player == null) return 0;
            return s_playerActiveComfort.TryGetValue(player, out int comfort) ? comfort : 0;
        }

        public static bool TryGetTierData(Player player, int comfort, out ComfortTierData data)
        {
            var tiers = GetTiers(player);
            return tiers.TryGetValue(comfort, out data);
        }

        public static bool TryGetTierBreakdown(Player player, int comfortLevel, out ComfortBreakdownSnapshot snapshot)
        {
            snapshot = null!;
            if (player == null) return false;
            GetTiers(player);
            return s_playerTierBreakdowns.TryGetValue(player, out var dict) &&
                   dict.TryGetValue(comfortLevel, out snapshot);
        }

        public static Dictionary<int, ComfortTierData> GetTiers(Player player)
        {
            if (!s_playerComfortTiers.TryGetValue(player, out var dict))
            {
                dict = new Dictionary<int, ComfortTierData>();
                s_playerComfortTiers[player] = dict;
                LoadFromCustomData(player, dict);
            }
            return dict;
        }

        public static void RecordComfortRest(Player player, int comfortLevel, ComfortBreakdownSnapshot? breakdown = null)
        {
            if (player == null || comfortLevel <= 0) return;

            var tiers = GetTiers(player);
            float duration = SERestedPatch.CalculateRestedDuration(comfortLevel);
            double now = GetNow();
            double newExpiresAt = now + duration;

            if (tiers.TryGetValue(comfortLevel, out var existing))
            {
                tiers[comfortLevel] = new ComfortTierData
                {
                    OriginalDuration = Math.Max(existing.OriginalDuration, duration),
                    ExpiresAt = Math.Max(existing.ExpiresAt, newExpiresAt)
                };
            }
            else
            {
                tiers[comfortLevel] = new ComfortTierData
                {
                    OriginalDuration = duration,
                    ExpiresAt = newExpiresAt
                };
            }

            if (breakdown != null)
            {
                var breakdowns = GetBreakdowns(player);
                breakdowns[comfortLevel] = breakdown;
            }

            PruneDominatedTiers(tiers, now, player);
            SaveToCustomData(player, tiers);
        }

        private static Dictionary<int, ComfortBreakdownSnapshot> GetBreakdowns(Player player)
        {
            if (!s_playerTierBreakdowns.TryGetValue(player, out var dict))
            {
                dict = new Dictionary<int, ComfortBreakdownSnapshot>();
                s_playerTierBreakdowns[player] = dict;
            }
            return dict;
        }

        private static void PruneDominatedTiers(Dictionary<int, ComfortTierData> tiers, double now, Player? player = null)
        {
            if (tiers.Count == 0) return;

            var toRemove = new List<int>();
            foreach (var kvp in tiers)
            {
                if (kvp.Value.ExpiresAt <= now)
                {
                    toRemove.Add(kvp.Key);
                    continue;
                }

                foreach (var other in tiers)
                {
                    if (other.Key > kvp.Key && other.Value.ExpiresAt >= kvp.Value.ExpiresAt && other.Value.ExpiresAt > now)
                    {
                        toRemove.Add(kvp.Key);
                        break;
                    }
                }
            }

            Dictionary<int, ComfortBreakdownSnapshot>? breakdowns = null;
            if (player != null)
            {
                s_playerTierBreakdowns.TryGetValue(player, out breakdowns);
            }

            for (int i = 0; i < toRemove.Count; i++)
            {
                int key = toRemove[i];
                tiers.Remove(key);
                breakdowns?.Remove(key);
            }
        }

        public static int GetHighestActiveComfort(Player player, double now, out float remainingSeconds)
        {
            var tiers = GetTiers(player);
            PruneDominatedTiers(tiers, now, player);

            int highestComfort = 0;
            double highestExpiresAt = 0;
            foreach (var kvp in tiers)
            {
                if (kvp.Key > highestComfort && kvp.Value.ExpiresAt > now)
                {
                    highestComfort = kvp.Key;
                    highestExpiresAt = kvp.Value.ExpiresAt;
                }
            }

            if (highestComfort > 0)
            {
                remainingSeconds = (float)Math.Max(0.0, highestExpiresAt - now);
                return highestComfort;
            }

            remainingSeconds = 0f;
            return 0;
        }

        public static float GetAbominationDecayMultiplier(Player? player, int comfortLevel)
        {
            if (player == null || comfortLevel <= 0 || !ModConfig.ModEnabled.Value)
            {
                return 1f;
            }

            var activeEntries = AttunementManager.GetActiveEntries(player, comfortLevel);
            for (int i = 0; i < activeEntries.Count; i++)
            {
                if (RiteDatabase.TryGetRite(activeEntries[i].PrefabName, out var rite) && rite.Id == TrophyId.Abomination)
                {
                    float bonusPercent = PowerCalculator.CalculatePower(rite.BaseMagnitude, comfortLevel, i);
                    float bonusFraction = Math.Max(0f, bonusPercent * 0.01f);
                    return 1f / (1f + bonusFraction);
                }
            }

            return 1f;
        }

        public static void Update(SE_Rested rested, Player player, float dt)
        {
            if (rested == null || player == null || !ModConfig.ModEnabled.Value) return;

            double now = GetNow();
            if (s_lastUpdateNow.TryGetValue(player, out double prevNow))
            {
                double jumped = now - prevNow - dt;
                if (jumped > 2.0 && !player.InBed())
                {
                    var tiersJump = GetTiers(player);
                    var jumpKeys = new List<int>(tiersJump.Keys);
                    for (int i = 0; i < jumpKeys.Count; i++)
                    {
                        int k = jumpKeys[i];
                        var td = tiersJump[k];
                        if (td.ExpiresAt > prevNow)
                        {
                            td.ExpiresAt += jumped;
                            tiersJump[k] = td;
                        }
                    }
                }
            }
            s_lastUpdateNow[player] = now;

            var tiers = GetTiers(player);
            if (dt > 0f && tiers.Count > 0)
            {
                int comfortForDecay = s_playerActiveComfort.TryGetValue(player, out int cachedComfort) && cachedComfort > 0
                    ? cachedComfort
                    : 0;
                if (comfortForDecay <= 0)
                {
                    foreach (var kvp in tiers)
                    {
                        if (kvp.Key > comfortForDecay && kvp.Value.ExpiresAt > now - dt)
                        {
                            comfortForDecay = kvp.Key;
                        }
                    }
                }

                float decayMultiplier = GetAbominationDecayMultiplier(player, comfortForDecay);
                if (decayMultiplier < 1f)
                {
                    double savedTime = dt * (1.0 - decayMultiplier);
                    if (savedTime > 0.0)
                    {
                        var keys = new List<int>(tiers.Keys);
                        for (int i = 0; i < keys.Count; i++)
                        {
                            int k = keys[i];
                            var td = tiers[k];
                            if (td.ExpiresAt > now - dt)
                            {
                                td.ExpiresAt = Math.Min(td.ExpiresAt + savedTime, now + td.OriginalDuration);
                                tiers[k] = td;
                            }
                        }
                    }
                }
            }

            int activeComfort = GetHighestActiveComfort(player, now, out float remainingSeconds);

            if (activeComfort <= 0)
            {
                // All comfort tiers naturally expired
                s_playerActiveComfort.Remove(player);
                tiers.Clear();
                SaveToCustomData(player, tiers);

                // Set TTL and time so native StatusEffect.IsDone() returns true
                rested.m_ttl = 0.001f;
                StatusEffectTimeRef(rested) = 1f;

                var seMan = player.GetSEMan();
                if (seMan != null)
                {
                    seMan.RemoveStatusEffect(rested);
                }
                return;
            }

            // Check if active tier stepped down or changed
            if (s_playerActiveComfort.TryGetValue(player, out int prevComfort))
            {
                if (activeComfort < prevComfort)
                {
                    // Step-down occurred!
                    int remMin = Mathf.FloorToInt(remainingSeconds / 60f);
                    int remSec = Mathf.FloorToInt(remainingSeconds % 60f);
                    string remStr = remMin > 0 ? $"{remMin}m {remSec:D2}s" : $"{remSec}s";

                    if (player == Player.m_localPlayer)
                    {
                        player.Message(MessageHud.MessageType.TopLeft, $"Rested comfort stepped down to Comfort {activeComfort} ({remStr} remaining)");
                    }

                    s_playerActiveComfort[player] = activeComfort;
                    SERestedPatch.ApplyCustomModifiers(rested, player);
                }
                else if (activeComfort > prevComfort)
                {
                    s_playerActiveComfort[player] = activeComfort;
                    SERestedPatch.ApplyCustomModifiers(rested, player);
                }
            }
            else
            {
                s_playerActiveComfort[player] = activeComfort;
            }

            // Keep status effect TTL and elapsed time synchronized
            if (TryGetTierData(player, activeComfort, out var data) && data.OriginalDuration > 0f)
            {
                rested.m_ttl = data.OriginalDuration;
                float elapsed = Mathf.Max(0f, data.OriginalDuration - remainingSeconds);
                StatusEffectTimeRef(rested) = elapsed;
            }
            else
            {
                rested.m_ttl = remainingSeconds;
                StatusEffectTimeRef(rested) = 0f;
            }
        }

        public static void OnPlayerSpawned(Player player)
        {
            if (player == null) return;
            var tiers = GetTiers(player);
            double now = GetNow();
            int activeComfort = GetHighestActiveComfort(player, now, out float remainingSeconds);

            if (activeComfort > 0 && remainingSeconds > 1f)
            {
                var seMan = player.GetSEMan();
                if (seMan != null)
                {
                    int restedHash = StringExtensionMethods.GetStableHashCode("Rested");
                    SE_Rested? rested = seMan.GetStatusEffect(restedHash) as SE_Rested;
                    if (rested == null)
                    {
                        rested = seMan.AddStatusEffect(restedHash, resetTime: true) as SE_Rested;
                    }

                    if (rested != null)
                    {
                        s_playerActiveComfort[player] = activeComfort;
                        if (tiers.TryGetValue(activeComfort, out var data) && data.OriginalDuration > 0f)
                        {
                            rested.m_ttl = data.OriginalDuration;
                            float elapsed = Mathf.Max(0f, data.OriginalDuration - remainingSeconds);
                            StatusEffectTimeRef(rested) = elapsed;
                        }
                        else
                        {
                            rested.m_ttl = remainingSeconds;
                            StatusEffectTimeRef(rested) = 0f;
                        }
                        SERestedPatch.ApplyCustomModifiers(rested, player);
                    }
                }
            }
            else
            {
                // No active tiers: ensure no lingering Rested status effect remains
                var seMan = player.GetSEMan();
                if (seMan != null)
                {
                    int restedHash = StringExtensionMethods.GetStableHashCode("Rested");
                    if (seMan.HaveStatusEffect(restedHash))
                    {
                        seMan.RemoveStatusEffect(restedHash);
                    }
                }
                Clear(player);
            }
        }

        public static void Clear(Player player)
        {
            if (player == null) return;
            s_playerComfortTiers.Remove(player);
            s_playerTierBreakdowns.Remove(player);
            s_playerActiveComfort.Remove(player);
            if (player.m_customData != null)
            {
                player.m_customData[CustomDataKey] = "";
                player.m_customData[BreakdownCustomDataKey] = "";
            }
        }

        public static void SaveToCustomData(Player player)
        {
            if (player == null) return;
            var tiers = GetTiers(player);
            SaveToCustomData(player, tiers);
        }

        private static void SaveToCustomData(Player player, Dictionary<int, ComfortTierData> tiers)
        {
            if (player == null || player.m_customData == null) return;

            double now = GetNow();
            var list = new List<string>();
            foreach (var kvp in tiers)
            {
                float remaining = (float)(kvp.Value.ExpiresAt - now);
                if (remaining > 0.5f)
                {
                    list.Add($"{kvp.Key}:{remaining:F1}:{kvp.Value.OriginalDuration:F1}");
                }
            }

            if (list.Count > 0)
            {
                player.m_customData[CustomDataKey] = string.Join(";", list);
            }
            else
            {
                player.m_customData[CustomDataKey] = "";
            }

            SaveBreakdownsToCustomData(player);
        }

        private static string SanitizeField(string? raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            return raw!.Replace("|", "/").Replace("^", "").Replace("~", "").Replace("\n", " ").Replace("\r", "");
        }

        private static void SaveBreakdownsToCustomData(Player player)
        {
            if (player.m_customData == null) return;
            if (!s_playerTierBreakdowns.TryGetValue(player, out var breakdowns) || breakdowns.Count == 0)
            {
                player.m_customData[BreakdownCustomDataKey] = "";
                return;
            }

            var lines = new List<string>(breakdowns.Count);
            foreach (var kvp in breakdowns)
            {
                var snap = kvp.Value;
                var pieceParts = new List<string>(snap.Pieces.Count);
                for (int i = 0; i < snap.Pieces.Count; i++)
                {
                    var p = snap.Pieces[i];
                    pieceParts.Add($"{SanitizeField(p.Name)}^{p.Comfort}^{SanitizeField(p.Group)}");
                }

                string piecesStr = string.Join("~", pieceParts);
                lines.Add($"{kvp.Key}|{(snap.InShelter ? 1 : 0)}|{snap.RedundantPieceCount}|{SanitizeField(snap.SourceLabel)}|{piecesStr}");
            }

            player.m_customData[BreakdownCustomDataKey] = string.Join("\n", lines);
        }

        private static void LoadBreakdownsFromCustomData(Player player)
        {
            if (player.m_customData == null) return;
            if (!player.m_customData.TryGetValue(BreakdownCustomDataKey, out string raw) || string.IsNullOrEmpty(raw))
            {
                return;
            }

            var breakdowns = GetBreakdowns(player);
            string[] lines = raw.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line)) continue;

                string[] parts = line.Split('|');
                if (parts.Length < 4) continue;
                if (!int.TryParse(parts[0], out int comfort)) continue;

                bool inShelter = parts[1] == "1";
                int.TryParse(parts[2], out int redundantCount);
                string sourceLabel = parts[3];

                var entries = new List<ComfortSourceEntry>();
                if (parts.Length >= 5 && !string.IsNullOrEmpty(parts[4]))
                {
                    string[] pieceTokens = parts[4].Split('~');
                    for (int j = 0; j < pieceTokens.Length; j++)
                    {
                        string[] fields = pieceTokens[j].Split('^');
                        if (fields.Length >= 2 && int.TryParse(fields[1], out int pieceComfort))
                        {
                            string group = fields.Length >= 3 ? fields[2] : "None";
                            entries.Add(new ComfortSourceEntry(fields[0], pieceComfort, group));
                        }
                    }
                }

                breakdowns[comfort] = new ComfortBreakdownSnapshot(comfort, inShelter, sourceLabel, entries, redundantCount);
            }
        }

        private static void LoadFromCustomData(Player player, Dictionary<int, ComfortTierData> tiers)
        {
            if (player == null || player.m_customData == null) return;
            if (!player.m_customData.TryGetValue(CustomDataKey, out string raw) || string.IsNullOrEmpty(raw))
            {
                return;
            }

            double now = GetNow();
            string[] pairs = raw.Split(';');
            foreach (var pair in pairs)
            {
                string[] parts = pair.Split(':');
                if (parts.Length >= 2 && int.TryParse(parts[0], out int comfort) &&
                    float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float remaining))
                {
                    if (remaining > 0f)
                    {
                        float orig = remaining;
                        if (parts.Length >= 3 && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedOrig))
                        {
                            orig = Math.Max(orig, parsedOrig);
                        }
                        else
                        {
                            orig = Math.Max(orig, SERestedPatch.CalculateRestedDuration(comfort));
                        }

                        tiers[comfort] = new ComfortTierData
                        {
                            OriginalDuration = orig,
                            ExpiresAt = now + remaining
                        };
                    }
                }
            }

            PruneDominatedTiers(tiers, now, player);
            LoadBreakdownsFromCustomData(player);
        }
    }
}
