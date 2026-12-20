using System;
using System.Collections.Generic;
using UnityEngine;
using VikingAI.Core;
using VikingAI.Simulation;
using VikingFactions.Configuration;
using VikingFactions.Core;

namespace VikingFactions.Wayfarers
{
    /// <summary>
    /// Evaluates active hearths for Hospitality Aura (lit Fireplace + roof cover + Comfort >= MinHospitalityComfort)
    /// and dispatches friendly Wayfarers from the unloaded simulation layer.
    /// Supports both local/listen hosts and headless dedicated servers.
    /// </summary>
    public static class HospitalityScanner
    {
        public const string WayfarerPrefabName = "VF_Wayfarer";

        private const float HearthScanRadius = 60f;
        private const float ComfortRadius = 10f;
        private const float PlayerClusterMergeRadiusSq = 8f * 8f;

        private struct PrefabHearthMeta
        {
            public bool IsFireplace;
            public bool InfiniteFuel;
            public bool IsCoverPiece;
            public int Comfort;
            public Piece.ComfortGroup ComfortGroup;
            public string PieceName;
        }

        private struct QualifyingHearth
        {
            public Vector3 Position;
            public int Comfort;
            public int Cap;
            public int AssignedWayfarers;
        }

        private static float _nextScanTime;
        private static float _lastSpawnTime = -9999f;
        private static readonly HashSet<ZDO> _wayfarerZdos = new HashSet<ZDO>();
        private static readonly List<Vector3> _activePlayerPositions = new List<Vector3>(16);
        private static readonly List<QualifyingHearth> _qualifyingHearths = new List<QualifyingHearth>(8);
        private static readonly List<ZDO> _sectorZdos = new List<ZDO>(256);
        private static readonly List<ZDO> _zdoFireplaces = new List<ZDO>(16);
        private static readonly List<ZDO> _zdoComfortPieces = new List<ZDO>(64);
        private static readonly List<ZDO> _zdoCoverPieces = new List<ZDO>(64);
        private static readonly Dictionary<int, PrefabHearthMeta> _prefabMetaCache = new Dictionary<int, PrefabHearthMeta>(128);
        private static readonly Dictionary<Piece.ComfortGroup, int> _bestGroupComfort = new Dictionary<Piece.ComfortGroup, int>(16);
        private static readonly HashSet<string> _countedPieceNames = new HashSet<string>();
        private static readonly SimulationDistance _hearthScanSimDist = new SimulationDistance(1, 0, classic: true);

        public static int LastEvaluatedComfort { get; private set; }
        public static Vector3 LastQualifyingHearthPos { get; private set; }
        public static int ActiveWayfarerCount { get; private set; }

        public static void RegisterWayfarer(ZDO zdo)
        {
            if (zdo != null) _wayfarerZdos.Add(zdo);
        }

        public static void Tick()
        {
            if (!ModConfig.ModEnabled.Value || !ModConfig.EnableWayfarers.Value) return;
            if (ZNet.instance == null || !ZNet.instance.IsServer()) return;

            float now = Time.time;
            if (now < _nextScanTime) return;
            _nextScanTime = now + 15f;

            CollectActivePlayerPositions(_activePlayerPositions);
            if (_activePlayerPositions.Count == 0)
            {
                LastEvaluatedComfort = 0;
                ActiveWayfarerCount = CountActiveWayfarers();
                return;
            }

            EvaluateAndSchedule(_activePlayerPositions, now);
        }

        private static void CollectActivePlayerPositions(List<Vector3> positions)
        {
            positions.Clear();

            if (Player.m_localPlayer != null && !Player.m_localPlayer.IsDead())
            {
                AddUniquePosition(positions, Player.m_localPlayer.transform.position);
            }

            List<Player> players = Player.GetAllPlayers();
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    Player p = players[i];
                    if (p != null && !p.IsDead())
                    {
                        AddUniquePosition(positions, p.transform.position);
                    }
                }
            }

