using MovingIslands.Authoring;
using Smoke.Assets.Authoring.World;
using Smoke.Assets.Gltf;

// Writes the source GLBs of the Moving Islands sample and cooks the level. Run it from the repository root.
var output = Path.GetFullPath(args.Length > 0 ? args[0] : "samples/MovingIslands/Assets");
Directory.CreateDirectory(output);
var level = Path.Combine(output, "level.glb");
GlbSceneWriter.Write(level, Level.Build());
File.WriteAllBytes(Path.Combine(output, "player.glb"), Player.Build());

var result = await GlbWorldPipeline.CookWorldAsync(level, Path.Combine(output, "world"),
    new WorldCookOptions { RequireSemanticIds = true });
Console.WriteLine(result.ToSummaryJson());
return result.Published ? 0 : 1;
