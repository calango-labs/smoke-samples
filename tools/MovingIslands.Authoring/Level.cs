using Smoke.Assets;
using Smoke.Assets.Gltf;
using Smoke.Graphics.Abstractions;
using System.Numerics;

namespace MovingIslands.Authoring;

/// <summary>The level layout. Ground heights are the top of each island or platform.</summary>
internal static class Level
{
    private const int Grass = 0, Rock = 1, Wood = 2, Trim = 3, Water = 4, Kenney = 5;

    private static readonly MeshMaterial[] Materials =
    [
        Paint("Grass", .36f, .68f, .22f), Paint("Rock", .47f, .39f, .33f), Paint("Wood", .55f, .33f, .16f),
        Paint("Trim", .96f, .62f, .16f), Paint("Water", .08f, .42f, .62f),
        new("Kenney", 1, 1, 1, 1, 0, .85f) { BaseColorTextureIndex = 0 }
    ];

    private static readonly List<GlbSceneNodeSpec> Nodes = [];
    private static readonly List<GlbSceneMeshSpec> Meshes = [];
    private static readonly string Source = Path.Combine(AppContext.BaseDirectory, "Source");
    private static ImportedScene _palette = null!;

    public static GlbSceneSpec Build()
    {
        Nodes.Clear();
        Meshes.Clear();
        var gem = Import("jewel");
        var trunk = Mesh(new Shape("Trunk").Box(Wood, new(-.2f, 0, -.2f), new(.2f, 2, .2f)));
        int[] trees = [Import("tree-pine"), Import("tree-pine-small")];
        int[] plants = [Import("grass"), Import("flowers"), Import("mushrooms"), Import("rocks")];
        var post = Import("sign");
        var flag = Import("flag");

        Node("water", Mesh(new Shape("Water").Box(Water, new(-160, -.5f, -160), new(160, 0, 160))), new(0, -7, -30));
        Node("rules", null, new(0, -5, 0), Number("checkpointRadius", 2.5));

        // 1. Learn to walk and jump, then ride a ferry.
        Island("island.start", new(0, 0, 0), new(8, 8));
        Marker("spawn", "spawn", new(0, 0, 2));
        Platform("platform.ferry", new(0, 0, -6.6f), new(3, 3), travel: new(0, 0, -7), period: 7);
        Gem(new(0, 1, -10));

        // 2. The next ledge is higher than one jump reaches.
        Island("island.ledge", new(0, 0, -20), new(7, 6));
        Checkpoint(1, new(2.4f, 0, -18.4f));
        Gem(new(-2, 1, -20));
        Island("island.high", new(0, 2.1f, -28.5f), new(6, 4.5f));
        Gem(new(0, 3.4f, -25.2f));

        // 3. A lift to the upper islands.
        Platform("platform.lift", new(0, 2.1f, -32.6f), new(3, 3), travel: new(0, 4.9f, 0), period: 8);
        Gem(new(0, 6.2f, -32.6f));
        Island("island.upper", new(0, 7, -38), new(7, 7));
        Checkpoint(2, new(-2.4f, 7, -36.4f));

        // 4. A turning disc and a platform that crosses the path.
        Platform("platform.disc", new(0, 7, -45.6f), new(5, 5), spin: 40);
        Gem(new(1.6f, 8, -45.6f));
        Platform("platform.shuttle", new(-4, 7, -51.4f), new(3.2f, 3.2f), travel: new(8, 0, 0), period: 8);
        Gem(new(0, 8, -51.4f));
        Island("island.goal", new(0, 7, -59), new(9, 9));
        Node("goal", flag, new(0, 7, -60), 4, Text("role", "goal"), Number("radius", 1.8));

        Tree(new(-3, 0, -2.6f), 1); Tree(new(3.1f, 0, .5f), .8f); Tree(new(-3, 0, 2.8f), .7f);
        Tree(new(2.6f, 0, -21.8f), .9f); Tree(new(2.6f, 7, -40), 1); Tree(new(-2.5f, 7, -40.4f), .75f);
        Tree(new(3.4f, 7, -62.3f), 1.1f); Tree(new(-3.3f, 7, -61.8f), .9f); Tree(new(-3.6f, 7, -56), .7f);
        Island("scenery.1", new(-17, -3, -14), new(6, 7)); Tree(new(-17, -3, -14), 1.3f);
        Island("scenery.2", new(16, 1, -26), new(7, 5)); Tree(new(15, 1, -26), 1.2f);
        Island("scenery.3", new(-15, 4, -44), new(5, 6)); Tree(new(-15, 4, -44), 1.1f);
        Island("scenery.4", new(18, 5, -58), new(6, 6)); Tree(new(18, 5, -58), 1.4f);

        Plants(new(0, 0, 0), new(8, 8), 11); Plants(new(0, 0, -20), new(7, 6), 9); Plants(new(0, 2.1f, -28.5f), new(6, 4.5f), 7);
        Plants(new(0, 7, -38), new(7, 7), 9); Plants(new(0, 7, -59), new(9, 9), 13);

        return new("Moving Islands", [.. Nodes], [.. Meshes], Materials, _palette.Images.ToArray(), _palette.Textures.ToArray());

        void Tree(Vector3 at, float scale)
        {
            var id = $"tree.{Nodes.Count}";
            Node(id, trees[Nodes.Count % 2], at, scale * 1.7f);
            // Only the trunk blocks the way.
            Node(id + ".trunk", trunk, at, scale, Flagged("collision"), ImportedExtraProperty.FromBoolean("visible", false));
        }
        void Plants(Vector3 top, Vector2 size, int count)
        {
            // Around the rim, where they do not hide the path.
            for (int i = 0; i < count; i++)
            {
                var angle = MathF.Tau * (i + .3f) / count;
                var rim = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                rim *= .43f / MathF.Max(MathF.Abs(rim.X), MathF.Abs(rim.Y));
                if (MathF.Abs(rim.X * size.X) < 1.2f) continue;
                Node($"plant.{Nodes.Count}", plants[i % plants.Length], top + new Vector3(rim.X * size.X, 0, rim.Y * size.Y), 1.3f);
            }
        }
        void Gem(Vector3 at) => Node($"gem.{Count("gem.") + 1}", gem, at, 1.6f, Text("role", "gem"));
        void Checkpoint(int number, Vector3 at)
        {
            Marker($"checkpoint.{number}", "checkpoint", at);
            Node($"checkpoint.{number}.post", post, at + new Vector3(at.X > 0 ? .7f : -.7f, 0, 0), 2);
        }
    }

