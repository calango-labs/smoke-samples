using Smoke.Assets;
using Smoke.Assets.Gltf;
using Smoke.Graphics.Abstractions;
using System.Numerics;

namespace MovingIslands.Authoring;

/// <summary>The level layout. Ground heights are the top of each island or platform.</summary>
internal static class Level
{
    private const int Grass = 0, Rock = 1, Wood = 2, Trim = 3, Leaf = 4, Gold = 5, Water = 6, Flag = 7;

    private static readonly MeshMaterial[] Materials =
    [
        Paint("Grass", .36f, .68f, .22f), Paint("Rock", .47f, .39f, .33f), Paint("Wood", .55f, .33f, .16f),
        Paint("Trim", .96f, .62f, .16f), Paint("Leaf", .16f, .48f, .24f),
        Paint("Gold", 1f, .76f, .1f) with { EmissiveRed = .35f, EmissiveGreen = .22f },
        Paint("Water", .08f, .42f, .62f), Paint("Flag", .86f, .16f, .2f)
    ];

    private static readonly List<GlbSceneNodeSpec> Nodes = [];
    private static readonly List<GlbSceneMeshSpec> Meshes = [];

    public static GlbSceneSpec Build()
    {
        Nodes.Clear();
        Meshes.Clear();
        var gem = Mesh(new Shape("Gem")
            .Prism(Gold, 6, new(0, -.32f, 0), default, Vector3.Zero, new(.24f))
            .Prism(Gold, 6, Vector3.Zero, new(.24f), new(0, .32f, 0), default));
        var trunk = Mesh(new Shape("Trunk").Prism(Wood, 5, Vector3.Zero, new(.2f), new(0, 1.4f, 0), new(.13f)));
        var crown = Mesh(new Shape("Crown")
            .Prism(Leaf, 6, new(0, 1.1f, 0), new(1.05f), new(0, 2.3f, 0), new(.25f))
            .Prism(Leaf, 6, new(0, 1.9f, 0), new(.75f), new(0, 3.2f, 0), default));
        var post = Mesh(new Shape("Checkpoint")
            .Prism(Wood, 5, Vector3.Zero, new(.08f), new(0, 1.7f, 0), new(.06f))
            .Box(Trim, new(.05f, 1.2f, -.03f), new(.75f, 1.65f, .03f)));
        var flag = Mesh(new Shape("Goal")
            .Prism(Rock, 8, Vector3.Zero, new(1f), new(0, .12f, 0), new(.9f))
            .Prism(Wood, 6, new(0, .12f, 0), new(.1f), new(0, 3.6f, 0), new(.07f))
            .Box(Flag, new(.06f, 2.5f, -.04f), new(1.6f, 3.5f, .04f)));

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
        Node("goal", flag, new(0, 7, -60), Text("role", "goal"), Number("radius", 1.8));

        Tree(new(-3, 0, -2.6f), 1); Tree(new(3.1f, 0, .5f), .8f); Tree(new(-3, 0, 2.8f), .7f);
        Tree(new(2.6f, 0, -21.8f), .9f); Tree(new(2.6f, 7, -40), 1); Tree(new(-2.5f, 7, -40.4f), .75f);
        Tree(new(3.4f, 7, -62.3f), 1.1f); Tree(new(-3.3f, 7, -61.8f), .9f); Tree(new(-3.6f, 7, -56), .7f);
        Island("scenery.1", new(-17, -3, -14), new(6, 7)); Tree(new(-17, -3, -14), 1.3f);
        Island("scenery.2", new(16, 1, -26), new(7, 5)); Tree(new(15, 1, -26), 1.2f);
        Island("scenery.3", new(-15, 4, -44), new(5, 6)); Tree(new(-15, 4, -44), 1.1f);
        Island("scenery.4", new(18, 5, -58), new(6, 6)); Tree(new(18, 5, -58), 1.4f);

        return new("Moving Islands", [.. Nodes], [.. Meshes], Materials);

        void Tree(Vector3 at, float scale)
        {
            var id = $"tree.{Nodes.Count}";
            Node(id, trunk, at, scale, Flagged("collision"));
            Node(id + ".crown", crown, at, scale);
        }
        void Gem(Vector3 at) => Node($"gem.{Count("gem.") + 1}", gem, at, Text("role", "gem"));
        void Checkpoint(int number, Vector3 at)
        {
            Marker($"checkpoint.{number}", "checkpoint", at);
            Node($"checkpoint.{number}.post", post, at + new Vector3(at.X > 0 ? .7f : -.7f, 0, 0));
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

    private static int Count(string prefix) => Nodes.Count(node => node.Name.StartsWith(prefix, StringComparison.Ordinal));
    private static ImportedExtraProperty Text(string key, string value) => ImportedExtraProperty.FromString(key, value);
    private static ImportedExtraProperty Number(string key, double value) => ImportedExtraProperty.FromNumber(key, value);
    private static ImportedExtraProperty Flagged(string key) => ImportedExtraProperty.FromBoolean(key, true);
    private static MeshMaterial Paint(string name, float r, float g, float b) => new(name, Shape.Linear(r), Shape.Linear(g), Shape.Linear(b), 1, 0, .85f);
}
