using System;
using System.Collections.Generic;

namespace VikingClimate.Features.Temperature.Simulation
{
    public readonly struct MaterialThermalSpec
    {
        public float HeatCapacity { get; }
        public float AirLoss { get; }
        public float Conductivity { get; }
        public float Absorption { get; }

        public MaterialThermalSpec(float heatCapacity, float airLoss, float conductivity, float absorption)
        {
            HeatCapacity = heatCapacity;
            AirLoss = airLoss;
            Conductivity = conductivity;
            Absorption = absorption;
        }
    }

    public readonly struct ConvectiveFireSpec
    {
        public float TotalWatts { get; }
        public float MaxWattsPerPiece { get; }
        public float Radius { get; }

        public ConvectiveFireSpec(float totalWatts, float maxWattsPerPiece, float radius)
        {
            TotalWatts = totalWatts;
            MaxWattsPerPiece = maxWattsPerPiece;
            Radius = radius;
        }
    }

    /// <summary>
    /// Single source of truth for all VikingClimate thermal constants, material defaults,
    /// and convective heat source parameters. Used by ModConfig, runtime fallbacks, and offline tests.
    /// </summary>
    public static class ThermalDefaults
    {
        // Graph & Shelter
        public const float DissimilarMaterialJointConductanceRatio = 0.08f;
        public const float ShelterAirLossBeta = 1.0f;
        public const float InsulationUnroofedFactor = 0.10f;
        public const float DirectFlameWarmthCoeff = 0.008f;
        public const float DirectFlameWarmthMax = 18.0f;
        public const float StructuralRelaxationRate = 1.0f;

        // Materials: HeatCapacity (J/°C), AirLoss (W/°C), Conductivity (W/°C), Absorption (0..1)
        public const float StoneHeatCapacity = 800.0f;
        public const float StoneAirLoss = 0.5f;
        public const float StoneConductivity = 20.0f;
        public const float StoneAbsorption = 1.0f;

        public const float WoodHeatCapacity = 200.0f;
        public const float WoodAirLoss = 2.5f;
        public const float WoodConductivity = 12.0f;
        public const float WoodAbsorption = 1.0f;

        public const float CoreWoodHeatCapacity = 300.0f;
        public const float CoreWoodAirLoss = 2.0f;
        public const float CoreWoodConductivity = 25.0f;
        public const float CoreWoodAbsorption = 1.0f;

        public const float MetalHeatCapacity = 200.0f;
        public const float MetalAirLoss = 2.0f;
        public const float MetalConductivity = 120.0f;
        public const float MetalAbsorption = 1.0f;

        public const float CrystalHeatCapacity = 60.0f;
        public const float CrystalAirLoss = 3.5f;
        public const float CrystalConductivity = 50.0f;
        public const float CrystalAbsorption = 0.85f;

        // Convective Heat Sources: TotalWatts, MaxWattsPerPiece, Radius (m)
        public const float CampfireTotalWatts = 400.0f;
        public const float CampfireMaxWattsPerPiece = 10.0f;
        public const float CampfireRadius = 8.0f;

        public const float HearthTotalWatts = 3200.0f;
        public const float HearthMaxWattsPerPiece = 25.0f;
        public const float HearthRadius = 16.0f;

        public const float StandingBrazierTotalWatts = 600.0f;
        public const float StandingBrazierMaxWattsPerPiece = 15.0f;
        public const float StandingBrazierRadius = 8.0f;

        public const float HangingBrazierTotalWatts = 600.0f;
        public const float HangingBrazierMaxWattsPerPiece = 15.0f;
        public const float HangingBrazierRadius = 8.0f;

        public const float BonfireTotalWatts = 2000.0f;
        public const float BonfireMaxWattsPerPiece = 20.0f;
        public const float BonfireRadius = 16.0f;

        public const float IndustrialTotalWatts = 3000.0f;
        public const float IndustrialMaxWattsPerPiece = 40.0f;
        public const float IndustrialRadius = 12.0f;

        public const float TorchTotalWatts = 50.0f;
        public const float TorchMaxWattsPerPiece = 10.0f;
        public const float TorchRadius = 3.0f;
    }

    /// <summary>
    /// Pure-C# parameter set for thermal graph simulation.
    /// Defaults match ModConfig.cs so in-game and offline unit/integration tests share identical physics.
    /// </summary>
    public class ThermalSimulationParams
    {
        public Dictionary<string, MaterialThermalSpec> Materials { get; } = new Dictionary<string, MaterialThermalSpec>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ConvectiveFireSpec> Fires { get; } = new Dictionary<string, ConvectiveFireSpec>(StringComparer.OrdinalIgnoreCase);

