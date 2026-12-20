using VikingClimate.Features.Temperature.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace VikingClimate.Tests;

public class ThermalEquilibriumTests
{
    private readonly ITestOutputHelper _output;

    public ThermalEquilibriumTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void RelaxationStep_ConservesConductiveEnergy_InClosedSystem()
    {
        var p = ThermalSimulationParams.CreateDefault();
        foreach (var key in p.Materials.Keys.ToList())
        {
            var m = p.Materials[key];
            p.Materials[key] = new MaterialThermalSpec(m.HeatCapacity, 0.0f, m.Conductivity, m.Absorption);
        }

        var snap = BuildFactory.CreateGridBuild("ClosedBox", 4, 4, 4, "Stone", "Wood", "Wood", 0, "Campfire", 0);
        var nodes = ThermalSolverCore.BuildSimGraph(snap, p, initialTemp: 10.0f);
        nodes[0].CurrentTemperature = 50.0f;

        float initialEnergy = nodes.Sum(n => n.HeatCapacity * n.CurrentTemperature);
        for (int i = 0; i < 60; i++)
        {
            ThermalSolverCore.StepRelaxation(nodes, ambientTemp: 10.0f, dt: 1.0f);
        }
        float finalEnergy = nodes.Sum(n => n.HeatCapacity * n.CurrentTemperature);

        Assert.InRange(Math.Abs(finalEnergy - initialEnergy), 0.0f, 0.1f);
    }

    [Fact]
    public void IterativeRelaxation_ConvergesToExactEquilibrium()
    {
        var p = ThermalSimulationParams.CreateDefault();
        var snap = BuildFactory.CreateGridBuild("ConvergenceHut", 4, 4, 4, "Wood", "Wood", "Wood", 0, "Campfire", 1);

        var eqNodes = ThermalSolverCore.BuildSimGraph(snap, p, 15.0f);
        ThermalSolverCore.ApplyConvectiveHeat(eqNodes, snap.Fires, p, out _);
        ThermalSolverCore.SolveExactEquilibrium(eqNodes, 15.0f);

        var iterNodes = ThermalSolverCore.BuildSimGraph(snap, p, 15.0f);
        ThermalSolverCore.ApplyConvectiveHeat(iterNodes, snap.Fires, p, out _);
        for (int i = 0; i < 1800; i++)
        {
            ThermalSolverCore.StepRelaxation(iterNodes, 15.0f, 1.0f);
        }

        for (int i = 0; i < eqNodes.Count; i++)
        {
            Assert.InRange(Math.Abs(eqNodes[i].CurrentTemperature - iterNodes[i].CurrentTemperature), 0.0f, 0.15f);
        }
    }

    [Fact]
    public void DissimilarMaterialJoint_CreatesThermalContactBarrier()
    {
        var p = ThermalSimulationParams.CreateDefault();
        float sameMatK = ThermalSolverCore.ComputeInterfaceConductivity(40f, 40f, "Stone", "Stone", p.DissimilarMaterialJointConductanceRatio);
        float diffMatK = ThermalSolverCore.ComputeInterfaceConductivity(40f, 40f, "Stone", "Wood", p.DissimilarMaterialJointConductanceRatio);

        Assert.Equal(40f, sameMatK, precision: 3);
        Assert.Equal(40f * p.DissimilarMaterialJointConductanceRatio, diffMatK, precision: 3);
    }

    [Fact]
    public void FixtureBuilds_IfPresent_SimulateCleanly()
    {
        var p = ThermalSimulationParams.CreateDefault();
        var fixtures = BuildFactory.LoadFixtureBuilds();
        foreach (var build in fixtures)
        {
            var report = ThermalSolverCore.RunTransientSimulation(build, p, 10.0f, "Black Forest (10°C)", 600, 300, 30);
            _output.WriteLine($"[Fixture] {build.Name} | Nodes: {report.NodeCount} | AvgPiece: {report.EquilibriumAvgPieceTemp:F1}°C | Perceived: {report.EquilibriumPerceivedTemp:F1}°C");
            Assert.True(report.NodeCount > 0);
        }
    }

    [Fact]
    public void GenerateThermalDashboardReport()
    {
        var p = ThermalSimulationParams.CreateDefault();
        var builds = BuildFactory.LoadFixtureBuilds();
        if (builds.Count == 0)
        {
            builds.Add(BuildFactory.CreateGridBuild("Fallback Hut (4x4m, Campfire)", 4, 4, 4, "Wood", "Wood", "Wood", 0, "Campfire", 1));
        }

        var reports = new List<ThermalSimulationReport>();
        foreach (var build in builds)
        {
            var report = ThermalSolverCore.RunTransientSimulation(build, p, ambientTemp: 0.0f, biomeName: "Delta");
            string eqStr = report.ReachedEquilibrium ? $"{report.TimeToEquilibriumSeconds / 60.0:F1}m" : $">{report.TimeToEquilibriumSeconds / 60.0:F0}m(Cap)";
            _output.WriteLine($"{build.Name,-42} | {report.NodeCount,3} pcs | {report.TotalAbsorbedWatts,6:F0}/{report.TotalFirePowerWatts,5:F0}W | dT Avg: +{report.EquilibriumAvgPieceTemp,5:F1}°C (Min +{report.EquilibriumMinPieceTemp,4:F1}°, Max +{report.EquilibriumMaxPieceTemp,5:F1}°) | Eq: {eqStr}");
            reports.Add(report);
        }

        string path = DashboardGenerator.Generate(reports);
        _output.WriteLine($"Generated dashboard with {reports.Count} build simulations at: {path}");
        Assert.True(File.Exists(path));
    }
}
