using System.Text.Json;
using VikingClimate.Features.Temperature.Simulation;

namespace VikingClimate.Tests;

public static class BuildFactory
{
    public static ThermalBuildSnapshot CreateGridBuild(
        string name,
        int widthMeters,
        int depthMeters,
        int wallHeightMeters,
        string floorMat,
        string wallMat,
        string roofMat,
        int crystalWindows,
        string fireType,
        int fireCount = 1)
    {
        var snap = new ThermalBuildSnapshot
        {
            Name = name,
            ExportedUtc = DateTime.UtcNow.ToString("O"),
            PlayerPosition = new ThermalVec3(0f, 0f, 0f)
        };

        int nx = Math.Max(1, widthMeters / 2);
        int nz = Math.Max(1, depthMeters / 2);
        int ny = Math.Max(1, wallHeightMeters / 2);
        float halfW = widthMeters * 0.5f;
        float halfD = depthMeters * 0.5f;
        int nextId = 1;

        void Add(float x, float y, float z, float sx, float sy, float sz, string mat, string pieceName, float cover, bool underRoof)
        {
            snap.Nodes.Add(new ThermalNodeSnapshot
            {
                Id = nextId++,
                Name = pieceName,
                MaterialType = mat,
                Position = new ThermalVec3(x - halfW, y, z - halfD),
                BoundsSize = new ThermalVec3(sx, sy, sz),
                CoverPercentage = cover,
                UnderRoof = underRoof
            });
        }

        // Floor
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Add((ix + 0.5f) * 2f, 0f, (iz + 0.5f) * 2f, 2f, 0.2f, 2f, floorMat, $"{floorMat}_floor", 0.92f, true);
            }
        }

        // Perimeter walls
        int winPlaced = 0;
        for (int iy = 0; iy < ny; iy++)
        {
            float y = iy * 2f + 1f;
            for (int ix = 0; ix < nx; ix++)
            {
                bool w1 = iy == 0 && winPlaced < crystalWindows && ix == nx / 2;
                if (w1) winPlaced++;
                Add((ix + 0.5f) * 2f, y, 0f, 2f, 2f, 0.3f, w1 ? "Crystal" : wallMat, w1 ? "crystal_wall" : $"{wallMat}_wall", 0.72f, true);

                bool w2 = iy == 0 && winPlaced < crystalWindows && ix == nx / 2;
                if (w2) winPlaced++;
                Add((ix + 0.5f) * 2f, y, depthMeters, 2f, 2f, 0.3f, w2 ? "Crystal" : wallMat, w2 ? "crystal_wall" : $"{wallMat}_wall", 0.72f, true);
            }
            for (int iz = 0; iz < nz; iz++)
            {
                bool w3 = iy == 0 && winPlaced < crystalWindows && iz == nz / 2;
                if (w3) winPlaced++;
                Add(0f, y, (iz + 0.5f) * 2f, 0.3f, 2f, 2f, w3 ? "Crystal" : wallMat, w3 ? "crystal_wall" : $"{wallMat}_wall", 0.72f, true);

                bool w4 = iy == 0 && winPlaced < crystalWindows && iz == nz / 2;
                if (w4) winPlaced++;
                Add(widthMeters, y, (iz + 0.5f) * 2f, 0.3f, 2f, 2f, w4 ? "Crystal" : wallMat, w4 ? "crystal_wall" : $"{wallMat}_wall", 0.72f, true);
            }
        }

        // Roof
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Add((ix + 0.5f) * 2f, wallHeightMeters + 0.5f, (iz + 0.5f) * 2f, 2f, 0.3f, 2f, roofMat, $"{roofMat}_roof", 0.85f, false);
            }
        }

        // Snapped edges (2.45m center-to-center threshold on 2m grid)
        for (int i = 0; i < snap.Nodes.Count; i++)
        {
            for (int j = i + 1; j < snap.Nodes.Count; j++)
            {
                var a = snap.Nodes[i].Position;
                var b = snap.Nodes[j].Position;
                float dx = a.X - b.X;
                float dy = a.Y - b.Y;
                float dz = a.Z - b.Z;
                if (dx * dx + dy * dy + dz * dz <= 2.45f * 2.45f)
                {
                    snap.Edges.Add(new ThermalEdgeSnapshot { A = snap.Nodes[i].Id, B = snap.Nodes[j].Id });
                }
            }
        }

        // Fires
        for (int f = 0; f < fireCount; f++)
        {
            float fx = fireCount == 1 ? 0f : -halfW + (widthMeters * (f + 1f)) / (fireCount + 1f);
            snap.Fires.Add(new ThermalFireSnapshot
            {
                Name = fireType,
                FireType = fireType,
                Position = new ThermalVec3(fx, 0.2f, 0f),
                IsActive = true
            });
        }

        snap.PlayerPosition = new ThermalVec3(Math.Min(2.2f, halfW * 0.6f), 0f, 0f);
        return snap;
    }

    public static List<ThermalBuildSnapshot> GetSyntheticBuilds() => new()
    {
        CreateGridBuild("Small Wood Hut (4x4m, Campfire)", 4, 4, 4, "Wood", "Wood", "Wood", 0, "Campfire", 1),
        CreateGridBuild("CoreWood Cabin (6x6m, Campfire)", 6, 6, 4, "Wood", "CoreWood", "Wood", 0, "Campfire", 1),
        CreateGridBuild("Stone Keep (8x8m, Hearth)", 8, 8, 6, "Stone", "Stone", "Wood", 0, "Hearth", 1),
        CreateGridBuild("Viking Longhouse (12x6m, Hearth)", 12, 6, 4, "Wood", "CoreWood", "Wood", 0, "Hearth", 1),
        CreateGridBuild("Mountain Stone Outpost (6x6m + Crystal)", 6, 6, 4, "Stone", "Stone", "Wood", 4, "Hearth", 1)
    };

    public static List<ThermalBuildSnapshot> LoadFixtureBuilds()
    {
        var list = new List<ThermalBuildSnapshot>();
        string fixturesDir = Path.Combine(GetProjectRoot(), "Fixtures");
        if (!Directory.Exists(fixturesDir)) return list;

        var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        foreach (string file in Directory.GetFiles(fixturesDir, "*.json"))
        {
            string json = File.ReadAllText(file);
            var snap = JsonSerializer.Deserialize<ThermalBuildSnapshot>(json, opts);
            if (snap != null && snap.Nodes.Count > 0)
            {
                list.Add(snap);
            }
        }
        return list;
    }

    public static string GetProjectRoot()
    {
        string dir = AppContext.BaseDirectory;
        for (int i = 0; i < 5; i++)
        {
            if (File.Exists(Path.Combine(dir, "VikingClimate.Tests.csproj")))
                return dir;
            dir = Path.GetDirectoryName(dir) ?? dir;
        }
        return AppContext.BaseDirectory;
    }
}
