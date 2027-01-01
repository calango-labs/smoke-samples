using MovingIslands.Authoring;
using Smoke.Assets;
using Smoke.Assets.Gltf;
using Smoke.Graphics.Abstractions;
using Smoke.Navigation;
using System.Numerics;

namespace Kart.Authoring;

/// <summary>The circuit, its scenery and the kart. It drives clockwise and starts at the origin toward -Z.</summary>
internal static class Level
{
    private const int Grass = 0, Shoulder = 1, Asphalt = 2, Line = 3, Red = 4, White = 5, Black = 6, Orange = 7,
        Steel = 8, Hill = 9, Far = 10, Kenney = 11, Car = 12, Ghost = 13;

    private static readonly MeshMaterial[] Materials =
    [
        Paint("Grass", .36f, .64f, .22f), Paint("Shoulder", .43f, .7f, .24f), Paint("Asphalt", .27f, .28f, .31f),
        Paint("Line", .87f, .86f, .78f), Paint("Red", .82f, .17f, .13f), Paint("White", .93f, .93f, .9f),
        Paint("Black", .08f, .08f, .09f), Paint("Orange", .96f, .55f, .1f), Paint("Steel", .5f, .53f, .58f),
        Paint("Hill", .28f, .5f, .27f), Paint("Far", .31f, .56f, .25f),
        new("Kenney", 1, 1, 1, 1, 0, .85f) { BaseColorTextureIndex = 0 },
        new("Car", 1, 1, 1, 1, 0, .7f) { BaseColorTextureIndex = 1 },
        Paint("Ghost", .65f, .82f, 1)
    ];

    private const float HalfWidth = 5, ShoulderWidth = 3.5f, Base = .25f;

    // Position of each control point as x, z, height and bank.
    private static readonly (float X, float Z, float Y, float Bank)[] Layout =
    [
        // Main straight and the fast sweeper.
        (0, 0, Base, 0), (0, -25, Base, 0), (0, -48, Base, 0), (0, -70, Base, 0),
        (4.7f, -87.5f, .5f, .05f), (17.5f, -100.3f, .5f, .05f), (35, -105, Base, 0),
        // Back straight and the hairpin.
        (55.2f, -105, Base, 0), (68.5f, -105.7f, Base, 0), (78.7f, -106.2f, Base, 0), (86.6f, -103.4f, Base, 0), (91.6f, -97.7f, Base, 0),
        (93, -91.7f, Base, 0), (91.5f, -86, Base, 0), (86.7f, -80.8f, Base, 0), (79.2f, -78.2f, Base, 0), (68.7f, -78.5f, Base, 0),
        (61.1f, -79, Base, 0), (53.4f, -77.5f, Base, 0), (45.4f, -71.4f, Base, 0), (42.2f, -63.9f, Base, 0),
        // The S section over the hill.
        (43.3f, -44.4f, Base, 0), (50.5f, -22.2f, 1.4f, 0), (43.1f, 1.1f, 2.5f, 0), (50.5f, 24, 1.4f, 0), (45, 44.5f, Base, 0),
        // Last turn back to the straight.
        (46, 59, Base, 0), (39.3f, 75.3f, Base, 0), (23, 82, Base, 0), (6.7f, 75.3f, Base, 0), (0, 59, Base, 0),
        (0, 40, Base, 0), (0, 20, Base, 0)
    ];

    private static readonly List<GlbSceneNodeSpec> Nodes = [];
    private static readonly List<GlbSceneMeshSpec> Meshes = [];
    private static readonly string Source = Path.Combine(AppContext.BaseDirectory, "Source");
    private static CoursePath _course = null!;

    /// <summary>Course length, curve radius and counts of the last build.</summary>
    public static string Summary { get; private set; } = "";

