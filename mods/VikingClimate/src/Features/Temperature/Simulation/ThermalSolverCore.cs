using System;
using System.Collections.Generic;

namespace VikingClimate.Features.Temperature.Simulation
{
    public class SimNode
    {
        public int Id { get; }
        public string Name { get; }
        public string MaterialType { get; }
        public ThermalVec3 Position { get; }
        public ThermalVec3 BoundsSize { get; }
        public float CoverPercentage { get; }
        public bool UnderRoof { get; }
        public List<ThermalBoxSnapshot> Boxes { get; }
        public List<ThermalTriSnapshot> Triangles { get; }

        public float HeatCapacity { get; }
        public float AirLossRate { get; }
        public float MaterialConductivity { get; }
        public float DirectAbsorption { get; }
        public float EffectiveAirLossRate { get; }

        public float CurrentTemperature { get; set; }
        public float DirectHeatFlux { get; set; }

        // Scratch fields for 5-phase symmetric relaxation
        public float TempAtStepStart { get; set; }
        public float DeltaEnergy { get; set; }
        public float DesiredOutSum { get; set; }
        public float DesiredInSum { get; set; }
        public float MinColdNeighborTemp { get; set; }
        public float MaxHotNeighborTemp { get; set; }
        public float ScaleOut { get; set; } = 1.0f;
        public float ScaleIn { get; set; } = 1.0f;

        public List<SimEdge> Edges { get; } = new List<SimEdge>(6);

        public SimNode(ThermalNodeSnapshot snap, ThermalSimulationParams p, float initialTemp)
        {
            Id = snap.Id;
            Name = snap.Name;
            MaterialType = snap.MaterialType;
            Position = snap.Position;
            BoundsSize = snap.BoundsSize;
            CoverPercentage = snap.CoverPercentage;
            UnderRoof = snap.UnderRoof;
            Boxes = snap.Boxes ?? new List<ThermalBoxSnapshot>();
            Triangles = snap.Triangles ?? new List<ThermalTriSnapshot>();

            var mat = p.GetMaterial(snap.MaterialType);
            HeatCapacity = Math.Max(1.0f, mat.HeatCapacity);
            AirLossRate = mat.AirLoss;
            MaterialConductivity = mat.Conductivity;
            DirectAbsorption = mat.Absorption;
            EffectiveAirLossRate = ThermalSolverCore.ComputeEffectiveAirLoss(
                AirLossRate,
                CoverPercentage,
                UnderRoof,
                p.InsulationUnroofedFactor,
                p.ShelterAirLossBeta);

            CurrentTemperature = initialTemp;
        }
    }

    public readonly struct SimEdge
    {
        public SimNode Target { get; }
        public float InterfaceConductivity { get; }

        public SimEdge(SimNode target, float interfaceConductivity)
        {
            Target = target;
            InterfaceConductivity = interfaceConductivity;
        }
    }

    public readonly struct ThermalTimePoint
    {
        public int TimeSeconds { get; }
        public bool FireActive { get; }
        public float AvgPieceTemp { get; }
        public float MinPieceTemp { get; }
        public float MaxPieceTemp { get; }
        public float PlayerPerceivedTemp { get; }

        public ThermalTimePoint(int timeSeconds, bool fireActive, float avg, float min, float max, float perceived)
        {
            TimeSeconds = timeSeconds;
            FireActive = fireActive;
            AvgPieceTemp = avg;
            MinPieceTemp = min;
            MaxPieceTemp = max;
            PlayerPerceivedTemp = perceived;
        }
    }

