using Smoke.Graphics.Abstractions;
using Smoke.Hosting;
using Smoke.Physics;
using System.Numerics;

namespace ThirdPerson;

internal static class Course
{
    internal static void Build(GameScene scene, PhysicsWorld world, CharacterControllerSettings settings, float low)
    {
        var width = 4 * settings.Radius;
        var height = settings.Height + 1;
        var stone = new Vector3(.22f, .36f, .48f);
        var amber = new Vector3(.95f, .45f, .08f);
        Box(new(32, 1, 32), new(0, -.5f, -6), new(.14f, .21f, .24f));
        Box(new(5, height, .3f), new(0, height / 2, 3f), stone);
        foreach (var side in new[] { -1, 1 })
            Box(new(.3f, height, 4), new(side * (width + .3f) / 2, height / 2, -5), stone);
        Box(new(width, .2f, 2), new(0, low + .24f, -5), amber);
        Box(new(.5f, height, 1), new(1.2f, height / 2, -2), amber);
        var step = settings.MaxStepHeight * .8f;
        Box(new(2, step, 2), new(-4, step / 2, -4), amber);

        var angle = settings.MaxSlopeDegrees * MathF.PI / 360;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
        var size = new Vector3(2, .2f, 3);
        var center = new Vector3(4, 0, -2) - Vector3.Transform(new Vector3(0, size.Y / 2, size.Z / 2), rotation);
        world.AddStaticBox(size, center, rotation);
        var mesh = Primitives.Cube().Mesh;
        var vertices = mesh.Vertices.ToArray();
        for (int i = 0; i < vertices.Length; i++)
        {
            var v = vertices[i];
            var p = Vector3.Transform(new Vector3(v.X, v.Y, v.Z) * size, rotation);
            var n = Vector3.Transform(new Vector3(v.NX, v.NY, v.NZ), rotation);
            vertices[i] = new(p.X, p.Y, p.Z, 1, 1, 1, n.X, n.Y, n.Z);
        }
        scene.Add(new MeshVisual(new MeshData("Ramp", vertices, mesh.Indices.ToArray())), center, amber);

        void Box(Vector3 dimensions, Vector3 position, Vector3 color)
        {
            world.AddStaticBox(dimensions, position);
            scene.Add(Primitives.Box(dimensions), position, color);
        }
    }
}
