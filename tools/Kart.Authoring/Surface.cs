using Smoke.Assets.Gltf;
using Smoke.Graphics.Abstractions;
using System.Numerics;

namespace Kart.Authoring;

/// <summary>A flat-shaded ground sheet. Neighboring quads repeat the same corner positions, so it has no gaps.</summary>
internal sealed class Surface(string name)
{
    private readonly SortedDictionary<int, List<(Vector3 Position, Vector3 Normal)>> _faces = [];

    /// <summary>Corners go counterclockwise seen from above.</summary>
    public void Quad(int material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Triangle(material, a, b, c);
        Triangle(material, a, c, d);
    }

    private void Triangle(int material, Vector3 a, Vector3 b, Vector3 c)
    {
        var normal = Vector3.Cross(b - a, c - a);
        if (normal.LengthSquared() < 1e-10f) return;
        if (normal.Y <= 0) throw new InvalidOperationException($"'{name}' folds over at {a}.");
        normal = Vector3.Normalize(normal);
        if (!_faces.TryGetValue(material, out var list)) _faces.Add(material, list = []);
        list.AddRange([(a, normal), (b, normal), (c, normal)]);
    }

    public GlbSceneMeshSpec ToMesh()
    {
        var vertices = new List<MeshVertex>();
        var primitives = new List<MeshPrimitive>();
        foreach (var (material, list) in _faces)
        {
            primitives.Add(new((uint)vertices.Count, (uint)list.Count, (uint)material));
            foreach (var (p, n) in list)
                vertices.Add(new(p.X, p.Y, p.Z, 1, 1, 1, n.X, n.Y, n.Z));
        }
        return new(name, [.. vertices], [.. Enumerable.Range(0, vertices.Count).Select(static i => (uint)i)], [.. primitives]);
    }
}