    public class ThermalSimulationReport
    {
        public string BuildName { get; set; } = string.Empty;
        public string BiomeName { get; set; } = string.Empty;
        public float AmbientTemp { get; set; }
        public float EquilibriumAvgPieceTemp { get; set; }
        public float EquilibriumMinPieceTemp { get; set; }
        public float EquilibriumMaxPieceTemp { get; set; }
        public float EquilibriumStructuralWarmth { get; set; }
        public float EquilibriumDirectFlameWarmth { get; set; }
        public float EquilibriumPerceivedTemp { get; set; }
        public float TotalFirePowerWatts { get; set; }
        public float TotalAbsorbedWatts { get; set; }
        public int TimeToEquilibriumSeconds { get; set; }
        public int FireOffTimeSeconds { get; set; }
        public bool ReachedEquilibrium { get; set; }
        public int NodeCount { get; set; }
        public int EdgeCount { get; set; }
        public List<SimNode> EquilibriumNodes { get; } = new List<SimNode>();
        public List<ThermalFireSnapshot> Fires { get; } = new List<ThermalFireSnapshot>();
        public ThermalVec3 PlayerPosition { get; set; }
        public List<ThermalTimePoint> TimeSeries { get; } = new List<ThermalTimePoint>();
        public Dictionary<int, List<float>> NodeTemperatureSeries { get; } = new Dictionary<int, List<float>>();
    }

    /// <summary>
    /// Single source of truth for VikingClimate's pure thermodynamic math.
    /// Shared by both the live Unity mod and the offline xUnit test suite.
    /// </summary>
    public static class ThermalSolverCore
    {
        public static float ComputeInterfaceConductivity(
            float k1,
            float k2,
            string mat1,
            string mat2,
            float dissimilarRatio)
        {
            float denom = Math.Max(0.001f, k1 + k2);
            float baseK = (2.0f * k1 * k2) / denom;
            if (!string.Equals(mat1, mat2, StringComparison.OrdinalIgnoreCase))
            {
                float clamped = Math.Min(1.0f, Math.Max(0.0f, dissimilarRatio));
                baseK *= clamped;
            }
            return baseK;
        }

        public static float ComputeEffectiveAirLoss(
            float airLossRate,
            float coverPercentage,
            bool underRoof,
            float unroofedFactor,
            float shelterAirLossBeta)
        {
            float rawShelter = coverPercentage * (underRoof ? 1.0f : unroofedFactor);
            float shelter = Math.Min(1.0f, Math.Max(0.0f, rawShelter));
            float insul;
            if (shelterAirLossBeta <= 0.001f)
            {
                insul = shelter > 0.001f ? 1.0f : 0.0f;
            }
            else
            {
                insul = Math.Min(1.0f, Math.Max(0.0f, shelter / shelterAirLossBeta));
            }
            return airLossRate * Math.Max(0.0f, 1.0f - insul);
        }

        public static float ComputeConvectiveDemand(
            float distance,
            float radius,
            float maxWattsPerPiece,
            float absorption)
        {
            if (distance > radius || distance < 0.01f || radius <= 0.001f)
            {
                return 0.0f;
            }
            float weight = Math.Max(0.0f, 1.0f - (distance / radius));
            return maxWattsPerPiece * weight * absorption;
        }

        public static float ComputeDirectFlameWarmth(
            float firePowerWatts,
            float distanceToPlayer,
            float directFlameWarmthCoeff)
        {
            float d2 = Math.Max(1.0f, distanceToPlayer * distanceToPlayer);
            return (firePowerWatts * directFlameWarmthCoeff) / d2;
        }

        public static List<SimNode> BuildSimGraph(ThermalBuildSnapshot snapshot, ThermalSimulationParams p, float initialTemp)
        {
            var nodes = new List<SimNode>(snapshot.Nodes.Count);
            var byId = new Dictionary<int, SimNode>(snapshot.Nodes.Count);

            for (int i = 0; i < snapshot.Nodes.Count; i++)
            {
                var node = new SimNode(snapshot.Nodes[i], p, initialTemp);
                nodes.Add(node);
                byId[node.Id] = node;
            }

            for (int i = 0; i < snapshot.Edges.Count; i++)
            {
                var e = snapshot.Edges[i];
                if (e.A == e.B) continue;
                if (byId.TryGetValue(e.A, out var na) && byId.TryGetValue(e.B, out var nb))
                {
                    float k = ComputeInterfaceConductivity(
                        na.MaterialConductivity,
                        nb.MaterialConductivity,
                        na.MaterialType,
                        nb.MaterialType,
                        p.DissimilarMaterialJointConductanceRatio);
                    na.Edges.Add(new SimEdge(nb, k));
                    nb.Edges.Add(new SimEdge(na, k));
                }
            }

            return nodes;
        }