    public static GlbSceneSpec Build()
    {
        Nodes.Clear();
        Meshes.Clear();
        var points = Layout.Select(static p => new CoursePoint(new(p.X, p.Y, p.Z), HalfWidth, HalfWidth, p.Bank)).ToArray();
        _course = new CoursePath(points, closed: true);
        var radius = CheckCourse();

        for (int i = 0; i < points.Length; i++)
            Node($"course.{i + 1}", null, points[i].Position, Number("left", points[i].LeftHalfWidth),
                Number("right", points[i].RightHalfWidth), Number("bank", points[i].Bank));
        Road();
        Scenery();
        var platformer = Decorate();
        var car = Karts();
        Node("rules", null, new(0, -3, 0), Number("laps", 3), Number("lostDistance", 25));
        Require(Nodes.Count <= 120, $"{Nodes.Count} nodes.");

        var triangles = Nodes.Sum(static n => n.MeshIndex is int m ? Meshes[m].Indices.Length / 3 : 0);
        Summary = $"course {_course.Length:F1} m, minimum radius {radius:F1} m, {points.Length} control points, " +
            $"{Nodes.Count} nodes, {Meshes.Count} meshes, {triangles} triangles";
        return new("Kart", [.. Nodes], [.. Meshes], Materials,
            [platformer.Images.Span[0], car.Images.Span[0]],
            [platformer.Textures.Span[0], car.Textures.Span[0] with { ImageIndex = 1 }]);
    }

    /// <summary>Returns the smallest curve radius.</summary>
    private static float CheckCourse()
    {
        var length = _course.Length;
        Require(length is >= 450 and <= 600, $"Course length {length}.");
        float radius = float.MaxValue;
        for (float d = 0; d < length; d += .5f)
            radius = MathF.Min(radius, 1 / MathF.Max(MathF.Abs(_course.Sample(d).Curvature), 1e-6f));
        Require(radius >= 10, $"Curve radius {radius}.");
        for (float d = -15; d <= 45; d++)
        {
            var at = _course.Sample(d).Position;
            Require(MathF.Abs(at.X) < .01f && MathF.Abs(at.Y - Base) < .01f, $"The start straight bends at {d} m: {at}.");
        }
        var line = Enumerable.Range(0, (int)length).Select(static d => _course.Sample(d).Position).ToArray();
        for (int i = 0; i < line.Length; i++)
            for (int j = i + 1; j < line.Length; j++)
            {
                // Closer than this along the course, two points are the same piece of road.
                if (MathF.Min(j - i, length - (j - i)) <= 40) continue;
                var apart = Vector2.Distance(new(line[i].X, line[i].Z), new(line[j].X, line[j].Z));
                Require(apart >= 25, $"Road at {i} m and {j} m is {apart} m apart.");
            }
        return radius;
    }

