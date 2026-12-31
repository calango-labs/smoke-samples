using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;

namespace MovingIslands.Authoring;

/// <summary>A blocky explorer, 1.6 m tall and facing +Z, with a skin and four clips in place.</summary>
internal static class Player
{
    private readonly record struct Joint(string Name, int Parent, Vector3 Pivot);
    private readonly record struct Key(float Time, float Leg, float Knee, float Arm, float Lean, float Bob, float Spread = 6);

    private const int Hips = 0, Spine = 1, Head = 2, ArmL = 3, ArmR = 4, LegL = 5, LegR = 6, ShinL = 7, ShinR = 8;

    // Pivots are in model space.
    private static readonly Joint[] Joints =
    [
        new("Hips", -1, new(0, .72f, 0)), new("Spine", Hips, new(0, .8f, 0)), new("Head", Spine, new(0, 1.18f, 0)),
        new("Arm_L", Spine, new(.27f, 1.12f, 0)), new("Arm_R", Spine, new(-.27f, 1.12f, 0)),
        new("Leg_L", Hips, new(.12f, .7f, 0)), new("Leg_R", Hips, new(-.12f, .7f, 0)),
        new("Shin_L", LegL, new(.12f, .38f, 0)), new("Shin_R", LegR, new(-.12f, .38f, 0))
    ];

    private static readonly (string Name, float[] Color)[] Materials =
    [
        ("Skin", [.93f, .68f, .5f]), ("Shirt", [.88f, .27f, .2f]), ("Trousers", [.16f, .25f, .46f]),
        ("Boots", [.3f, .18f, .11f]), ("Hat", [.95f, .75f, .25f]), ("Dark", [.09f, .08f, .1f])
    ];

    private static readonly (string Name, Key[] Keys)[] Clips =
    [
        ("Idle", [new(0, 0, 2, 0, 0, 0), new(1, 0, 4, 4, 2, -.012f, 9), new(2, 0, 2, 0, 0, 0)]),
        ("Walk", Stride(.9f, 28, 26, 26, 4, .02f)),
        ("Run", Stride(.6f, 46, 70, 52, 13, .05f)),
        ("Jump", [new(0, 24, 48, 60, 6, 0, 38), new(.4f, 30, 40, 52, 4, 0, 46), new(.8f, 24, 48, 60, 6, 0, 38)])
    ];

    // Legs and arms swing in opposition. The trailing knee bends as the leg comes forward.
    private static Key[] Stride(float duration, float leg, float knee, float arm, float lean, float bob) =>
        [.. Enumerable.Range(0, 9).Select(i =>
        {
            var phase = MathF.Tau * i / 8;
            return new Key(duration * i / 8, leg * MathF.Cos(phase), knee, arm * MathF.Cos(phase), lean, bob * MathF.Cos(2 * phase));
        })];

