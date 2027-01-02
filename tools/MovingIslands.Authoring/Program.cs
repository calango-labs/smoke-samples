using MovingIslands.Authoring;
using Smoke.Assets.Authoring.World;
using Smoke.Assets.Gltf;

// Writes the level GLB of the Moving Islands sample and cooks it. Run it from the repository root.
// Pass the folder of the unpacked KayKit packs to build the player again as well.
var output = Path.GetFullPath("samples/MovingIslands/Assets");
Directory.CreateDirectory(output);
var level = Path.Combine(output, "level.glb");
GlbSceneWriter.Write(level, Level.Build());
if (args.Length > 0)
    File.WriteAllBytes(Path.Combine(output, "player.glb"), Player.Build(args[0]));

var player = Smoke.Assets.SkinnedModelAuthoring.LoadGlb(Path.Combine(output, "player.glb"));
await player.WriteCookedAsync(Path.Combine(output, "player.smchar"), CancellationToken.None);

// Cooking keeps the files of earlier versions.
var world = Path.Combine(output, "world");
if (Directory.Exists(world))
    Directory.Delete(world, true);
var result = await GlbWorldPipeline.CookWorldAsync(level, world,
    new WorldCookOptions { RequireSemanticIds = true });
Console.WriteLine(result.ToSummaryJson());
return result.Published ? 0 : 1;