    private static void Road()
    {
        const float Checker = .7f;
        var length = _course.Length;
        int spans = (int)MathF.Ceiling((length - 2 * Checker) / 2);
        List<float> distances = [-Checker, 0];
        for (int i = 0; i < spans; i++)
            distances.Add(Checker + (length - 2 * Checker) * i / spans);

        var road = new List<Vector3[]>();
        var left = new List<Vector3[]>();
        var right = new List<Vector3[]>();
        foreach (var distance in distances)
        {
            var s = _course.Sample(distance);
            float[] across = [-5, -4.3f, -4.15f, .. Enumerable.Range(1, 9).Select(static i => -4.15f + .83f * i), 4.15f, 4.3f, 5];
            var row = across.Select(x => s.Position + s.Right * x).ToArray();
            Require(row.All(static p => p.Y >= .15f), $"Road too low at {distance} m.");
            road.Add(row);
            var side = Vector3.Normalize(s.Right with { Y = 0 });
            left.Add([.. Verge(row[0], -side).Reverse()]);
            right.Add(Verge(row[^1], side));
        }
        // The last row closes on the first.
        road.Add(road[0]);
        left.Add(left[0]);
        right.Add(right[0]);

        int cells = road[0].Length - 1;
        var track = new Surface("track");
        var verge = new Surface("verge");
        for (int i = 0; i + 1 < road.Count; i++)
        {
            for (int j = 0; j < cells; j++)
            {
                int material =
                    j == 0 || j == cells - 1 ? (i % 2 == 0 ? Red : White) :
                    j == 1 || j == cells - 2 ? Line :
                    i < 2 ? ((i + j) % 2 == 0 ? White : Black) : Asphalt;
                track.Quad(material, road[i][j], road[i][j + 1], road[i + 1][j + 1], road[i + 1][j]);
            }
            foreach (var rows in (List<Vector3[]>[])[left, right])
                for (int j = 0; j < 2; j++)
                    verge.Quad(Shoulder, rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]);
        }
        Node("track", Add(track.ToMesh()), default, Flagged("collision"), Flagged("meshCollider"), Number("surfaceTag", 1));
        Node("verge", Add(verge.ToMesh()), default, Flagged("collision"), Flagged("meshCollider"), Number("surfaceTag", 2));
    }

    /// <summary>The road edge, the end of the shoulder and, beside the hill, the foot of the bank.</summary>
    private static Vector3[] Verge(Vector3 edge, Vector3 outward)
    {
        var end = edge + outward * ShoulderWidth;
        end.Y = edge.Y - MathF.Min(edge.Y + .1f, .9f);
        var foot = end + outward * ((end.Y + .1f) * 2);
        foot.Y = -.1f;
        return [edge, end, foot];
    }

    private static void Scenery()
    {
        Node("ground", Add(new Shape("Ground").Box(Grass, new(-60, -1, -150), new(150, 0, 130)).ToMesh()), default,
            Flagged("collision"), Number("surfaceTag", 2));
        var backdrop = new Shape("Backdrop").Box(Far, new(-355, -3, -410), new(445, -.6f, 390));
        var center = new Vector3(45, -.6f, -10);
        for (int i = 0; i < 16; i++)
        {
            var angle = MathF.Tau * i / 16;
            var at = center + new Vector3(MathF.Cos(angle) * (165 + i % 3 * 18), 0, MathF.Sin(angle) * (195 + i % 2 * 25));
            float size = 34 + i * 7 % 5 * 6;
            backdrop.Prism(Hill, 6, at, new(size), at + new Vector3(0, 12 + i * 5 % 7 * 4, 0), new(size * .15f), i);
        }
        Node("backdrop", Add(backdrop.ToMesh()), default);

        var start = Add(Arch("StartArch", checker: true));
        var arch = Add(Arch("Arch", checker: false));
        int[] at4 = [0, 7, 21, 28];
        for (int i = 0; i < at4.Length; i++)
        {
            var s = _course.Sample(_course.GetPointDistance(at4[i]));
            Nodes.Add(new($"checkpoint.{i + 1}", MeshIndex: i == 0 ? start : arch, Translation: s.Position,
                Rotation: Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-s.Forward.X, -s.Forward.Z)),
                Extras: [Text("semanticId", $"checkpoint.{i + 1}"), Number("radius", HalfWidth + 1.5f)]));
        }
    }

    private static GlbSceneMeshSpec Arch(string name, bool checker)
    {
        const float Post = HalfWidth + 2.2f, Low = 4.2f;
        var shape = new Shape(name);
        foreach (var x in (float[])[-Post, Post])
            shape.Box(checker ? Red : Steel, new(x - .25f, -3, -.25f), new(x + .25f, 5.6f, .25f));
        if (!checker)
            return shape.Box(Orange, new(-Post, Low, -.15f), new(Post, 5.2f, .15f)).ToMesh();
        const int Columns = 18;
        for (int i = 0; i < Columns; i++)
            for (int j = 0; j < 2; j++)
            {
                var x = -Post + 2 * Post * i / Columns;
                shape.Box((i + j) % 2 == 0 ? White : Black, new(x, Low + j * .6f, -.15f), new(x + 2 * Post / Columns, Low + (j + 1) * .6f, .15f));
            }
        return shape.ToMesh();
    }

    private static ImportedScene Decorate()
    {
        var platformer = Read("tree-pine", "colormap.png");
        int[] trees = [Whole("tree-pine", "colormap.png", Kenney), Whole("tree-pine-small", "colormap.png", Kenney)];
        int[] plants = [Whole("grass", "colormap.png", Kenney), Whole("flowers", "colormap.png", Kenney), Whole("rocks", "colormap.png", Kenney)];
        var trunk = Add(new Shape("Trunk").Box(Steel, new(-.2f, 0, -.2f), new(.2f, 2, .2f)).ToMesh());
        var cone = Whole("cone", "car-colormap.png", Car);
        var stack = Add(Stack());

        // Pines beyond the shoulders, as distance along the course, side (-1 is left) and gap to the road edge.
        (float D, int Side, float Gap)[] pines =
        [
            (20, -1, 7), (48, 1, 8), (72, -1, 9), (105, -1, 8), (135, -1, 10), (170, -1, 7), (200, 1, 7), (232, -1, 9),
            (262, -1, 8), (300, 1, 9), (345, -1, 9), (385, 1, 10), (420, -1, 9), (455, -1, 8), (490, -1, 10),
            (-35, 1, 8), (-60, 1, 7), (2, 1, 9)
        ];
        for (int i = 0; i < pines.Length; i++)
        {
            var scale = 1.5f + i % 3 * .25f;
            var at = Beside(pines[i].D, pines[i].Side, pines[i].Gap, .2f * scale);
            Node($"tree.{i + 1}", trees[i % 2], at, scale * 1.7f);
            Node($"tree.{i + 1}.trunk", trunk, at, scale, Flagged("collision"), ImportedExtraProperty.FromBoolean("visible", false));
        }
        for (int i = 0; i < 18; i++)
            Node($"plant.{i + 1}", plants[i % 3], Beside(14 + i * _course.Length / 18, i % 2 == 0 ? 1 : -1, 4.6f + i % 4 * .5f, 1, solid: false), 2);

        // Both corners turn right, so the outside is on the left.
        var hairpin = _course.GetPointDistance(12);
        for (int i = 0; i < 6; i++)
            Node($"cone.{i + 1}", cone, Beside(hairpin - 12.5f + i * 5, -1, 2.4f, .25f), 1, Flagged("collision"));
        var sweeper = _course.GetPointDistance(5);
        float[] stacks = [sweeper - 12, sweeper, sweeper + 12, _course.GetPointDistance(28) - 9, _course.GetPointDistance(28) + 9];
        for (int i = 0; i < stacks.Length; i++)
            Node($"tires.{i + 1}", stack, Beside(stacks[i], -1, 3, .3f), 1, Flagged("collision"));
        return platformer;
    }

    /// <summary>A point on the grass beside the road, checked against the whole course.</summary>
    private static Vector3 Beside(float distance, int side, float gap, float radius, bool solid = true)
    {
        var s = _course.Sample(distance);
        var outward = Vector3.Normalize(s.Right with { Y = 0 }) * side;
        var at = s.Position + outward * (HalfWidth + gap);
        var verge = Verge(s.Position + s.Right * (side * HalfWidth), outward);
        at.Y = gap < ShoulderWidth
            ? float.Lerp(verge[0].Y, verge[1].Y, gap / ShoulderWidth)
            : float.Lerp(verge[1].Y, verge[2].Y, Math.Clamp((gap - ShoulderWidth) / MathF.Max((verge[1].Y + .1f) * 2, .01f), 0, 1));
        at.Y = MathF.Max(at.Y, 0);
        for (float d = 0; d < _course.Length; d += .5f)
        {
            var road = _course.Sample(d).Position;
            var clear = Vector2.Distance(new(at.X, at.Z), new(road.X, road.Z)) - HalfWidth - radius;
            Require(clear >= (solid ? 2 : 1), $"Decoration at {distance} m is {clear} m from the road at {d} m.");
        }
        return at;
    }

    private static GlbSceneMeshSpec Stack()
    {
        var tire = Read("debris-tire", "car-colormap.png").Meshes.Span[0];
        var parts = new List<MeshVertex[]>();
        // The model stands on its tread: the axle turns upright and three are piled.
        for (int i = 0; i < 3; i++)
            parts.Add([.. tire.Vertices.ToArray().Select(v =>
                Vertex(v, new(-v.Y, v.X + .175f + .35f * i, v.Z), new(-v.NY, v.NX, v.NZ)))]);
        return Merge("TireStack", Car, [.. parts.Select(p => (p, tire.Indices.ToArray()))]);
    }

    /// <summary>The player kart with separate wheels, and the ghost as one pale mesh.</summary>
    private static ImportedScene Karts()
    {
        var car = Read("race", "car-colormap.png");
        var parts = car.Nodes.ToArray().Where(static n => n.MeshIndex is not null)
            .ToDictionary(static n => n.Name, n => (At: n.LocalTransform.Translation, Mesh: car.Meshes.Span[n.MeshIndex!.Value]));
        string[] names = ["wheel-front-left", "wheel-front-right", "wheel-back-left", "wheel-back-right"];
        // The model faces +Z: everything takes a half turn about the middle of the wheel base.
        var middle = (parts[names[0]].At.Z + parts[names[2]].At.Z) / 2;

        var body = Turned(parts["body"].Mesh, new(-parts["body"].At.X, parts["body"].At.Y, middle - parts["body"].At.Z));
        var ghost = new List<(MeshVertex[], uint[])> { (body, parts["body"].Mesh.Indices.ToArray()) };
        var spawn = _course.Sample(_course.Length - 6).Position;
        Node("spawn", null, spawn);
        Node("kart", Add(Merge("KartBody", Car, [ghost[0]])), spawn);
        for (int i = 0; i < names.Length; i++)
        {
            var (at, mesh) = parts[names[i]];
            var wheel = Turned(mesh, default);
            // The model's wheel hangs outward from its pivot; center it on the tread.
            var shift = (wheel.Min(static v => v.X) + wheel.Max(static v => v.X)) / 2;
            wheel = [.. wheel.Select(v => Moved(v, new(-shift, 0, 0)))];
            var offset = new Vector3(-at.X + shift, at.Y, middle - at.Z);
            var indices = mesh.Indices.ToArray();
            Node($"kart.wheel.{i + 1}", Add(Merge($"Wheel{i + 1}", Car, [(wheel, indices)])), spawn + offset);
            ghost.Add(([.. wheel.Select(v => Moved(v, offset))], indices));
        }
        Node("ghost", Add(Merge("Ghost", Ghost, ghost)), spawn);
        return car;

        static MeshVertex[] Turned(ImportedMesh mesh, Vector3 offset) => [.. mesh.Vertices.ToArray().Select(v =>
            Vertex(v, offset + new Vector3(-v.X, v.Y, -v.Z), new(-v.NX, v.NY, -v.NZ)))];
    }

    private static MeshVertex Vertex(MeshVertex source, Vector3 p, Vector3 n) =>
        new(p.X, p.Y, p.Z, source.R, source.G, source.B, n.X, n.Y, n.Z, source.U, source.V);

    private static MeshVertex Moved(MeshVertex v, Vector3 by) => Vertex(v, new Vector3(v.X, v.Y, v.Z) + by, new(v.NX, v.NY, v.NZ));

    private static GlbSceneMeshSpec Merge(string name, int material, List<(MeshVertex[] Vertices, uint[] Indices)> parts)
    {
        var vertices = new List<MeshVertex>();
        var indices = new List<uint>();
        foreach (var part in parts)
        {
            var first = (uint)vertices.Count;
            vertices.AddRange(part.Vertices);
            indices.AddRange(part.Indices.Select(i => first + i));
        }
        return new(name, [.. vertices], [.. indices], [new(0, (uint)indices.Count, (uint)material)]);
    }

    private static ImportedScene Read(string model, string palette)
    {
        var file = new Glb(Path.Combine(Source, model + ".glb"));
        file.EmbedImage(Path.Combine(Source, palette));
        return GlbMeshImporter.LoadScene(file.ToArray(), model);
    }

    /// <summary>A Kenney model as one mesh.</summary>
    private static int Whole(string model, string palette, int material)
    {
        var mesh = Read(model, palette).CreatePreviewMesh();
        return Add(new(model, mesh.Vertices.ToArray(), mesh.Indices.ToArray(),
            [.. mesh.Primitives.ToArray().Select(p => p with { MaterialIndex = (uint)material })]));
    }

    private static int Add(GlbSceneMeshSpec mesh)
    {
        Meshes.Add(mesh);
        return Meshes.Count - 1;
    }

    private static void Node(string id, int? mesh, Vector3 at, params ImportedExtraProperty[] extras) => Node(id, mesh, at, 1, extras);

    private static void Node(string id, int? mesh, Vector3 at, float scale, params ImportedExtraProperty[] extras) =>
        Nodes.Add(new(id, MeshIndex: mesh, Translation: at, Scale: new(scale), Extras: [Text("semanticId", id), .. extras]));

    private static void Require(bool holds, string message)
    {
        if (!holds) throw new InvalidOperationException(message);
    }

    private static ImportedExtraProperty Text(string key, string value) => ImportedExtraProperty.FromString(key, value);
    private static ImportedExtraProperty Number(string key, double value) => ImportedExtraProperty.FromNumber(key, value);
    private static ImportedExtraProperty Flagged(string key) => ImportedExtraProperty.FromBoolean(key, true);
    private static MeshMaterial Paint(string name, float r, float g, float b) => new(name, Shape.Linear(r), Shape.Linear(g), Shape.Linear(b), 1, 0, .85f);
}
