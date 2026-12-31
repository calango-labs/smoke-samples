using System.Buffers.Binary;
using System.Text.Json.Nodes;

namespace MovingIslands.Authoring;

/// <summary>The JSON and binary chunks of a GLB file, for edits that keep everything else as the author made it.</summary>
internal sealed class Glb
{
    private readonly MemoryStream _bin = new();

    public JsonObject Json { get; }

    public Glb(string path)
    {
        var file = File.ReadAllBytes(path);
        var length = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(12));
        Json = JsonNode.Parse(file.AsSpan(20, length))!.AsObject();
        _bin.Write(file.AsSpan(28 + length, (int)Json["buffers"]![0]!["byteLength"]!));
    }

    /// <summary>The importer reads images only from inside the file.</summary>
    public void EmbedImage(string path)
    {
        foreach (var image in Json["images"]!.AsArray())
        {
            image!.AsObject().Remove("uri");
            image["bufferView"] = AddView(File.ReadAllBytes(path));
            image["mimeType"] = "image/png";
        }
    }

    /// <summary>Copies a clip from another file and binds it to the nodes with the same names.</summary>
    public void AddAnimation(Glb source, string name, string rename)
    {
        var clip = source.Json["animations"]!.AsArray().Single(a => (string)a!["name"]! == name)!.DeepClone();
        clip["name"] = rename;
        var copies = new Dictionary<int, int>();
        foreach (var sampler in clip["samplers"]!.AsArray())
            foreach (var key in (string[])["input", "output"])
            {
                var index = (int)sampler![key]!;
                if (!copies.TryGetValue(index, out var copy))
                    copies.Add(index, copy = AddAccessor(source, index));
                sampler[key] = copy;
            }
        var nodes = Json["nodes"]!.AsArray();
        foreach (var channel in clip["channels"]!.AsArray())
        {
            var target = channel!["target"]!;
            var node = (string)source.Json["nodes"]![(int)target["node"]!]!["name"]!;
            target["node"] = nodes.Index().Single(n => (string?)n.Item!["name"] == node).Index;
        }
        if (Json["animations"] is null) Json["animations"] = new JsonArray();
        Json["animations"]!.AsArray().Add(clip);
    }

    public byte[] ToArray()
    {
        Pad();
        Json["buffers"]![0]!["byteLength"] = (int)_bin.Length;
        var json = System.Text.Encoding.UTF8.GetBytes(Json.ToJsonString());
        int jsonLength = (json.Length + 3) & ~3;
        var file = new byte[28 + jsonLength + (int)_bin.Length];
        var span = file.AsSpan();
        uint[] head = [0x46546C67, 2, (uint)file.Length, (uint)jsonLength, 0x4E4F534A];
        for (int i = 0; i < head.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(span[(i * 4)..], head[i]);
        span.Slice(20, jsonLength).Fill((byte)' ');
        json.CopyTo(span[20..]);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(20 + jsonLength)..], (uint)_bin.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(span[(24 + jsonLength)..], 0x004E4942);
        _bin.ToArray().CopyTo(span[(28 + jsonLength)..]);
        return file;
    }

    // Clips store tightly packed 32-bit floats.
    private int AddAccessor(Glb source, int index)
    {
        var accessor = source.Json["accessors"]![index]!.DeepClone().AsObject();
        var view = source.Json["bufferViews"]![(int)accessor["bufferView"]!]!;
        if ((int)accessor["componentType"]! != 5126 || view["byteStride"] is not null)
            throw new InvalidDataException("Expected packed float animation data.");
        int width = (string)accessor["type"]! switch { "SCALAR" => 1, "VEC3" => 3, "VEC4" => 4, var type => throw new InvalidDataException(type) };
        int offset = ((int?)view["byteOffset"] ?? 0) + ((int?)accessor["byteOffset"] ?? 0);
        accessor["bufferView"] = AddView(source._bin.ToArray().AsSpan(offset, (int)accessor["count"]! * width * 4));
        accessor["byteOffset"] = 0;
        var accessors = Json["accessors"]!.AsArray();
        accessors.Add(accessor);
        return accessors.Count - 1;
    }

    private int AddView(ReadOnlySpan<byte> bytes)
    {
        Pad();
        var views = Json["bufferViews"]!.AsArray();
        views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = (int)_bin.Length, ["byteLength"] = bytes.Length });
        _bin.Write(bytes);
        return views.Count - 1;
    }

    private void Pad()
    {
        while (_bin.Length % 4 != 0) _bin.WriteByte(0);
    }
}
