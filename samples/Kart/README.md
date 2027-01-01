# Kart

From the [repository root](../../README.md), run `dotnet run --project samples/Kart -c Release`. Use WASD to drive, hold Space in a turn to drift and release it to boost, R to restart and Escape to exit.

![A drift through a corner of the circuit](preview.jpg)

Race three laps against your own ghost. Hold a drift longer for a longer boost: the bar turns blue, then orange, then pink. The best lap becomes the ghost of the next ones, also after a restart. Grass is slow, and a lost kart returns to the last checkpoint with the clock running.

## How it works

- [KartRace](KartRace.cs) holds the rules and the tuning. In each fixed step `VehicleDrift` applies the tire, drift and boost forces, the physics world steps, and the lap rules follow.
- [VehicleDrift](VehicleDrift.cs) is the drift and its charged boost, built on the public `VehicleController` and `PhysicsWorld`. [VehicleDriftSettings](VehicleDriftSettings.cs) holds its tuning.
- [LapRules](LapRules.cs) counts laps with `CourseProgress`, which follows the kart along the centreline. Driving back and forth over the line counts nothing.
- `PoseTrackRecorder` records each lap and `PoseTrack` replays the best one.
- `VehicleChaseCamera` looks along the travel, so a drift shows the side of the kart.
- [Hud](Hud.cs) draws the lap, the times and the drift charge.

## Change the circuit

`Assets/level.glb` owns the centreline, the checkpoints, the colliders and every placement. Nodes carry their data in glTF extras:

| Extra | Meaning |
| --- | --- |
| `semanticId` | The unique name the game looks up: `spawn`, `rules`, `kart`, `ghost`, `course.1`, `checkpoint.1`, `kart.wheel.1` and so on, without gaps in the numbers |
| `left`, `right`, `bank` | Half widths of the road in metres and its roll in radians at a `course` point |
| `collision`, `meshCollider` | Adds a box around the mesh, or its triangles |
| `surfaceTag` | 1 is road and 2 is grass |
| `laps`, `lostDistance` | Race length, and metres from the centreline where the kart counts as lost |

The level is generated from [Level.cs](../../tools/Kart.Authoring/Level.cs) and the Kenney models next to it. After a change, run this from the repository root. It also cooks the level into `Assets/circuit`.

```powershell
dotnet run --project tools/Kart.Authoring -c Release
```

## Limits

The ghost lasts until the game closes. There are no opponents, sound or gamepad support. The car and the scenery are CC0 models by Kenney. See [LICENSES](LICENSES.md).