    public static byte[] Build()
    {
        using var bin = new MemoryStream();
        var views = new List<object>();
        var accessors = new List<object>();
        var primitives = Mesh().Select(part => (object)new
        {
            attributes = new
            {
                POSITION = Floats([.. part.Vertices.SelectMany(static v => Array(v.Position))], "VEC3", 3, bounds: true),
                NORMAL = Floats([.. part.Vertices.SelectMany(static v => Array(v.Normal))], "VEC3", 3),
                JOINTS_0 = Accessor(View([.. part.Vertices.SelectMany(static v => new byte[] { (byte)v.Joint, 0, 0, 0 })]), 5121, part.Vertices.Count, "VEC4"),
                WEIGHTS_0 = Floats([.. part.Vertices.SelectMany(static _ => new float[] { 1, 0, 0, 0 })], "VEC4", 4)
            },
            indices = Indices(part.Vertices.Count),
            material = part.Material
        }).ToArray();
        var inverseBinds = Floats([.. Joints.SelectMany(static joint => new float[]
            { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, -joint.Pivot.X, -joint.Pivot.Y, -joint.Pivot.Z, 1 })], "MAT4", 16);
        var animations = Clips.Select(clip => Animation(clip.Name, clip.Keys)).ToArray();

        // Node 0 is the mesh. Joint i is node i + 1.
        var nodes = new List<object> { new { name = "Explorer", mesh = 0, skin = 0 } };
        for (int i = 0; i < Joints.Length; i++)
        {
            var children = Enumerable.Range(0, Joints.Length).Where(child => Joints[child].Parent == i).Select(static child => child + 1).ToArray();
            var translation = Array(Local(i));
            nodes.Add(children.Length > 0
                ? new { name = Joints[i].Name, translation, children }
                : new { name = Joints[i].Name, translation });
        }

        return Pack(JsonSerializer.SerializeToUtf8Bytes(new
        {
            asset = new { version = "2.0", generator = "MovingIslands.Authoring" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0, 1 } } },
            nodes,
            meshes = new[] { new { name = "Explorer", primitives } },
            materials = Materials.Select(static m => new
            {
                name = m.Name,
                pbrMetallicRoughness = new { baseColorFactor = new[] { Shape.Linear(m.Color[0]), Shape.Linear(m.Color[1]), Shape.Linear(m.Color[2]), 1 }, metallicFactor = 0f, roughnessFactor = .85f }
            }),
            skins = new[] { new { name = "Explorer", joints = Enumerable.Range(1, Joints.Length), inverseBindMatrices = inverseBinds } },
            animations,
            buffers = new[] { new { byteLength = (int)bin.Length } },
            bufferViews = views,
            accessors
        }), bin.ToArray());

        object Animation(string name, Key[] keys)
        {
            var input = Floats([.. keys.Select(static key => key.Time)], "SCALAR", 1, bounds: true);
            var samplers = new List<object>();
            var channels = new List<object>();
            Channel(Hips, "translation", key => Array(Local(Hips) + new Vector3(0, key.Bob, 0)));
            Channel(Spine, "rotation", static key => Turn(key.Lean, 0));
            Channel(Head, "rotation", static key => Turn(-key.Lean * .7f, 0));
            Channel(ArmL, "rotation", static key => Turn(key.Arm, key.Spread));
            Channel(ArmR, "rotation", key => Turn(name == "Jump" ? key.Arm : -key.Arm, -key.Spread));
            Channel(LegL, "rotation", static key => Turn(-key.Leg, 0));
            Channel(LegR, "rotation", key => Turn(name == "Jump" ? key.Leg * .4f : key.Leg, 0));
            Channel(ShinL, "rotation", key => Turn(Bend(key, 1), 0));
            Channel(ShinR, "rotation", key => Turn(Bend(key, -1), 0));
            return new { name, samplers, channels };

            float Bend(Key key, int side)
            {
                if (name is "Idle" or "Jump") return key.Knee;
                var phase = MathF.Tau * key.Time / keys[^1].Time + (side < 0 ? MathF.PI : 0);
                return 6 + key.Knee * MathF.Max(0, -MathF.Sin(phase));
            }
            void Channel(int joint, string path, Func<Key, float[]> value)
            {
                samplers.Add(new { input, output = Floats([.. keys.SelectMany(value)], path == "rotation" ? "VEC4" : "VEC3", path == "rotation" ? 4 : 3) });
                channels.Add(new { sampler = samplers.Count - 1, target = new { node = joint + 1, path } });
            }
        }

        int View(byte[] bytes)
        {
            while (bin.Length % 4 != 0) bin.WriteByte(0);
            views.Add(new { buffer = 0, byteOffset = (int)bin.Length, byteLength = bytes.Length });
            bin.Write(bytes);
            return views.Count - 1;
        }
        int Accessor(int bufferView, int componentType, int count, string type)
        {
            accessors.Add(new { bufferView, componentType, count, type });
            return accessors.Count - 1;
        }
        int Indices(int count)
        {
            var bytes = new byte[count * 2];
            for (int i = 0; i < count; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), (ushort)i);
            return Accessor(View(bytes), 5123, count, "SCALAR");
        }
        int Floats(float[] values, string type, int width, bool bounds = false)
        {
            var bytes = new byte[values.Length * 4];
            for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
            var bufferView = View(bytes);
            int count = values.Length / width;
            if (!bounds) return Accessor(bufferView, 5126, count, type);
            // glTF requires the range of positions and key times.
            accessors.Add(new
            {
                bufferView, componentType = 5126, count, type,
                min = Enumerable.Range(0, width).Select(c => values.Where((_, i) => i % width == c).Min()).ToArray(),
                max = Enumerable.Range(0, width).Select(c => values.Where((_, i) => i % width == c).Max()).ToArray()
            });
            return accessors.Count - 1;
        }
    }

    private static List<(int Material, List<(Vector3 Position, Vector3 Normal, int Joint)> Vertices)> Mesh()
    {
        const int skin = 0, shirt = 1, trousers = 2, boots = 3, hat = 4, dark = 5;
        var parts = new SortedDictionary<int, List<(Vector3, Vector3, int)>>();
        Add(Hips, new Shape("").Box(trousers, new(-.2f, .64f, -.13f), new(.2f, .84f, .13f)));
        Add(Spine, new Shape("").Prism(shirt, 4, new(0, .82f, 0), new(.19f, .13f), new(0, 1.18f, 0), new(.25f, .15f))
            .Box(boots, new(-.16f, .86f, -.27f), new(.16f, 1.14f, -.14f)));
        Add(Head, new Shape("").Box(skin, new(-.15f, 1.2f, -.14f), new(.15f, 1.46f, .15f))
            .Box(dark, new(-.09f, 1.32f, .145f), new(-.045f, 1.38f, .16f)).Box(dark, new(.045f, 1.32f, .145f), new(.09f, 1.38f, .16f))
            .Prism(hat, 8, new(0, 1.44f, 0), new(.27f), new(0, 1.48f, 0), new(.27f))
            .Prism(hat, 8, new(0, 1.48f, 0), new(.17f), new(0, 1.6f, 0), new(.12f)));
        foreach (var side in (int[])[1, -1])
        {
            Limb(side > 0 ? ArmL : ArmR, shirt, .27f * side, .94f, 1.17f, .065f);
            Limb(side > 0 ? ArmL : ArmR, skin, .27f * side, .74f, .94f, .055f);
            Limb(side > 0 ? LegL : LegR, trousers, .12f * side, .36f, .72f, .085f);
            Limb(side > 0 ? ShinL : ShinR, trousers, .12f * side, .16f, .4f, .075f);
            Add(side > 0 ? ShinL : ShinR, new Shape("").Box(boots, new(.12f * side - .085f, 0, -.1f), new(.12f * side + .085f, .17f, .17f)));
        }
        return [.. parts.Select(static pair => (pair.Key, pair.Value))];

        void Limb(int joint, int material, float x, float low, float high, float half) =>
            Add(joint, new Shape("").Box(material, new(x - half, low, -half), new(x + half, high, half)));
        void Add(int joint, Shape shape)
        {
            foreach (var (material, vertices) in shape.Parts)
            {
                if (!parts.TryGetValue(material, out var list)) parts.Add(material, list = []);
                list.AddRange(vertices.Select(v => (v.Position, v.Normal, joint)));
            }
        }
    }

    private static Vector3 Local(int joint) => Joints[joint].Pivot - (Joints[joint].Parent < 0 ? Vector3.Zero : Joints[Joints[joint].Parent].Pivot);
    private static float[] Array(Vector3 v) => [v.X, v.Y, v.Z];

    // Positive pitch leans forward, positive roll lifts the left arm.
    private static float[] Turn(float pitch, float roll)
    {
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, pitch * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll * MathF.PI / 180);
        return [q.X, q.Y, q.Z, q.W];
    }

    private static byte[] Pack(byte[] json, byte[] bin)
    {
        int jsonLength = (json.Length + 3) & ~3, binLength = (bin.Length + 3) & ~3;
        var glb = new byte[28 + jsonLength + binLength];
        var span = glb.AsSpan();
        uint[] head = [0x46546C67, 2, (uint)glb.Length, (uint)jsonLength, 0x4E4F534A];
        for (int i = 0; i < head.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(span[(i * 4)..], head[i]);
        span.Slice(20, jsonLength).Fill((byte)' ');
        json.CopyTo(span[20..]);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(20 + jsonLength)..], (uint)binLength);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(24 + jsonLength)..], 0x004E4942);
        bin.CopyTo(span[(28 + jsonLength)..]);
        return glb;
    }
}
