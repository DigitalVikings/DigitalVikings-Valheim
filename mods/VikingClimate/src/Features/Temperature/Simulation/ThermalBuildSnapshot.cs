using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VikingClimate.Features.Temperature.Simulation
{
    public struct ThermalVec3
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }

        public ThermalVec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public struct ThermalQuat
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float W { get; set; }

        public ThermalQuat(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }
    }

    public class ThermalBoxSnapshot
    {
        public ThermalVec3 Center { get; set; }
        public ThermalVec3 Size { get; set; }
        public ThermalQuat Rotation { get; set; } = new ThermalQuat(0f, 0f, 0f, 1f);
    }

    public class ThermalTriSnapshot
    {
        public ThermalVec3 A { get; set; }
        public ThermalVec3 B { get; set; }
        public ThermalVec3 C { get; set; }
    }

    public class ThermalNodeSnapshot
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string MaterialType { get; set; } = "Wood";
        public ThermalVec3 Position { get; set; }
        public ThermalVec3 BoundsSize { get; set; } = new ThermalVec3(2f, 2f, 0.4f);
        public float CoverPercentage { get; set; }
        public bool UnderRoof { get; set; }
        public List<ThermalBoxSnapshot> Boxes { get; set; } = new List<ThermalBoxSnapshot>();
        public List<ThermalTriSnapshot> Triangles { get; set; } = new List<ThermalTriSnapshot>();
    }

    public class ThermalEdgeSnapshot
    {
        public int A { get; set; }
        public int B { get; set; }
    }

    public class ThermalFireSnapshot
    {
        public string Name { get; set; } = string.Empty;
        public string FireType { get; set; } = "Campfire";
        public ThermalVec3 Position { get; set; }
        public bool IsActive { get; set; } = true;
    }

    /// <summary>
    /// Serializable snapshot of a Valheim building's structural thermal graph and active heat sources.
    /// </summary>
    public class ThermalBuildSnapshot
    {
        public string Name { get; set; } = "UnnamedBuild";
        public string ExportedUtc { get; set; } = string.Empty;
        public ThermalVec3 PlayerPosition { get; set; }
        public List<ThermalNodeSnapshot> Nodes { get; set; } = new List<ThermalNodeSnapshot>();
        public List<ThermalEdgeSnapshot> Edges { get; set; } = new List<ThermalEdgeSnapshot>();
        public List<ThermalFireSnapshot> Fires { get; set; } = new List<ThermalFireSnapshot>();

        public string ToJson()
        {
            var sb = new StringBuilder(4096);
            sb.AppendLine("{");
            sb.Append("  \"Name\": ").Append(JsonString(Name)).AppendLine(",");
            sb.Append("  \"ExportedUtc\": ").Append(JsonString(ExportedUtc)).AppendLine(",");
            sb.Append("  \"PlayerPosition\": ").Append(Vec3Json(PlayerPosition)).AppendLine(",");

            sb.AppendLine("  \"Nodes\": [");
            for (int i = 0; i < Nodes.Count; i++)
            {
                var n = Nodes[i];
                sb.Append("    { \"Id\": ").Append(n.Id)
                  .Append(", \"Name\": ").Append(JsonString(n.Name))
                  .Append(", \"MaterialType\": ").Append(JsonString(n.MaterialType))
                  .Append(", \"Position\": ").Append(Vec3Json(n.Position))
                  .Append(", \"BoundsSize\": ").Append(Vec3Json(n.BoundsSize))
                  .Append(", \"CoverPercentage\": ").Append(F(n.CoverPercentage))
                  .Append(", \"UnderRoof\": ").Append(n.UnderRoof ? "true" : "false")
                  .Append(", \"Boxes\": ").Append(BoxesJson(n.Boxes))
                  .Append(", \"Triangles\": ").Append(TrisJson(n.Triangles))
                  .Append(" }");
                if (i < Nodes.Count - 1) sb.Append(',');
                sb.AppendLine();
            }
            sb.AppendLine("  ],");

            sb.AppendLine("  \"Edges\": [");
            for (int i = 0; i < Edges.Count; i++)
            {
                var e = Edges[i];
                sb.Append("    { \"A\": ").Append(e.A).Append(", \"B\": ").Append(e.B).Append(" }");
                if (i < Edges.Count - 1) sb.Append(',');
                sb.AppendLine();
            }
            sb.AppendLine("  ],");

            sb.AppendLine("  \"Fires\": [");
            for (int i = 0; i < Fires.Count; i++)
            {
                var f = Fires[i];
                sb.Append("    { \"Name\": ").Append(JsonString(f.Name))
                  .Append(", \"FireType\": ").Append(JsonString(f.FireType))
                  .Append(", \"Position\": ").Append(Vec3Json(f.Position))
                  .Append(", \"IsActive\": ").Append(f.IsActive ? "true" : "false")
                  .Append(" }");
                if (i < Fires.Count - 1) sb.Append(',');
                sb.AppendLine();
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

        private static string Vec3Json(ThermalVec3 v)
            => $"{{\"X\": {F(v.X)}, \"Y\": {F(v.Y)}, \"Z\": {F(v.Z)}}}";

        private static string QuatJson(ThermalQuat q)
            => $"{{\"X\": {F(q.X)}, \"Y\": {F(q.Y)}, \"Z\": {F(q.Z)}, \"W\": {F(q.W)}}}";

        private static string BoxesJson(List<ThermalBoxSnapshot> boxes)
        {
            if (boxes == null || boxes.Count == 0) return "[]";
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (i > 0) sb.Append(", ");
                sb.Append("{\"Center\": ").Append(Vec3Json(b.Center))
                  .Append(", \"Size\": ").Append(Vec3Json(b.Size))
                  .Append(", \"Rotation\": ").Append(QuatJson(b.Rotation)).Append('}');
            }
            sb.Append(']');
            return sb.ToString();
        }

        private static string TrisJson(List<ThermalTriSnapshot> tris)
        {
            if (tris == null || tris.Count == 0) return "[]";
            var sb = new StringBuilder();
            sb.Append('[');
            for (int i = 0; i < tris.Count; i++)
            {
                var t = tris[i];
                if (i > 0) sb.Append(", ");
                sb.Append("{\"A\": ").Append(Vec3Json(t.A))
                  .Append(", \"B\": ").Append(Vec3Json(t.B))
                  .Append(", \"C\": ").Append(Vec3Json(t.C)).Append('}');
            }
            sb.Append(']');
            return sb.ToString();
        }

        private static string JsonString(string? s)
        {
            if (string.IsNullOrEmpty(s)) return "\"\"";
            return "\"" + s!.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", " ") + "\"";
        }
    }
}
