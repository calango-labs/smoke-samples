using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Xunit;

namespace Smoke.Samples.Tests;

internal static class CookedWorldAssert
{
    public static void Matches(string committed, string rebuilt)
    {
        // Smoke 0.2 hashes indented JSON with platform-specific line endings.
        // Keep the exact file list check on the platform that generated the samples.
        if (OperatingSystem.IsWindows())
            Assert.Equal(Files(committed), Files(rebuilt));

        Assert.Equal(Models(committed, out var expected), Models(rebuilt, out var actual));
        Assert.Equal(Region(committed, expected), Region(rebuilt, actual));
        Assert.Equal(Textures(committed), Textures(rebuilt));
    }

    private static string[] Files(string folder) => [.. Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(folder, file)).Order(StringComparer.Ordinal)];

    private static string[] Textures(string folder) => [.. Directory.EnumerateFiles(folder, "*.smkt", SearchOption.AllDirectories)
        .Select(file => Path.GetFileName(file) + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))
        .Order(StringComparer.Ordinal)];

    private static string[] Models(string folder, out Dictionary<string, string> ids)
    {
        ids = new();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(folder, "assets"), "*.smasset"))
        {
            using var archive = ZipFile.OpenRead(file);
            var entries = new List<string>();
            foreach (var entry in archive.Entries.OrderBy(e => e.FullName, StringComparer.Ordinal))
            {
                using var stream = entry.Open();
                byte[] digest;
                if (entry.FullName == "model.json")
                {
                    using var reader = new StreamReader(stream);
                    digest = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd().ReplaceLineEndings("\n")));
                }
                else
                    digest = SHA256.HashData(stream);
                entries.Add(entry.FullName + ":" + Convert.ToHexString(digest));
            }
            ids.Add(Path.GetFileNameWithoutExtension(file), string.Join("|", entries));
        }
        return [.. ids.Values.Order(StringComparer.Ordinal)];
    }

    private static string Region(string folder, Dictionary<string, string> ids)
    {
        var file = Assert.Single(Directory.EnumerateFiles(Path.Combine(folder, "regions"), "*.smregion.json"));
        var region = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
        region.Remove("regionHash");
        foreach (var entity in region["entities"]!.AsArray())
            if (entity!["assetHash"] is JsonNode hash)
                entity["assetHash"] = ids[hash.GetValue<string>()];
        return region.ToJsonString();
    }
}