    private static void Island(string id, Vector3 top, Vector2 size)
    {
        var half = size / 2;
        Node(id, Mesh(new Shape(id)
            .Prism(Grass, 4, new(0, -.5f, 0), half * .98f, Vector3.Zero, half)
            .Prism(Rock, 4, new(0, -1.6f, 0), half * .72f, new(0, -.5f, 0), half * .94f)
            .Prism(Rock, 4, new(.2f, -3.4f, -.1f), half * .2f, new(0, -1.6f, 0), half * .72f)), top,
            Flagged("collision"), Flagged("navWalkable"));
    }

    private static void Platform(string id, Vector3 top, Vector2 size, Vector3 travel = default, double period = 0, double spin = 0)
    {
        var half = size / 2;
        Node(id, Mesh(new Shape(id)
            .Prism(Wood, 4, new(0, -.45f, 0), half * .9f, new(0, -.12f, 0), half)
            .Prism(Trim, 4, new(0, -.12f, 0), half, Vector3.Zero, half)
            .Box(Rock, new(-half.X * .8f, -.05f, -.1f), new(half.X * .8f, .012f, .1f))), top,
            Text("role", "platform"), Flagged("collision"), Flagged("navWalkable"),
            ImportedExtraProperty.FromVector3("travel", travel), Number("period", period), Number("spin", spin));
    }

    private static void Marker(string id, string role, Vector3 at) => Node(id, null, at, Text("role", role));

    private static void Node(string id, int? mesh, Vector3 at, params ImportedExtraProperty[] extras) => Node(id, mesh, at, 1, extras);

    private static void Node(string id, int? mesh, Vector3 at, float scale, params ImportedExtraProperty[] extras) =>
        Nodes.Add(new(id, MeshIndex: mesh, Translation: at, Scale: new(scale), Extras: [Text("semanticId", id), .. extras]));

    private static int Mesh(Shape shape)
    {
        Meshes.Add(shape.ToMesh());
        return Meshes.Count - 1;
    }

    /// <summary>Reads a Kenney model. They all share one palette texture.</summary>
    private static int Import(string model)
    {
        var file = new Glb(Path.Combine(Source, model + ".glb"));
        file.EmbedImage(Path.Combine(Source, "colormap.png"));
        _palette = GlbMeshImporter.LoadScene(file.ToArray(), model);
        var mesh = _palette.CreatePreviewMesh();
        Meshes.Add(new(model, mesh.Vertices.ToArray(), mesh.Indices.ToArray(),
            [.. mesh.Primitives.ToArray().Select(static p => p with { MaterialIndex = Kenney })]));
        return Meshes.Count - 1;
    }

    private static int Count(string prefix) => Nodes.Count(node => node.Name.StartsWith(prefix, StringComparison.Ordinal));
    private static ImportedExtraProperty Text(string key, string value) => ImportedExtraProperty.FromString(key, value);
    private static ImportedExtraProperty Number(string key, double value) => ImportedExtraProperty.FromNumber(key, value);
    private static ImportedExtraProperty Flagged(string key) => ImportedExtraProperty.FromBoolean(key, true);
    private static MeshMaterial Paint(string name, float r, float g, float b) => new(name, Shape.Linear(r), Shape.Linear(g), Shape.Linear(b), 1, 0, .85f);
}