        public float DissimilarMaterialJointConductanceRatio { get; set; } = ThermalDefaults.DissimilarMaterialJointConductanceRatio;
        public float ShelterAirLossBeta { get; set; } = ThermalDefaults.ShelterAirLossBeta;
        public float InsulationUnroofedFactor { get; set; } = ThermalDefaults.InsulationUnroofedFactor;
        public float DirectFlameWarmthCoeff { get; set; } = ThermalDefaults.DirectFlameWarmthCoeff;
        public float DirectFlameWarmthMax { get; set; } = ThermalDefaults.DirectFlameWarmthMax;
        public float StructuralRelaxationRate { get; set; } = ThermalDefaults.StructuralRelaxationRate;

        public MaterialThermalSpec GetMaterial(string matType)
        {
            if (!string.IsNullOrEmpty(matType) && Materials.TryGetValue(matType, out var spec))
            {
                return spec;
            }
            return Materials["Wood"];
        }

        public ConvectiveFireSpec GetFire(string fireType)
        {
            if (!string.IsNullOrEmpty(fireType) && Fires.TryGetValue(fireType, out var spec))
            {
                return spec;
            }
            return Fires["Campfire"];
        }

        public static ThermalSimulationParams CreateDefault()
        {
            var p = new ThermalSimulationParams();

            p.Materials["Stone"] = new MaterialThermalSpec(ThermalDefaults.StoneHeatCapacity, ThermalDefaults.StoneAirLoss, ThermalDefaults.StoneConductivity, ThermalDefaults.StoneAbsorption);
            p.Materials["Wood"] = new MaterialThermalSpec(ThermalDefaults.WoodHeatCapacity, ThermalDefaults.WoodAirLoss, ThermalDefaults.WoodConductivity, ThermalDefaults.WoodAbsorption);
            p.Materials["CoreWood"] = new MaterialThermalSpec(ThermalDefaults.CoreWoodHeatCapacity, ThermalDefaults.CoreWoodAirLoss, ThermalDefaults.CoreWoodConductivity, ThermalDefaults.CoreWoodAbsorption);
            p.Materials["Metal"] = new MaterialThermalSpec(ThermalDefaults.MetalHeatCapacity, ThermalDefaults.MetalAirLoss, ThermalDefaults.MetalConductivity, ThermalDefaults.MetalAbsorption);
            p.Materials["Crystal"] = new MaterialThermalSpec(ThermalDefaults.CrystalHeatCapacity, ThermalDefaults.CrystalAirLoss, ThermalDefaults.CrystalConductivity, ThermalDefaults.CrystalAbsorption);

            p.Fires["Campfire"] = new ConvectiveFireSpec(ThermalDefaults.CampfireTotalWatts, ThermalDefaults.CampfireMaxWattsPerPiece, ThermalDefaults.CampfireRadius);
            p.Fires["Hearth"] = new ConvectiveFireSpec(ThermalDefaults.HearthTotalWatts, ThermalDefaults.HearthMaxWattsPerPiece, ThermalDefaults.HearthRadius);
            p.Fires["StandingBrazier"] = new ConvectiveFireSpec(ThermalDefaults.StandingBrazierTotalWatts, ThermalDefaults.StandingBrazierMaxWattsPerPiece, ThermalDefaults.StandingBrazierRadius);
            p.Fires["HangingBrazier"] = new ConvectiveFireSpec(ThermalDefaults.HangingBrazierTotalWatts, ThermalDefaults.HangingBrazierMaxWattsPerPiece, ThermalDefaults.HangingBrazierRadius);
            p.Fires["Bonfire"] = new ConvectiveFireSpec(ThermalDefaults.BonfireTotalWatts, ThermalDefaults.BonfireMaxWattsPerPiece, ThermalDefaults.BonfireRadius);
            p.Fires["Industrial"] = new ConvectiveFireSpec(ThermalDefaults.IndustrialTotalWatts, ThermalDefaults.IndustrialMaxWattsPerPiece, ThermalDefaults.IndustrialRadius);
            p.Fires["Torch"] = new ConvectiveFireSpec(ThermalDefaults.TorchTotalWatts, ThermalDefaults.TorchMaxWattsPerPiece, ThermalDefaults.TorchRadius);

            return p;
        }
    }
}