        public static float ApplyConvectiveHeat(
            List<SimNode> nodes,
            IReadOnlyList<ThermalFireSnapshot> fires,
            ThermalSimulationParams p,
            out float totalFirePower)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].DirectHeatFlux = 0.0f;
            }

            totalFirePower = 0.0f;
            float totalAbsorbed = 0.0f;
            var demands = new float[nodes.Count];

            for (int f = 0; f < fires.Count; f++)
            {
                var fire = fires[f];
                if (!fire.IsActive || string.Equals(fire.FireType, "Industrial", StringComparison.OrdinalIgnoreCase)) continue;

                var spec = p.GetFire(fire.FireType);
                totalFirePower += spec.TotalWatts;

                float fx = fire.Position.X;
                float fy = fire.Position.Y + 0.20f;
                float fz = fire.Position.Z;

                float totalDemand = 0.0f;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    float dx = n.Position.X - fx;
                    float dy = n.Position.Y - fy;
                    float dz = n.Position.Z - fz;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);

                    float d = ComputeConvectiveDemand(dist, spec.Radius, spec.MaxWattsPerPiece, n.DirectAbsorption);
                    demands[i] = d;
                    totalDemand += d;
                }

                float scale = totalDemand > spec.TotalWatts ? (spec.TotalWatts / totalDemand) : 1.0f;
                for (int i = 0; i < nodes.Count; i++)
                {
                    if (demands[i] > 0.001f)
                    {
                        float energy = demands[i] * scale;
                        nodes[i].DirectHeatFlux += energy;
                        totalAbsorbed += energy;
                    }
                }
            }

            return totalAbsorbed;
        }

        public static float StepRelaxation(List<SimNode> nodes, float ambientTemp, float dt)
        {
            // Phase 1: Environmental Exchange
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                node.TempAtStepStart = node.CurrentTemperature;
                node.DeltaEnergy = 0.0f;
                node.DesiredOutSum = 0.0f;
                node.DesiredInSum = 0.0f;
                node.MinColdNeighborTemp = float.MaxValue;
                node.MaxHotNeighborTemp = float.MinValue;
                node.ScaleOut = 1.0f;
                node.ScaleIn = 1.0f;

                if (node.DirectHeatFlux > 0.001f)
                {
                    node.DeltaEnergy += node.DirectHeatFlux * dt;
                }
                float airFlux = node.EffectiveAirLossRate * (ambientTemp - node.CurrentTemperature);
                node.DeltaEnergy += airFlux * dt;
            }

            // Phase 2: Accumulate Desired Conduction & Neighbor Extrema
            for (int i = 0; i < nodes.Count; i++)
            {
                var nodeA = nodes[i];
                for (int e = 0; e < nodeA.Edges.Count; e++)
                {
                    var edge = nodeA.Edges[e];
                    var nodeB = edge.Target;
                    if (nodeA.Id >= nodeB.Id) continue;

                    float deltaT = nodeA.CurrentTemperature - nodeB.CurrentTemperature;
                    if (Math.Abs(deltaT) < 0.001f) continue;

                    var hot = deltaT > 0.0f ? nodeA : nodeB;
                    var cold = deltaT > 0.0f ? nodeB : nodeA;
                    float desiredEnergy = edge.InterfaceConductivity * Math.Abs(deltaT) * dt;

                    hot.DesiredOutSum += desiredEnergy;
                    cold.DesiredInSum += desiredEnergy;

                    if (cold.CurrentTemperature < hot.MinColdNeighborTemp) hot.MinColdNeighborTemp = cold.CurrentTemperature;
                    if (hot.CurrentTemperature > cold.MaxHotNeighborTemp) cold.MaxHotNeighborTemp = hot.CurrentTemperature;
                }
            }

            // Phase 3: Dual-Capacity Node Scaling Factors
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                float cap = node.HeatCapacity;

                if (node.DesiredOutSum > 0.001f && node.MinColdNeighborTemp < float.MaxValue)
                {
                    float maxShed = cap * Math.Max(0.0f, node.CurrentTemperature - node.MinColdNeighborTemp) * 0.45f;
                    if (node.DesiredOutSum > maxShed)
                    {
                        node.ScaleOut = maxShed / node.DesiredOutSum;
                    }
                }

                if (node.DesiredInSum > 0.001f && node.MaxHotNeighborTemp > float.MinValue)
                {
                    float maxAbsorb = cap * Math.Max(0.0f, node.MaxHotNeighborTemp - node.CurrentTemperature) * 0.45f;
                    if (node.DesiredInSum > maxAbsorb)
                    {
                        node.ScaleIn = maxAbsorb / node.DesiredInSum;
                    }
                }
            }

            // Phase 4: Symmetrically Scaled Pairwise Conduction
            for (int i = 0; i < nodes.Count; i++)
            {
                var nodeA = nodes[i];
                for (int e = 0; e < nodeA.Edges.Count; e++)
                {
                    var edge = nodeA.Edges[e];
                    var nodeB = edge.Target;
                    if (nodeA.Id >= nodeB.Id) continue;

                    float deltaT = nodeA.CurrentTemperature - nodeB.CurrentTemperature;
                    if (Math.Abs(deltaT) < 0.001f) continue;

                    var hot = deltaT > 0.0f ? nodeA : nodeB;
                    var cold = deltaT > 0.0f ? nodeB : nodeA;
                    float desiredEnergy = edge.InterfaceConductivity * Math.Abs(deltaT) * dt;
                    float actualEnergy = desiredEnergy * Math.Min(hot.ScaleOut, cold.ScaleIn);

                    hot.DeltaEnergy -= actualEnergy;
                    cold.DeltaEnergy += actualEnergy;
                }
            }

            // Phase 5: Commit Temperature Updates
            float maxDelta = 0.0f;
            for (int i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                float nextTemp = node.CurrentTemperature + (node.DeltaEnergy / node.HeatCapacity);
                nextTemp = Math.Min(ambientTemp + 95.0f, Math.Max(ambientTemp - 15.0f, nextTemp));
                node.CurrentTemperature = nextTemp;

                float d = Math.Abs(nextTemp - node.TempAtStepStart);
                if (d > maxDelta) maxDelta = d;
            }
            return maxDelta;
        }

        public static void SolveExactEquilibrium(List<SimNode> nodes, float ambientTemp, int maxIterations = 500)
        {
            var dT = new float[nodes.Count];
            var indexOf = new Dictionary<int, int>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                indexOf[nodes[i].Id] = i;
            }

            for (int iter = 0; iter < maxIterations; iter++)
            {
                float maxDiff = 0.0f;
                for (int i = 0; i < nodes.Count; i++)
                {
                    var n = nodes[i];
                    float sumK = n.EffectiveAirLossRate;
                    float rhs = n.DirectHeatFlux;

                    for (int e = 0; e < n.Edges.Count; e++)
                    {
                        var edge = n.Edges[e];
                        sumK += edge.InterfaceConductivity;
                        rhs += edge.InterfaceConductivity * dT[indexOf[edge.Target.Id]];
                    }

                    float next = sumK > 0.0001f ? Math.Min(95.0f, Math.Max(-15.0f, rhs / sumK)) : 0.0f;
                    float diff = Math.Abs(next - dT[i]);
                    if (diff > maxDiff) maxDiff = diff;
                    dT[i] = next;
                }
                if (maxDiff < 1e-4f) break;
            }

            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].CurrentTemperature = ambientTemp + dT[i];
            }
        }

        public static ThermalSimulationReport RunTransientSimulation(
            ThermalBuildSnapshot snapshot,
            ThermalSimulationParams p,
            float ambientTemp,
            string biomeName,
            int maxWarmUpSeconds = 28800,
            int maxCoolDownSeconds = 28800,
            int sampleIntervalSeconds = 10,
            float hotStartFraction = 0.5f)
        {
            var report = new ThermalSimulationReport
            {
                BuildName = snapshot.Name,
                BiomeName = biomeName,
                AmbientTemp = ambientTemp,
                NodeCount = snapshot.Nodes.Count,
                EdgeCount = snapshot.Edges.Count,
                PlayerPosition = snapshot.PlayerPosition
            };
            report.Fires.AddRange(snapshot.Fires);

            // 1. Exact Equilibrium
            var eqNodes = BuildSimGraph(snapshot, p, ambientTemp);
            float absorbed = ApplyConvectiveHeat(eqNodes, snapshot.Fires, p, out float totalPower);
            SolveExactEquilibrium(eqNodes, ambientTemp);

            float sumEq = 0.0f, minEq = float.MaxValue, maxEq = float.MinValue;
            for (int i = 0; i < eqNodes.Count; i++)
            {
                float t = eqNodes[i].CurrentTemperature;
                sumEq += t;
                if (t < minEq) minEq = t;
                if (t > maxEq) maxEq = t;
                report.EquilibriumNodes.Add(eqNodes[i]);
            }

            float avgEq = eqNodes.Count > 0 ? sumEq / eqNodes.Count : ambientTemp;
            float directFlameEq = ComputeTotalDirectFlame(snapshot.Fires, snapshot.PlayerPosition, p);

            report.EquilibriumAvgPieceTemp = avgEq;
            report.EquilibriumMinPieceTemp = eqNodes.Count > 0 ? minEq : ambientTemp;
            report.EquilibriumMaxPieceTemp = eqNodes.Count > 0 ? maxEq : ambientTemp;
            report.EquilibriumStructuralWarmth = Math.Max(0.0f, avgEq - ambientTemp);
            report.EquilibriumDirectFlameWarmth = directFlameEq;
            report.EquilibriumPerceivedTemp = ambientTemp + report.EquilibriumStructuralWarmth + directFlameEq;
            report.TotalFirePowerWatts = totalPower;
            report.TotalAbsorbedWatts = absorbed;

            // 2. Transient Warm-Up until every node reaches equilibrium (within 0.25°C) + plateau, then Cool-Down
            var trNodes = BuildSimGraph(snapshot, p, ambientTemp);
            if (hotStartFraction > 0.0f)
            {
                for (int i = 0; i < trNodes.Count; i++)
                {
                    trNodes[i].CurrentTemperature = ambientTemp + hotStartFraction * (eqNodes[i].CurrentTemperature - ambientTemp);
                }
            }
            ApplyConvectiveHeat(trNodes, snapshot.Fires, p, out _);

            var rawPoints = new List<ThermalTimePoint>(512);
            var rawNodeTemps = new float[trNodes.Count];
            var rawNodeSeries = new List<float[]>(512);

            void RecordSample(int tSec, bool fireOn)
            {
                float sum = 0.0f, min = float.MaxValue, max = float.MinValue;
                var snapTemps = new float[trNodes.Count];
                for (int i = 0; i < trNodes.Count; i++)
                {
                    float temp = trNodes[i].CurrentTemperature;
                    snapTemps[i] = temp;
                    sum += temp;
                    if (temp < min) min = temp;
                    if (temp > max) max = temp;
                }
                float avg = trNodes.Count > 0 ? sum / trNodes.Count : ambientTemp;
                float structWarmth = Math.Max(0.0f, avg - ambientTemp);
                float flame = fireOn ? directFlameEq : 0.0f;
                rawPoints.Add(new ThermalTimePoint(
                    tSec,
                    fireOn,
                    avg,
                    trNodes.Count > 0 ? min : ambientTemp,
                    trNodes.Count > 0 ? max : ambientTemp,
                    ambientTemp + structWarmth + flame));
                rawNodeSeries.Add(snapTemps);
            }

            int elapsedSec = 0;
            int eqReachedAt = -1;

            while (elapsedSec <= maxWarmUpSeconds)
            {
                if (elapsedSec % sampleIntervalSeconds == 0) RecordSample(elapsedSec, true);

                if (eqReachedAt < 0)
                {
                    bool allAtEq = true;
                    for (int i = 0; i < trNodes.Count; i++)
                    {
                        if (Math.Abs(trNodes[i].CurrentTemperature - eqNodes[i].CurrentTemperature) > 0.25f)
                        {
                            allAtEq = false;
                            break;
                        }
                    }
                    if (allAtEq) eqReachedAt = elapsedSec;
                }

                if (eqReachedAt >= 0)
                {
                    int plateauHold = Math.Min(600, Math.Max(60, eqReachedAt / 12));
                    if (elapsedSec >= eqReachedAt + plateauHold)
                    {
                        break;
                    }
                }

                StepRelaxation(trNodes, ambientTemp, p.StructuralRelaxationRate);
                elapsedSec++;
            }

            report.ReachedEquilibrium = eqReachedAt >= 0;
            if (eqReachedAt < 0) eqReachedAt = elapsedSec;
            report.TimeToEquilibriumSeconds = eqReachedAt;
            report.FireOffTimeSeconds = elapsedSec;

            // Ensure exact FireOff point is recorded
            if (rawPoints.Count == 0 || rawPoints[rawPoints.Count - 1].TimeSeconds != elapsedSec)
            {
                RecordSample(elapsedSec, true);
            }

            // Turn off fires and cool down until within 0.2°C of ambient
            for (int i = 0; i < trNodes.Count; i++) trNodes[i].DirectHeatFlux = 0.0f;

            int coolEnd = elapsedSec + maxCoolDownSeconds;
            while (elapsedSec < coolEnd)
            {
                StepRelaxation(trNodes, ambientTemp, p.StructuralRelaxationRate);
                elapsedSec++;

                bool allCooled = true;
                for (int i = 0; i < trNodes.Count; i++)
                {
                    if (Math.Abs(trNodes[i].CurrentTemperature - ambientTemp) > 0.15f)
                    {
                        allCooled = false;
                        break;
                    }
                }

                if (elapsedSec % sampleIntervalSeconds == 0 || allCooled || elapsedSec == coolEnd)
                {
                    RecordSample(elapsedSec, false);
                }

                if (allCooled) break;
            }

            // Downsample to at most ~180 points while preserving t=0, FireOff, and final point
            int targetMax = 180;
            int step = rawPoints.Count > targetMax ? (int)Math.Ceiling((double)rawPoints.Count / targetMax) : 1;

            for (int i = 0; i < trNodes.Count; i++)
            {
                report.NodeTemperatureSeries[trNodes[i].Id] = new List<float>(Math.Min(rawPoints.Count, targetMax + 4));
            }

            for (int idx = 0; idx < rawPoints.Count; idx++)
            {
                bool isKey = idx == 0 || idx == rawPoints.Count - 1 || rawPoints[idx].TimeSeconds == report.FireOffTimeSeconds;
                if (idx % step == 0 || isKey)
                {
                    report.TimeSeries.Add(rawPoints[idx]);
                    for (int i = 0; i < trNodes.Count; i++)
                    {
                        report.NodeTemperatureSeries[trNodes[i].Id].Add(rawNodeSeries[idx][i]);
                    }
                }
            }

            return report;
        }

        private static float ComputeTotalDirectFlame(
            IReadOnlyList<ThermalFireSnapshot> fires,
            ThermalVec3 playerPos,
            ThermalSimulationParams p)
        {
            float total = 0.0f;
            for (int i = 0; i < fires.Count; i++)
            {
                var f = fires[i];
                if (!f.IsActive || string.Equals(f.FireType, "Industrial", StringComparison.OrdinalIgnoreCase)) continue;
                float dx = f.Position.X - playerPos.X;
                float dy = f.Position.Y - (playerPos.Y + 1.0f);
                float dz = f.Position.Z - playerPos.Z;
                float dist = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (dist > 8.0f) continue;

                var spec = p.GetFire(f.FireType);
                total += ComputeDirectFlameWarmth(spec.TotalWatts, dist, p.DirectFlameWarmthCoeff);
            }
            return Math.Min(p.DirectFlameWarmthMax, Math.Max(0.0f, total));
        }
    }
}