            if (ZNet.instance == null) return;
            List<ZNetPeer> peers = ZNet.instance.GetPeers();
            if (peers == null) return;

            for (int i = 0; i < peers.Count; i++)
            {
                ZNetPeer peer = peers[i];
                if (peer == null || !peer.IsReady()) continue;

                Vector3 peerPos = Vector3.zero;
                bool hasPos = false;

                if (ZDOMan.instance != null && !peer.m_characterID.IsNone())
                {
                    ZDO? charZdo = ZDOMan.instance.GetZDO(peer.m_characterID);
                    if (charZdo != null && charZdo.IsValid())
                    {
                        if (charZdo.GetBool(ZDOVars.s_dead, false)) continue;
                        Vector3 zdoPos = charZdo.GetPosition();
                        if (zdoPos.sqrMagnitude > 0.01f)
                        {
                            peerPos = zdoPos;
                            hasPos = true;
                        }
                    }
                }

                if (!hasPos)
                {
                    Vector3 refPos = peer.GetRefPos();
                    if (refPos.sqrMagnitude > 0.01f)
                    {
                        peerPos = refPos;
                        hasPos = true;
                    }
                }

                if (hasPos)
                {
                    AddUniquePosition(positions, peerPos);
                }
            }
        }

        private static void AddUniquePosition(List<Vector3> positions, Vector3 pos)
        {
            for (int i = 0; i < positions.Count; i++)
            {
                if ((positions[i] - pos).sqrMagnitude <= PlayerClusterMergeRadiusSq)
                {
                    return;
                }
            }
            positions.Add(pos);
        }

        public static int EvaluateComfortNear(Vector3 origin)
        {
            return TryFindQualifyingHearth(origin, out _, out int comfort) ? comfort : 0;
        }

        public static bool TryFindQualifyingHearth(Vector3 origin, out Vector3 hearthPos, out int comfort)
        {
            hearthPos = Vector3.zero;
            comfort = 0;
            int best = 0;
            float rSq = HearthScanRadius * HearthScanRadius;
            bool foundLoadedFireplaceInRange = false;

            foreach (Fireplace fp in PieceRegistry.Fireplaces)
            {
                if (fp == null || (fp.transform.position - origin).sqrMagnitude > rSq) continue;
                foundLoadedFireplaceInRange = true;
                if (!fp.IsBurning()) continue;

                Vector3 check = fp.transform.position + Vector3.up * 0.8f;
                Cover.GetCoverForPoint(check, out float cover, out bool underRoof, 0.5f);
                if (!underRoof && cover < 0.7f) continue;

                int c = SE_Rested.CalculateComfortLevel(true, check);
                if (c > best)
                {
                    best = c;
                    hearthPos = fp.transform.position;
                }
            }

            if (foundLoadedFireplaceInRange)
            {
                if (best < ModConfig.MinHospitalityComfort.Value) return false;
                comfort = best;
                return true;
            }

            return TryFindQualifyingHearthFromZdos(origin, out hearthPos, out comfort);
        }

        /// <summary>
        /// Evaluates hearths directly from local sector ZDOs when the target zone is not instantiated
        /// in the server's scene (headless dedicated servers or distant remote peer settlements).
        /// </summary>
        private static bool TryFindQualifyingHearthFromZdos(Vector3 origin, out Vector3 hearthPos, out int comfort)
        {
            hearthPos = Vector3.zero;
            comfort = 0;

            if (ZDOMan.instance == null || ZNetScene.instance == null || ZoneSystem.instance == null)
            {
                return false;
            }

            _sectorZdos.Clear();
            _zdoFireplaces.Clear();
            _zdoComfortPieces.Clear();
            _zdoCoverPieces.Clear();

            Vector2s centerSector = ZoneSystem.GetZone(origin);
            ZDOMan.instance.FindSectorObjects(centerSector, _hearthScanSimDist, _sectorZdos);

            float fpRadiusSq = HearthScanRadius * HearthScanRadius;
            float pieceRadiusSq = (HearthScanRadius + ComfortRadius) * (HearthScanRadius + ComfortRadius);

            for (int i = 0; i < _sectorZdos.Count; i++)
            {
                ZDO zdo = _sectorZdos[i];
                if (zdo == null || !zdo.IsValid()) continue;

                float distSq = (zdo.GetPosition() - origin).sqrMagnitude;
                if (distSq > pieceRadiusSq) continue;

                PrefabHearthMeta meta = GetPrefabMeta(zdo.GetPrefab());
                if (meta.IsFireplace && distSq <= fpRadiusSq)
                {
                    if (IsZdoFireplaceBurning(zdo, in meta))
                    {
                        _zdoFireplaces.Add(zdo);
                    }
                }

                if (meta.Comfort > 0)
                {
                    _zdoComfortPieces.Add(zdo);
                }

                if (meta.IsCoverPiece)
                {
                    _zdoCoverPieces.Add(zdo);
                }
            }

            if (_zdoFireplaces.Count == 0)
            {
                return false;
            }

            int best = 0;
            for (int i = 0; i < _zdoFireplaces.Count; i++)
            {
                Vector3 fpPos = _zdoFireplaces[i].GetPosition();
                if (!HasOverheadZdoCover(fpPos, _zdoCoverPieces)) continue;

                Vector3 check = fpPos + Vector3.up * 0.8f;
                int c = CalculateZdoComfort(check, _zdoComfortPieces);
                if (c > best)
                {
                    best = c;
                    hearthPos = fpPos;
                }
            }

            if (best < ModConfig.MinHospitalityComfort.Value) return false;
            comfort = best;
            return true;
        }

        private static PrefabHearthMeta GetPrefabMeta(int prefabHash)
        {
            if (_prefabMetaCache.TryGetValue(prefabHash, out PrefabHearthMeta cached))
            {
                return cached;
            }

            if (ZNetScene.instance == null)
            {
                return default;
            }

            GameObject? prefab = ZNetScene.instance.GetPrefab(prefabHash);
            if (prefab == null)
            {
                return default;
            }

            PrefabHearthMeta meta = default;
            if (prefab.TryGetComponent<Fireplace>(out Fireplace fp))
            {
                meta.IsFireplace = true;
                meta.InfiniteFuel = fp.m_infiniteFuel;
            }

            if (prefab.TryGetComponent<Piece>(out Piece piece))
            {
                meta.Comfort = piece.m_comfort;
                meta.ComfortGroup = piece.m_comfortGroup;
                meta.PieceName = !string.IsNullOrEmpty(piece.m_name) ? piece.m_name : prefab.name;
                meta.IsCoverPiece =
                    (piece.m_usage & (Piece.UsageTagFlags.Roof | Piece.UsageTagFlags.Floor)) != 0 ||
                    prefab.name.IndexOf("roof", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefab.name.IndexOf("ceiling", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prefab.name.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            _prefabMetaCache[prefabHash] = meta;
            return meta;
        }

        private static bool IsZdoFireplaceBurning(ZDO zdo, in PrefabHearthMeta meta)
        {
            if (zdo.GetInt(ZDOVars.s_state, 1) != 1) return false;
            return meta.InfiniteFuel || zdo.GetFloat(ZDOVars.s_fuel, 0f) > 0f;
        }

        private static bool HasOverheadZdoCover(Vector3 hearthPos, List<ZDO> coverPieces)
        {
            const float horizRadiusSq = 6f * 6f;
            for (int i = 0; i < coverPieces.Count; i++)
            {
                Vector3 p = coverPieces[i].GetPosition();
                float dy = p.y - hearthPos.y;
                if (dy < 1.2f || dy > 16f) continue;

                float dx = p.x - hearthPos.x;
                float dz = p.z - hearthPos.z;
                if (dx * dx + dz * dz <= horizRadiusSq)
                {
                    return true;
                }
            }
            return false;
        }

        private static int CalculateZdoComfort(Vector3 checkPos, List<ZDO> comfortPieces)
        {
            int total = 2; // 1 base + 1 sheltered (matches SE_Rested.CalculateComfortLevel)
            _bestGroupComfort.Clear();
            _countedPieceNames.Clear();

            float comfortRadiusSq = ComfortRadius * ComfortRadius;
            for (int i = 0; i < comfortPieces.Count; i++)
            {
                ZDO zdo = comfortPieces[i];
                if ((zdo.GetPosition() - checkPos).sqrMagnitude >= comfortRadiusSq) continue;

                PrefabHearthMeta meta = GetPrefabMeta(zdo.GetPrefab());
                if (meta.Comfort <= 0) continue;
                if (meta.IsFireplace && !IsZdoFireplaceBurning(zdo, in meta)) continue;

                if (meta.ComfortGroup != Piece.ComfortGroup.None)
                {
                    if (!_bestGroupComfort.TryGetValue(meta.ComfortGroup, out int prev) || meta.Comfort > prev)
                    {
                        _bestGroupComfort[meta.ComfortGroup] = meta.Comfort;
                    }
                }
                else if (!string.IsNullOrEmpty(meta.PieceName) && _countedPieceNames.Add(meta.PieceName))
                {
                    total += meta.Comfort;
                }
            }

            foreach (int groupComfort in _bestGroupComfort.Values)
            {
                total += groupComfort;
            }

            return total;
        }

        private static void EvaluateAndSchedule(List<Vector3> playerPositions, float now)
        {
            int totalActive = CountActiveWayfarers();
            ActiveWayfarerCount = totalActive;

            _qualifyingHearths.Clear();
            int comfortPerCap = Mathf.Max(1, ModConfig.ComfortPerWayfarerCap.Value);
            float hearthMergeRadiusSq = HearthScanRadius * HearthScanRadius;

            int bestComfort = 0;
            Vector3 bestHearthPos = Vector3.zero;

            for (int i = 0; i < playerPositions.Count; i++)
            {
                if (!TryFindQualifyingHearth(playerPositions[i], out Vector3 hearth, out int comfort))
                {
                    continue;
                }

                if (comfort > bestComfort)
                {
                    bestComfort = comfort;
                    bestHearthPos = hearth;
                }

                int existingIndex = -1;
                for (int j = 0; j < _qualifyingHearths.Count; j++)
                {
                    if ((_qualifyingHearths[j].Position - hearth).sqrMagnitude <= hearthMergeRadiusSq)
                    {
                        existingIndex = j;
                        break;
                    }
                }

                int cap = Mathf.Max(1, comfort / comfortPerCap);
                if (existingIndex >= 0)
                {
                    if (comfort > _qualifyingHearths[existingIndex].Comfort)
                    {
                        _qualifyingHearths[existingIndex] = new QualifyingHearth
                        {
                            Position = hearth,
                            Comfort = comfort,
                            Cap = cap,
                            AssignedWayfarers = CountActiveWayfarersNear(hearth)
                        };
                    }
                }
                else
                {
                    _qualifyingHearths.Add(new QualifyingHearth
                    {
                        Position = hearth,
                        Comfort = comfort,
                        Cap = cap,
                        AssignedWayfarers = CountActiveWayfarersNear(hearth)
                    });
                }
            }

            if (_qualifyingHearths.Count == 0)
            {
                LastEvaluatedComfort = 0;
                return;
            }

            LastEvaluatedComfort = bestComfort;
            LastQualifyingHearthPos = bestHearthPos;

            if (now - _lastSpawnTime < ModConfig.WayfarerSpawnIntervalSeconds.Value) return;

            int chosenIndex = -1;
            for (int i = 0; i < _qualifyingHearths.Count; i++)
            {
                QualifyingHearth candidate = _qualifyingHearths[i];
                if (candidate.AssignedWayfarers >= candidate.Cap) continue;

                if (chosenIndex < 0)
                {
                    chosenIndex = i;
                }
                else
                {
                    QualifyingHearth currentBest = _qualifyingHearths[chosenIndex];
                    if (candidate.AssignedWayfarers < currentBest.AssignedWayfarers ||
                        (candidate.AssignedWayfarers == currentBest.AssignedWayfarers && candidate.Comfort > currentBest.Comfort))
                    {
                        chosenIndex = i;
                    }
                }
            }

            if (chosenIndex < 0) return;

            QualifyingHearth chosen = _qualifyingHearths[chosenIndex];
            if (SpawnWayfarerTowards(chosen.Position, comfortForLog: chosen.Comfort))
            {
                _lastSpawnTime = now;
                ActiveWayfarerCount = totalActive + 1;
            }
        }

        private static int CountActiveWayfarersNear(Vector3 hearthPos, float radius = HearthScanRadius)
        {
            int count = 0;
            float rSq = radius * radius;
            foreach (ZDO z in _wayfarerZdos)
            {
                if (z == null || !z.IsValid()) continue;
                if (z.GetInt(FactionKeys.WfState, 0) == 2) continue;

                Vector3 target = z.GetVec3(FactionKeys.WfTargetPos, z.GetPosition());
                if ((target - hearthPos).sqrMagnitude <= rSq)
                {
                    count++;
                }
            }
            return count;
        }

        public static int CountActiveWayfarers()
        {
            int count = 0;
            _wayfarerZdos.RemoveWhere(z => z == null || !z.IsValid());
            foreach (ZDO z in _wayfarerZdos)
            {
                if (z.GetInt(FactionKeys.WfState, 0) != 2) count++;
            }
            return count;
        }

        public static bool SpawnWayfarerTowards(Vector3 hearthPos, float minDist = 150f, float maxDist = 280f, int? comfortForLog = null)
        {
            if (!FindValidLandPoint(hearthPos, minDist, maxDist, out Vector3 spawnPos)) return false;

            Vector3 lookDir = hearthPos - spawnPos;
            lookDir.y = 0f;
            Quaternion spawnRot = lookDir.sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.identity;

            ZDO? zdo = VirtualAgentDirector.SpawnVirtualAgentZdo(
                WayfarerPrefabName,
                spawnPos,
                spawnRot,
                FactionRoles.Wayfarer,
                isCustomNpc: true);
            if (zdo == null) return false;

            double now = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : 0.0;
            zdo.Set(FactionKeys.WfState, 0);
            zdo.Set(FactionKeys.WfTargetPos, hearthPos);
            zdo.Set(FactionKeys.WfOriginPos, spawnPos);
            zdo.Set(FactionKeys.WfLastMeal, (float)now);
            zdo.Set(FactionKeys.WfMood, 0);
            zdo.Set(FactionKeys.WfSince, (float)now);
            RegisterWayfarer(zdo);

            int logComfort = comfortForLog ?? LastEvaluatedComfort;
            VikingFactionsPlugin.Log.LogInfo($"[Hospitality] Wayfarer dispatched from {spawnPos:F0} toward hearth {hearthPos:F0} (comfort {logComfort}).");
            return true;
        }

        public static bool FindValidLandPoint(Vector3 center, float minDist, float maxDist, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (WorldGenerator.instance == null) return false;

            float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
            for (int i = 0; i < 24; i++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float d = UnityEngine.Random.Range(minDist, maxDist);
                Vector3 c = center + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);

                Heightmap.Biome biome = WorldGenerator.instance.GetBiome(c.x, c.z);
                if (biome == Heightmap.Biome.Ocean || biome == Heightmap.Biome.None) continue;

                float h = WorldGenerator.instance.GetHeight(c.x, c.z);
                if (h <= water + 1.2f) continue;

                c.y = h;
                pos = c;
                return true;
            }
            return false;
        }
    }
}
