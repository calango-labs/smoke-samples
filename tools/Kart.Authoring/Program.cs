using Kart.Authoring;
using Smoke.Assets.Authoring.World;
using Smoke.Assets.Gltf;
using System.IO.Compression;

// Writes the level GLB of the Kart sample and cooks it. Run it from the repository root.
var output = Path.GetFullPath("samples/Kart/Assets");
Directory.CreateDirectory(output);
var level = Path.Combine(output, "level.glb");
GlbSceneWriter.Write(level, Level.Build());

// Cooking keeps the files of earlier versions.
var world = Path.Combine(output, "circuit");
if (Directory.Exists(world))
    Directory.Delete(world, true);
var result = await GlbWorldPipeline.CookWorldAsync(level, world,
    new WorldCookOptions { RequireSemanticIds = true });
Console.WriteLine(result.ToSummaryJson());
foreach (var finding in result.ValidationReport.Findings)
    Console.WriteLine($"{finding.Severity} {finding.Code} {finding.SemanticId}: {finding.Message}");
if (!result.Published)
    return 1;

// The cooked models are ZIP files stamped with the current time. A fixed stamp keeps their bytes stable.
foreach (var file in Directory.EnumerateFiles(world, "*.smasset", SearchOption.AllDirectories))
{
    using var zip = ZipFile.Open(file, ZipArchiveMode.Update);
    foreach (var entry in zip.Entries)
        entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
}
var cooked = Directory.EnumerateFiles(world, "*", SearchOption.AllDirectories).Sum(static f => new FileInfo(f).Length);
Console.WriteLine(Level.Summary);
Console.WriteLine($"level.glb {new FileInfo(level).Length} bytes, circuit {cooked} bytes");
return 0;
