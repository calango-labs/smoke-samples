using Smoke.Assets.Gltf;
using Smoke.Graphics.Abstractions;
using System.Numerics;

namespace MovingIslands.Authoring;

/// <summary>A flat-shaded low poly mesh with one primitive per material.</summary>
internal sealed class Shape(string name)
{
    /// <summary>glTF material factors are linear. The palettes here are written as they look on screen.</summary>
    public static float Linear(float shade) => MathF.Round(MathF.Pow(shade, 2.2f), 4);

    private readonly SortedDictionary<int, List<(Vector3 Position, Vector3 Normal)>> _faces = [];

    /// <summary>A prism between two horizontal polygons. A zero radius makes a point.</summary>
    public Shape Prism(int material, int sides, Vector3 bottom, Vector2 bottomSize, Vector3 top, Vector2 topSize, float turn = 0)
    {
        var low = Ring(bottom, bottomSize);
        var high = Ring(top, topSize);
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            Triangle(material, low[i], high[next], low[next]);
            Triangle(material, low[i], high[i], high[next]);
            Triangle(material, bottom, low[i], low[next]);
            Triangle(material, top, high[next], high[i]);
        }
        return this;

        Vector3[] Ring(Vector3 center, Vector2 size)
        {
            // The scale keeps the flat sides of a square, not its corners, at the given half size.
            var scale = sides == 4 ? MathF.Sqrt(2) : 1;
            var points = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                var angle = turn + MathF.Tau * (i + .5f) / sides;
                points[i] = center + new Vector3(MathF.Cos(angle) * size.X, 0, MathF.Sin(angle) * size.Y) * scale;
            }
            return points;
        }
    }

    public Shape Box(int material, Vector3 min, Vector3 max)
    {
        var center = (min + max) / 2;
        var half = new Vector2(max.X - min.X, max.Z - min.Z) / 2;
        return Prism(material, 4, center with { Y = min.Y }, half, center with { Y = max.Y }, half);
    }

    private void Triangle(int material, Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a);
        if (normal.LengthSquared() < 1e-12f) return;
        normal = Vector3.Normalize(normal);
        if (!_faces.TryGetValue(material, out var list)) _faces.Add(material, list = []);
        list.AddRange([(a, normal), (b, normal), (c, normal)]);
    }

    public IEnumerable<(int Material, List<(Vector3 Position, Vector3 Normal)> Vertices)> Parts =>
        _faces.Select(static pair => (pair.Key, pair.Value));

    public GlbSceneMeshSpec ToMesh()
    {
        var vertices = new List<MeshVertex>();
        var primitives = new List<MeshPrimitive>();
        foreach (var (material, list) in Parts)
        {
            primitives.Add(new((uint)vertices.Count, (uint)list.Count, (uint)material));
            foreach (var (p, n) in list)
                vertices.Add(new(p.X, p.Y, p.Z, 1, 1, 1, n.X, n.Y, n.Z));
        }
        return new(name, [.. vertices], [.. Enumerable.Range(0, vertices.Count).Select(static i => (uint)i)], [.. primitives]);
    }
}
