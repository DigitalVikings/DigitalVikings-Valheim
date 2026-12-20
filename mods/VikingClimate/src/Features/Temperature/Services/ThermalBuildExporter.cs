using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;
using VikingClimate.Features.Temperature.Simulation;

namespace VikingClimate.Features.Temperature.Services
{
    /// <summary>
    /// Exports the live connected structural thermal graph around the local player to a JSON fixture
    /// for offline equilibrium testing and dashboard visualization in VikingClimate.Tests.
    /// </summary>
    public static class ThermalBuildExporter
    {
        public static bool ExportNearbyDwelling(Player player, string buildName, out string outputPath, out string message)
        {
            outputPath = string.Empty;
            if (player == null)
            {
                message = "No local player found.";
                return false;
            }

            var mgr = ThermalGraphManager.Instance;
            if (mgr.NodeCount == 0)
            {
                message = "No thermal graph nodes registered nearby. Stand inside or near a building first.";
                return false;
            }

            // Find closest structural node to player
            PieceThermalNode? startNode = null;
            float bestDistSqr = float.MaxValue;
            Vector3 playerPos = player.transform.position;

            foreach (var kvp in mgr.Nodes)
            {
                float d2 = (kvp.Value.Position - playerPos).sqrMagnitude;
                if (d2 < bestDistSqr)
                {
                    bestDistSqr = d2;
                    startNode = kvp.Value;
                }
            }

            if (startNode == null)
            {
                message = "Could not locate a starting structural node near player.";
                return false;
            }

            // BFS connected dwelling
            var visited = new HashSet<int>();
            var queue = new Queue<PieceThermalNode>();
            var cluster = new List<PieceThermalNode>();
            visited.Add(startNode.InstanceId);
            queue.Enqueue(startNode);

            while (queue.Count > 0)
            {
                var curr = queue.Dequeue();
                cluster.Add(curr);
                for (int i = 0; i < curr.Edges.Count; i++)
                {
                    var neighbor = curr.Edges[i].Target;
                    if (visited.Add(neighbor.InstanceId))
                    {
                        queue.Enqueue(neighbor);
                    }
                }
            }

            // Compute centering offset (X/Z center, min Y)
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;

            for (int i = 0; i < cluster.Count; i++)
            {
                Vector3 p = cluster[i].Position;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < minY) minY = p.y;
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
            }

            Vector3 origin = new Vector3((minX + maxX) * 0.5f, minY, (minZ + maxZ) * 0.5f);

            var snapshot = new ThermalBuildSnapshot
            {
                Name = SanitizeFileName(buildName),
                ExportedUtc = DateTime.UtcNow.ToString("O"),
                PlayerPosition = ToRel(playerPos, origin)
            };

            for (int i = 0; i < cluster.Count; i++)
            {
                var n = cluster[i];
                var nodeSnap = new ThermalNodeSnapshot
                {
                    Id = n.InstanceId,
                    Name = n.PieceName,
                    MaterialType = n.MaterialType,
                    Position = ToRel(n.Position, origin),
                    BoundsSize = new ThermalVec3(n.WorldBounds.size.x, n.WorldBounds.size.y, n.WorldBounds.size.z),
                    CoverPercentage = n.CoverPercentage,
                    UnderRoof = n.UnderRoof
                };

                if (n.PieceRef != null)
                {
                    var colliders = n.PieceRef.GetComponentsInChildren<Collider>();
                    for (int c = 0; c < colliders.Length; c++)
                    {
                        var col = colliders[c];
                        if (col == null || !col.enabled || col.isTrigger) continue;

                        if (col is BoxCollider bc)
                        {
                            Vector3 lossy = bc.transform.lossyScale;
                            Vector3 worldCenter = bc.transform.TransformPoint(bc.center);
                            Quaternion rot = bc.transform.rotation;
                            nodeSnap.Boxes.Add(new ThermalBoxSnapshot
                            {
                                Center = ToRel(worldCenter, origin),
                                Size = new ThermalVec3(
                                    Mathf.Abs(bc.size.x * lossy.x),
                                    Mathf.Abs(bc.size.y * lossy.y),
                                    Mathf.Abs(bc.size.z * lossy.z)),
                                Rotation = new ThermalQuat(rot.x, rot.y, rot.z, rot.w)
                            });
                        }
                        else if (col is MeshCollider mc && mc.sharedMesh != null && mc.sharedMesh.isReadable)
                        {
                            int[] tris = mc.sharedMesh.triangles;
                            if (tris.Length > 0 && tris.Length <= 360)
                            {
                                Vector3[] verts = mc.sharedMesh.vertices;
                                for (int t = 0; t + 2 < tris.Length; t += 3)
                                {
                                    nodeSnap.Triangles.Add(new ThermalTriSnapshot
                                    {
                                        A = ToRel(mc.transform.TransformPoint(verts[tris[t]]), origin),
                                        B = ToRel(mc.transform.TransformPoint(verts[tris[t + 1]]), origin),
                                        C = ToRel(mc.transform.TransformPoint(verts[tris[t + 2]]), origin)
                                    });
                                }
                            }
                        }
                    }
                }

                snapshot.Nodes.Add(nodeSnap);

                for (int e = 0; e < n.Edges.Count; e++)
                {
                    int targetId = n.Edges[e].Target.InstanceId;
                    if (n.InstanceId < targetId && visited.Contains(targetId))
                    {
                        snapshot.Edges.Add(new ThermalEdgeSnapshot { A = n.InstanceId, B = targetId });
                    }
                }
            }

            // Include nearby heat sources within 25m of dwelling center (excluding temporary Industrial smelters/kilns/blast furnaces)
            foreach (var src in mgr.TrackedHeatSources)
            {
                if (src.GameObject == null || src.SmelterRef != null) continue;
                if (Vector3.Distance(src.Position, origin) <= 25.0f)
                {
                    snapshot.Fires.Add(new ThermalFireSnapshot
                    {
                        Name = src.DisplayName,
                        FireType = ClassifyFireType(src),
                        Position = ToRel(src.Position, origin),
                        IsActive = src.IsActive
                    });
                }
            }

            string dir = Path.Combine(Paths.ConfigPath, "VikingClimate_Builds");
            Directory.CreateDirectory(dir);
            outputPath = Path.Combine(dir, snapshot.Name + ".json");
            File.WriteAllText(outputPath, snapshot.ToJson());

            message = $"Exported '{snapshot.Name}' ({snapshot.Nodes.Count} pieces, {snapshot.Edges.Count} edges, {snapshot.Fires.Count} fires) to {outputPath}";
            return true;
        }

        private static ThermalVec3 ToRel(Vector3 world, Vector3 origin)
            => new ThermalVec3(world.x - origin.x, world.y - origin.y, world.z - origin.z);

        private static string ClassifyFireType(ActiveHeatSource src)
        {
            string name = (src.DisplayName + " " + (src.GameObject != null ? src.GameObject.name : "")).ToLowerInvariant();
            if (name.Contains("hearth")) return "Hearth";
            if (name.Contains("hanging") || name.Contains("ceiling")) return "HangingBrazier";
            if (name.Contains("brazier")) return "StandingBrazier";
            if (name.Contains("bonfire")) return "Bonfire";
            if (name.Contains("smelter") || name.Contains("blast") || name.Contains("kiln")) return "Industrial";
            if (name.Contains("torch") || name.Contains("sconce")) return "Torch";
            return "Campfire";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "exported_build";
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }
            return name.Trim();
        }
    }
}
